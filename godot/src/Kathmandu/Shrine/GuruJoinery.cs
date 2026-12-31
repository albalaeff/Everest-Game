using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>Instanced joinery. The dimensions are in metres even on a turned piece.
/// Each storey gets one draw per profile and finish, independent of the number of repeats.</summary>
internal sealed class GuruJoinery
{
    internal enum Finish { Paint, Timber, Stone, Gold, Steel, Glass, Lamp, Brocade }
    private enum Profile { Panel, Shaft, Flare, Bead, Ring }
    private readonly record struct Piece(Transform3D Pose, Color Colour);
    private readonly Dictionary<(Profile, Finish), List<Piece>> _pieces = [];
    private readonly Dictionary<Finish, StandardMaterial3D> _surface = [];
    private readonly Dictionary<Profile, Mesh> _forms = new()
    {
        [Profile.Panel] = new BoxMesh(),
        [Profile.Shaft] = new CylinderMesh { Height = 1, RadialSegments = 16, Rings = 1 },
        [Profile.Flare] = new CylinderMesh { Height = 1, RadialSegments = 24, Rings = 1, BottomRadius = .32f, TopRadius = .5f },
        [Profile.Bead] = new SphereMesh { RadialSegments = 16, Rings = 9 },
        [Profile.Ring] = new TorusMesh { InnerRadius = .38f, OuterRadius = .5f, Rings = 32, RingSegments = 8 }
    };

    // Bake the gradient of a periodic height field once, not per fragment. Cut lines
    // follow the grain. The gilding has a much shallower chased repeat than the timber.
    private static Texture2D Relief(Finish finish)
    {
        const int n = 256;
        var heights = new float[n * n];
        byte[] pixels = new byte[n * n * 3];
        var rng = new Random(898 + (int)finish);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = Tau * x / n, v = Tau * y / n;
                float cut = 19 * v + 1.45f * Sin(2 * u + Sin(v)) + .26f * Sin(7 * u - 2 * v);
                float grain = .32f * Sin(cut) + .18f * Sin(3 * cut + 4 * v) + .1f * Sin(5 * cut);
                float tooth = rng.NextSingle() - .5f;
                heights[y * n + x] = finish switch
                {
                    Finish.Timber => grain + tooth * .16f,
                    Finish.Paint => .34f * grain + tooth * .075f,
                    Finish.Gold => .06f * Sin(24 * u + 3 * Sin(12 * v)) + tooth * .06f,
                    Finish.Steel => .025f * Sin(77 * v) + .02f * tooth,
                    Finish.Brocade => .17f * (Sin(62 * v) + Sin(56 * u)) + tooth * .12f,
                    _ => .18f * tooth + .13f * Sin(9 * u + 3 * Sin(4 * v))
                };
            }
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

    private Material Surface(Finish f)
    {
        if (_surface.TryGetValue(f, out var found)) return found;
        var m = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
            Roughness = f switch { Finish.Gold => .36f, Finish.Steel => .22f, Finish.Glass => .14f,
                Finish.Paint => .52f, Finish.Timber => .66f, _ => .85f },
            Metallic = f switch { Finish.Gold => .76f, Finish.Steel => .85f, _ => 0 }
        };
        if (f == Finish.Lamp)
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
            m.NormalTexture = Relief(f);
            m.NormalScale = .64f;
        }
        return _surface[f] = m;
    }

    private void PieceAt(Profile profile, Vector3 at, Vector3 size, string colour, Finish f, Basis axes)
    {
        if (!_pieces.TryGetValue((profile, f), out var group)) _pieces[(profile, f)] = group = [];
        group.Add(new(new(axes * Basis.FromScale(size), at), new Color(colour)));
    }

    internal void Box(Vector3 at, Vector3 size, string colour, Finish f = Finish.Paint, Basis? axes = null) =>
        PieceAt(Profile.Panel, at, size, colour, f, axes ?? Basis.Identity);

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

    internal void Mount(Node3D room, string name, float reach)
    {
        foreach (var ((profile, f), pieces) in _pieces)
        {
            var many = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = _forms[profile],
                UseColors = true, InstanceCount = pieces.Count
            };
            for (int i = 0; i < pieces.Count; i++)
            {
                many.SetInstanceTransform(i, pieces[i].Pose);
                many.SetInstanceColor(i, pieces[i].Colour);
            }
            room.AddChild(new MultiMeshInstance3D
            {
                Name = $"{name}{profile}{f}", Multimesh = many, MaterialOverride = Surface(f),
                VisibilityRangeEnd = reach, VisibilityRangeEndMargin = 1,
                CastShadow = f is Finish.Glass or Finish.Lamp
                    ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On
            });
        }
        _pieces.Clear();
    }
}
