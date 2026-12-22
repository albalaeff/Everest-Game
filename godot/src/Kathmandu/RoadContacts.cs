using System;
using Godot;

namespace Everest.Kathmandu;

/// <summary>One world-space pool for loose material and water displaced at ground contacts.
/// The driver, traffic and walking cast never spawn their own emitter or audio nodes.</summary>
internal sealed class RoadContacts
{
    private readonly record struct Trace(Vector3 Point, Vector3 Velocity, float Life, float Size, float Alpha, bool Water)
    {
        internal float Age { get; init; }
    }

    private const int Capacity = 128;
    private readonly Trace[] _traces = new Trace[Capacity];
    private readonly float[] _buffer = new float[Capacity * 16];
    private readonly MultiMesh _cloud = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseColors = true,
        Mesh = new QuadMesh { Size = Vector2.One },
        InstanceCount = Capacity,
        VisibleInstanceCount = 0
    };
    private readonly Random _random = new(598);
    private readonly GroundAudio _audio;
    private Vector3 _viewer;
    private int _count;
    private float _splashDelay;

    internal RoadContacts(Node3D root)
    {
        _audio = new GroundAudio(root);
        root.AddChild(new MultiMeshInstance3D
        {
            Name = "RoadContacts",
            Multimesh = _cloud,
            PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                BillboardKeepScale = true,
                VertexColorUseAsAlbedo = true,
                AlbedoTexture = new GradientTexture2D
                {
                    Width = 32, Height = 32, Fill = GradientTexture2D.FillEnum.Radial,
                    FillFrom = new(.5f, .5f), FillTo = new(1, .5f),
                    Gradient = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0)] }
                }
            }
        });
    }

    internal void Stop() => _audio.Stop();
    internal void Listener(bool inside, bool cabin) => _audio.Listener(inside, cabin);

    // The terminal canopy extends past the hall. Its sheltered apron gets a dry contact.
    internal static bool Canopy(Vector3 p) => p.X is >= 656.4f and <= 689 && Math.Abs(p.Z - 150) <= 42.5f;

    // Same physical basin and fill curve as street_ground. Painted seams and
    // shader-only flecks of moisture have no displaced volume.
    private static float Water(RoadSurface surface, float rain) =>
        Mathf.SmoothStep(.48f, .97f, rain) * Mathf.SmoothStep(.11f, .41f, surface.Depression * 18);

    private void Burst(Vector3 at, Vector3 wake, bool water, float power, bool shoe)
    {
        int amount = water ? shoe ? 4 : 7 : 2;
        for (int i = 0; i < amount && _count < Capacity; i++)
        {
            var jitter = new Vector3(_random.NextSingle() - .5f, 0, _random.NextSingle() - .5f);
            float scale = shoe ? .44f : 1;
            float lift = (.55f + _random.NextSingle()) * scale;
            var velocity = water
                ? (wake + jitter * 2.4f) * scale + Vector3.Up * lift * 1.65f
                : (wake * .32f + jitter * .48f) * scale + new Vector3(.21f, lift * .3f, .1f);
            float life = water ? velocity.Y / 4.905f : .52f + .58f * _random.NextSingle();
            float size = (water ? .037f : .44f) * (.7f + .64f * _random.NextSingle()) * scale;
            _traces[_count++] = new(at + Vector3.Up * .032f, velocity, life, size,
                (water ? .82f : .24f) * power, water);
        }
    }

    internal void Tyre(Vector3 point, Vector3 velocity, Vector3 outwards, RoadSurface surface, float rain, float dt)
    {
        float speed = velocity.Length();
        if (speed < 1.4f || point.DistanceSquaredTo(_viewer) > 22 * 22 || Canopy(point)) return;
        bool wet = rain > .2f;
        float power = wet ? Water(surface, rain) : surface.Dust * (1 - 5 * rain);
        power *= Mathf.SmoothStep(1.4f, 7, speed);
        // Distance-based density so changing physics tick rate does not double the wake.
        if (power < .03f || _random.NextSingle() > speed * dt * (wet ? 3.8f : 1.5f)) return;
        Burst(point, outwards * 1.28f - velocity.LimitLength(18) * .1f, wet, power, false);
        if (wet && power > .32f && _splashDelay <= 0 && point.DistanceSquaredTo(_viewer) < 11 * 11)
        {
            _audio.Splash(point, power);
            _splashDelay = .22f;
        }
    }

    internal void Foot(Vector3 point, bool inside, float rain, bool player, float speed)
    {
        if (!player && point.DistanceSquaredTo(_viewer) > 10 * 10) return;
        if (inside || Canopy(point)) rain = 0;
        var surface = inside ? new RoadSurface(GroundKind.Concrete) : RoadSurface.At(point);
        float water = Water(surface, rain);
        bool splash = water > .1f;
        _audio.Foot(point, surface.Kind, inside, player, speed, splash ? water : 0);
        if (splash) Burst(point, Vector3.Zero, true, water, true);
        else if (rain < .13f && surface.Dust > .35f)
            Burst(point, Vector3.Zero, false, surface.Dust * (1 - rain / .13f), true);
    }

    internal void Step(float dt, Vector3 viewer, float daylight)
    {
        _viewer = viewer;
        _splashDelay -= dt;
        if (_count == 0) return;
        float light = .12f + daylight * .88f;
        int live = 0;
        for (int i = 0; i < _count; i++)
        {
            var trace = _traces[i];
            float t = trace.Age + dt;
            if (t >= trace.Life) continue;
            var pos = trace.Point + trace.Velocity * t;
            if (trace.Water) pos.Y -= 4.905f * t * t;
            float phase = t / trace.Life;
            int row = live * 16;
            _traces[live++] = trace with { Age = t };
            // Three transform rows, followed by linear RGBA for the whole instance.
            _buffer[row] = _buffer[row + 5] = _buffer[row + 10] = trace.Size * (trace.Water ? 1 : .45f + phase);
            _buffer[row + 3] = pos.X;
            _buffer[row + 7] = pos.Y;
            _buffer[row + 11] = pos.Z;
            _buffer[row + 12] = light * (trace.Water ? .66f : .58f);
            _buffer[row + 13] = light * (trace.Water ? .78f : .43f);
            _buffer[row + 14] = light * (trace.Water ? .84f : .28f);
            _buffer[row + 15] = trace.Alpha * (1 - phase * phase);
        }
        _count = live;
        if (live > 0) _cloud.Buffer = _buffer;
        _cloud.VisibleInstanceCount = live;
    }
}
