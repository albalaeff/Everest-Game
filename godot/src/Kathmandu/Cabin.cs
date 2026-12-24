using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

public partial class ExpeditionCar
{
    private readonly Node3D _cabin = new() { Visible = false };
    internal Transform3D WheelPose => _rim.Transform;
    internal const float GripRadius = .178f;
    private const float GripThickness = .023f;
    // The steering wheel as the street sees it.
    private readonly Node3D _outside = new();
    private MeshInstance3D _rim = null!, _wheel = null!, _needle = null!, _tach = null!;
    private MeshInstance3D _heading = null!;
    private readonly SubViewport _rear = new()
    {
        Size = new(384, 132),
        RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
    };
    private readonly Camera3D _rearLens = new() { Fov = 31, Far = 190, Current = true };

    internal void ShowCabin(bool show)
    {
        _outside.Visible = !show;
        _cabin.Visible = show;
        Door.ShowMirror(show);
        if (show) UpdateDials();
        if (!show) _rear.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    private void Instruments()
    {
        if (Engine.GetPhysicsFrames() % 3 == 0)
        {
            _rearLens.GlobalTransform = GlobalTransform * new Transform3D(Basis.FromEuler(new(-.066f, Mathf.Pi, 0)), new(0, .82f, 2.4f));
            _rear.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        UpdateDials();
    }

    private void UpdateDials()
    {
        _heading.Rotation = Vector3.Back * Mathf.Atan2(GlobalBasis.Z.X, GlobalBasis.Z.Z);
        _needle.Rotation = Vector3.Back * Sweep(Mathf.Abs(Speed) * 3.6f, 180);
        _tach.Rotation = Vector3.Back * Sweep(Rpm, 6000);
    }

    // Keep both hands on their spokes, even at parking lock. This changes only
    // the visible handwheel. The tyre angle and steering forces are independent.
    private void TurnWheel() =>
        _rim.Basis = _wheel.Basis = new Basis(Vector3.Right, -.32f) * new Basis(Vector3.Back, .65f * Mathf.Atan(_steer * 3.8f));

    private void BuildCabin()
    {
        AddChild(_cabin);
        AddChild(_outside);
        AddChild(_rear);
        _rear.AddChild(_rearLens);
        var reflection = new StandardMaterial3D
        {
            AlbedoTexture = _rear.GetTexture(),
            Uv1Scale = new(-1, 1, 1),
            Uv1Offset = new(1, 0, 0),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        void Mirror(Vector3 p, Vector2 size)
        {
            var surface = Model.Part(_cabin, new QuadMesh { Size = size, Material = reflection }, p);
            surface.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        Mirror(new(0, 1.015f, -.604f), new(.271f, .084f));
        // Before the glass in the body's own pods, the corners inside their frames.
        Door.Reflect(new QuadMesh { Size = new(.262f, .164f), Material = reflection }, new(1.072f, .567f, -.7095f));
        Mirror(new(-1.072f, .567f, -.7095f), new(.262f, .164f));
        Color leather = new("22242a"), dash = new("303339"), black = new("0e1218");
        Model m = new(), sill = new();
        var dials = new ExpeditionBody.Panels();
        var pad = new Moulding();
        var satin = new Moulding();
        Dashboard(m, pad, satin);
        pad.Sweep(black, 0, (-654, 1015, 144, 46, 16), (-639, 1015, 150, 51, 15),
            (-620, 1015, 150, 51, 13), (-614, 1015, 146, 49, 11));
        m.Box(0, 1.015f, -.612f, .271f, .084f, .012f, Glass);
        m.Box(0, 1.087f, -.634f, .024f, .077f, .032f, dash);
        foreach (int s in new[] { -1, 1 })
        {
            m.Box(s * .426f, .47f, -1.196f, .71f, .018f, .043f, black, -.035f);
            m.Box(s * .426f - .14f, .465f, -1.174f, .34f, .018f, .033f, dash, .13f);
            // Sill follows the belt line. The front seats and door cards are in Cabin.glb.
            void Belt(Model part, float from, float to) =>
                part.Box(s * .885f, .403f + .02f * ((from + to) / 2 - .412f), (from + to) / 2, .108f, .086f, to - from, leather, 0, -.02f);
            if (s < 0) Belt(m, -1.176f, 2);
            else
            {
                Belt(m, -1.176f, -.95f);
                Belt(sill, -.93f, .322f);
                Belt(m, .34f, 2);
            }
            m.Box(s * .395f, .809f, 1.519f, .262f, .174f, .129f, leather, 0, .088f);
        }
        m.Loft(leather, (.283f, 1.49f, 1.167f, 1.587f), (.412f, 1.475f, 1.267f, 1.592f),
            (.715f, 1.394f, 1.415f, 1.59f), (.739f, 1.304f, 1.453f, 1.578f));
        BuildInstruments(dials);

        // The fixed trim is also visible from the street through the inset glass.
        var trim = CityFleet.Load("Cabin");
        var shader = GD.Load<Shader>("res://shaders/vehicle_cabin.gdshader");
        var finish = new ShaderMaterial { Shader = shader };
        var fascia = new ShaderMaterial { Shader = shader };
        fascia.SetShaderParameter("dash", true);
        var wrap = new ShaderMaterial { Shader = shader };
        wrap.SetShaderParameter("grip", true);
        Model.Part(this, trim["Interior"].Mesh, Vector3.Zero).MaterialOverride = finish;
        Door.Line(trim["DoorTrim"].Mesh).MaterialOverride = finish;
        Door.Line(sill.Done(.72f));
        Model.Part(this, m.Done(.72f), Vector3.Zero);
        Model.Part(this, dials.Finish(.39f), Vector3.Zero);
        Model.Part(this, pad.Finish(.81f), Vector3.Zero).MaterialOverride = fascia;
        Model.Part(this, satin.Finish(.44f, .32f), Vector3.Zero);
        var spokes = trim["Hub"].Mesh;
        spokes.SurfaceSetMaterial(0, finish);
        _rim = Model.Part(_cabin, spokes, new(.395f, .373f, -.416f));
        TorusMesh Hoop(int rings, int segments) => new()
        {
            InnerRadius = GripRadius - GripThickness,
            OuterRadius = GripRadius + GripThickness,
            Rings = rings,
            RingSegments = segments,
            Material = wrap
        };
        // Preserve the cockpit rim, stitch positions and hand targets. The
        // stationary rim seen through the windscreen needs fewer subdivisions.
        _wheel = Model.Part(_outside, spokes, _rim.Position);
        Model.Part(_rim, Hoop(96, 20), Vector3.Zero).Rotation = Vector3.Right * Mathf.Pi / 2;
        Model.Part(_wheel, Hoop(48, 8), Vector3.Zero).Rotation = Vector3.Right * Mathf.Pi / 2;
        TurnWheel();
    }

    // The two scales share a 261-degree sweep. The heading arrow is in the
    // tilted face's frame, with north along the map's negative Z axis.
    private static float Sweep(float value, float maximum) =>
        Mathf.Lerp(2.28f, -2.28f, Mathf.Clamp(value / maximum, 0, 1));

    private void BuildInstruments(ExpeditionBody.Panels dials)
    {
        var ink = new SurfaceTool();
        ink.Begin(Mesh.PrimitiveType.Triangles);
        var pointer = new ExpeditionBody.Panels();
        pointer.Quad(new(-.004f, -.017f, 0), new(-.0016f, .077f, 0),
            new(.0016f, .077f, 0), new(.004f, -.017f, 0), new("ff501e"));
        pointer.Bezel(new(0, 0, .002f), .012f, new("c7cfca"), new("30383b"));
        var hand = Luminous(pointer);
        for (int j = 0; j < 2; j++)
        {
            float x = .299f + .192f * j;
            dials.Bezel(new(x, .363f, -.553f), .094f, new("7f8a91"), new("080b0f"));
            var centre = new Vector3(x, .363f, -.546f);
            var pixel = new Vector2(256 + 512 * j, 256);
            for (int i = 0; i < 64; i++)
            {
                Mark(centre, pixel, Vector3.Back);
                Edge(i + 1);
                Edge(i);
            }
            void Edge(int index)
            {
                var point = Vector2.FromAngle(index * Mathf.Tau / 64);
                Mark(centre + new Vector3(point.X, point.Y, 0) * .085f,
                    pixel + new Vector2(point.X, -point.Y) * 240, Vector3.Back);
            }
            var needle = Model.Part(_cabin, hand, centre + Vector3.Back * .006f);
            needle.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            if (j == 0) _tach = needle; else _needle = needle;
        }

        // Match the glass recess in Cabin.glb. One mipmapped sheet for both
        // analogue faces and the radio, with no extra cameras or font loads.
        var frame = new Basis(Vector3.Up, .17f) * new Basis(Vector3.Right, -.5f);
        var screen = new Transform3D(frame, new(-.012f, .419f, -.635f));
        Vector3 Display(float x, float y) =>
            screen * new Vector3((x - 512) * .000296f, (768 - y) * .000296f, .027f);
        void Corner(int x, int y) => Mark(Display(x, y), new(x, y), frame.Z);
        Corner(0, 516); Corner(1024, 516); Corner(1024, 1024);
        Corner(0, 516); Corner(1024, 1024); Corner(0, 1024);
        ink.SetMaterial(new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoTexture = GD.Load<Texture2D>("res://vehicles/Instruments.svg"),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            TextureRepeat = false
        });
        Model.Part(_cabin, ink.Commit(), Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        void Mark(Vector3 point, Vector2 uv, Vector3 normal)
        {
            ink.SetUV(uv / 1024);
            ink.SetNormal(normal);
            ink.AddVertex(point);
        }

        var arrow = new ExpeditionBody.Panels();
        arrow.Triangle(new(-.007f, -.015f, 0), new(0, .026f, 0), Vector3.Zero, new("ff9c36"));
        arrow.Triangle(Vector3.Zero, new(0, .026f, 0), new(.007f, -.015f, 0), new("fff1ca"));
        var mount = new Node3D { Basis = frame, Position = Display(819, 728) + frame.Z * .001f };
        _cabin.AddChild(mount);
        _heading = Model.Part(mount, Luminous(arrow), Vector3.Zero);
        _heading.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        static ArrayMesh Luminous(ExpeditionBody.Panels source)
        {
            var mesh = source.Finish(.45f);
            var material = (StandardMaterial3D)mesh.SurfaceGetMaterial(0);
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            return mesh;
        }
    }

    private static void Dashboard(Model m, Moulding pad, Moulding satin)
    {
        Color top = new("272b30"), lower = new("46484a"), rim = new("959b9d");
        // Padded roll at the windshield base. A narrow reveal separates the glovebox.
        pad.Sweep(lower, 0,
            (-913, 119, 862, 121, 67), (-687, 79, 886, 164, 64),
            (-584, 76, 888, 167, 49), (-554, 74, 880, 166, 42),
            (-538, 72, 863, 157, 36), (-533, 70, 849, 142, 30));
        pad.Sweep(top, 0,
            (-1160, 368, 883, 59, 40), (-1020, 316, 888, 101, 73),
            (-885, 326, 903, 96, 77), (-803, 327, 903, 94, 72),
            (-751, 324, 901, 89, 68), (-709, 317, 897, 81, 64),
            (-670, 306, 892, 68, 58), (-633, 291, 889, 51, 48),
            (-596, 275, 886, 33, 39), (-571, 265, 878, 21, 28),
            (-561, 259, 871, 14, 23), (-557, 256, 865, 9, 17),
            (-556, 255, 860, 5, 13));
        satin.Sweep(rim, -442, (-568, 241, 270, 5, 5), (-551, 241, 270, 5, 5),
            (-546, 241, 268, 4, 4), (-545, 241, 266, 2, 3));

        // Roll the hood back into a shadowed recess just behind the stock dial faces.
        pad.Sweep(new("202329"), 395,
            (-868, 334, 157, 71, 106), (-820, 345, 178, 98, 117),
            (-767, 354, 197, 119, 128), (-706, 361, 211, 130, 137),
            (-641, 364, 219, 134, 144), (-586, 365, 222, 134, 146), (-548, 365, 223, 134, 147),
            (-535, 365, 222, 134, 146), (-529, 365, 221, 133, 145),
            (-525, 365, 218, 130, 142), (-523, 365, 214, 126, 138),
            (-524, 365, 210, 122, 134), (-527, 365, 207, 120, 131),
            (-533, 365, 205, 119, 129), (-545, 365, 204, 119, 128),
            (-561, 365, 204, 119, 128));
        foreach (int side in new[] { -1, 1 }) Vent(m, pad, satin, side);
        m.Box(.395f, .348f, -.489f, .086f, .069f, .145f, top, 0, -.32f);
        m.Box(.423f, -.241f, -.448f, .543f, .046f, .53f, new("11161a"));
    }

    private static void Vent(Model m, Moulding pad, Moulding satin, int side)
    {
        float x = side * .739f;
        pad.Sweep(new("2a2d32"), side * 739,
            (-702, 317, 108, 78, 40), (-650, 319, 104, 78, 38),
            (-592, 321, 99, 73, 34), (-561, 321, 94, 68, 29),
            (-543, 321, 91, 64, 26), (-534, 321, 88, 59, 22),
            (-531, 321, 83, 54, 17));
        satin.Sweep(new("777978"), side * 739,
            (-537, 321, 86, 57, 20), (-518, 321, 86, 57, 20),
            (-515, 321, 84, 55, 18), (-514, 321, 82, 53, 16),
            (-515, 321, 79, 50, 13), (-519, 321, 78, 49, 12),
            (-530, 321, 78, 49, 12));
        pad.Sweep(new("101318"), side * 739,
            (-532, 321, 79, 50, 13), (-526, 321, 79, 50, 13));
        for (int i = -2; i <= 2; i++)
            m.Box(x, .321f + i * .017f, -.52f, .149f, .004f, .02f, new("404246"), 0, -.18f);
        m.Box(x, .322f, -.508f, .035f, .009f, .009f, new("959b9d"));
    }

    // Body-local sections in millimetres. Z grows toward the driver. Radius is
    // horizontal at each corner and limited by the height on the vertical arc.
    private sealed class Moulding
    {
        private const int Corner = 8, Count = 4 * (Corner + 1);
        private readonly SurfaceTool _tool = new();
        internal Moulding() => _tool.Begin(Mesh.PrimitiveType.Triangles);

        internal void Sweep(Color colour, float x, params (float Z, float Y, float HalfWidth, float HalfHeight, float Radius)[] rows)
        {
            var p = new Vector3[rows.Length, Count];
            var n = new Vector3[rows.Length, Count];
            for (int i = 0; i < rows.Length; i++)
                Section(x, rows[i], i, p, n);
            Blend(p, n);
            _tool.SetColor(colour);
            Skin(p, n);
            Cap(0, Vector3.Forward);
            Cap(rows.Length - 1, Vector3.Back);

            void Cap(int i, Vector3 normal)
            {
                var centre = new Vector3(x, rows[i].Y, rows[i].Z) * .001f;
                _tool.SetNormal(normal);
                for (int j = 0; j < Count; j++)
                {
                    int k = (j + 1) % Count;
                    _tool.AddVertex(centre);
                    _tool.AddVertex(p[i, i == 0 ? j : k]);
                    _tool.AddVertex(p[i, i == 0 ? k : j]);
                }
            }
        }

        private static void Section(float x, (float Z, float Y, float HalfWidth, float HalfHeight, float Radius) row,
            int i, Vector3[,] p, Vector3[,] n)
        {
            var (z, y, w, h, r) = row;
            float ry = Mathf.Min(r, .91f * h);
            for (int j = 0; j < Count; j++)
            {
                int q = j / (Corner + 1);
                float a = (q + (j % (Corner + 1)) / (float)Corner) * Mathf.Pi / 2;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float dx = q is 0 or 3 ? w - r : r - w;
                float dy = q < 2 ? h - ry : ry - h;
                p[i, j] = new Vector3(x + dx + r * c, y + dy + ry * s, z) * .001f;
                n[i, j] = new Vector3(c / r, s / ry, 0).Normalized();
            }
        }

        private static void Blend(Vector3[,] p, Vector3[,] n)
        {
            // Bisect the section tangents, then choose the outward
            // normal perpendicular to both the arc and the bisector.
            for (int i = 0; i < p.GetLength(0); i++)
            for (int j = 0; j < Count; j++)
            {
                var t = Vector3.Zero;
                if (i > 0) t += (p[i, j] - p[i - 1, j]).Normalized();
                if (i + 1 < p.GetLength(0)) t += (p[i + 1, j] - p[i, j]).Normalized();
                var radial = n[i, j];
                n[i, j] = (radial * t.Z - Vector3.Back * radial.Dot(t)).Normalized();
            }
        }

        private void Skin(Vector3[,] p, Vector3[,] n)
        {
            for (int i = 1; i < p.GetLength(0); i++)
            for (int j = 0; j < Count; j++)
            {
                int k = (j + 1) % Count;
                Vertex(i - 1, j); Vertex(i, j); Vertex(i, k);
                Vertex(i - 1, j); Vertex(i, k); Vertex(i - 1, k);
            }
            void Vertex(int i, int j)
            {
                _tool.SetNormal(n[i, j]);
                _tool.AddVertex(p[i, j]);
            }
        }

        internal ArrayMesh Finish(float roughness, float metallic = 0)
        {
            _tool.SetMaterial(new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                Roughness = roughness, Metallic = metallic
            });
            _tool.Index();
            return _tool.Commit();
        }
    }
}
