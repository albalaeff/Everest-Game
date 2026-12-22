using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    private readonly StreetMesh _m;
    private readonly int _streetRange;
    private readonly Node3D _root;
    private readonly Random _random = new(8848);
    private readonly List<Vector3> _plots = [];
    private readonly Color[] _plaster = [new("b7684b"),new("b1654d"),new("b2876f"),new("c99874"),
        new("ead4aa"),new("e6af6b"),new("91babb"),new("c7c496"),new("c48c78"),new("e2d4ba")];
    private readonly Color[] _banners = [new("265798"), White, new("b83230"), new("228260"), Gold];
    private readonly string[] _signs = ["BHAKTAPUR POTTERY","MOMO HOUSE","HIMAL TRAVELS","YAK WOOL",
        "MOUNTAIN TEA","KTM  GUEST HOUSE","THAKALI KITCHEN","BOOKS & MAPS","BAKERY","HANDLOOM","PASHMINA"];
    private float R(float min, float max) => float.Lerp(min, max, _random.NextSingle());
    private static Vector3 Y(float by) => Vector3.Up * by;
    internal readonly List<(Vector3 A, Vector3 B)> Walks = [];
    internal RoadGrade Grade { get; }
    internal StaticBody3D GateDoor { get; private set; } = null!;

    public Valley(Node3D root, Graphics graphics)
    {
        _root = root;
        _streetRange = graphics.ShadowSplits >= 4 ? 235 : graphics.ShadowSplits == 2 ? 165 : 116;
        _m = new(root, _streetRange);
        Lighting(graphics);
        var data = FileAccess.GetFileAsBytes("res://terrain/kathmandu.bin");
        Hills(data);
        Grade = new RoadGrade(data);
        _m.Box(Y(-.125f), new(1900, .15f, 1450), new("96886b"), kind: Finish.Stone, range: 0);
        Grade.Build(root, _m);
        foreach (var s in new[] { -1, 1 })
        {
            _m.Box(P(s * 758, 0) + Y(1.3f), new(1, 2.6f, 1180), Red, kind: Finish.Brick, solid: true);
            _m.Box(P(0, s * 571) + Y(1.3f), new(1520, 2.6f, 1), Red, kind: Finish.Brick, solid: true);
        }
        foreach (var road in Roads) Block(road);
        AirportHall();
        foreach (var shop in Shops) Outfitter(shop);
        Monuments();
        Bazaar();
        for (int i = 0; i < 3200; i++)
        {
            var p = P(R(-840, 840), R(-660, 660));
            if (Reserved(p) || Roads.Any(r => r.Distance(p) < 31)) continue;
            if (_random.Next(5) == 0) { Tree(p); continue; }
            if (_plots.Exists(q => p.DistanceSquaredTo(q) < 245)) continue;
            _plots.Add(p);
            float h = R(5, 22);
            var col = _plaster[_random.Next(_plaster.Length)];
            _m.Box(p + Y(h / 2), new(12, h, 12), col, kind: Finish.Brick, range: 0, solid: true);
            _m.Box(p + Y(h), new(12.5f, .28f, 12.5f), White);
            for (float j = 3; j < h - 1; j += 3)
                _m.Box(p + Y(j), new(12.08f, 1, 12.08f), Glass, kind: Finish.Glass);
        }
        NewarCourt.Build(_m, _plots);
        _m.Flush();
        GD.Print($"Kathmandu: {Roads.Count} links, {Roads.Sum(r => r.Length):F0} m, {_plots.Count} plots, {_m.Pieces} instances");
    }

    private void Lighting(Graphics graphics)
    {
        var sky = new PanoramaSkyMaterial
        {
            Panorama = GD.Load<Texture2D>("res://textures/kt_sky.hdr"),
            EnergyMultiplier = .45f
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new("cbd5e6"),
            AmbientLightEnergy = .43f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            FogEnabled = true,
            FogLightColor = new("e0d4c5"),
            FogDensity = .00056f,
            FogSkyAffect = .18f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.12f,
            TonemapWhite = 4
        };
        _root.AddChild(new WorldEnvironment { Environment = env });
        _root.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new(-34, -54, 0),
            LightColor = new("ffe5c4"),
            LightEnergy = 1.77f,
            ShadowEnabled = graphics.ShadowSplits > 0,
            DirectionalShadowMode = graphics.ShadowSplits >= 4 ? DirectionalLight3D.ShadowMode.Parallel4Splits :
                graphics.ShadowSplits == 2 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Orthogonal,
            DirectionalShadowMaxDistance = (float)graphics.ShadowDistance,
            ShadowBias = (float)graphics.ShadowBias,
            DirectionalShadowBlendSplits = true,
            ShadowNormalBias = 1.3f
        });
    }

    private void Hills(byte[] data)
    {
        // COP30 sample every sixth cell. Compress the horizontal extent with the roads.
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        const int nx = 216, nz = 192;
        for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int i = z * nx + x;
                float elevation = BitConverter.ToInt16(data, 2 * i);
                var p = P((x - 108) * 33, (z - 96) * 37);
                var fade = Mathf.SmoothStep(875, 1400, p.Length());
                p.Y = float.Lerp(-8, (elevation - 1360) * .26f, fade);
                mesh.SetColor(new Color("596641").Lerp(new Color("324e48"), Mathf.Clamp((elevation - 1370) / 800, 0, 1)).Lightened(R(0, .07f)));
                mesh.AddVertex(p);
                if (x == 0 || z == 0) continue;
                foreach (var idx in new[] { i - nx - 1, i - nx, i, i - nx - 1, i, i - 1 }) mesh.AddIndex(idx);
            }
        mesh.GenerateNormals();
        _root.AddChild(new MeshInstance3D
        {
            Mesh = mesh.Commit(),
            MaterialOverride = new StandardMaterial3D
            { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private static bool Reserved(Vector3 p) => (p.X > 603 && Math.Abs(p.Z - 150) < 55)
        || p.DistanceTo(Stupa) < 45 || p.DistanceTo(Durbar) < 48 || p.DistanceTo(Park) < 42
        || Shops.Any(s => s.Inside.DistanceTo(p) < 12)
        || (p.X > 462 && p.X < 491 && p.Z > -148 && p.Z < 310);

    private void Block(Street road)
    {
        float len = road.Length, edge = road.Width / 2;
        var d = road.Dir;
        var side = d.Cross(Vector3.Up);
        var mid = (road.A + road.B) / 2;
        float yaw = Mathf.Atan2(d.X, d.Z);
        bool graded = road.A == Gate && road.B == Bridge;
        float asphaltOffset = .041f + R(0, .003f); // Keep the seeded city sequence identical.
        if (graded) Grade.Markings(_m);
        else _m.Box(mid - Y(asphaltOffset), new(road.Width, .08f, len + road.Width * .72f), new("626365"), yaw, Finish.Tar, 0);
        if (!graded && road.Width > 8)
        {
            for (float i = 8; i < len - 7; i += 8)
                _m.Box(road.A + d * i + Y(.009f), new(.105f, .012f, 3.8f), White, yaw);
            if (len > 90)
                for (float x = -edge + 1; x < edge; x += .85f)
                    _m.Box(road.A + d * 10 + side * x + Y(.018f), new(.45f, .01f, 2.6f), White, yaw);
        }
        foreach (int dir in new[] { -1, 1 })
        {
            var across = side * dir;
            var face = -across;
            var angle = Mathf.Atan2(face.X, face.Z);
            var foot = mid + across * (edge + .92f);
            if (!graded && len > 26)
            {
                _m.Box(foot, new(1.8f, .12f, len - 19), new("b7a99a"), yaw, Finish.Stone);
                _m.Box(foot - across * .91f, new(.16f, .16f, len - 19), new("99928a"), yaw);
                _m.Box(mid + across * (edge - .29f) + Y(.006f), new(.09f, .012f, len - 17), Gold, yaw);
            }
            if (len > 55 && !(mid.X > 603 && Math.Abs(mid.Z - 150) < 30))
                Walks.Add((foot - d * (len / 2 - 14), foot + d * (len / 2 - 14)));
            Vector3? last = null;
            for (float i = 14; i < len - 10; i += 26)
            {
                var pole = road.A + i * d + across * (edge + 1.67f);
                if (Reserved(pole) || Roads.Any(r => r != road && r.Distance(pole) < r.Width / 2 + 1)) { last = null; continue; }
                if (graded) pole.Y = Grade.Height(pole);
                if (dir < 0 && road.Width > 9 && _random.Next(3) == 0) { Tree(pole); continue; }
                _m.Box(pole + Y(3.55f), new(.18f, 7.1f, .18f), new("807c70"), solid: true);
                _m.Beam(pole + Y(6.7f), pole + Y(6.7f) + face * 1.35f, .07f, Ink);
                _m.Box(pole + Y(6.68f) + face * 1.37f, new(.58f, .12f, .29f), White, yaw);
                if (last is { } prev)
                    for (int cable = 0; cable < 4; cable++)
                        StringLine(prev + Y(5.3f + cable * .36f), pole + Y(5.3f + cable * .36f), R(.32f, 1.14f), false);
                if (dir > 0 && pole.X < -390 && _random.Next(3) != 0)
                    StringLine(pole + Y(6.3f), pole + Y(6.1f) + face * (road.Width + 3.75f), 1.2f, true);
                last = pole;
            }
            float cursor = 9;
            while (cursor < len - 11)
            {
                bool old = mid.X < -397;
                float width = old ? R(5.2f, 9.1f) : R(8, 13), depth = old ? 8 : 11;
                float along = cursor + width / 2;
                cursor += width + R(.02f, .46f);
                var p = road.A + d * along + across * (edge + 2.1f + depth / 2);
                if (Reserved(p) || Roads.Any(r => r != road && r.Distance(p) < r.Width / 2 + depth * .7f)
                    || _plots.Exists(q => q.DistanceSquaredTo(p) < 30)) continue;
                _plots.Add(p);
                if (graded)
                {
                    // Keep the plot and its roof level. Continue the foundation down
                    // past the rear falloff, with the sill at the high end of the walk.
                    var front = p + face * (depth / 2);
                    var half = d * (width / 2);
                    float sill = Math.Max(Grade.Height(front), Math.Max(Grade.Height(front - half), Grade.Height(front + half)));
                    _m.Box(p + Y((sill - .1f) / 2), new(width, sill + .1f, depth), new("948576"), angle, Finish.Stone, 0, true);
                    p.Y = sill;
                }
                House(p, width, depth, angle, old);
            }
        }
    }

    private void House(Vector3 p, float w, float depth, float angle, bool old)
    {
        int stories = _random.Next(3, old ? 6 : 8);
        float h = stories * 3.1f;
        var color = _plaster[_random.Next(old ? 6 : 10)];
        var banner = _banners[_random.Next(5)];
        Vector3 At(float x, float y, float z) => p + new Vector3(x, y, z + depth / 2).Rotated(Vector3.Up, angle);
        bool brick = old ? _detail.Next(5) < 3 : _random.Next(3) == 0;
        if (!brick && old) color = _plaster[_detail.Next(3, _plaster.Length)];
        _m.Box(p + Y(h / 2), new(w, h, depth), color, angle, brick ? Finish.Brick : Finish.Stucco, 0, true);
        _m.Box(p + Y(h), new(w + .45f, .22f, depth + .45f), White.Darkened(.18f), angle);
        _m.Box(p + Y(h + .73f), new(w * .55f, 1.42f, depth * .53f), color, angle);
        _m.Drum(At(w * .29f, h + .94f, -2), 1.42f, 1.76f, Ink);
        bool balcony = _random.Next(3) != 0;
        var frames = old ? Wood : White;
        for (int j = 1; j < stories; j++)
        {
            float y = 3.1f * j;
            int windows = w > 9 ? 3 : 2;
            for (int i = 0; i < windows; i++)
            {
                float x = (i + .5f) * w / windows - w / 2;
                float size = w / windows * .63f;
                _m.Box(At(x, y + 1.55f, .045f), new(size + .21f, 1.86f, .14f), frames, angle, range: 2);
                _m.Box(At(x, y + 1.55f, .13f), new(size, 1.66f, .07f), Glass, angle, Finish.Glass);
                _m.Box(At(x, y + 1.55f, .18f), new(.085f, 1.69f, .04f), frames, angle, range: 2);
                _m.Box(At(x, y + 1.98f, .18f), new(size, .065f, .04f), frames, angle, range: 2);
            }
            _m.Box(At(0, y + .045f, .28f), new(w, .18f, balcony ? 1.52f : .7f), frames, angle);
            if (!balcony) continue;
            for (int i = 0; i < 3; i++) _m.Box(At(0, y + .48f + .31f * i, 1), new(w, .042f, .05f), Ink, angle, range: 2);
            for (float x = .12f; x < w; x += 1.2f) _m.Box(At(x - w / 2, y + .61f, 1), new(.05f, 1, .05f), Ink, angle, range: 2);
        }
        bool signed = old || _random.Next(4) == 0;
        var title = signed ? _signs[_random.Next(_signs.Length)] : "";
        Frontage(p, w, depth, h, angle, old, banner, title, At);
    }

    private void StringLine(Vector3 a, Vector3 b, float sag, bool flags)
    {
        int n = flags ? (int)(a.DistanceTo(b) / .58f) : 6;
        Vector3 last = a;
        for (int i = 1; i <= n; i++)
        {
            float t = (float)i / n;
            var p = a.Lerp(b, t) - Y(4 * sag * t * (1 - t));
            _m.Beam(last, p, .027f, Ink);
            if (flags)
            {
                var basis = Basis.LookingAt(p - last, Vector3.Up).Rotated((p - last).Normalized(), R(-.36f, .42f));
                _m.Add(_flag, (last + p) / 2 - basis.Y * .25f, new(.018f, .51f, .47f), _banners[i % 5], basis, Finish.Paint, 1);
            }
            last = p;
        }
    }
    private readonly BoxMesh _flag = new();

    private readonly ArrayMesh _canopy = Branches();

    private static ArrayMesh Branches()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new Random(846);
        float Range(float limit) => limit * (rng.NextSingle() * 2 - 1);
        Vector3 Scatter() => new(Range(1), Range(1), Range(1));
        for (int i = 0; i < 38; i++)
        {
            var center = Scatter().Normalized() * .74f;
            for (int j = 0; j < 58; j++)
            {
                var leaf = center + Scatter() * .32f;
                var dir = (Scatter() + center * .8f).Normalized();
                var across = dir.Cross(Vector3.Up).Normalized() * (.049f + Range(.02f));
                var tip = dir * (.15f + Range(.06f));
                var normal = (leaf + Vector3.Up * .63f + Scatter() * .27f).Normalized();
                tool.SetColor(new Color("3b5427").Lerp(new Color("92a84b"), .42f + .18f * leaf.Y + Range(.2f)));
                tool.SetNormal(normal);
                tool.AddVertex(leaf + tip);
                tool.AddVertex(leaf - across);
                tool.AddVertex(leaf - tip);
                tool.AddVertex(leaf + tip);
                tool.AddVertex(leaf - tip);
                tool.AddVertex(leaf + across);
            }
        }
        tool.SetMaterial(new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 1,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        });
        return tool.Commit();
    }

    private void Tree(Vector3 p)
    {
        float h = R(4, 8);
        // Only the two rows placed by AirportHall. Keep the same wall and city seed below.
        bool approach = (p.Z is 130 or 170) && (p.X is 600 or 611 or 622 or 633 or 644);
        if (approach)
        {
            int slot = (int)(p.X - 600) / 11 + (p.Z == 170 ? 5 : 0);
            using var generator = (GodotObject)GD.Load<GDScript>("res://src/Kathmandu/ApproachTree.gd").New();
            var tree = generator.Call("build", slot, _streetRange).As<Node3D>();
            tree.Position = p;
            _root.AddChild(tree);
        }
        else _m.Drum(p + Y(h * .32f), .34f, h * .65f, Wood);
        _m.Wall(p + Y(1.5f), new(.34f, 3, .34f));
        for (int i = 0; i < 7; i++)
        {
            var a = p + Y(h * .44f);
            var b = p + new Vector3(R(-1.7f, 1.7f), h * R(.7f, 1), R(-1.7f, 1.7f));
            var size = new Vector3(R(2, 3.5f), R(2, 3.7f), R(2, 3.5f));
            var hue = new Color("384722").Lightened(R(0, .085f));
            if (approach) continue;
            _m.Beam(a, b, .12f, Wood);
            _m.Ball(b, size * .58f, hue, 1, Finish.Leaves);
            _root.AddChild(new MeshInstance3D
            {
                Mesh = _canopy,
                Position = b,
                Scale = size * .59f,
                Rotation = Vector3.Up * (i * 2.39f),
                VisibilityRangeEnd = 130
            });
            for (int j = 0; j < 4; j++)
                _m.Beam(a.Lerp(b, .58f), b + Vector3.Back.Rotated(Vector3.Up, j * 1.57f + i) * .91f, .048f, Wood);
        }
    }
}
