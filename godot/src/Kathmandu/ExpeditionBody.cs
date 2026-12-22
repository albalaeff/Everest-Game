using Godot;
using System;

namespace Everest.Kathmandu;

/// <summary>Original expedition wagon. Metres from the road at rest, nose towards -Z.
/// Keep the metal, hood and window reveals in both views. Only the tinted panes and
/// exterior fittings go away when the driver's mirrors and instruments come on.</summary>
internal sealed class ExpeditionBody
{
    private const float Axle = 1.39f, Hub = .907f, Liner = .54f;
    private const float WellY = .415f, Opening = .49f, Flare = .054f, Sill = .304f;
    private const int Steps = 24;
    private const float Nose = -2.204f, Tail = 2.184f, Header = 1.80f;
    private static readonly Color Paint = new("eab354"), Shadow = new("ba772f"),
        Lip = new("383a3b"), Seal = new("191e23"), Steel = new("afb6b6"),
        Felt = new("313135"), Lining = new("13171a"), Lens = new("e9eddf");
    private readonly Panels _skin = new(), _windows = new(), _front = new();
    private readonly Model _trim = new(), _outside = new();

    internal static MeshInstance3D Build(Node3D car, Action<ShaderMaterial> register, out ExpeditionWipers wipers,
        out Tailgate hatch) => new ExpeditionBody().Assemble(car, register, out wipers, out hatch);

    private MeshInstance3D Assemble(Node3D car, Action<ShaderMaterial> register, out ExpeditionWipers wipers,
        out Tailgate hatch)
    {
        Sides();
        Ends();
        Greenhouse();
        Roof();
        var origin = Vector3.Down * .67f;
        var finish = FleetFinish.Body(Paint);
        Model.Part(car, _skin.Finish(.36f), origin).MaterialOverride = finish;
        Model.Part(car, _trim.Done(.65f), origin).MaterialOverride = finish;
        var shell = Model.Part(car, _outside.Done(.43f), origin);
        shell.MaterialOverride = finish;
        var glass = Model.Part(shell, _windows.Finish(.16f, glass: true), Vector3.Zero);
        var panes = FleetFinish.Glass();
        glass.MaterialOverride = panes;
        register(finish);
        register(panes);
        glass.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        wipers = new ExpeditionWipers(car, _front.Finish(.16f, glass: true), register);
        hatch = new Tailgate(car, finish, panes);
        return shell;
    }

    private static float Width(float z) => .986f - 1.08f * Mathf.Max(0, Mathf.Abs(z) - 2);
    private static float Belt(float z) => 1.105f + .02f * z - .17f * Mathf.Max(0, -z - 1.22f);
    private static Vector3 Shoulder(float z) => new(Width(z) - .046f, Belt(z), z);

    private void Sides()
    {
        const float reach = Opening + Flare;
        Slab(Nose, -2);
        Slab(-2, -Axle - reach);
        Arch(-Axle);
        Slab(-Axle + reach, Axle - reach);
        Arch(Axle);
        Slab(Axle + reach, 2);
        Slab(2, Tail);
        // Keep the floor between the axles and the backbone inboard of the steered tyres.
        _trim.Box(0, .319f, -.01f, 2 * Liner, .146f, 4.31f, Lining);
        _trim.Box(0, .38f, 0, 1.91f, .051f, 1.68f, Lining);
        foreach (int side in new[] { -1, 1 })
        {
            _trim.Box(side * .969f, .362f, 0, .102f, .126f, 1.69f, Seal);
            _trim.Box(side * .971f, .332f, 0, .169f, .054f, 1.62f, Lip);
            _trim.Box(side * 1.053f, .334f, 0, .012f, .023f, 1.55f, Steel);
            _trim.Box(side * .981f, .484f, 0, .021f, .052f, 1.685f, Lip);
            Door(side, .154f);
            Door(side, 1.055f);
        }
        Seam(-.795f, .448f);
        Seam(.344f, .448f);
        Seam(1.237f, .944f);
    }

