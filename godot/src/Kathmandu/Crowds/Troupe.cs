using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Crowds;

/// <summary>Draws the people of a place, whichever crowd they belong to: one batch for every cut of clothes and level of
/// detail. The few who are nearest are posed by hand, everybody else from the stage.</summary>
internal sealed class Troupe
{
    private const int Stride = 20;
    // Three levels of detail, and the shadows of the nearest, which the middle one throws for them.
    private const int Cast = 3, Buckets = 4;
    /// <summary>How many are posed by hand at a time, and from how near the eye.</summary>
    internal const int Most = 24;
    private const float Near = 11, Rebase = 40;
    internal const float Reach = Kora.SightRange;
    // The batch origin trails the eye. Include that drift, rounding and an outstretched arm.
    private const float Bounds = Reach + Rebase + 3;

    private sealed class Batch
    {
        internal MultiMesh Mesh = null!;
        internal MultiMeshInstance3D Node = null!;
        internal float[] Rows = [];
        internal int Filled;
        internal bool WasFilled;
    }

    private readonly Node3D _root;
    private readonly Look[] _looks;
    private readonly Batch[][] _shown;
    private readonly Batch _shade;
    private readonly Dictionary<Moves, Acting> _acting = [];
    private readonly List<Figure> _live = [];
    private readonly List<(float Far, Figure Who)> _near = [];
    private readonly Stack<Live> _spare = [];
    private readonly Stack<int> _free = new(Enumerable.Range(0, Most).Reverse());
    private readonly int _width;
    private readonly float[] _pixels;
    private readonly byte[] _bytes;
    private readonly Image _image;
    private readonly ImageTexture _texture;
    private Transform3D _view;
    private Vector3 _eye, _player, _origin;
    private Body _you;
    private Footing? _shod;
    private Vector3[] _legs = [];
    private float _tan, _scale, _dt;
    private bool _drawn;
    private int _frame;
    private float _windTime;

    internal IReadOnlyList<Look> Looks => _looks;
    internal Everest.Core.Kathmandu.CityDay? Weather { get; set; }
    /// <summary>For looking at the stage's own poses.</summary>
    internal bool Staged { get; set; }
    /// <summary>For looking closely: told of everybody who has just been posed by hand.</summary>
    internal Action<Figure, Acting>? Posed { get; set; }

    internal Troupe(Node3D root, Look[] looks)
    {
        _root = root;
        _looks = looks;
        _shown = [.. looks.Select((look, i) => Enumerable.Range(0, Buckets).Select(level => Sheet($"People{i}_{level}", look.Meshes[level], look.Material, 2, true, level == Cast)).ToArray())];
        _shade = Sheet("PeopleContacts", new PlaneMesh { Size = Vector2.One, Material = Contact() }, null, 64, false, false);
        // After the bone palette come three face texels, then two cloth texels for the wrap and hem.
        _width = looks.Max(l => l.Rig.Count) * 3 + 5;
        _pixels = new float[_width * 4 * Most];
        _bytes = new byte[_pixels.Length * 4];
        _image = Image.CreateFromData(_width, Most, false, Image.Format.Rgbaf, _bytes);
        _texture = ImageTexture.CreateFromImage(_image);
        foreach (var material in looks.Select(l => l.Material).Distinct())
        {
            material.SetShaderParameter("live", _texture);
            material.SetShaderParameter("crowd_reach", Reach);
        }
    }

