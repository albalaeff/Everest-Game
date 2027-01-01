using Godot;
using static Everest.Core.Kathmandu.ShechenPlan;
using static Everest.Kathmandu.Shechen.Site;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Precinct
{
    private void Wings()
    {
        // The enclosed volumes are inaccessible. Only the axial passage cuts
        // through the south building. The side blocks sit against the podium.
        Box(0,Court+7.65f,Passage,5,6.9f,7,_cream,Finish.Stucco,0,true);
        foreach (int side in new[] {-1,1})
        {
            Box(side*11.75f,Court+5.55f,Passage,18.5f,11.1f,7,_cream,Finish.Stucco,0,true);
            // Recess the side returns behind the passage facade. The two
            // volumes share a metre of width at each end of that facade.
            Box(side*23,5.9f,6.96f,6,12.6f,70.92f,_cream,Finish.Stucco,0,true);
            Box(side*23,12.3f,7,6.9f,.28f,71.6f,_dark,Finish.Paint,0);
            Cover(side*23,12.4f,7,6.9f,71.6f);
            for (int j = -6; j <= 7; j++)
            {
                float z = 5 + j*4.48f;
                for (int f = 0; f < 3; f++)
                {
                    float y = Court + 1.58f + 3.26f*f;
                    float x = 20 * side;
                    Box(x,y,z,.16f,2.12f,2.51f,_red);
                    Box(x-side*.1f,y,z,.09f,1.81f,2.23f,_dark);
                    for (int k = -1; k <= 1; k++)
                        Box(x-side*.15f,y,z+k*.73f,.032f,1.67f,.644f,StreetMesh.Glass,Finish.Window);
                    Box(x-side*.17f,y+.37f,z,.039f,.061f,2.25f,_red);
                    Box(x-side*.12f,y+1.1f,z,.43f,.14f,2.79f,_white);
                }
                Box(side*19.82f,Court+1.56f,z+2.21f,.38f,3.14f,.37f,_red,solid:true);
                Box(side*19.78f,Court+2.97f,z+2.21f,.49f,.22f,1.11f,_dark);
            }
            for (int f = 1; f <= 3; f++)
            {
                Box(side*19.74f,Court+f*3.23f,7,.64f,.19f,70.98f,_red);
                Box(side*19.73f,Court+f*3.23f+.14f,7,.69f,.09f,71,_white);
            }
            foreach (int face in new[] { -1,1 })
            {
                for (int f = 0; f < 3; f++)
                    for (int j = 0; j < 7; j++)
                    {
                        if (f == 0 && j < 2) continue;
                        float x = side*(1.56f+2.97f*j), y = Court+2.07f + f*3.43f;
                        float z = Passage+3.5f*face;
                        PassageWindow(x,y,z,face);
                    }
            }
            for (int f=0;f<3;f++)
                PassageWindow(side*23.41f, Court+2.07f+f*3.43f,42.42f,1);
            float pipe = side*20.7f;
            _m.Drum(W(pipe,6.63f,42.73f),.135f,13.28f,new("776150"));
            for (int j=0;j<7;j++)
            {
                Box(pipe,1.13f+j*1.79f,42.61f,.083f,.078f,.27f,_dark,range:2);
                _m.Drum(W(pipe,1.13f+j*1.79f,42.73f),.162f,.13f,_dark,2);
            }
            // A drip edge beneath the red fascia, with short timber ends.
            for (int j=0;j<33;j++)
                Box(side*(.32f+j*.626f),Court+10.95f,42.73f,.132f,.231f,.52f,_red,range:2);
            Box(side*13.4f,.9f,40,15.3f,2.32f,5.04f,_sill,Finish.Stone,1,true);
        }
        Box(0,Court+11.19f,Passage,42,.18f,7.95f,_red,Finish.Paint,0);
        Box(0,Court+11.39f,Passage,42.22f,.22f,8.14f,_white,Finish.Paint,0);
        Box(0,Court+10.92f,Passage,42,.16f,7.35f,_dark);
        Box(0,5.85f,-26.45f,40,12.5f,6.9f,_cream,Finish.Stucco,0,true);
        Box(0,12.2f,-26.45f,40,.29f,7.64f,_red,Finish.Paint,0);
        // Closed service doors in both returns between the garden and the hall.
        foreach (int s in new[] {-1,1})
        {
            Box(s*16.77f,Court+1.77f,-.87f,6.46f,3.54f,.44f,_cream,Finish.Stucco,1,true);
            Box(s*16.77f,Court+3.6f,-.87f,6.57f,.17f,.8f,_red);
            Box(s*16.77f,Court+1.38f,-.62f,2.33f,2.79f,.12f,_dark);
            foreach (int h in new[] {-1,1})
            {
                float x = s*16.77f+h*.51f;
                Box(x,Court+1.31f,-.53f,.97f,2.65f,.09f,_red,Finish.Shutter);
                _m.Ball(W(x-h*.35f,Court+1.2f,-.46f),Vector3.One*.105f,StreetMesh.Gold,2);
            }
        }
    }

    private void PassageWindow(float x, float y, float z, int face)
    {
        Box(x,y,z,1.87f,2.18f,.21f,_dark);
        foreach (int s in new[] {-1,1})
        {
            float u = x+.421f*s;
            Box(u,y-.28f,z+.12f*face,.762f,1.319f,.07f,StreetMesh.Glass,Finish.Window);
            Box(u,y+.711f,z+.12f*face,.762f,.482f,.07f,StreetMesh.Glass,Finish.Glass);
            Box(x+.863f*s,y,z+.124f*face,.092f,2,.099f,_red,range:2);
            Box(x+.692f*s,y+1.011f,z+.218f*face,.136f,.162f,.32f,_dark,range:2);
            for (int j=0;j<2;j++)
                Box(x+.787f*s,y-.74f+j*.92f,z+.171f*face,.079f,.153f,.04f,_iron,range:3);
        }
        Box(x,y,z+.164f*face,.081f,1.94f,.084f,_red);
        Box(x,y+.425f,z+.187f*face,1.68f,.092f,.081f,_red);
        Box(x,y-1.12f,z+.1f*face,2.12f,.12f,.41f,_white);
        Box(x,y-1.213f,z+.04f*face,1.96f,.092f,.328f,_sill,range:2);
        Box(x,y+1.137f,z+.15f*face,2.28f,.15f,.62f,_red);
        Box(x,y+1.226f,z+.16f*face,2.32f,.059f,.65f,_white,range:2);
    }

    private void Garden()
    {
        // Metal leaves open from the last alley on the east. Turn on the other
        // side of them to see the upper gate. The high wall returns round the bend.
        void Wall(float x,float z,float w,float d)
        {
            Box(x,1.28f,z,w,2.72f,d,_cream,Finish.Stucco,0,true);
            Box(x,.2f,z,w+.047f,.48f,d+.047f,_sill,Finish.Stone);
            Box(x,2.71f,z,w+.16f,.14f,d+.16f,_red);
            Box(x,2.82f,z,w+.22f,.084f,d+.22f,_white);
        }
        Wall(6.8f,54.82f,.41f,20.82f);
        Wall(6.8f,71.58f,.41f,2.66f);
        Wall(-7,58.7f,.44f,28.4f);
        Wall(-.1f,73.09f,14.24f,.37f);
        foreach (int s in new[] {-1,1})
        {
            Wall(s*7.9f,43.45f,.47f,2.01f);
            Wall(s*7.34f,44.33f,.95f,.35f);
            Box(4.01f*s,.19f,55.76f,3.6f,.38f,11.8f,_sill,Finish.Stone,1,true);
            Box(4.01f*s,.416f,55.76f,3.32f,.084f,11.59f,new("563b2c"),Finish.Soil);
            for (int j=0;j<8;j++)
            {
                float z = 50.88f+1.44f*j;
                Hedge(s*2.84f,.61f,z,1.41f,j+s);
                if (j%3 == 0) _m.Plant(W(s*4.5f,.46f,z), 4+j*.53f);
            }
        }
        Pave(new(0,.026f,58),new(4.37f,18.42f),.135f);
        Pave(new(0,.026f,69.97f),new(13.46f,5.52f),.135f);
        // A belt of mature trees screens the properties beyond the south wall.
        // Keep the opposite building visible through the iron gate.
        foreach (var (x,z,h,r) in new (float,float,float,float)[] {
            (-12,69,12.3f,3.6f),(-6,77,10,3.2f),(-1,78,13,4.1f),
            (4,79,10.7f,3.1f),(-11,60,9.4f,2.8f),(-11,48,8.3f,2.6f)
        })
        {
            _m.Plant(W(x,0,z),h,r);
            _m.Wall(W(x,1.54f,z),new(.32f,3.3f,.32f));
        }
        Alley();
    }

    private void Alley()
    {
        // Return the high walls along the last length of paving. Their line is
        // taken from the lane rather than the perpendicular garden axis.
        var corner = Local(Approach[^4]);
        float angle = Yaw - Atan2(corner.Y-StreetGate,corner.X);
        var axis = new Basis(Vector3.Up,angle);
        Vector3 AtWall(float x,float y,float z) => W(0,0,StreetGate) + axis * new Vector3(x,y,z);
        foreach (int side in new[] { -1,1 })
        {
            float start = 7.13f+.33f*side, end = 23.58f;
            float length = end-start, x = (start+end)/2;
            float z = 2.16f*side;
            void Part(float y,float h,float d,Color dye,Finish surface,bool solid=false) =>
                _m.Box(AtWall(x,y,z),new(length,h,d),dye,angle,surface,1,solid);
            Part(1.16f,2.57f,.32f,new(side>0?"e4cfaa":"dc9063"),Finish.Stucco,true);
            Part(.2f,side>0 ? 1.29f : .52f,.372f,new("998678"),Finish.Stone);
            if (side < 0)
                EcoWall.Paint(_root,_m,new(new Basis(Vector3.Up,angle-Yaw),new(0,0,StreetGate)),start,length);
            Part(2.53f,.17f,.41f,_red,Finish.Paint);
            Part(2.66f,.09f,.49f,_white,Finish.Stone);
            for (int j=0;j<=4;j++)
            {
                float at = start+.24f+(length-.48f)*j/4;
                _m.Box(AtWall(at,1.31f,z),new(.4f,2.81f,.43f),_cream,angle,Finish.Stucco);
                _m.Box(AtWall(at,2.74f,z),new(.54f,.116f,.57f),_sill,angle,Finish.Stone);
                if (j%2==1)
                {
                    float row = side*4.01f;
                    _m.Box(AtWall(at,.083f,row),new(2.43f,.457f,1.24f),_sill,angle,Finish.Stone,1,true);
                    _m.Box(AtWall(at,.32f,row),new(2.21f,.046f,1.06f),new("5f4731"),angle,Finish.Soil);
                    _m.Plant(AtWall(at,.324f,row),6.6f+.94f*j,2.35f,axis.X);
                    for (int k=-1;k<=1;k+=2)
                    {
                        var root = AtWall(at+.671f*k,.525f,row);
                        _m.Ball(root,new(.84f,.54f,.842f),new("547732"),1,Finish.Leaves);
                        for (int n=0;n<14;n++)
                        {
                            float a = n*2.4f;
                            var tip = root+axis*new Vector3(.298f*Sin(a),.134f+.089f*Cos(4*a),.302f*Cos(a));
                            _m.Add(_sprig,tip,new(.24f,.3f,.194f),new(n%2==0?"789340":"497039"),
                                axis*new Basis(Vector3.Up,a)*new Basis(Vector3.Right,.75f),Finish.Leaves,2);
                        }
                    }
                }
                _m.Box(AtWall(at,3.074f,z),new(.041f,.57f,.041f),_iron,angle,Finish.Paint,2);
            }
            for (int k=0;k<3;k++)
                _m.Box(AtWall(x,2.95f+k*.183f,z),new(length-.48f,.018f,.018f),_iron,angle,Finish.Paint,2);
            // A weathered, fixed service gate set between two bays on the return side.
            if (side>0)
            {
                float centre = end-.24f-(length-.48f)/8;
                for (int s=-1;s<=1;s+=2)
                {
                    float u = centre+.74f*s;
                    _m.Box(AtWall(u,1.192f,1.934f),new(1.46f,2.32f,.105f),new("445c65"),angle);
                    for (int j=-5;j<=5;j++)
                        _m.Box(AtWall(u+j*.131f,1.19f,1.872f),new(.045f,2.24f,.04f),new("637d82"),angle,Finish.Paint,2);
                    for (int j=0;j<3;j++)
                        _m.Box(AtWall(u,.17f+1.007f*j,1.845f),new(1.466f,.069f,.052f),_iron,angle);
                    _m.Box(AtWall(centre+s*.077f,1.205f,1.802f),new(.043f,.36f,.079f),_sill,angle,Finish.Paint,2);
                }
                _m.Wall(AtWall(centre,1.2f,1.92f),new(2.98f,2.4f,.24f),angle);
            }
            // Dark slotted stone gutter just inside each curb.
            _m.Box(AtWall(x,.012f,1.777f*side),new(length,.036f,.25f),_dark,angle,Finish.Stone);
            for (int i=0;i<65;i++)
                _m.Box(AtWall(start+(i+.5f)*length/65,.04f,1.777f*side),
                    new(length/65-.026f,.024f,.241f),_sill,angle,Finish.Stone,2);
        }
        _m.Box(AtWall(9.4f,1.68f,-1.927f),new(3.37f,.58f,.15f),_red,angle);
        _m.Sign(AtWall(9.4f,1.68f,-1.845f),angle,"Shechen Monastery",.218f,_white,24);
    }

    private void CourtDetail()
    {
        foreach (int side in new[] {-1,1})
        {
            // Long slotted rain channels run along the planting beds.
            Box(side*14.9f,Court+.002f,20,.32f,.009f,29,new("494341"));
            for (int i = 0; i < 290; i++)
                Box(side*14.9f,Court+.009f,5.54f+.1f*i,.31f,.01f,.057f,new("897e6e"),Finish.Paint,3);
            Box(side*17.39f,Court+.15f,18.1f,3.56f,.31f,28.2f,_white,Finish.Stone,1,true);
            Box(side*17.39f,Court+.307f,18.1f,3.29f,.016f,27.9f,new("61442f"),Finish.Soil);
            for (int i = 0; i < 35; i++)
            {
                float z = 4.56f+i*.79f;
                float x = side*15.73f;
                Hedge(side*16.39f,Court+.52f,z,1.1f,i+side);
                for (int j=0;j<9;j++)
                {
                    Vector3 Rail(float a) => W(x,Court+.29f+.65f*Sin(a),z-.395f*Cos(a));
                    _m.Beam(Rail(PI*j/9),Rail(PI*(j+1)/9),.031f,_iron,2);
                }
                if (i%9==1) _m.Plant(W(side*17.9f,Court+.31f,z),side<0?10:6.8f);
            }
            _m.Beam(W(side*15.73f,Court+.55f,4.08f),W(side*15.73f,Court+.55f,31.93f),.028f,_iron);
            float pole = side*16.6f;
            _m.Drum(W(pole,Court+6.9f,2.1f),.155f,13.8f,_iron);
            _m.Wall(W(pole,Court+1.5f,2.1f),new(.57f,3,.57f),Yaw);
            _m.Drum(W(pole,Court+.55f,2.1f),.59f,1.1f,_white);
            _m.Ball(W(pole,Court+13.98f,2.1f),Vector3.One*.37f,StreetMesh.Gold);
            Banner(pole,side);
            for (int j=0;j<6;j++) Planter(side*(8.2f+j*.89f),Court+Deck,4.67f,side+j);
        }
    }

    private readonly SphereMesh _sprig = new() { RadialSegments = 5, Rings = 2 };

    private void Hedge(float x,float y,float z,float span,int seed)
    {
        var core = new Color(seed%3==1?"304828":"374f28");
        _m.Ball(W(x,y,z),new(1.08f,.78f,span),core,1,Finish.Leaves);
        // Small twig clusters break up the rim of the clipped hedge in
        // silhouette without carrying individual leaves into the far view.
        for (int i=0;i<32;i++)
        {
            float a = seed*5.1f+i*2.39996f, b = (i+.5f)/32;
            float radius = Sqrt(1-b*b) * (.92f+.102f*Sin(7*a));
            var tip = W(x+.535f*radius*Sin(a), y+.4f*b+.04f*Cos(4*a), z+span*.485f*radius*Cos(a));
            var tint = core.Lerp(new("789440"),.34f+.27f*Sin(3*a)+.23f*b);
            var turn = Axes * new Basis(Vector3.Up,a) * new Basis(Vector3.Right,.58f+b*.94f);
            _m.Add(_sprig,tip,new(.247f,.263f,.176f),tint,turn,Finish.Leaves,2);
            for (int j=-1;j<=1;j++)
                _m.Add(_sprig,tip+turn.Y*.117f+turn.X*(.061f*j),new(.066f,.144f,.033f),
                    tint,turn * new Basis(Vector3.Back,-.73f*j),Finish.Leaves,3);
        }
    }

    private void Banner(float pole,int side)
    {
        var cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/shechen_banner.gdshader") };
        cloth.SetShaderParameter("fabric_scan",GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        _root.AddChild(new MeshInstance3D
        {
            Name = side < 0 ? "WestBanner" : "EastBanner",
            Mesh = new QuadMesh { Size = new(.72f,9.6f), SubdivideWidth = 23, SubdivideDepth = 95 },
            Position = new(pole-side*.435f,Court+8.73f,2.1f),
            Rotation = Vector3.Up * (side > 0 ? PI : 0),
            MaterialOverride = cloth, ExtraCullMargin = .44f, VisibilityRangeEnd = 115
        });
        for (int j=0;j<13;j++)
            _m.Drum(W(pole,Court+3.95f+j*.796f,2.1f),.183f,.028f,new("b89558"));
    }

    private readonly CylinderMesh _pot = new() { TopRadius = .183f, BottomRadius = .121f, Height = .31f, RadialSegments = 28, Rings = 1 };
    private readonly SphereMesh _leaf = new() { RadialSegments = 8, Rings = 4 };

    private void Planter(float x,float y,float z,int seed)
    {
        var at = W(x,y,z);
        _m.Add(_pot,at+Vector3.Up*.155f,Vector3.One,new("924735"),Axes,Finish.Paint,1);
        _m.Drum(at+Vector3.Up*.285f,.396f,.056f,new("b86a48"));
        _m.Drum(at+Vector3.Up*.317f,.334f,.014f,_dark);
        _m.Wall(at+Vector3.Up*.29f,new(.36f,.58f,.36f),Yaw);
        for (int i=0;i<24;i++)
        {
            float a = seed+i*2.4f, h = .49f+.16f*Sin(i*5.8f);
            var offset = new Vector3(.087f*Sin(a),h,.087f*Cos(a));
            var tilt = new Basis(Vector3.Up,a)*new Basis(Vector3.Right,.9f-h*.5f);
            _m.Add(_leaf,at+offset,new(.104f,.37f,.038f),new Color(i%3==0?"698535":"365833"),tilt,Finish.Leaves,2);
            if (i%5==0) _m.Ball(at+offset+tilt.Y*.177f,Vector3.One*.073f,new Color(i%2==0?"eb9337":"be4335"),2);
        }
    }
}
