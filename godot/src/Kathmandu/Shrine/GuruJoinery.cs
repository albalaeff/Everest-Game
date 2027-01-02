using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>Instanced joinery. The dimensions are in metres even on a turned piece.
/// Each storey gets one draw per profile and finish, independent of the number of repeats.</summary>
internal sealed class GuruJoinery(Node3D building)
{
    internal enum Finish { Paint, Timber, Stone, Gold, Steel, Glass, Lamp, Brocade, Floral, Lacquer }
    private enum Profile { Panel, Moulding, Shaft, Flare, Bead, Ring }
    private readonly record struct Piece(Transform3D Pose, Color Colour);
    private readonly Dictionary<(Profile, Finish), List<Piece>> _pieces = [];
    private readonly Dictionary<Finish, StandardMaterial3D> _surface = [];
    private readonly Dictionary<Profile, Mesh> _forms = new()
    {
        [Profile.Panel] = new BoxMesh(),
        [Profile.Moulding] = GuruCarving.Moulding(),
        [Profile.Shaft] = new CylinderMesh { Height = 1, RadialSegments = 28, Rings = 1 },
        [Profile.Flare] = new CylinderMesh { Height = 1, RadialSegments = 48, Rings = 1, BottomRadius = .32f, TopRadius = .5f },
        [Profile.Bead] = new SphereMesh { RadialSegments = 24, Rings = 13 },
        [Profile.Ring] = new TorusMesh { InnerRadius = .38f, OuterRadius = .5f, Rings = 48, RingSegments = 12 }
    };

    private readonly Dictionary<Profile, Mesh> _distant = new()
    {
        [Profile.Moulding] = new BoxMesh(),
        [Profile.Shaft] = new CylinderMesh { Height = 1, RadialSegments = 8, Rings = 0 },
        [Profile.Flare] = new CylinderMesh { Height = 1, RadialSegments = 12, Rings = 0, BottomRadius = .32f, TopRadius = .5f },
        [Profile.Bead] = new SphereMesh { RadialSegments = 8, Rings = 4 },
        [Profile.Ring] = new TorusMesh { InnerRadius = .38f, OuterRadius = .5f, Rings = 12, RingSegments = 5 }
    };

