using Godot;

namespace Everest.Kathmandu;

/// <summary>A shallow slatted crate at the shutter. Each visible orange is one unit of stall stock.</summary>
internal sealed class FruitTray
{
    private readonly MultiMesh _fruit;
    private readonly StaticBody3D _stand;
    private readonly MeshInstance3D _pointer;
    private const float Size = 1.25f;
    private static readonly Vector3 First = new(.056f, .811f, .098f);

    internal FruitTray(Node3D root, Vector3 at, Vector3 outward)
    {
        var stand = new StaticBody3D
        {
            CollisionLayer = 1, CollisionMask = 0, Position = at,
            Rotation = Vector3.Up * Mathf.Atan2(outward.X, outward.Z)
        };
        root.AddChild(stand);
        _stand = stand;
        stand.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new(.67f, .84f, .35f) }, Position = Vector3.Up * .42f
        });
        var wood = new Model();
        var pine = new Color("b88653");
        foreach (float x in new[] { -.3f, .3f })
            foreach (float z in new[] { -.144f, .144f })
                wood.Box(x, .41f, z, .044f, .82f, .044f, StreetMesh.Wood);
        foreach (float z in new[] { -.163f, .163f })
            for (int i = 0; i < 6; i++)
                wood.Box(0, .105f + i * .136f, z, .66f, .094f, .022f, i % 2 == 0 ? pine : pine.Darkened(.16f));
        foreach (float x in new[] { -.318f, .318f })
            for (int i = 0; i < 3; i++)
                wood.Box(x, .176f + i * .28f, 0, .02f, .13f, .303f, pine.Darkened(.11f));
        wood.Box(0, .745f, 0, .615f, .043f, .31f, StreetMesh.Wood);
        // The small spring scale next to the crate faces the customer.
        stand.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new(.405f, .89f, .34f) }, Position = new(.571f, .445f, .053f)
        });
        var enamel = new Color("31716a");
        foreach (float x in new[] { .414f, .722f })
            foreach (float z in new[] { -.073f, .182f })
                wood.Box(x, .29f, z, .044f, .58f, .044f, pine);
        wood.Box(.57f, .59f, .05f, .402f, .062f, .329f, pine);
        wood.Box(.57f, .721f, .05f, .286f, .203f, .238f, enamel);
        wood.Box(.57f, .721f, .177f, .236f, .14f, .018f, StreetMesh.White);
        wood.Box(.57f, .841f, .05f, .065f, .043f, .065f, StreetMesh.Ink);
        wood.Box(.57f, .875f, .08f, .32f, .026f, .233f, StreetMesh.Gold);
        for (int i = -3; i <= 3; i++)
            wood.Box(.57f + i * .027f, .768f - i*i*.003f, .189f, .006f, .016f, .003f, StreetMesh.Ink);
        var needle = new Model();
        needle.Box(0, .037f, 0, .011f, .084f, .004f, StreetMesh.Red);
        _pointer = Model.Part(stand, needle.Done(), new(.57f, .677f, .195f));
        _pointer.Rotation = Vector3.Back;
        _pointer.VisibilityRangeEnd = 78;
        Model.Part(stand, wood.Done(), Vector3.Zero).VisibilityRangeEnd = 120;
        _fruit = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = Asan.Wares.Mesh(Asan.Good.Orange, 0),
            InstanceCount = 12
        };
        for (int i = 0; i < 12; i++)
        {
            int slot = (i * 5 + 10) % 12;
            _fruit.SetInstanceTransform(i, new(Basis.FromEuler(new(i * 1.7f % 1.6f - .8f, i * 2.3f, i * 1.1f % 1.4f - .7f)).Scaled(Vector3.One * Size), new((slot % 4 - 1.5f) * .112f, .811f, (slot / 4 - 1) * .098f)));
            _fruit.SetInstanceColor(i, Colors.White.Lerp(new Color(1, 1.12f, .9f), (i % 5) * .22f));
        }
        stand.AddChild(new MultiMeshInstance3D
        {
            Multimesh = _fruit, VisibilityRangeEnd = 78,
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = .55f }
        });
    }

    internal void Show(int stock) => _fruit.VisibleInstanceCount = stock;

    // Transfer a real instance so the tray plus the scale still add up to stock.
    internal Vector3 Weigh(float portion)
    {
        var p = First.Lerp(new(.57f, .933f, .102f), portion);
        p.Y += .18f * Mathf.Sin(Mathf.Pi * portion);
        p.Z += .056f * Mathf.Sin(Mathf.Pi * portion);
        _fruit.SetInstanceTransform(0, new(Basis.Identity.Scaled(Vector3.One * Size), p));
        _pointer.Rotation = Vector3.Back * (1 - 1.65f * Mathf.SmoothStep(.95f, 1, portion));
        return _stand.ToGlobal(p);
    }
}
