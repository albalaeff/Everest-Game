using Godot;

namespace Everest.Kathmandu;

/// <summary>The hand targets and all moving fittings use the same roof pin. The
/// parked car can settle on its springs without moving the cargo relative to it.</summary>
internal sealed class Tailgate
{
    // Floor and hand targets are in chassis space. The model's vertices stay in
    // the body's road-relative frame, and its two bars are where the hands reach.
    internal const float Floor = .31f;
    private static Vector3 Datum => ExpeditionBody.Road;
    private static readonly Vector3 Pin = new(0, 1.746f, 2.073f);
    private static readonly Vector3 Outside = new(-.16f, .92f, 2.28f);
    private static readonly Vector3 Inside = new(-.16f, .823f, 2.099f);
    private static readonly Color Steel = new("afb6b6"),
        Rubber = new("191e23"), Felt = new("373b3f"), Black = new("0e1218");
    private readonly Node3D _hinge = new() { Name = "Tailgate", Position = Datum + Pin };
    private readonly OmniLight3D _lamp = new()
    {
        Name = "LuggageLight", Position = new(0, 1.014f, 1.874f),
        LightColor = new("ffdfb4"), OmniRange = .94f, LightCullMask = ApronReflection.Vehicle, Visible = false
    };
    private readonly MeshInstance3D[] _sleeve = new MeshInstance3D[2], _rod = new MeshInstance3D[2];

    private static Transform3D Pose(float fraction)
    {
        var swing = new Basis(Vector3.Right, -1.64f * Mathf.Clamp(fraction, 0, 1));
        return new(swing, Pin + Datum - swing * Pin);
    }

    internal static Transform3D Grip(float fraction) => Pose(fraction).TranslatedLocal(Outside);
    internal static Transform3D Pull(float fraction) => Pose(fraction).TranslatedLocal(Inside);

    internal Tailgate(Node3D car, ExpeditionBody body)
    {
        car.AddChild(_hinge);
        car.AddChild(_lamp);
        Model.Part(car, Compartment(), Datum).Name = "CargoBay";
        body.Hang(_hinge, "Hatch", -Pin);
        body.Hang(_hinge, "HatchGlass", -Pin, body.Panes);

        var sleeve = Cylinder(.011f, .398f, Rubber, .21f);
        var rod = Cylinder(.005f, .395f, Steel, .85f);
        for (int i = 0; i < 2; i++)
        {
            _sleeve[i] = Model.Part(car, sleeve, Vector3.Zero);
            _rod[i] = Model.Part(car, rod, Vector3.Zero);
        }
        Set(0);
    }

    private static CylinderMesh Cylinder(float radius, float height, Color colour, float metal) => new()
    {
        TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 12, Rings = 1,
        Material = new StandardMaterial3D { AlbedoColor = colour, Metallic = metal, Roughness = .36f }
    };

    internal void Set(float fraction)
    {
        var pose = Pose(fraction);
        _hinge.Basis = pose.Basis;
        _lamp.Visible = fraction > .015f;
        _lamp.LightEnergy = .12f * Mathf.SmoothStep(0, .28f, fraction);

        // Each gas spring has a fixed-length barrel and a polished piston
        // sliding into it. Both ends are ball joints, one fixed to each frame.
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -.575f : .575f;
            var lower = Datum + new Vector3(x, 1.05f, 2.01f);
            var upper = pose * new Vector3(x, 1.50f, 2.073f);
            var axis = lower.DirectionTo(upper);
            var frame = new Basis(Vector3.Right, axis, Vector3.Right.Cross(axis));
            _sleeve[i].Transform = new(frame, lower + axis * .199f);
            _rod[i].Transform = new(frame, upper - axis * .1975f);
        }
    }

    private static ArrayMesh Compartment()
    {
        var bay = new Model();
        const float deck = Floor + .67f;
        // A ribbed mat over the rear axle, carpeted cheeks, brushed scuff
        // plate and two flush tie-down tracks. All load-bearing tops coincide.
        bay.Box(0, deck - .024f, 1.835f, 1.202f, .036f, .486f, Black);
        for (int i = -10; i <= 10; i++)
            bay.Box(i * .041f, deck - .003f, 1.806f, .035f, .006f, .422f, Felt);
        bay.Box(0, deck - .003f, 2.045f, 1.102f, .006f, .055f, new("888a88"));
        for (int i = -13; i <= 13; i++)
            bay.Box(i * .038f, deck - .002f, 2.045f, .009f, .005f, .042f, Rubber);
        bay.Box(0, .839f, 2.058f, 1.22f, .202f, .04f, Rubber);
        bay.Box(0, .736f, 2.121f, 1.218f, .018f, .13f, Rubber);
        bay.Box(0, .743f, 2.137f, .097f, .015f, .046f, Steel);
        bay.Box(0, 1.747f, 1.863f, .236f, .03f, .095f, Rubber);
        bay.Box(0, 1.73f, 1.863f, .184f, .007f, .062f, new("fff1d2"));
        foreach (int side in new[] { -1, 1 })
        {
            bay.Box(side * .5f, deck - .003f, 1.807f, .136f, .006f, .42f, Rubber);
            bay.Box(side * .482f, deck - .002f, 1.805f, .037f, .005f, .406f, Steel);
            bay.Box(side * .482f, deck - .002f, 1.805f, .016f, .007f, .39f, Black);
            bay.Box(side * .624f, 1.051f, 1.832f, .072f, .177f, .492f, Felt);
            bay.Box(side * .721f, 1.012f, 1.777f, .155f, .145f, .381f, Rubber);
            bay.Box(side * .597f, 1.05f, 2.01f, .076f, .036f, .058f, Black);
            bay.Box(side * .616f, 1.437f, 2.072f, .048f, .61f, .051f, Felt, 0, -.117f);
            bay.Box(side * .401f, 1.746f, 2.073f, .139f, .038f, .038f, Rubber);
        }
        return bay.Done(.77f);
    }
}
