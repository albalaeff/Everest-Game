using Godot;

namespace Everest.Kathmandu;

/// <summary>The hand targets and all moving fittings use the same roof pin. The
/// parked car can settle on its springs without moving the cargo relative to it.</summary>
internal sealed class Tailgate
{
    // Floor and hand targets are in chassis space. Model vertices stay in the
    // body's original road-relative frame for the gold paint and grime atlas.
    internal const float Floor = .31f;
    private static readonly Vector3 Datum = Vector3.Down * .67f;
    private static readonly Vector3 Pin = new(0, 1.746f, 2.073f);
    private static readonly Vector3 Outside = new(-.16f, .92f, 2.28f);
    private static readonly Vector3 Inside = new(-.16f, .823f, 2.099f);
    private static readonly Color Gold = new("eab354"), Steel = new("afb6b6"),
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

    internal Tailgate(Node3D car, ShaderMaterial paint, ShaderMaterial panes)
    {
        car.AddChild(_hinge);
        car.AddChild(_lamp);
        Model.Part(car, Compartment(), Datum).Name = "CargoBay";
        var lid = Model.Part(_hinge, Door(), -Pin);
        lid.MaterialOverride = paint;
        var glass = new ExpeditionBody.Panels();
        glass.Pair(new(0, 1.16f, 2.144f), new(.53f, 1.16f, 2.144f),
            new(.53f, 1.688f, 2.081f), new(0, 1.688f, 2.081f), new("94b2bc"));
        var pane = Model.Part(_hinge, glass.Finish(.16f, glass: true), -Pin);
        pane.MaterialOverride = panes;
        pane.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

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

    private static ArrayMesh Door()
    {
        var door = new Model();
        door.Loft(Gold, (.752f, 1.148f, 2.139f, 2.172f), (.774f, 1.174f, 2.136f, 2.184f),
            (1.092f, 1.174f, 2.136f, 2.184f), (1.145f, 1.174f, 2.115f, 2.159f));
        door.Box(0, .946f, 2.134f, 1.116f, .339f, .023f, Felt);
        door.Box(0, 1.146f, 2.133f, 1.165f, .059f, .064f, Rubber);
        door.Box(0, 1.703f, 2.083f, 1.171f, .051f, .032f, Rubber);
        foreach (int side in new[] { -1, 1 })
        {
            door.Box(side * .556f, 1.426f, 2.112f, .061f, .546f, .044f, Rubber, 0, -.119f);
            door.Box(side * .568f, 1.50f, 2.081f, .053f, .038f, .037f, Black);
            door.Box(side * .401f, 1.723f, 2.084f, .077f, .051f, .039f, Steel);
        }
        // Parked rear wiper, ferrule and blade move with the rear glass.
        door.Box(.041f, 1.162f, 2.175f, .046f, .095f, .041f, Rubber);
        door.Box(.213f, 1.217f, 2.164f, .61f, .022f, .024f, Rubber, .072f);
        door.Box(.276f, 1.226f, 2.147f, .476f, .011f, .023f, Black, .072f);
        door.Box(0, .837f, 2.198f, 1.15f, .049f, .043f, Steel);
        door.Box(0, .802f, 2.214f, .288f, .041f, .029f, Rubber);
        door.Box(0, .766f, 2.146f, .086f, .032f, .044f, Black);
        door.Box(Outside.X, Outside.Y, 2.187f, .362f, .112f, .016f, Rubber);
        Bar(Outside, 2.184f);
        Bar(Inside, 2.131f);
        return door.Done(.43f);

        void Bar(Vector3 point, float mount)
        {
            foreach (int side in new[] { -1, 1 })
                door.Box(point.X + side * .107f, point.Y, (point.Z + mount) * .5f,
                    .038f, .047f, Mathf.Abs(point.Z - mount) + .022f, Rubber);
            for (int i = 0; i < 4; i++)
                door.Box(point.X, point.Y, point.Z, .213f, .034f, .014f, Black, 0, i * Mathf.Pi / 4);
            door.Box(point.X, point.Y + .017f, point.Z, .186f, .003f, .012f, Steel);
        }
    }
}