    // Bake the gradient of a periodic height field once, not per fragment. Cut lines
    // follow the grain. The gilding has a much shallower chased repeat than the timber.
    private static Texture2D Relief(Finish finish, out Texture2D albedo)
    {
        const int n = 256;
        var heights = new float[n * n];
        byte[] pixels = new byte[n * n * 3];
        var rng = new Random(898 + (int)finish);
        byte[] patina = new byte[n * n * 3];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = Tau * x / n, v = Tau * y / n;
                float cut = 19 * v + 1.45f * Sin(2 * u + Sin(v)) + .26f * Sin(7 * u - 2 * v);
                float grain = .32f * Sin(cut) + .18f * Sin(3 * cut + 4 * v) + .1f * Sin(5 * cut);
                float tooth = rng.NextSingle() - .5f;
                heights[y * n + x] = finish switch
                {
                    Finish.Stone => .13f * tooth + .07f * Sin(5 * u + 2 * v + 3 * Sin(4 * v)),
                    Finish.Timber => grain + tooth * .16f,
                    Finish.Paint => .34f * grain + tooth * .075f,
                    Finish.Gold => .06f * Sin(24 * u + 3 * Sin(12 * v)) + tooth * .06f,
                    Finish.Steel => .025f * Sin(77 * v) + .02f * tooth,
                    Finish.Brocade => .17f * (Sin(62 * v) + Sin(56 * u)) + tooth * .12f,
                    _ => .18f * tooth + .13f * Sin(9 * u + 3 * Sin(4 * v))
                };
                float brush = Sin(6 * u + 3 * Sin(v)) * Sin(5 * v + Sin(3 * u));
                float light = finish switch
                {
                    // Keep fine stone grain without the regular brush grid on the long flights.
                    Finish.Stone => .938f + .06f * tooth + .012f * Sin(2 * u + Sin(3 * v) + 2 * Sin(u - v)),
                    Finish.Timber => .84f + .25f * grain + .04f * brush,
                    Finish.Paint => .938f + .067f * grain + .04f * brush,
                    Finish.Steel => .978f + .014f * tooth,
                    Finish.Gold => .955f + .04f * brush - .135f * Max(0, 1.7f * brush + tooth - .76f),
                    Finish.Brocade => .9f + .09f * heights[y * n + x] + .04f * brush,
                    _ => .938f + .035f * brush + .06f * tooth
                };
                int k = (y * n + x) * 3;
                patina[k] = (byte)(255 * Min(1, light));
                patina[k + 1] = (byte)(255 * Min(1, light * .992f));
                patina[k + 2] = (byte)(255 * Min(1, light * .983f));
            }
        using var tint = Image.CreateFromData(n, n, false, Image.Format.Rgb8, patina);
        tint.GenerateMipmaps();
        albedo = ImageTexture.CreateFromImage(tint);
        float H(int x, int y) => heights[(y & (n - 1)) * n + (x & (n - 1))];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = (y * n + x) * 3;
                var normal = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), 1).Normalized();
                pixels[i] = (byte)(127.5f * (1 + normal.X));
                pixels[i + 1] = (byte)(127.5f * (1 + normal.Y));
                pixels[i + 2] = (byte)(127.5f * (1 + normal.Z));
            }
        using var image = Image.CreateFromData(n, n, false, Image.Format.Rgb8, pixels);
        image.GenerateMipmaps(true);
        return ImageTexture.CreateFromImage(image);
    }

    internal Material Surface(Finish f)
    {
        if (_surface.TryGetValue(f, out var found)) return found;
        var m = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
            Roughness = f switch { Finish.Gold => .36f, Finish.Steel => .22f, Finish.Glass => .14f,
                Finish.Paint => .52f, Finish.Timber => .66f, _ => .85f },
            Metallic = f switch { Finish.Gold => .76f, Finish.Steel => .85f, _ => 0 }
        };
        if (f is Finish.Floral or Finish.Lacquer)
            GuruPaint.Apply(m, f == Finish.Lacquer);
        else if (f == Finish.Lamp)
        {
            m.EmissionEnabled = true;
            m.Emission = new Color("ffe5af");
            m.EmissionEnergyMultiplier = 1.6f;
        }
        else if (f == Finish.Glass)
        {
            m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            m.AlbedoColor = new Color(1, 1, 1, .23f);
        }
        else
        {
            m.Uv1Triplanar = m.Uv1WorldTriplanar = true;
            m.Uv1Scale = Vector3.One * 1.55f;
            m.NormalEnabled = true;
            m.NormalTexture = Relief(f, out var grain);
            m.AlbedoTexture = grain;
            m.NormalScale = .64f;
            if (f == Finish.Stone) m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        }
        return _surface[f] = m;
    }

    private void PieceAt(Profile profile, Vector3 at, Vector3 size, string colour, Finish f, Basis axes)
    {
        if (!_pieces.TryGetValue((profile, f), out var group)) _pieces[(profile, f)] = group = [];
        group.Add(new(new(axes * Basis.FromScale(size), at), new Color(colour)));
    }

    internal void Box(Vector3 at, Vector3 size, string colour, Finish f = Finish.Paint, Basis? axes = null) =>
        PieceAt(f is Finish.Stone or Finish.Glass || Max(size.X, Max(size.Y, size.Z)) > 1.9f ? Profile.Panel : Profile.Moulding, at, size, colour, f, axes ?? Basis.Identity);

    internal void Oval(Vector3 at, Vector3 size, string colour, Finish f = Finish.Gold, Basis? axes = null) =>
        PieceAt(Profile.Bead, at, size, colour, f, axes ?? Basis.Identity);

    internal void Rim(Vector3 at, float diameter, string colour, Finish f = Finish.Gold, Basis? axes = null) =>
        PieceAt(Profile.Ring, at, Vector3.One * diameter, colour, f, axes ?? new Basis(Vector3.Right, PI / 2));

    internal void Turned(Vector3 at, float diameter, float height, string colour, Finish f = Finish.Gold, bool flare = false, Basis? axes = null) =>
        PieceAt(flare ? Profile.Flare : Profile.Shaft, at, new(diameter, height, diameter), colour, f, axes ?? Basis.Identity);

    internal void Rod(Vector3 a, Vector3 b, float diameter, string colour, Finish f = Finish.Steel)
    {
        var d = b - a;
        var axis = new Basis(new Quaternion(Vector3.Up, d.Normalized()));
        Turned((a + b) / 2, diameter, d.Length(), colour, f, axes: axis);
    }

    // Trace across batches in building coordinates before instancing. The
    // headless renderer does not retain MultiMesh transforms for readback.
    private readonly Houses.Seams? _seams = OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_GURU") == "1"
        ? new(null, 0, _ => 0) : null;
    private int _panelCount;

    internal bool PanelsClear() => _panelCount > 0 && _seams?.Report(.001f, minimumArea: 0) == 0;

    internal void Mount(Node3D room, string name, float reach)
    {
        foreach (var ((profile, f), pieces) in _pieces)
        {
            if (_seams != null && profile == Profile.Panel && f != Finish.Glass)
            {
                var frame = room == building ? Transform3D.Identity : room.Transform;
                foreach (var piece in pieces)
                    _seams.Box($"{room.Name}/{name}/{f}", ++_panelCount, HashCode.Combine(f, piece.Colour), frame * piece.Pose);
            }

            void Instances(Mesh form, float from, float to)
            {
                var many = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = form,
                    UseColors = true, InstanceCount = pieces.Count
                };
                for (int i = 0; i < pieces.Count; i++)
                {
                    many.SetInstanceTransform(i, pieces[i].Pose);
                    many.SetInstanceColor(i, pieces[i].Colour);
                }
                room.AddChild(new MultiMeshInstance3D
                {
                    Name = $"{name}{profile}{f}{(int)from}", Multimesh = many, MaterialOverride = Surface(f),
                    VisibilityRangeBegin = from, VisibilityRangeEnd = to,
                    CastShadow = f is Finish.Glass or Finish.Lamp
                        ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On
                });
            }
            // Keep each piece in place at distance, reducing only the number
            // of subdivisions on mouldings, round shafts and small ornaments.
            if (reach > 22 && _distant.TryGetValue(profile, out var simpler))
            {
                Instances(_forms[profile], 0, 22);
                Instances(simpler, 22, reach);
                Kit.Align(room, 2);
            }
            else Instances(_forms[profile], 0, reach);
        }
        _pieces.Clear();
    }
}
