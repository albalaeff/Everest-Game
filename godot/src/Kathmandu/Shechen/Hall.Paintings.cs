using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Hall
{
    private readonly Texture2D _plaster;

    private void Paintings()
    {
        // South B is on the door side. The other surviving references do not
        // establish the figure sequence past the windows. Continue just the
        // landscape and cloud borders in those bays, without adding teachers.
        var border = GD.Load<Texture2D>("res://textures/shechen/borders.svg");
        var south = GD.Load<Texture2D>("res://textures/shechen/south_b.svg");
        void Paint(Vector3 at, float yaw, float width, float height, Texture2D map, float u = 0, float span = 1)
        {
            var frame = new Basis(Vector3.Up, yaw);
            var size = new Vector2(width, height);
            _root.AddChild(new MeshInstance3D
            {
                Name = map == south ? "SouthBStudy" : "PaintedBorder",
                Transform = new(frame, at + frame.Z * .02f), Mesh = new QuadMesh { Size = size },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = map, Roughness = .82f,
                    NormalEnabled = true, NormalTexture = _plaster, NormalScale = .055f, Uv1Scale = new(span, 1, 1),
                    Uv1Offset = new(u, 0, 0)
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 43
            });
            foreach (int s in new[] { -1, 1 })
            {
                Piece(at + frame.X * (s * (width * .5f + .014f)), new(.046f, height + .066f, .065f), _gold, Skin.Leaf, yaw: yaw);
                Piece(at + frame.Y * (s * (height * .5f + .018f)), new(width, .055f, .07f), _gold, Skin.Leaf, yaw: yaw);
            }
        }

        Paint(new(-4.826f, 2.68f, 0), PI, 5.09f, 3.8175f, south);
        Paint(new(4.826f, 2.68f, 0), PI, 5.09f, 3.8175f, border);

        foreach (int s in new[] { -1, 1 })
        {
            float yaw = -s * PI / 2;
            for (int j = 0; j < 4; j++)
                Paint(new(13 * s, 2.75f, -5.5f - j * 5), yaw, 1.71f, 3.34f, border,
                    s < 0 ? j * .193f : .614f - j * .195f, .384f);
            // Dark wainscot and narrow painted rails wrap the openings.
            Piece(new(12.963f * s, .48f, -11), new(.082f, .96f, 21.99f), _ox, Skin.Timber);
            Piece(new(12.931f * s, .995f, -11), new(.143f, .108f, 22), _jade);
            Piece(new(12.92f * s, 1.054f, -11), new(.167f, .026f, 22), _gold, Skin.Leaf);
            for (int i = 0; i < 24; i++)
            {
                float z = -.526f - .912f * i;
                Piece(new(12.91f * s, .514f, z), new(.05f, .67f, .816f), _red);
                Piece(new(12.867f * s, .514f, z), new(.69f, .528f, .042f), _ox, Skin.Brocade, yaw: yaw);
            }
            Piece(new(7.3f * s, .328f, -.045f), new(11.38f, .656f, .098f), _ox, Skin.Timber);
            Piece(new(7.3f * s, .665f, -.061f), new(11.4f, .068f, .137f), _jade);
            Piece(new(7.3f * s, .713f, -.063f), new(11.4f, .028f, .149f), _gold, Skin.Leaf);
            Piece(new(1.752f * s, 2.315f, -.082f), new(.303f, 4.63f, .208f), _ox, Skin.Brocade);
            Piece(new(1.917f * s, 2.315f, -.083f), new(.042f, 4.63f, .217f), _gold, Skin.Leaf);
            Piece(new(10 * s, 2.43f, -21.89f), new(5.96f, 4.86f, .232f), _ox, Skin.Timber);
            for (int i = 0; i < 6; i++)
            {
                float x = (7.55f + .979f * i) * s;
                Piece(new(x, 2.451f, -21.738f), new(.902f, 4.49f, .085f), _red);
                Piece(new(x, 2.451f, -21.67f), new(.727f, 4.16f, .08f), _ox, Skin.Brocade);
                Piece(new(x, 2.451f, -21.607f), new(.59f, .59f, .1f), _jade, roll: PI / 4);
                Piece(new(x, 2.451f, -21.526f), new(.198f, .198f, .134f), _gold, Skin.Leaf, _bud);
            }
            Block(new(10 * s, 2.43f, -21.79f), new(5.96f, 4.86f, .42f));
        }
        Piece(new(0, 4.09f, -.071f), new(3.2f, .98f, .162f), _ox, Skin.Brocade);
        Piece(new(0, 3.65f, -.125f), new(3.78f, .095f, .239f), _gold, Skin.Leaf);
    }
}
