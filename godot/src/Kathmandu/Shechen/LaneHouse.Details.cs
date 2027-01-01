using Godot;
using static Everest.Core.Kathmandu.Neighbour;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class LaneHouse
{
    private void Door(float x, float y, float w)
    {
        Box(x,y+1.16f,.055f,w+.22f,2.39f,.19f,Ink);
        Box(x,y+2.19f,.156f,w,.246f,.065f,StreetMesh.Glass,Finish.Glass);
        for (int i=-2;i<=2;i++) Box(x+i*w*.18f,y+2.19f,.198f,.035f,.26f,.029f,Wood,range:2);
        foreach (int s in new[] {-1,1})
        {
            float u = x+s*w*.25f;
            Box(u,y+1.01f,.153f,w*.5f-.03f,1.99f,.091f,Wood);
            for (int j=0;j<3;j++)
            {
                Box(u,y+.36f+j*.64f,.204f,w*.5f-.15f,.54f,.032f,Ink,range:2);
                Box(u,y+.36f+j*.64f,.225f,w*.5f-.22f,.477f,.04f,
                    j==2 ? StreetMesh.Glass : new("8d5333"),j==2 ? Finish.Glass : Finish.Paint,2);
            }
            Box(x+s*.067f,y+1.04f,.248f,.039f,.31f,.12f,Ochre,range:2);
        }
    }

    private void Entry()
    {
        Door(0,.235f,1.5f);
        Step(0,2.21f);
        for (int s=-1;s<=1;s+=2)
        {
            int bays = _w>11 ? 2 : 1;
            float space = (_w/2-1.22f)/bays;
            for (int i=0;i<bays;i++)
                Window(s*(1.16f+(i+.5f)*space),1.63f,0,0,Mathf.Min(2.39f,space-.62f),3,true);
        }
        if (_kind is Annex or GuestHouse)
        {
            Box(0,2.84f,.69f,3.05f,.19f,1.42f,Rust,solid:true);
            _roofs.Add(At(0,2.94f,.7f),_axes,3.05f,1.42f);
            for (int i=-6;i<=6;i++)
                Box(i*.23f,2.71f,.67f,.1f,.114f,1.36f,Wood,range:2);
        }
        else
        {
            Box(-1.12f,1.47f,.124f,.27f,.41f,.179f,Grey,range:2);
            Box(-1.12f,1.56f,.226f,.184f,.124f,.04f,Ink,range:2);
            Box(-1.12f,2.32f,.104f,.035f,1.32f,.035f,Iron,range:2);
        }
    }

    private void Step(float x, float width)
    {
        Box(x,-.08f,.34f,width,.38f,.79f,Grey,Finish.Stone,1,true);
        Box(x,.156f,.21f,width-.04f,.16f,.53f,new("aa8972"),Finish.Tile,1,true);
    }

    private void Shop()
    {
        var (word, colour, enamel) = _kind switch
        {
            Clinic => ("CLINIC", new Color("237aaf"), Cream),
            Grocer => ("KIRANA", Jade, new Color("706056")),
            Workshop => ("THANGKA", Rust, new Color("763c32")),
            _ => ("LAPHING", new Color("883435"), Grey)
        };
        float open = _w - 2.72f;
        float left = -_w/2+.34f;
        float middle = left+open/2;
        float width = open/2-.096f;
        Box(middle,1.43f,.056f,open+.13f,2.56f,.24f,Ink);
        Step(middle,open+.4f);
        Door(_w/2-1.26f,.235f,1.12f);
        Step(_w/2-1.26f,1.65f);
        for (int i=0;i<2;i++)
        {
            float u = left+(i+.5f)*open/2;
            float lift = _kind==Grocer && i==0 ? 1.54f : 0;
            Box(u,1.36f+lift/2,.2f,width,2.22f-lift,.091f,enamel,Finish.Shutter);
            Box(u,.273f+lift,.253f,width,.088f,.063f,Iron,range:2);
            foreach (int s in new[] {-1,1})
            {
                Box(u+s*(width/2-.013f),1.38f,.266f,.058f,2.31f,.091f,Grey,range:2);
                Box(u+s*width*.33f,.325f+lift,.31f,.071f,.16f,.053f,Silver,range:2);
                Box(u+s*width*.33f,.287f+lift,.35f,.11f,.088f,.04f,Ink,range:3);
            }
            if (lift>0) Produce(u,width);
        }
        // Metal shutter housing, projecting on angle brackets, under a sloped cover.
        Box(middle,2.48f,.249f,open+.16f,.233f,.272f,Iron);
        Box(middle,2.798f,.234f,open+.1f,.524f,.205f,colour);
        Box(middle,2.569f,.342f,open+.075f,.035f,.044f,Ochre,range:2);
        _m.Sign(At(middle,2.809f,.348f),_yaw,word,.263f,Lime,32);
        for (int s=-1;s<=1;s+=2)
        {
            float x = middle+s*(open/2-.46f);
            Box(x,2.818f,.355f,.195f,.189f,.029f,Ochre,range:2);
            Span(new(x-.32f,2.818f,.355f),new(x+.32f,2.818f,.355f),.032f,Lime);
            if (_kind is Workshop or Grocer)
                Span(new(x,2.09f,.22f),new(x,2.424f,.816f),.041f,Iron);
        }
        if (_kind is Workshop or Grocer)
        {
            var tilt = _axes * new Basis(Vector3.Right,.175f);
            _m.Pitch(At(middle,2.468f,.61f),new(open+.31f,.065f,.975f),tilt,colour,Finish.Paint);
            for (int j=0;j<18;j++)
            {
                float x = left+.05f+j*(open-.1f)/17;
                Span(new(x,2.586f,.154f),new(x,2.423f,1.082f),.034f,j%3==0 ? Cream : colour);
            }
            Box(middle,2.321f,1.083f,open+.312f,.162f,.064f,colour);
            _roofs.Add(At(middle,2.393f,.61f),_axes,open+.31f,.97f,.17f);
            _m.Wall(At(middle,2.40f,.61f),new(open+.31f,.28f,.992f),_yaw);
        }
        if (_kind==Laphing)
        {
            // Top and bottom runners, end stiles and the folding diamond grille.
            foreach (int side in new[] {-1,1})
            {
                Box(middle,1.375f+side*1.078f,.382f,open,.068f,.058f,Iron,range:2);
                Box(middle+side*2.565f,1.375f,.382f,.063f,2.165f,.058f,Iron,range:2);
            }
            for (int j=0;j<5;j++)
                for (int i=-9;i<=9;i++)
                    for (int s=-1;s<=1;s+=2)
                    {
                        float x = middle+i*.27f, y = .3f+.43f*j;
                        Span(new(x-s*.135f,y,.384f),new(x+s*.135f,y+.43f,.384f),.028f,Silver);
                    }
        }
    }

    private void LodgeFront()
    {
        // Paired red ribs climb the yellow returns either side of the narrow stair bay.
        for (int s=-1;s<=1;s+=2)
        {
            for (int i=-1;i<=1;i++)
                Box(s*(_w/2+.083f),_height/2,-_d/2+i*.283f,.212f,_height,.125f,Rust);
            Box(s*(_w/2-.26f),_height/2,.107f,.257f,_height,.23f,Lime);
            Box(s*1.49f,1.45f,1.01f,.207f,3.02f,.21f,Wood,solid:true);
            Box(s*1.49f,.134f,1.01f,.328f,.46f,.33f,Grey,Finish.Stone,solid:true);
            Span(new(s*1.49f,2.27f,1.01f),new(s*1.49f,2.894f,.31f),.09f,Wood);
        }
        Box(0,2.94f,.649f,3.76f,.202f,1.386f,Lime,solid:true);
        Box(0,3.024f,.649f,3.841f,.09f,1.491f,Rust);
        _roofs.Add(At(0,3.072f,.649f),_axes,3.84f,1.49f);
        for (int i=-3;i<=3;i++) Box(i*.48f,2.796f,.698f,.113f,.127f,1.374f,Wood,range:2);
        for (int i=-1;i<=1;i++)
            Box(i*(_w/2-.32f),_height+1.47f,-.39f,.1f,2.45f,.102f,Iron,range:0);
        Box(0,_height+2.7f,-.39f,_w+.32f,.15f,.152f,Rust,range:0);
        Box(0,_height+2.81f,-_d*.358f,_w+.57f,.118f,_d*.81f,Grey,range:0);
        for (int i=-1;i<=1;i+=2)
            Box(i*(_w/2-.32f),_height+1.5f,-_d*.723f,.1f,2.52f,.102f,Iron,range:0);
    }

    private void YardGate()
    {
        const float z = 1.29f;
        // A fixed double leaf with masonry lamp piers on a stepped stone sill.
        Box(0,.811f,z+.124f,3.25f,1.754f,.158f,Wood);
        _m.Wall(At(0,1.047f,z+.137f),new(3.82f,2.235f,.344f),_yaw);
        for (int s=-1;s<=1;s+=2)
        {
            float x = s*1.78f;
            float w = _w/2-1.91f, pier = s*(_w/2-w/2);
            Box(pier,.77f,z,w,1.82f,.23f,new("e4cdac"),Finish.Stucco,1,true);
            Box(pier,.19f,z,w+.035f,.64f,.301f,Grey,Finish.Stone);
            Box(pier,1.716f,z,w+.051f,.1f,.315f,Rust);
            Box(s*(_w/2-.117f),.77f,.61f,.23f,1.82f,1.23f,Cream,Finish.Stucco,1,true);
            Box(s*(_w/2-.117f),1.716f,.61f,.296f,.1f,1.21f,Rust);
            Box(x,1.018f,z+.072f,.43f,2.31f,.5f,Cream,Finish.Brick);
            Box(x,2.16f,z+.072f,.56f,.14f,.593f,Lime);
            Box(x,2.408f,z+.072f,.241f,.368f,.243f,new("dec284"));
            Box(x,2.625f,z+.072f,.361f,.094f,.366f,Iron);
            for (int i=-1;i<=1;i+=2)
                Box(x+i*.112f,2.405f,z+.192f,.036f,.37f,.032f,Iron,range:2);
            Box(s*.79f,.879f,z+.217f,1.476f,1.648f,.046f,Rust);
            for (int j=0;j<10;j++)
            {
                float rail = s*(.084f+j*.155f);
                Box(rail,1.152f,z+.249f,.036f,1.989f,.046f,Iron,range:2);
                _m.Ball(At(rail,2.146f,z+.249f),new(.069f,.128f,.068f),Ochre,2);
            }
            for (int j=0;j<3;j++)
                Box(s*.773f,.193f+j*.896f,z+.271f,1.523f,.055f,.049f,Iron,range:2);
            Box(s*.14f,1.004f,z+.324f,.042f,.34f,.073f,Ochre,range:2);
        }
    }

    private void Produce(float x, float w)
    {
        Box(x,.53f,.403f,w-.04f,.55f,.505f,Wood,solid:true);
        Box(x,.838f,.44f,w+.055f,.075f,.56f,Cream);
        float bay = (w-.1f)/3;
        for (int i=0;i<3;i++)
        {
            float u = x+(i-1)*bay;
            Color fruit = new(i==0 ? "c24729" : i==1 ? "dca541" : "8c9b41");
            Box(u,.927f,.431f,bay-.045f,.122f,.45f,Ink,range:2);
            for (int s=-1;s<=1;s+=2)
            {
                Box(u+s*(bay/2-.042f),1,.44f,.038f,.26f,.465f,Ochre,range:2);
                for (int k=0;k<3;k++)
                    Box(u,.914f+.075f*k,.44f+s*.22f,bay-.035f,.051f,.025f,Wood,range:2);
            }
            for (int k=0;k<4;k++)
                for (int j=0;j<3;j++)
                    _m.Ball(At(u+(k-1.5f)*.126f,1.04f+.024f*((k+i+j)%3),.44f+.137f*(j-1)),
                        new(.13f,.138f,.13f),fruit,3);
        }
    }

    private void Roof()
    {
        float y = _height;
        float over = _kind is Loggia or Laphing or Terrace or Balcony or Workshop ? 1.34f : .46f;
        Box(0,y+.1375f,(-_d+over-.26f)/2,_w+.44f,.315f,_d+over+.26f,Lime,range:0);
        _roofs.Add(At(0,y+.295f,(-_d+over-.26f)/2),_axes,_w+.44f,_d+over+.26f);
        if (_kind == GuestHouse)
        {
            // Shallow pitched sheet roof, with two square brick chimney stacks.
            float half = (_d+1.48f)/2;
            using var sides = new SurfaceTool();
            sides.Begin(Mesh.PrimitiveType.Triangles);
            for (int side=-1;side<=1;side+=2)
            {
                float ridgeEnd = side*(_w/2+.019f);
                sides.SetNormal(Vector3.Right * side);
                sides.AddVertex(new(ridgeEnd,.24f,-_d/2-side*half));
                sides.AddVertex(new(ridgeEnd,.24f,-_d/2+side*half));
                sides.AddVertex(new(ridgeEnd,.27f+half*.217f,-_d/2));
                var turn = _axes*new Basis(Vector3.Right, side*.214f);
                _m.Pitch(At(0,y+.29f+half*.108f,-_d/2+side*half/2),
                    new(_w+1.26f,.15f,half*1.037f),turn,Rust,Finish.Paint);
                for (int j=-9;j<=9;j++)
                    Span(new(j*.54f,y+.389f,-_d/2+side*half),new(j*.54f,y+.39f+half*.217f,-_d/2),.054f,Rust);
                float x = side*_w*.31f;
                Box(x,y+.99f,-_d/2-.95f,.73f,1.98f,.79f,Wood,Finish.Brick,0);
                Box(x,y+1.944f,-_d/2-.95f,.94f,.15f,.96f,Ink,range:0);
            }
            _m.Add(sides.Commit(),At(0,y,0),Vector3.One,Lime,_axes,Finish.Stucco,0);
            Box(0,y+.39f+half*.217f,-_d/2,_w+1.39f,.17f,.21f,Wood,range:0);
            return;
        }
        for (int side=-1;side<=1;side+=2)
        {
            Box(0,y+.64f,side>0 ? -.09f : .09f-_d,_w,.78f,.18f,_trim,Finish.Stucco,0);
            Box(side*(_w/2-.1f),y+.63f,-_d/2,.21f,.76f,_d-.29f,_trim,Finish.Stucco,0);
            Box(0,y+1.05f,side>0 ? -.09f : .09f-_d,_w+.06f,.087f,.26f,Lime,range:0);
        }
        if (_kind == Annex)
        {
            // Solar collectors on frames above the long flat roof.
            for (int j=-2;j<=2;j++)
            {
                float x = j*2.41f;
                foreach (int s in new[] {-1,1})
                {
                    Box(x+s*.965f,y+.88f,-3.56f,.069f,1.2f,.068f,Iron);
                    Box(x+s*.965f,y+.64f,-1.86f,.069f,.76f,.068f,Iron);
                }
                var tilt = _axes * new Basis(Vector3.Right,.273f);
                _m.Pitch(At(x,y+1.22f,-2.71f),new(2.31f,.081f,2.014f),tilt,Silver,Finish.Paint);
                for (int k=-1;k<=1;k++)
                    _m.Pitch(At(x+k*.748f,y+1.281f,-2.694f),new(.714f,.054f,1.91f),tilt,new("30425c"),Finish.Glass);
            }
            return;
        }
        float room = _kind is Loggia or Laphing ? 2.61f : 1.96f;
        Box(-_w*.205f,y+room/2+.21f,-_d*.64f,3.08f,room,2.65f,_trim,Finish.Stucco,0);
        Box(-_w*.205f,y+room+.22f,-_d*.64f,3.46f,.178f,3.03f,Lime,range:0);
        Box(-_w*.205f,y+room-.43f,-_d*.64f+1.36f,1.69f,.71f,.14f,Ink);
        for (int k=-1;k<=1;k++)
            Box(-_w*.205f+k*.55f,y+room-.43f,-_d*.64f+1.46f,.49f,.60f,.078f,StreetMesh.Glass,Finish.Window);
        if (_kind is Workshop or Grocer) return;
        float tank = _w*.26f;
        Box(tank,y+.58f,-_d*.34f,1.73f,.61f,1.76f,Grey,Finish.Stone);
        _m.Drum(At(tank,y+1.65f,-_d*.34f),1.43f,1.57f,Ink);
        for (int i=0;i<4;i++) _m.Drum(At(tank,y+1.02f+i*.42f,-_d*.34f),1.5f,.091f,Iron);
        _m.Drum(At(tank,y+2.49f,-_d*.34f),.68f,.13f,Iron);
    }
}
