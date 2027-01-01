using System;
using Everest.Core.Kathmandu;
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
    private readonly CityDay _day;
    private readonly Node3D _city;
    private float _held;
    internal Action<Vector3, float>? PlayerSplash { get; set; }
    private Vector3 _viewer;
    private int _count;
    private float _splashDelay;

    internal RoadContacts(Node3D root, CityDay day)
    {
        _city = root;
        _day = day;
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
    private float Water(Vector3 at, RoadSurface surface) =>
        Math.Max(StreetWeather.WaterAt(at), Mathf.SmoothStep(.48f, .97f, _day.Puddles)
            * Mathf.SmoothStep(.11f, .41f, surface.Depression * 18));

    private void Burst(Vector3 at, Vector3 wake, bool water, float power, bool shoe)
    {
        int amount = water ? shoe ? 3 + (int)(5 * power) : 7 : 2;
        for (int i = 0; i < amount && _count < Capacity; i++)
        {
            var jitter = new Vector3(_random.NextSingle() - .5f, 0, _random.NextSingle() - .5f);
            float scale = shoe ? water ? .34f + .23f * power : .44f : 1;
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
        float damp = Math.Max(rain, _day.Wetness);
        bool wet = damp > .2f || _day.Puddles > .1f;
        float power = wet ? Water(point, surface) * (1 - StreetWeather.CoverAt(point)) : surface.Dust * (1 - 5 * damp);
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

    internal void Foot(Vector3 point, bool inside, float rain, bool player, float speed, bool landing = false)
    {
        if (!player && point.DistanceSquaredTo(_viewer) > 10 * 10) return;
        if (player && !inside && StreetWeather.OnHood(point))
        {
            HoodContact(point, _day.Wetness, speed);
            return;
        }
        inside |= Shechen.Site.Inside(point) > .5f;
        float exposed = inside || Canopy(point) ? 0 : 1 - StreetWeather.CoverAt(point);
        var surface = inside ? new RoadSurface(GroundKind.Concrete) : RoadSurface.At(point);
        if (!inside && (Shechen.Site.Raised(point) > 0 || surface.Kind == GroundKind.Soil && Shechen.Site.OnWay(point, 1)))
            surface = new RoadSurface(GroundKind.Stone);
        float water = exposed > 0 && _day.Puddles > 0 ? exposed * Water(point, surface) : 0;
        float damp = exposed * Math.Max(rain, _day.Wetness);
        if (landing) water = Math.Max(water, .5f * damp);
        bool splash = water > .1f;
        float power = water * (landing ? 1 : .50f + .36f * Mathf.SmoothStep(2.55f, 5.55f, speed));
        _audio.Foot(point, surface.Kind, inside, player, landing ? 5.55f : speed, splash ? power : 0);
        if (splash)
        {
            Burst(point, Vector3.Zero, true, power, true);
            if (player) PlayerSplash?.Invoke(point, power);
        }
        else if (damp < .13f && surface.Dust > .35f)
            Burst(point, Vector3.Zero, false, surface.Dust * (1 - damp / .13f), true);
    }

    // Contact.Centre is the point on the painted triangles. The coarse box
    // can identify the parked vehicle but must never set the splash height.
    internal void Palm(Vector3 point)
    {
        if (_day.Wetness <= .1f || StreetWeather.CoverAt(point) > 0) return;
        bool pressing = _held > 0;
        _held = .18f;
        if (pressing) return;
        if (!StreetWeather.OnHood(point))
        {
            using var ray = PhysicsRayQueryParameters3D.Create(point + Vector3.Up * 3, point - Vector3.Up * .3f, 8);
            using var hit = _city.GetWorld3D().DirectSpaceState.IntersectRay(ray);
            if (hit.Count == 0 || hit["collider"].AsGodotObject() is not StaticBody3D parked
                || parked.GetParent().Name.ToString() != "Kerbside" || !parked.Name.ToString().StartsWith("Parked")
                || parked.GetNodeOrNull<MeshInstance3D>("Body") is not { } shell) return;
            var bounds = shell.Mesh.GetAabb();
            var local = shell.ToLocal(point);
            float depth = local.Z - bounds.Position.Z;
            if (depth < .08f || depth > bounds.Size.Z * .28f || !bounds.Grow(.03f).HasPoint(local)) return;
        }
        Displace(point, _day.Wetness, 5.55f);
    }

    // Called once at actual support, never merely for passing close to a car.
    internal void HoodContact(Vector3 point, float wetness, float speed = 4.5f)
    {
        if (StreetWeather.OnHood(point)) Displace(point, wetness, speed);
    }

    private void Displace(Vector3 point, float wetness, float speed)
    {
        float power = Math.Clamp(wetness * (1 - StreetWeather.CoverAt(point + Vector3.Up * .3f)), 0, 1);
        _audio.Foot(point, GroundKind.Concrete, false, true, speed, power > .1f ? power : 0);
        if (power <= .1f) return;
        Burst(point, Vector3.Zero, true, power, true);
        PlayerSplash?.Invoke(point, power);
    }

    internal void Step(float dt, Vector3 viewer, float daylight)
    {
        _viewer = viewer;
        _held -= dt;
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
