using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

public partial class ExpeditionCar
{
    private readonly Node3D _cabin = new() { Visible = false };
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
        if (!show) _rear.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    private void Instruments()
    {
        if (Engine.GetPhysicsFrames() % 3 == 0)
        {
            _rearLens.GlobalTransform = GlobalTransform * new Transform3D(Basis.FromEuler(new(-.066f, Mathf.Pi, 0)), new(0, .82f, 2.4f));
            _rear.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        _rim.Basis = new Basis(Vector3.Right, -.32f) * new Basis(Vector3.Back, _steer * 9.8f);
        _needle.Rotation = Vector3.Back * (2.28f - Mathf.Clamp(Mathf.Abs(Speed) * .092f, 0, 4.56f));
        _tach.Rotation = Vector3.Back * (2.28f - Rpm * .00076f);
    }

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
        m.Loft(new("eab354"), (.22f, 1.81f, -2.16f, -.89f), (.38f, 1.89f, -2.12f, -.88f), (.436f, 1.83f, -1.23f, -.86f));
        m.Loft(dash, (-.13f, 1.85f, -1.22f, -.41f), (.335f, 1.88f, -1.22f, -.48f), (.441f, 1.84f, -1.21f, -.64f));
        m.Box(0, .29f, -.464f, 1.76f, .018f, .033f, chrome);
        m.Box(0, 1.162f, -.33f, 1.84f, .089f, .63f, leather);
        m.Box(0, 1.015f, -.634f, .3f, .103f, .04f, black);
        m.Box(0, 1.015f, -.612f, .271f, .084f, .012f, Glass);
        m.Box(0, 1.091f, -.65f, .024f, .11f, .039f, dash);
        foreach (int s in new[] { -1, 1 })
        {
            m.Box(.871f * s, .797f, -.925f, .129f, .98f, .122f, leather, s * .12f, .72f);
            m.Box(.901f * s, .797f, -.926f, .132f, .98f, .074f, chrome, s * .12f, .72f);
            m.Box(s * .92f, .162f, 0, .115f, .567f, 1.87f, leather);
            m.Box(s * 1.072f, .567f, -.78f, .316f, .219f, .125f, black);
            m.Box(s * 1.072f, .567f, -.711f, .276f, .175f, .012f, Glass);
            m.Box(s * .426f, .46f, -1.196f, .71f, .018f, .043f, black, -.035f);
            m.Box(s * .426f - .14f, .448f, -1.174f, .34f, .018f, .033f, dash, .13f);
            m.Box(.395f + s * .215f, .372f, -.577f, .039f, .213f, .209f, leather, s * .07f);
            m.Box(s * .744f, .334f, -.511f, .211f, .104f, .06f, black);
            for (int i = 0; i < 5; i++) m.Box(s * .744f, .297f + i * .018f, -.478f, .19f, .006f, .009f, chrome);
        }
        m.Box(.395f, .478f, -.642f, .452f, .042f, .352f, leather, 0, -.08f);
        m.Box(.395f, .371f, -.594f, .427f, .187f, .08f, black);
        m.Box(-.028f, .249f, -.451f, .349f, .251f, .051f, black);
        m.Box(-.028f, .249f, -.421f, .321f, .209f, .01f, new("214658"));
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
            for (int i = 0; i < 41; i++)
            {
                float a = 2.28f - i * .114f;
                m.Box(x - .081f * Mathf.Sin(a), .363f + .081f * Mathf.Cos(a), -.549f, .003f, i % 5 == 0 ? .015f : .007f, .004f,
                    j == 0 && i > 33 ? Red : White, a);
            }
            var needle = Model.Part(_cabin, hand, new(x, .363f, -.538f));
            if (j == 0) _tach = needle; else _needle = needle;
        }
        Model.Part(_cabin, m.Done(), Vector3.Zero);
        var wheel = new Model();
        for (int s = -1; s <= 1; s += 2)
        {
            wheel.Box(s * .12f, -.012f, 0, .127f, .049f, .035f, leather, s * .07f);
            wheel.Box(s * .115f, -.032f, .018f, .111f, .005f, .008f, chrome, s * .07f);
            wheel.Box(s * .045f, -.108f, 0, .028f, .136f, .035f, dash, -s * .2f);
        }
        wheel.Box(0, 0, 0, .165f, .137f, .061f, leather);
        wheel.Box(0, .009f, .034f, .036f, .009f, .007f, chrome, .6f);
        wheel.Box(.026f, .009f, .034f, .036f, .009f, .007f, chrome, -.6f);
        _rim = Model.Part(_cabin, wheel.Done(), new(.395f, .332f, -.424f));
        Model.Part(_rim, new TorusMesh
        {
            InnerRadius = .155f,
            OuterRadius = .201f,
            Rings = 48,
            RingSegments = 14,
            Material = new StandardMaterial3D { AlbedoColor = leather, Roughness = .52f }
        }, Vector3.Zero).Rotation = Vector3.Right * Mathf.Pi / 2;
    }
}