    private void Door(int s, float z)
    {
        _trim.Box(s * .991f, .945f, z, .028f, .059f, .216f, Shadow);
        _trim.Box(s * 1.008f, .949f, z, .019f, .036f, .192f, Seal);
        _trim.Box(s * 1.019f, .957f, z, .012f, .016f, .161f, Steel);
    }

    private void Seam(float z, float low)
    {
        var a = new Vector3(.991f, low, z - .004f);
        var b = new Vector3(.996f, Belt(z) - .058f, a.Z);
        var c = new Vector3(.942f, Belt(z), a.Z);
        var width = Vector3.Back * .008f;
        _skin.Pair(a, a + width, b + width, b, Lip);
        _skin.Pair(b, b + width, c + width, c, Lip);
    }

    private void Slab(float a, float b)
    {
        Vector3 Edge(float z) => new(Width(z), Sill, z);
        Vector3 Floor(float z) => new(Liner, Sill, z);
        Flank(Edge(a), Edge(b));
        _skin.Pair(Floor(a), Floor(b), Edge(b), Edge(a), Lining);
    }

    private void Flank(Vector3 a, Vector3 b)
    {
        // Include the break in the hood slope even between two samples of the front arch.
        if (a.Z < -1.22f && b.Z > -1.22f)
        {
            var split = a.Lerp(b, (-1.22f - a.Z) / (b.Z - a.Z)) with { Z = -1.22f };
            Flank(a, split);
            Flank(split, b);
            return;
        }
        Vector3 Fold(float z) => new(Width(z) + .008f, Belt(z) - .058f, z);
        _skin.Pair(a, b, Fold(b.Z), Fold(a.Z), Paint);
        _skin.Pair(Fold(a.Z), Fold(b.Z), Shoulder(b.Z), Shoulder(a.Z), Paint);
    }

    // Recess the liner above the tread. The last 55 mm of its width slopes back
    // to the original opening, leaving the outer lip and shoulder in place.
    private void Arch(float at)
    {
        Vector3[] Row(float a, float y)
        {
            float rise = Mathf.Sin(a);
            float relief = .025f * rise * rise;
            Vector3 Point(float x, float r, float lift = 0) => new(x, y + r * rise + lift, at - r * Mathf.Cos(a));
            return [
                Point(Liner, Opening, relief), Point(Hub + .09f, Opening, relief),
                Point(Hub + .145f, Opening),
                Point(Hub + .155f, Opening + .016f), Point(Hub + .15f, Opening + .039f),
                Point(.986f, Opening + Flare)
            ];
        }
        _trim.Box(0, .657f, at, 2 * Liner, .594f, 1.092f, Lining);
        var previous = Row(0, Sill);
        for (int i = 0; i <= Steps + 1; i++)
        {
            var next = i > Steps ? Row(Mathf.Pi, Sill) : Row(i * Mathf.Pi / Steps, WellY);
            for (int j = 0; j < previous.Length - 1; j++)
                _skin.Pair(previous[j], next[j], next[j + 1], previous[j + 1],
                    j < 2 ? Lining : j == 3 ? Seal : Lip);
            if (i > 0 && i <= Steps) Flank(previous[^1], next[^1]);
            previous = next;
        }
    }

