using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

public partial class ExpeditionCar
{
    private readonly Node3D _cabin = new() { Visible = false };
    internal Transform3D WheelPose => _rim.Transform;
    internal const float GripRadius = .178f;
    private const float GripThickness = .023f;
    private MeshInstance3D _shell = null!, _rim = null!, _needle = null!, _tach = null!;
    private readonly SubViewport _rear = new()
    {
        Size = new(384, 132),
        RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
    };
    private readonly Camera3D _rearLens = new() { Fov = 31, Far = 190, Current = true };

    internal void ShowCabin(bool show)
    {
        _shell.Visible = !show;
        _cabin.Visible = show;
        if (show) TurnWheel();
        if (!show) _rear.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    private void Instruments()
    {
        if (Engine.GetPhysicsFrames() % 3 == 0)
        {
            _rearLens.GlobalTransform = GlobalTransform * new Transform3D(Basis.FromEuler(new(-.066f, Mathf.Pi, 0)), new(0, .82f, 2.4f));
            _rear.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        TurnWheel();
        _needle.Rotation = Vector3.Back * (2.28f - Mathf.Clamp(Mathf.Abs(Speed) * .092f, 0, 4.56f));
        _tach.Rotation = Vector3.Back * (2.28f - Rpm * .00076f);
    }

    // Keep both hands on their spokes, even at parking lock. This changes only
    // the visible handwheel. The tyre angle and steering forces are independent.
    private void TurnWheel() =>
        _rim.Basis = new Basis(Vector3.Right, -.32f) * new Basis(Vector3.Back, .65f * Mathf.Atan(_steer * 3.8f));

    private void BuildCabin()
    {
        AddChild(_cabin);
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
        Mirror(new(1.072f, .567f, -.70f), new(.276f, .175f));
        Mirror(new(-1.072f, .567f, -.70f), new(.276f, .175f));
        Color leather = new("22242a"), dash = new("303339"), chrome = new("a9b0b3"), black = new("0e1218");
        var m = new Model();
        var dials = new ExpeditionBody.Panels();
        var pad = new Moulding();
        var satin = new Moulding();
        Dashboard(m, dials, pad, satin);
        pad.Sweep(black, 0, (-654, 1015, 144, 46, 16), (-639, 1015, 150, 51, 15),
            (-620, 1015, 150, 51, 13), (-614, 1015, 146, 49, 11));
        m.Box(0, 1.015f, -.612f, .271f, .084f, .012f, Glass);
        m.Box(0, 1.087f, -.634f, .024f, .077f, .032f, dash);
        foreach (int s in new[] { -1, 1 })
        {
            // The mirror's live plane and its backing stay at their original coordinates.
            pad.Sweep(black, s * 1072,
                (-842, 568, 83, 54, 46), (-833, 568, 108, 72, 52),
                (-809, 568, 129, 90, 50), (-781, 568, 140, 99, 39),
                (-752, 567, 145, 103, 27), (-728, 567, 145, 102, 20),
                (-716, 567, 145, 100, 16), (-710, 567, 144, 97, 13),
                (-708, 567, 142, 94, 10));
            m.Box(s * 1.072f, .567f, -.711f, .276f, .175f, .012f, Glass);
            m.Box(s * .953f, .469f, -.78f, .087f, .122f, .097f, leather, -s * .58f);
            m.Box(s * .426f, .47f, -1.196f, .71f, .018f, .043f, black, -.035f);
            m.Box(s * .426f - .14f, .465f, -1.174f, .34f, .018f, .033f, dash, .13f);
            Upholstery(m, s);
        }
        m.Loft(leather, (.283f, 1.49f, 1.167f, 1.587f), (.412f, 1.475f, 1.267f, 1.592f),
            (.715f, 1.394f, 1.415f, 1.59f), (.739f, 1.304f, 1.453f, 1.578f));
        _cabin.AddChild(new Label3D
        {
            Text = "KTM    /    88.4 FM",
            Position = new(-.028f, .285f, -.411f),
            OutlineSize = 0,
            PixelSize = .00053f,
            FontSize = 41
        });
        var pointer = new Model();
        pointer.Box(0, .032f, 0, .005f, .068f, .007f, new("ff4d21"));
        var hand = pointer.Done();
        for (int j = 0; j < 2; j++)
        {
            float x = .299f + .192f * j;
            dials.Bezel(new(x, .363f, -.553f), .094f, chrome, black);
            for (int i = 0; i < 41; i++)
            {
                float a = 2.28f - i * .114f;
                m.Box(x - .081f * Mathf.Sin(a), .363f + .081f * Mathf.Cos(a), -.549f, .003f, i % 5 == 0 ? .015f : .007f, .004f,
                    j == 0 && i > 33 ? Red : White, a);
            }
            var needle = Model.Part(_cabin, hand, new(x, .363f, -.538f));
            if (j == 0) _tach = needle; else _needle = needle;
        }
        // The static interior is also visible from the street through the inset glass.
        Model.Part(this, m.Done(.72f), Vector3.Zero);
        Model.Part(this, dials.Finish(.39f), Vector3.Zero);
        Model.Part(this, pad.Finish(.81f), Vector3.Zero);
        Model.Part(this, satin.Finish(.44f, .32f), Vector3.Zero);
        var wheel = new Model();
        for (int s = -1; s <= 1; s += 2)
        {
            wheel.Box(s * .12f, -.012f, 0, .127f, .049f, .035f, leather, s * .07f);
            wheel.Box(s * .115f, -.032f, .018f, .111f, .005f, .008f, chrome, s * .07f);
            for (int k = 0; k < 3; k++)
                wheel.Box(s * (.09f + .017f * k), -.004f, .02f, .013f, .014f, .006f, dash, s * .07f);
            wheel.Box(s * .045f, -.108f, 0, .028f, .136f, .035f, dash, -s * .2f);
        }
        wheel.Box(0, 0, 0, .165f, .137f, .061f, leather);
        wheel.Box(0, .009f, .034f, .036f, .009f, .007f, chrome, .6f);
        wheel.Box(.026f, .009f, .034f, .036f, .009f, .007f, chrome, -.6f);
        var spokes = wheel.Done();
        _rim = Model.Part(_cabin, spokes, new(.395f, .373f, -.416f));
        var hoop = new TorusMesh
        {
            InnerRadius = GripRadius - GripThickness,
            OuterRadius = GripRadius + GripThickness,
            Rings = 48,
            RingSegments = 14,
            Material = new StandardMaterial3D { AlbedoColor = leather, Roughness = .52f }
        };
        // The street view borrows the same mesh at rest. Only the original cabin rim moves.
        var parked = Model.Part(_shell, spokes, _rim.Position - _shell.Position);
        parked.Rotation = Vector3.Right * -.32f;
        foreach (var hub in new[] { _rim, parked })
            Model.Part(hub, hoop, Vector3.Zero).Rotation = Vector3.Right * Mathf.Pi / 2;
    }

    private static void Dashboard(Model m, ExpeditionBody.Panels dials, Moulding pad, Moulding satin)
    {
        Color top = new("272b30"), lower = new("46484a"), dark = new("11161a"), rim = new("959b9d");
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
        m.Box(-.451f, .147f, -.543f, .429f, .009f, .035f, dark);
        m.Box(-.451f, .139f, -.523f, .115f, .022f, .011f, rim);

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
        foreach (int side in new[] { -1, 1 })
        {
            Vent(m, pad, satin, side);
            m.Box(.395f + side * .126f, .327f, -.491f, .116f, .021f, .027f, top, side * .18f);
        }
        m.Box(.395f, .348f, -.489f, .128f, .084f, .145f, top, 0, -.32f);
        m.Box(.423f, -.241f, -.448f, .543f, .046f, .53f, dark);

        // Blend the centre stack into the dash and retain the existing radio glass.
        pad.Sweep(top, -28,
            (-703, 122, 192, 260, 55), (-615, 121, 193, 271, 51),
            (-535, 119, 191, 272, 42), (-486, 116, 188, 269, 37),
            (-454, 111, 185, 265, 31), (-439, 107, 181, 261, 26),
            (-435, 105, 175, 253, 21));
        pad.Sweep(dark, -28, (-468, 260, 175, 108, 16), (-431, 260, 175, 108, 16),
            (-426, 260, 173, 106, 14), (-423, 260, 169, 102, 10));
        m.Box(-.028f, .27f, -.421f, .321f, .157f, .01f, new("214658"));
        m.Box(-.028f, .213f, -.414f, .284f, .003f, .002f, new("7ab6c1"));
        for (int i = -1; i <= 1; i++)
        {
            float x = i * .102f;
            m.Box(x, .076f, -.401f, .054f, .054f, .075f, dark);
            dials.Bezel(new(x, .076f, -.359f), .039f, rim, top);
            m.Box(x, .099f, -.355f, .003f, .012f, .003f, White);
        }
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
        private const int Corner = 10, Count = 4 * (Corner + 1);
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

    private static void Upholstery(Model m, int side)
    {
        Color trim = new("27292b"), cloth = new("474643"), seam = new("ae834e");
        // The sill steps in under the lowered side glass. Its top rises with the belt.
        m.Box(side * .885f, .403f, .412f, .108f, .086f, 3.176f, trim, 0, -.02f);
        m.Box(side * .917f, .117f, .001f, .106f, .519f, 1.691f, trim);
        m.Box(side * .867f, .262f, -.164f, .027f, .159f, .857f, cloth);
        m.Box(side * .848f, .304f, -.355f, .042f, .033f, .167f, trim);
        m.Box(side * .829f, .311f, -.355f, .013f, .013f, .147f, new("aaada8"));
        m.Box(side * .823f, .165f, -.062f, .107f, .063f, .521f, trim);
        m.Box(side * .775f, .184f, -.06f, .016f, .006f, .483f, seam);
        float x = side * .395f;
        m.Box(x, -.115f, .058f, .401f, .326f, .406f, trim);
        m.Box(x, .096f, .048f, .511f, .122f, .514f, cloth, 0, .073f);
        m.Box(x, .397f, .331f, .493f, .618f, .144f, trim, 0, .162f);
        m.Box(x, .397f, .266f, .338f, .55f, .049f, cloth, 0, .162f);
        m.Box(x, .809f, 1.519f, .262f, .174f, .129f, trim, 0, .088f);
        m.Box(x, .819f, .418f, .281f, .193f, .133f, trim, 0, .073f);
        foreach (int edge in new[] { -1, 1 })
        {
            m.Box(x + edge * .065f, .723f, .391f, .012f, .099f, .012f, new("878886"));
            m.Box(x + edge * .196f, .397f, .265f, .068f, .557f, .119f, trim, 0, .162f);
            m.Box(x + edge * .163f, .397f, .204f, .005f, .539f, .009f, seam, 0, .162f);
        }
    }
}
