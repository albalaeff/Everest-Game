using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Swayambhu;
using Everest.Core.Swayambhu.Monkeys;
using Everest.Kathmandu;
using Everest.Kathmandu.Asan;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>The small things of the level as one sees them: food, offerings, and what can be stolen. Most come from the
/// shops' modelled goods (goods/ShopGoods.glb, tools/goods).</summary>
internal sealed class Trifles
{
    private readonly Node3D _root = new() { Name = "Trifles" };
    private readonly Dictionary<Thing, Node3D> _shown = [];
    private readonly Dictionary<string, Mesh> _goods = [];
    private readonly List<Thing> _lost = [];

    internal Trifles(Node3D under)
    {
        under.AddChild(_root);
        var library = GD.Load<PackedScene>("res://goods/ShopGoods.glb").Instantiate<Node3D>();
        Shader Look(string name) => GD.Load<Shader>($"res://shaders/{name}.gdshader");
        var solid = new ShaderMaterial { Shader = Look("shop_goods") };
        solid.SetShaderParameter("prints", GD.Load<Texture2D>("res://textures/shop_goods.jpg"));
        solid.SetShaderParameter("walls", GD.Load<Texture2D>("res://textures/shop_walls.jpg"));
        var glass = new ShaderMaterial { Shader = Look("shop_glass") };
        foreach (var name in new[] { "biscuits", "sunglasses", "topi", "phone", "bottle_drink", "garland", "butter_lamp", "incense", "bowl_plain", "tray_laddu" })
        {
            if (library.FindChild(name, true, false) is not MeshInstance3D { Mesh: ArrayMesh mesh }) throw new InvalidOperationException("no " + name + " among the goods");
            for (int i = 0; i < mesh.GetSurfaceCount(); i++) mesh.SurfaceSetMaterial(i, mesh.SurfaceGetMaterial(i).ResourceName == "Glass" ? glass : solid);
            _goods[name] = mesh;
        }
        library.Free();
    }