    private void Ends()
    {
        // The small longitudinal crown and two pressed ribs continue under the wipers.
        Vector3[] Bonnet(float z)
        {
            float y = Belt(z), x = Shoulder(z).X;
            return [Shoulder(z), new(x * .86f, y + .014f, z), new(x * .8f, y + .034f, z),
                new(x * .75f, y + .034f, z), new(x * .68f, y + .023f, z), new(0, y + .032f, z)];
        }
        var prev = Bonnet(Nose);
        for (int j = 0; j < 5; j++)
        {
            var a = prev[j];
            var b = prev[j + 1];
            _skin.Pair(a, b, b with { Y = Belt(Nose) }, a with { Y = Belt(Nose) }, Paint);
        }
        foreach (float z in new[] { -2f, -1.22f, -1.12f })
        {
            var next = Bonnet(z);
            for (int j = 0; j < 5; j++) _skin.Pair(prev[j], next[j], next[j + 1], prev[j + 1], Paint);
            prev = next;
        }
        Cap(Nose);
        TailFrame();
        _outside.Loft(Seal, (.322f, 1.53f, -2.234f, -1.96f), (.46f, 1.91f, -2.25f, -1.955f),
            (.572f, 1.88f, -2.239f, -1.96f));
        _outside.Box(0, .411f, -2.253f, .97f, .094f, .031f, Steel);
        _outside.Box(0, .752f, -2.211f, 1.057f, .341f, .034f, Seal);
        for (int i = -2; i <= 2; i++)
            _outside.Box(0, .746f + .058f * i, -2.239f, .975f, .018f, .031f, i == 2 ? Steel : Lip);
        _outside.Loft(Seal, (.314f, 1.59f, 1.96f, 2.192f), (.437f, 1.88f, 1.96f, 2.251f),
            (.523f, 1.894f, 1.96f, 2.232f));
        _outside.Box(0, .433f, 2.254f, 1.36f, .062f, .032f, Steel);
        _outside.Box(0, .638f, 2.208f, .505f, .178f, .066f, new("a01b23"));
        foreach (int s in new[] { -1, 1 }) Lamps(s);
    }

    // Keep the number plate on the fixed valance and the high stop lamp on the
    // header. Cut the opening all the way through the belt and the rear screen.
    private void TailFrame()
    {
        const float jamb = .608f;
        var top = Shoulder(Tail);
        var fold = new Vector3(Width(Tail) + .008f, top.Y - .058f, Tail);
        var bottom = new Vector3(Width(Tail), Sill, Tail);
        var rail = bottom.Lerp(fold, (.744f - Sill) / (fold.Y - Sill));
        _skin.Pair(bottom with { X = 0 }, bottom, rail, rail with { X = 0 }, Paint);
        _skin.Pair(rail with { X = jamb }, rail, fold, fold with { X = jamb }, Paint);
        _skin.Pair(fold with { X = jamb }, fold, top, top with { X = jamb }, Paint);
        var post = Shoulder(2);
        _skin.Pair(post, top, top with { X = jamb }, post with { X = jamb }, Paint);
        var corner = High(1.929f);
        var upper = new Vector3(jamb, Header, 2.062f);
        _skin.Pair(post, corner, upper, top with { X = jamb }, Paint);
        _skin.Pair(corner, High(2.054f), upper, upper with { Z = 1.929f }, Seal);
        _trim.Box(0, 1.768f, 2.031f, 1.23f, .064f, .104f, Seal);
        foreach (int side in new[] { -1, 1 })
        {
            _trim.Box(side * .602f, .949f, 2.137f, .024f, .415f, .087f, Seal);
            _trim.Box(side * .602f, 1.443f, 2.105f, .024f, .599f, .055f, Seal, 0, -.13f);
        }
    }

    private void Cap(float z)
    {
        var edge = Shoulder(z);
        _skin.Pair(new(0, Sill, z), new(Width(z), Sill, z),
            new(Width(z) + .008f, edge.Y - .058f, z), new(0, edge.Y - .058f, z), Paint);
        _skin.Pair(new(0, edge.Y - .058f, z), new(Width(z) + .008f, edge.Y - .058f, z),
            edge, new(0, edge.Y, z), Paint);
    }

