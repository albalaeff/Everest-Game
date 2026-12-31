using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Hall
{
    private readonly Texture2D _plaster;
    private readonly List<StandardMaterial3D> _pigments = [];
    private float _lastBounce = -1;

    // One indexed surface per painting for the whole room. Split the plaster
    // at the reveals so none of the pictures spans a real window or a door.
    private void Paintings()
    {
        using var south = new SurfaceTool();
        using var valley = new SurfaceTool();
        using var bays = new SurfaceTool();
        using var upper = new SurfaceTool();
        foreach (var wall in new[] { south, valley, bays, upper })
            wall.Begin(Mesh.PrimitiveType.Triangles);

        void Mount(SurfaceTool wall, string name)
        {
            var texture = GD.Load<Texture2D>($"res://textures/shechen/fresco_{name}.png");
            var mineral = new StandardMaterial3D
            {
                AlbedoTexture = texture, Roughness = .83f, MetallicSpecular = .23f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                NormalEnabled = true, NormalTexture = _plaster, NormalScale = .045f,
                EmissionEnabled = true, Emission = Colors.White, EmissionTexture = texture
            };
            _pigments.Add(mineral);
            wall.Index();
            wall.GenerateTangents();
            _root.AddChild(new MeshInstance3D
            {
                Name = $"Fresco_{name}", Mesh = wall.Commit(), MaterialOverride = mineral,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 48
            });
        }

        void Paint(SurfaceTool wall, Vector3 at, float yaw, float width, float height,
            float u = 0, float span = 1, float v = 0, float h = 1)
        {
            var frame = new Basis(Vector3.Up, yaw);
            void Corner(float x, float y)
            {
                wall.SetNormal(frame.Z);
                wall.SetUV(new(u + span*x, v + h*y));
                wall.AddVertex(at + frame * new Vector3((x-.5f)*width, (.5f-y)*height, .024f));
            }
            Corner(0,0); Corner(1,0); Corner(1,1);
            Corner(0,0); Corner(1,1); Corner(0,1);
            foreach (int s in new[] { -1, 1 })
            {
                Piece(at + frame.X * (s * (width * .5f + .009f)), new(.028f, height + .03f, .063f), _gold, Skin.Leaf, yaw: yaw);
                Piece(at + frame.Y * (s * (height * .5f + .009f)), new(width, .028f, .062f), _gold, Skin.Leaf, yaw: yaw);
            }
        }

        // The full-width South B composition is a study. The continuous
        // mountain border and the teachers above the transoms are separate
        // interpretations. Do not crop the lotus seats or mirror the hands.
        Paint(south, new(-4.91f, 2.706f, 0), PI, 5.59f, 3.881f);
        Paint(valley, new(4.91f, 2.706f, 0), PI, 5.59f, 3.881f);
        Paint(upper, new(0, 4.099f, -.16f), PI, 3.12f, .759f, v:.102f, h:.685f);
        for (int i = -1; i <= 1; i++)
        {
            Paint(upper, new(i * 4.5f, 5.576f, -5), PI, 4.418f, .768f, v:.181f, h:.526f);
            Paint(valley, new(i * 4.5f, 8.765f, -5), PI, 4.418f, .62f, v:.774f, h:.226f);
        }
        foreach (int s in new[] { -1, 1 })
        {
            float yaw = -s * PI / 2;
            Paint(valley, new(11.87f*s,2.706f,0),PI,2.14f,3.881f, s<0 ? .016f : .617f, .367f);
            // In the side aisles the painted shell runs from the wainscot to
            // the lintel. The three individual bays are divided at the folds
            // of the landscape between figures.
            for (int j = 0; j < 4; j++)
            {
                float z = -5.5f - j * 5;
                bool portrait = s < 0 ? j is 0 or 2 : j == 1;
                if (portrait)
                    Paint(bays, new(13*s,2.885f,z), yaw, 2.184f,3.542f,j/3f,1/3f);
                else
                    Paint(valley, new(13*s,2.885f,z), yaw, 2.184f,3.542f,j==1 ? .184f : .054f+j*.179f,.404f);
                Sash(new(13*s,2.575f,z+2.5f),yaw,2.7f,2.65f);
                if (j != 0)
                {
                    float mid = z+2.5f;
                    Paint(upper, new(7*s,5.576f,mid), yaw,4.91f,.766f,v:.191f,h:.503f);
                    Paint(valley, new(7*s,8.765f,mid),yaw,4.91f,.62f,v:.774f,h:.226f);
                    Paint(valley, new(7*s,7.195f,z),yaw,2.195f,2.4f,j==2 ? .184f : j*.127f,.581f);
                    Sash(new(7*s,7.2f,mid),yaw,2.7f,2.4f);
                }
            }
            Paint(valley, new(13*s,2.885f,-.875f),yaw,1.43f,3.542f,s<0 ? .12f : .66f,.28f);
            Sash(new(9.3f*s,2.575f,0),PI,2.7f,2.65f);
            Paint(upper, new(9.3f*s,4.296f,0),PI,2.925f,.669f,v:.108f,h:.676f);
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
            Block(new(1.77f * s, 2.315f, -.096f), new(.34f, 4.63f, .192f));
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
            Block(new(10 * s, 2.43f, -21.72f), new(5.96f, 4.86f, .56f));
        }
        Mount(south, "study");
        Mount(valley, "valley");
        Mount(upper, "register");
        Mount(bays, "bays");
        Block(new(0, 4.09f, -.123f), new(3.2f, .98f, .246f));
        Piece(new(0, 4.09f, -.071f), new(3.2f, .98f, .162f), _ox, Skin.Brocade);
        Piece(new(0, 3.65f, -.125f), new(3.78f, .095f, .239f), _gold, Skin.Leaf);
    }

    // A scarlet inner face to the tenon frame and a separate gilt bead on the
    // return. Leave the real mullions, glass and daylight in the outside wall.
    private void Sash(Vector3 centre, float yaw, float width, float height)
    {
        var frame = new Basis(Vector3.Up, yaw);
        void Rail(float x, float y, float depth, float span, float rise, float thickness, Color tint, Skin finish) =>
            Piece(centre + frame * new Vector3(x,y,depth), new(span,rise,thickness),tint,finish,yaw:yaw);
        foreach (int s in new[] { -1, 1 })
        {
            Rail(s*width*.5f,0,.004f,.106f,height+.16f,.157f,_red,Skin.Lacquer);
            Rail(s*(width*.5f-.031f),0,.09f,.017f,height+.045f,.02f,_gold,Skin.Leaf);
            Rail(0,s*height*.5f,.019f,width+.13f,.121f,.148f,_red,Skin.Lacquer);
            Rail(0,s*(height*.5f-.035f),.104f,width+.052f,.019f,.017f,_gold,Skin.Leaf);
            Rail(0,s*(height*.5f+.083f),.052f,width+.195f,.044f,.119f,_lapis,Skin.Timber);
        }
        for (int i = -5; i <= 5; i++)
        {
            float x = i*(width-.17f)/10;
            Rail(x,height*.5f+.082f,.119f,.067f,.046f,.026f,_gold,Skin.Leaf);
            Piece(centre + frame * new Vector3(x,height*.5f+.082f,.136f),new(.039f,.036f,.016f),
                i%2==0 ? _red : _jade, Skin.Lacquer,_bud,yaw);
        }
    }
}
