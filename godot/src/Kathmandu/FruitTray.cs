using Godot;

namespace Everest.Kathmandu;

/// <summary>A shallow slatted crate at the shutter. Each visible orange is one unit of stall stock.</summary>
internal sealed class FruitTray
{
    private readonly MultiMesh _fruit;

    internal FruitTray(Node3D root, Vector3 at, Vector3 outward)
    {
        var stand = new StaticBody3D
        {
            CollisionLayer = 1, CollisionMask = 0, Position = at + Vector3.Up * .06f,
            Rotation = Vector3.Up * Mathf.Atan2(outward.X, outward.Z)
        };
        root.AddChild(stand);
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
        Model.Part(stand, wood.Done(), Vector3.Zero).VisibilityRangeEnd = 60;
        _fruit = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = new SphereMesh { Radius = .047f, Height = .09f, RadialSegments = 12, Rings = 6,
                Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .77f } },
            InstanceCount = 12
        };
        for (int i = 0; i < 12; i++)
        {
            int slot = i * 5 % 12;
            _fruit.SetInstanceTransform(i, new(Basis.Identity, new((slot % 4 - 1.5f) * .112f, .811f, (slot / 4 - 1) * .098f)));
            _fruit.SetInstanceColor(i, new Color("e57d20").Lerp(new Color("fac242"), (i % 5) * .17f));
        }
        stand.AddChild(new MultiMeshInstance3D { Multimesh = _fruit, VisibilityRangeEnd = 38 });
    }

    internal void Show(int stock) => _fruit.VisibleInstanceCount = stock;
}