    private void Lamps(int s)
    {
        _outside.Box(s * .697f, .76f, -2.174f, .372f, .236f, .122f, Seal);
        _outside.Box(s * .684f, .777f, -2.237f, .293f, .146f, .018f, Steel);
        _skin.Bezel(new(s * .614f, .777f, -2.251f), .066f, Lip, Lens, front: true);
        _skin.Bezel(new(s * .756f, .777f, -2.251f), .052f, Lip, new("cadbdc"), front: true);
        _outside.Box(s * .695f, .687f, -2.239f, .265f, .024f, .019f, Lens);
        _outside.Box(s * .852f, .774f, -2.231f, .043f, .15f, .037f, new("e98826"));
        _outside.Box(s * .754f, .486f, -2.233f, .167f, .057f, .022f, Lens);
        _outside.Box(s * .741f, .84f, 2.148f, .227f, .559f, .136f, Seal);
        _outside.Box(s * .741f, .842f, 2.217f, .197f, .532f, .016f, new("8d1925"));
        _outside.Box(s * .743f, .758f, 2.226f, .174f, .064f, .011f, Lens);
        _outside.Box(s * .827f, .915f, 2.227f, .026f, .339f, .012f, new("f74734"));
        for (int i = 0; i < 3; i++)
            _outside.Box(s * .727f, .875f + .076f * i, 2.227f, .134f, .023f, .012f, new("ed412c"));
    }

    // The lower edge follows the rising belt, the header is level, and the window tops
    // lean inboard. Each bay has its own recessed pane and four rubber reveals.
    private static Vector3 High(float z) => new(.822f, Header, z);

    private void Greenhouse()
    {
        Post(-1.22f, -.614f, -1.106f, -.504f, Paint);
        Window(-1.106f, -.504f, .318f, .274f);
        Post(.318f, .274f, .436f, .393f, Seal);
        Window(.436f, .393f, 1.245f, 1.19f);
        Post(1.245f, 1.19f, 1.342f, 1.292f, Seal);
        Window(1.342f, 1.292f, 1.875f, 1.752f);
        Post(1.875f, 1.752f, 2f, 1.929f, Paint);
        Screen(-1.22f, -.614f, -.037f);
        _trim.Box(0, 1.113f, -1.165f, 1.782f, .038f, .128f, Seal);
        _outside.Box(0, 1.799f, 2.081f, .487f, .042f, .029f, new("c92622"));
    }

    private void Post(float bottom, float top, float end, float upper, Color color)
    {
        var a = Shoulder(bottom); var b = Shoulder(end);
        var c = High(upper); var d = High(top);
        var depth = Vector3.Left * .062f;
        _skin.Pair(a, b, c, d, color);
        _skin.Pair(d + depth, c + depth, b + depth, a + depth, Felt);
        _skin.Pair(a, d, d + depth, a + depth, color);
        _skin.Pair(c, b, b + depth, c + depth, Seal);
    }

    private void Window(float bottom, float top, float end, float upper)
    {
        var a = Shoulder(bottom); var b = Shoulder(end);
        var c = High(upper); var d = High(top);
        var depth = Vector3.Left * .027f;
        var sillA = a.Lerp(d, .043f); var sillB = b.Lerp(c, .043f);
        var railA = d.Lerp(a, .048f); var railB = c.Lerp(b, .048f);
        _skin.Pair(a, b, sillB, sillA, Seal);
        _skin.Pair(sillA, sillB, sillB + depth, sillA + depth, Lip);
        _skin.Pair(railA, railB, c, d, Seal);
        _skin.Pair(railA + depth, railB + depth, railB, railA, Seal);
        _windows.Pair(sillA + depth, sillB + depth, railB + depth, railA + depth, new("668595"));
    }