    // The goods' shaders read which one of them this is from the instance: its print, how much light reaches it, its dye, its luck.
    private static MultiMeshInstance3D One(Mesh mesh, Transform3D at, Color own, Material? skin = null, float reach = 45)
    {
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = skin is not null, UseCustomData = skin is null, Mesh = mesh, InstanceCount = 1 };
        many.SetInstanceTransform(0, at);
        if (skin is null) many.SetInstanceCustomData(0, own); else many.SetInstanceColor(0, own);
        return new() { Multimesh = many, MaterialOverride = skin, VisibilityRangeEnd = reach };
    }

    private MultiMeshInstance3D Good(string name, Vector3 by, Vector3 turn = default, float size = 1) =>
        One(_goods[name], new(Basis.FromEuler(turn).Scaled(Vector3.One * size), by), new(0, 1, 0xffffff, .37f));

    /// <summary>A thing's shape, standing about the middle of where a hand closes on it.</summary>
    internal Node3D Make(ThingKind kind)
    {
        var node = new Node3D { Name = kind.ToString() };
        void Put(Node3D piece) => node.AddChild(piece);
        void Fruit(Good good, float size, Color tint) => Put(One(Wares.Mesh(good, 0), new(Basis.FromScale(Vector3.One * size), default), tint, Produce.Skin()));
        switch (kind)
        {
            case ThingKind.Banana: Put(new MeshInstance3D { Mesh = Plantain(), VisibilityRangeEnd = 45 }); break;
            case ThingKind.Apple: Fruit(Kathmandu.Asan.Good.Apple, 1, Colors.White); break;
            case ThingKind.Biscuit: Put(Good("biscuits", new(0, -.03f, 0))); break;
            case ThingKind.Sweet: Fruit(Kathmandu.Asan.Good.Lemon, .62f, new("e8a23a")); break;
            case ThingKind.Glasses: Put(Good("sunglasses", new(0, -.025f, .02f))); break;
            case ThingKind.Cap: Put(Good("topi", new(0, -.05f, 0))); break;
            case ThingKind.Phone: Put(Good("phone", new(0, -.08f, 0))); break;
            case ThingKind.Bottle: Put(Good("bottle_drink", new(0, -.12f, 0))); break;
            case ThingKind.Garland: Put(Good("garland", new(0, .05f, 0), size: .75f)); break;
            case ThingKind.Corn: node.AddChild(new MeshInstance3D { Mesh = Cob(), VisibilityRangeEnd = 45 }); break;
            case ThingKind.Peanuts: node.AddChild(new MeshInstance3D { Mesh = Nuts(), VisibilityRangeEnd = 45 }); break;
            default: node.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = .012f, BottomRadius = .012f, Height = .002f, RadialSegments = 20, Rings = 0 }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new("c9b26a"), Metallic = .9f, Roughness = .35f } }); break;
        }
        return node;
    }

    /// <summary>One of the five offerings, standing on its foot.</summary>
    internal Node3D Make(Gift gift)
    {
        var node = new Node3D { Name = gift.ToString() };
        void Put(Node3D piece) => node.AddChild(piece);
        switch (gift)
        {
            case Gift.Flowers: Put(Good("garland", new(0, .024f, .20f), new(PI / 2, 0, 0), .64f)); break;
            case Gift.Incense: Put(Good("incense", Vector3.Zero)); break;
            case Gift.Light: Put(Good("butter_lamp", Vector3.Zero)); break;
            case Gift.Rice:
                Put(Good("bowl_plain", Vector3.Zero));
                node.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = .058f, Height = .05f, RadialSegments = 20, Rings = 8 }, Position = Vector3.Up * .052f, MaterialOverride = new StandardMaterial3D { AlbedoColor = new("ece6d8"), Roughness = .95f }, VisibilityRangeEnd = 40 });
                break;
            default: Put(Good("tray_laddu", Vector3.Zero, size: .7f)); break;
        }
        return node;
    }

    // One small banana of the hills: a bent, five-sided fruit with a dry tip and a green stalk. The stalls' ones hang in bunches.
    private static ArrayMesh Plantain()
    {
        var t = new SurfaceTool();
        t.Begin(Mesh.PrimitiveType.Triangles);
        const int along = 22, around = 15;
        const float bend = .13f, turn = 1.25f;
        (Vector3 At, Vector3 Out, Vector3 Side, float Thick, float U) Ring(int i)
        {
            float u = i / (float)along, a = (u - .5f) * turn;
            float body = Pow(Sin(PI * Mathf.Clamp((u - .02f) / .84f, 0, 1)), .42f), thick = u < .86f ? Max(.0032f, .0165f * body) : Mathf.Lerp(.0040f, .0046f, (u - .86f) / .14f);
            return (new(Sin(a) * bend, bend * (Cos(turn / 2) * .5f + .5f) - Cos(a) * bend, 0), new(-Sin(a), Cos(a), 0), Vector3.Back, thick, u);
        }
        (Vector3, Vector3, Color) Spot(int i, int k)
        {
            var (at, out_, side, thick, u) = Ring(i);
            float a = Tau * k / around, edge = 1 + .055f * Cos(a * 5);
            var n = (out_ * Cos(a) + side * Sin(a)).Normalized();
            var tint = new Color("e3b531").Lerp(new("a9a43a"), Mathf.SmoothStep(.78f, .95f, u)).Lerp(new("4a3520"), 1 - Mathf.SmoothStep(.015f, .05f, u));
            // Brown flecks along the ridges, as on every ripe one.
            float fleck = Sin(i * 12.98f + k * 78.23f) * 43758.55f;
            if (fleck - Floor(fleck) > .87f) tint = tint.Lerp(new("7a5424"), .55f);
            return (at + n * thick * edge, n, tint.Lerp(new("b98a2c"), .22f * Mathf.Clamp(Cos(a * 5), 0, 1)));
        }
        for (int i = 0; i < along; i++)
            for (int k = 0; k < around; k++)
                foreach (var (x, y) in new[] { (0, 0), (0, 1), (1, 1), (0, 0), (1, 1), (1, 0) })
                {
                    var (at, n, tint) = Spot(i + y, k + x);
                    t.SetColor(tint);
                    t.SetNormal(n);
                    t.AddVertex(at);
                }
        t.Index();
        var mesh = t.Commit();
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = .55f, CullMode = BaseMaterial3D.CullModeEnum.Disabled });
        return mesh;
    }

    // Maize on the cob, its leaves drawn back.
    private static ArrayMesh Cob()
    {
        var t = new SurfaceTool();
        t.Begin(Mesh.PrimitiveType.Triangles);
        const int rows = 12, long_ = 20;
        for (int r = 0; r < rows; r++)
            for (int i = 0; i < long_; i++)
            {
                float u = (i + .5f * (r % 2)) / long_, a = Tau * r / rows, thick = .021f * Sqrt(Max(.05f, 1 - Pow(u * 1.02f, 5)));
                Kernel(t, new(Cos(a) * thick, Sin(a) * thick, .07f - u * .15f), new(Cos(a), Sin(a), 0), .0056f, new Color("d9a93c").Lerp(new("8a5a22"), .5f * Abs(Sin(r * 12.9f + i * 78.2f))));
            }
        t.Index();
        var mesh = t.Commit();
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = .5f });
        return mesh;
    }

    private static ArrayMesh Nuts()
    {
        var t = new SurfaceTool();
        t.Begin(Mesh.PrimitiveType.Triangles);
        var dice = new Random(4);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, far = .021f * Sqrt(i / 9f) * 1.5f, yaw = dice.NextSingle() * Tau;
            var at = new Vector3(Cos(a) * far, -.012f + .007f * (i % 3), Sin(a) * far);
            var way = new Vector3(Cos(yaw), .15f, Sin(yaw)) * .0085f;
            var tint = new Color("b98a56").Darkened(.2f * dice.NextSingle());
            Kernel(t, at - way, Vector3.Up, .0072f, tint);
            Kernel(t, at + way, Vector3.Up, .0068f, tint);
        }
        t.Index();
        var mesh = t.Commit();
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = .9f });
        return mesh;
    }

    private static void Kernel(SurfaceTool t, Vector3 at, Vector3 up, float r, Color tint)
    {
        t.SetColor(tint);
        const int around = 6, high = 4;
        Vector3 P(int i, int k) { float a = Tau * i / around, b = PI * k / high; return new(Sin(b) * Cos(a), Cos(b), Sin(b) * Sin(a)); }
        for (int k = 0; k < high; k++)
            for (int i = 0; i < around; i++)
                foreach (var (x, y) in new[] { (0, 0), (1, 0), (1, 1), (0, 0), (1, 1), (0, 1) })
                {
                    var n = P(i + x, k + y);
                    t.SetNormal(n);
                    t.AddVertex(at + n * r);
                }
    }

    /// <summary>Puts everything where it is now.</summary>
    internal void Show(List<Thing> things, Thing? hand)
    {
        // What the visitor wears is behind the eyes that look.
        foreach (var t in things) if (!t.Worn || t == hand) Place(t);
        _lost.Clear();
        foreach (var t in _shown.Keys) if (t.Gone || t.Worn && t != hand || !things.Contains(t)) _lost.Add(t);
        foreach (var t in _lost)
        {
            _shown[t].QueueFree();
            _shown.Remove(t);
        }
    }

    private void Place(Thing t)
    {
        if (t.Gone) return;
        if (!_shown.TryGetValue(t, out var node))
        {
            _shown[t] = node = Make(t.Kind);
            _root.AddChild(node);
        }
        // What is eaten grows smaller, bite by bite.
        float left = t.Edible ? .45f + .55f * Ceiling(Max(0, t.Left) * 5) / 5 : 1;
        node.Transform = new(new Basis(new Quaternion(t.Turn.X, t.Turn.Y, t.Turn.Z, t.Turn.W)).Scaled(Vector3.One * left), Grounds.V(t.At));
    }
}