    private Batch Sheet(string name, Mesh mesh, Material? material, int count, bool people, bool shadow)
    {
        var batch = new Batch
        {
            Mesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = people, UseCustomData = people, Mesh = mesh, InstanceCount = count,
                VisibleInstanceCount = 0, CustomAabb = new(-Vector3.One * Bounds, Vector3.One * (2 * Bounds))
            },
            Rows = new float[count * (people ? Stride : 12)]
        };
        batch.Node = new MultiMeshInstance3D
        {
            Name = name, Multimesh = batch.Mesh, MaterialOverride = material, Visible = false, PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.Off
        };
        _root.AddChild(batch.Node);
        return batch;
    }

    // A soft dark pool under each pair of feet, which the phone-class renderer cannot shade itself.
    private static StandardMaterial3D Contact()
    {
        var spot = new GradientTexture2D
        {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(.5f, 0),
            Gradient = new Gradient { Offsets = [0, .45f, 1], Colors = [new(0, 0, 0, .5f), new(0, 0, 0, .28f), new(0, 0, 0, 0)] }
        };
        return new() { AlbedoTexture = spot, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, RenderPriority = 1 };
    }

    /// <summary>A new frame. Of the player's own body the people need to know where the shoes and the <paramref name="legs"/>
    /// are, from hip to ankle, as long as they walk about.</summary>
    internal void Begin(float dt, Camera3D eye, Vector3 player, Body you, Footing? shod = null, Vector3[]? legs = null)
    {
        (_dt, _eye, _player, _you, _shod, _legs) = (dt, eye.GlobalPosition, player, you, shod, legs ?? []);
        _view = eye.GlobalTransform.AffineInverse();
        var size = eye.GetViewport().GetVisibleRect().Size;
        _tan = Tan(Mathf.DegToRad(eye.Fov) / 2) * Max(1.9f, size.X / Max(1, size.Y));
        _scale = 60 / eye.Fov;
        // Numbers stay small and exact wherever in the city this is.
        if (!_drawn || _origin.DistanceSquaredTo(_eye) > Rebase * Rebase) _origin = _eye.Round();
        foreach (var level in _shown) foreach (var batch in level) batch.Filled = 0;
        _shade.Filled = 0;
        _near.Clear();
        _drawn = true;
        _frame++;
        _windTime = (_windTime + dt) % (Mathf.Tau * 1000);
    }

    /// <summary>How near a lens that isn't anybody's eye may come to somebody, in metres: whoever it would go through is left out
    /// of the picture, but not their shadow.</summary>
    internal float Clear { get; set; }

    /// <summary>Whether somebody was in the last picture.</summary>
    internal bool Drew(Figure f) => _drawn && f.Shown == _frame;

    private bool InView(Vector3 seen) => seen.Z <= 1 && Abs(seen.X) <= -seen.Z * _tan * 1.25f + 2;

    // A gate in the picture, or close enough to turn back to, cannot recycle walkers.
    internal bool Watched(Vector3 at, float buffer = 40)
    {
        var seen = _view * (at + Vector3.Up * .9f);
        return seen.LengthSquared() < buffer * buffer || seen.LengthSquared() < (Reach + 4) * (Reach + 4) && InView(seen);
    }

    /// <summary>The seed somebody goes by. The shader takes a tone of skin from it for all but the visitors, who are over two and
    /// keep their own.</summary>
    internal static float Tone(Look look, float any) => ((look.Role & Role.Visitor) != 0 ? 2 : 0) + any * .98f;

    private int Index(Figure f) => f.Index >= 0 ? f.Index : f.Index = Array.IndexOf(_looks, f.Look);

    /// <summary>One figure of this frame. <paramref name="seat"/> is where somebody sits who is carried along, and
    /// <paramref name="pool"/> how wide the dark is under their feet.</summary>
    internal void Show(Figure f, Transform3D? seat = null, float pool = .7f, Func<Vector3, float>? ground = null)
    {
        var at = seat?.Origin ?? f.Here;
        var seen = _view * (at + Vector3.Up * .9f);
        float d = seen.Length();
        if (d > Reach) return;
        if (seat is null)
        {
            float far = Min(d, at.DistanceTo(_player) * 1.6f);
            if (far < Near || f.Live is not null)
            {
                bool contact = f.Passer is { Heeds: true } or { Voicing: not Meant.None } || f.Line is not null;
                _near.Add((far * (f.Live is null ? 1 : .8f) * (contact && far < 5 ? .36f : 1), f));
            }
        }
        var live = f.Live;
        // Even one behind the eye goes on standing on their own feet.
        if (live is not null && _acting.TryGetValue(f.Look.Moves, out var acting))
        {
            if (ConversationBeat.Expressive(f.Clip)) live.Room = Room(f);
            var pose = _pixels.AsSpan(live.Row * _width * 4, _width * 4);
            float rain = 0;
            var wind = System.Numerics.Vector2.Zero;
            if (!f.Sheltered && seat is null && Weather is { } day)
            {
                float exposed = 1 - StreetWeather.CoverAt(at + Vector3.Up * 1.4f);
                rain = day.Rain * exposed;
                var flow = new System.Numerics.Vector2(day.WindX, day.WindZ);
                float speed = flow.Length();
                // Street gusts travel down the lines of flags. Each loose hem lags its own seam.
                float gust = Everest.Core.Kathmandu.Breeze.Gust(at.X, at.Z, _windTime - .45f * (f.Seed % 1), rain);
                wind = flow * (exposed * (1.3f + .105f * Min(10, speed)) * gust / Max(1, speed));
            }
            live.Pose(f, acting, _dt, _player, _you, _shod, _legs, ground, pose[..(f.Look.Rig.Count * 12)], pose[^8..], wind, rain);
            live.WriteFace(pose[^20..^8]);
            Posed?.Invoke(f, acting);
        }
        if (d > 11 && !InView(seen)) return;
        float close = d / _scale;
        // Submit the same figure once. Keep the finer cut a little longer
        // on retreat so a shoulder swing cannot alternate two silhouettes.
        float fine = f.Detail == 0 ? 9.5f : 8.5f;
        float middle = f.Detail is 0 or 1 ? 26 : 24;
        int level = f.Detail = close < fine ? 0 : close < middle ? 1 : 2;
        int look = Index(f);
        var basis = seat?.Basis ?? new Basis(Vector3.Up, f.Yaw + (f.Passer?.Swivel ?? 0)).Scaled(Vector3.One * f.Size);
        var (a, b, t) = live is { Drawn: true } ? (-1 - live.Row, -1 - live.Row, 0f) : f.Rows();
        bool through = seat is null && ((_eye - at) with { Y = 0 }).Length() < Clear && _eye.Y < at.Y + 2 * f.Size;
        float wet = f.Sheltered || seat is not null ? 0 : Weather?.Wetness ?? 0;
        if (!through) Put(_shown[look][level], basis, at, f, a, b, t, wet);
        f.Shown = _frame;
        if (level < 2) Put(_shown[look][Cast], basis, at, f, a, b, t, wet);
        if (d < 45 && seat is null) Pool(at, f.Yaw, .62f * f.Size, pool);
    }

    // Only active gestures look at neighbours, bounded by the existing close-pose pool.
    private float Room(Figure f)
    {
        float nearest = 1.15f;
        foreach (var other in _live)
        {
            if (other == f || Abs(f.Here.Y - other.Here.Y) > 1.3f) continue;
            var delta = (f.Here - other.Here) with { Y = 0 };
            nearest = Min(nearest, delta.Length());
        }
        return Mathf.SmoothStep(.54f, 1.05f, nearest);
    }

    private void Put(Batch batch, Basis basis, Vector3 at, Figure f, float a, float b, float t, float wet)
    {
        int o = batch.Filled++ * Stride;
        if (o + Stride > batch.Rows.Length) Array.Resize(ref batch.Rows, batch.Rows.Length * 2);
        var row = batch.Rows.AsSpan(o, Stride);
        at -= _origin;
        (row[0], row[1], row[2], row[3]) = (basis.X.X, basis.Y.X, basis.Z.X, at.X);
        (row[4], row[5], row[6], row[7]) = (basis.X.Y, basis.Y.Y, basis.Z.Y, at.Y);
        (row[8], row[9], row[10], row[11]) = (basis.X.Z, basis.Y.Z, basis.Z.Z, at.Z);
        // The fractional part never spills into the prop mask, even in a downpour.
        // A negative mask marks a streamed shopkeeper, using the same batch and wardrobe.
        float mask = f.Props + .375f * wet;
        (row[12], row[13], row[14], row[15]) = (f.Dye.R, f.Dye.G, f.Dye.B, Keepers.BehindCounter(f) ? -1 - mask : mask);
        (row[16], row[17], row[18], row[19]) = (a, b, t, f.Seed);
    }

    /// <summary>The dark under something that stands on the ground.</summary>
    internal void Pool(Vector3 at, float yaw, float wide, float deep)
    {
        int o = _shade.Filled++ * 12;
        if (o + 12 > _shade.Rows.Length) Array.Resize(ref _shade.Rows, _shade.Rows.Length * 2);
        var row = _shade.Rows.AsSpan(o, 12);
        float c = Cos(yaw), k = Sin(yaw);
        at -= _origin;
        (row[0], row[1], row[2], row[3]) = (c * wide, 0, k * deep, at.X);
        (row[4], row[5], row[6], row[7]) = (0, 1, 0, at.Y + .012f);
        (row[8], row[9], row[10], row[11]) = (-k * wide, 0, c * deep, at.Z);
    }

    /// <summary>Hand it all to the renderer, and say who is posed by hand from the next frame on.</summary>
    internal void End()
    {
        foreach (var level in _shown) foreach (var batch in level) Send(batch, Stride);
        Send(_shade, 12);
        if (_live.Count > 0)
        {
            MemoryMarshal.AsBytes(_pixels.AsSpan()).CopyTo(_bytes);
            _image.SetData(_width, Most, false, Image.Format.Rgbaf, _bytes);
            _texture.Update(_image);
        }
        Choose();
    }

    private void Send(Batch batch, int stride)
    {
        int n = batch.Filled;
        // Only the first empty frame needs to retire a batch. Leave live batches
        // in their original order, including shadow-only and contact instances.
        if (n == 0 && !batch.WasFilled) return;
        batch.WasFilled = n > 0;
        if (n > 0)
        {
            int room = batch.Rows.Length / stride;
            if (batch.Mesh.InstanceCount != room) batch.Mesh.InstanceCount = room;
            batch.Mesh.Buffer = batch.Rows;
            batch.Node.Position = _origin;
        }
        if (batch.Mesh.VisibleInstanceCount != n) batch.Mesh.VisibleInstanceCount = n;
        if (batch.Node.Visible != n > 0) batch.Node.Visible = n > 0;
    }

    private void Choose()
    {
        _near.Sort((a, b) => a.Far.CompareTo(b.Far));
        for (int i = _live.Count - 1; i >= 0; i--)
        {
            var f = _live[i];
            int rank = _near.FindIndex(n => n.Who == f);
            // Out of the crowd altogether, or only further off than the others by now.
            f.Live!.Leaving = Staged || rank < 0 || rank >= Most || _near[rank].Far > Near;
            if (rank >= 0 && (!f.Live.Leaving || f.Live.In > 0)) continue;
            Release(f);
        }
        if (Staged) return;
        for (int i = 0; i < _near.Count && _free.Count > 0; i++)
        {
            var (far, f) = _near[i];
            if (far > Near) break;
            if (f.Live is not null) continue;
            if (!_acting.ContainsKey(f.Look.Moves)) _acting[f.Look.Moves] = new Acting(f.Look.Rig);
            f.Live = _spare.Count > 0 ? _spare.Pop() : new Live();
            f.Live.Begin(f, _free.Pop());
            _live.Add(f);
        }
    }

    private void Release(Figure f)
    {
        _free.Push(f.Live!.Row);
        _spare.Push(f.Live);
        if (f.Passer is { } pass) pass.Feet = null;
        f.Live = null;
        _live.Remove(f);
    }

    /// <summary>Nobody is near enough to be drawn.</summary>
    internal void Rest()
    {
        if (!_drawn) return;
        _drawn = false;
        foreach (var batch in _shown.SelectMany(l => l).Append(_shade))
        {
            batch.Filled = 0;
            Send(batch, batch == _shade ? 12 : Stride);
        }
        while (_live.Count > 0) Release(_live[^1]);
    }
}