    private void Screen(float bottom, float top, float bow)
    {
        var a = Shoulder(bottom); var b = High(top);
        var c = new Vector3(0, Header, top + bow);
        var d = new Vector3(0, a.Y, bottom + bow);
        var inset = Vector3.Left * .052f;
        _skin.Pair(b + inset, c, c.Lerp(d, .055f), b.Lerp(a, .055f) + inset, Seal);
        _skin.Pair(a + inset, d, d.Lerp(c, .07f), a.Lerp(b, .07f) + inset, Seal);
        _front.Pair(a.Lerp(b, .07f) + inset, b.Lerp(a, .055f) + inset,
            c.Lerp(d, .055f), d.Lerp(c, .07f), new("94b2bc"));
    }

    private void Roof()
    {
        _trim.Loft(Paint, (1.789f, 1.692f, -.738f, 2.055f), (1.839f, 1.701f, -.709f, 2.024f),
            (1.886f, 1.594f, -.574f, 1.935f), (1.906f, 1.33f, -.471f, 1.824f));
        _trim.Loft(Felt, (1.766f, 1.572f, -.609f, 1.942f), (1.807f, 1.637f, -.597f, 1.946f));
        foreach (int side in new[] { -1, 1 })
        {
            _outside.Box(side * .674f, 1.988f, .683f, .049f, .046f, 2.26f, Lip);
            foreach (float z in new[] { -.38f, .624f, 1.724f })
                _outside.Box(side * .674f, 1.926f, z, .068f, .106f, .137f, Seal);
        }
        foreach (float z in new[] { -.242f, .347f, 1.22f, 1.614f })
            _outside.Box(0, 1.988f, z, 1.311f, .036f, .066f, Seal);
        _outside.Loft(new("525b58"), (2f, 1.14f, -.095f, 1.589f), (2.062f, 1.23f, -.122f, 1.62f),
            (2.168f, 1.189f, -.063f, 1.593f), (2.216f, 1.038f, .15f, 1.472f));
        foreach (float z in new[] { .346f, 1.222f })
        {
            _outside.Box(0, 2.218f, z, 1.056f, .012f, .052f, Seal);
            foreach (int side in new[] { -1, 1 })
                _outside.Box(side * .598f, 2.109f, z, .036f, .251f, .052f, Seal, side * .51f);
        }
    }

    // Hard creases keep the facets of the sheet metal distinct. Godot uses clockwise faces.
    internal sealed class Panels
    {
        private readonly SurfaceTool _tool = new();
        internal Panels() => _tool.Begin(Mesh.PrimitiveType.Triangles);

        internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            var normal = (c - a).Cross(b - a);
            if (normal.LengthSquared() < 1e-14f) return;
            _tool.SetNormal(normal.Normalized());
            _tool.SetColor(color);
            _tool.AddVertex(a);
            _tool.AddVertex(b);
            _tool.AddVertex(c);
        }

        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Triangle(a, b, c, color);
            Triangle(a, c, d, color);
        }

        internal void Pair(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            static Vector3 Flip(Vector3 p) => new(-p.X, p.Y, p.Z);
            Quad(a, b, c, d, color);
            Quad(Flip(a), Flip(d), Flip(c), Flip(b), color);
        }

        internal void Bezel(Vector3 centre, float radius, Color rim, Color face, bool front = false)
        {
            var depth = (front ? Vector3.Back : Vector3.Forward) * .009f;
            Vector3 Edge(int i)
            {
                float angle = (front ? i : -i) * Mathf.Tau / 40;
                return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
            }
            var a = Edge(0);
            for (int i = 1; i <= 40; i++)
            {
                var b = Edge(i);
                Quad(centre + a + depth, centre + b + depth, centre + b, centre + a, rim);
                Quad(centre + a, centre + b, centre + b * .949f, centre + a * .949f, rim);
                Triangle(centre + a * .949f, centre + b * .949f, centre, face);
                a = b;
            }
        }

        internal ArrayMesh Finish(float roughness, bool glass = false)
        {
            _tool.SetMaterial(new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Roughness = roughness,
                Transparency = glass ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
                AlbedoColor = new Color(1f, 1f, 1f, glass ? .43f : 1f)
            });
            return _tool.Commit();
        }
    }
}
