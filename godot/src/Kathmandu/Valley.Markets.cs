using System;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // Sign atlas slots. Neighbourhood mixes only apply to non-enterable displays.
    // The trade and artwork for each walk-in room still come from that room.
    private static readonly int[] AsanTrades = [20, 27, 21, 4, 20, 14, 0, 27, 13, 6, 8, 11];
    private static readonly int[] IndraTrades = [28, 9, 10, 3, 18, 11, 25, 28, 23, 9, 10, 31];
    private static readonly int[] NewRoadTrades = [16, 29, 15, 28, 7, 23, 31, 16, 22, 8, 17, 29];
    private static readonly int[] ThamelTrades = [24, 2, 5, 7, 3, 4, 22, 30, 11, 24, 1, 25, 10, 31];

    private void MarketCounter(Func<float,float,float,Vector3> at, float yaw, float w, int seed, int frameRange = 2)
    {
        // End the frontage at the plinth edge. The hem of the canvas cover
        // stays above the walking volume and the sacks stay behind the rail.
        var canvas = _cloth[seed % _cloth.Length];
        var timber = new Color("70412d");
        void Box(float x,float y,float z,float width,float height,float depth,Color paint) =>
            _m.Box(at(x,y,z),new(width,height,depth),paint,yaw,range:frameRange);
        float span = Math.Min(w-.52f,5.9f);
        int n = (int)(span/.49f);
        Box(0,.37f,.385f,span,.62f,.72f,timber);
        Box(0,.66f,.395f,span+.08f,.1f,.77f,new("b27c4b"));
        Box(0,.33f,.77f,span,.22f,.03f,canvas);
        for (int end = -1; end <= 1; end += 2)
            Box(end*span*.48f,1.22f,.53f,.07f,2.38f,.085f,timber);
        Box(0,2.39f,.53f,span,.09f,.12f,timber);
        Color[] stock = [new("e6c374"),new("b34426"),new("f0dac3"),new("778447"),new("cd8614")];
        for (int i = 0; i < n; ++i)
        {
            float x = span*((i+.5f)/n-.5f);
            float h = .32f + (i*7+seed)%4*.069f;
            var bag = i%2 == 0 ? new Color("ceaf82") : White;
            _m.Drum(at(x,.705f+h*.5f,.443f),.418f,h,bag,2);
            _m.Drum(at(x,.69f+h,.443f),.468f,.087f,bag.Darkened(.13f),2);
            _m.Ball(at(x,.713f+h,.443f),new(.4f,.244f,.4f),stock[(i+seed)%stock.Length],2);
            if ((i+seed)%3 == 0)
                Box(x,.63f+h,.676f,.18f,.095f,.028f,White);
        }
        // Strings of dried goods hang from a rod across the back of the stall.
        for (int i = -3; i <= 3; i++)
        {
            float x = i*span*.114f, drop = .42f + .076f*((seed+i+5)%4);
            var col = i%2 == 0 ? new Color("a52e13") : new Color("de8422");
            Box(x,2.39f-drop*.5f,.55f,.041f,drop,.055f,timber);
            for (int j = 0; j < 5; j++)
                _m.Ball(at(x+.022f*(j%2),2.29f-j*drop/5,.57f),new(.117f,.15f,.114f),col,3);
        }
    }

    private void TradingEave(Func<float,float,float,Vector3> at, float yaw, float width)
    {
        // Covered bays along the Indra approach. Red valance below a timber
        // fascia. This is shop architecture and carries no temple emblems.
        float w = width-.075f;
        _m.Pitch(at(0,3.546f,.65f), new(w,.092f,1.38f),
            new Basis(Vector3.Up,yaw)*new Basis(Vector3.Right,.28f),new("9e4930"),Finish.Tile);
        _m.Box(at(0,3.337f,1.29f),new(w,.152f,.136f),Wood,yaw,range:1);
        _m.Box(at(0,3.194f,1.307f),new(w,.171f,.046f),new("ad2725"),yaw,Finish.Fabric);
        _m.Box(at(0,3.115f,1.322f),new(w,.034f,.036f),Gold,yaw,range:2);
        for (int i = -1; i <= 1; ++i)
        {
            float x = i*w*.46f;
            _m.Beam(at(x,3.22f,.13f),at(x,3.345f,1.28f),.1f,Wood,2);
            _m.Box(at(x,3.33f,1.376f),new(.12f,.119f,.035f),Gold,yaw,range:2);
        }
    }

    private void BeadStand(Func<float,float,float,Vector3> at,float yaw,float w)
    {
        float centre = -w*.254f;
        _m.Box(at(centre,1.33f,.284f),new(w*.32f,1.73f,.11f),new("49322d"),yaw,range:2);
        Color[] gems = [new("a22420"),new("42996b"),Gold,new("da3725"),new("58abb7")];
        for (int j = 0; j < 7; ++j)
        {
            float x = centre + w*.043f*(j-3);
            float end = 1.07f+.22f*(j%3);
            var thread = gems[j%gems.Length];
            foreach (int side in new[] {-1,1})
                _m.Beam(at(x+side*.088f,2.13f,.375f),at(x,end,.4f),.038f,thread,2);
            _m.Ball(at(x,end,.395f),new(.11f,.144f,.082f),Gold,2);
        }
        _m.Box(at(centre,.505f,.412f),new(w*.35f,.48f,.51f),Wood,yaw,range:2);
        for (int i = 0; i < 10; ++i)
            _m.Drum(at(centre+(i-4.5f)*w*.031f,.84f,.507f),.14f,.22f,gems[i%5],2);
    }

    private void TrekDisplay(Func<float,float,float,Vector3> at,float yaw,float w,int slot)
    {
        if (slot != 24)
        {
            // Poster rail and travel desk on the closed side of this frontage.
            _m.Box(at(w*.25f,.53f,.388f),new(w*.391f,.62f,.42f),Wood,yaw,range:2);
            _m.Box(at(w*.25f,.86f,.388f),new(w*.41f,.054f,.51f),White,yaw,range:2);
            _m.Board(at(w*.25f,1.76f,.183f),yaw,new(w*.42f,.619f,.128f),Ink,slot);
            for (int j = 0; j < 3; j++)
                _m.Box(at(w*(.13f+j*.124f),.981f,.391f),new(w*.074f,.2f,.25f),_cloth[(j+slot)%_cloth.Length],yaw,range:3);
            return;
        }
        _m.Box(at(w*.251f,2.03f,.32f),new(w*.438f,.062f,.161f),Wood,yaw,range:2);
        for (int i = 0; i < 4; ++i)
        {
            float x = w*(.105f+i*.096f);
            var col = _cloth[(i*3+1)%_cloth.Length];
            _m.Box(at(x,1.44f,.327f),new(.067f,1.23f,.098f),Ink,yaw,range:3);
            _m.Ball(at(x,1.38f,.34f),new(.45f,.878f,.43f),col,2,Finish.Fabric);
            _m.Box(at(x,1.32f,.503f),new(.34f,.45f,.134f),col.Darkened(.22f),yaw,Finish.Fabric,2);
            _m.Box(at(x,1.626f,.497f),new(.375f,.067f,.089f),Ink,yaw,range:2);
            _m.Box(at(x,1.42f,.576f),new(.095f,.055f,.034f),White,yaw,range:3);
        }
    }

    private void GlassCase(Func<float,float,float,Vector3> at,float yaw,float w,int slot)
    {
        var green = new Color("254941");
        _m.Box(at(0,1.33f,.26f),new(w-.39f,2.26f,.081f),Glass,yaw,Finish.Glass);
        for (int i = -2; i <= 2; ++i)
            _m.Box(at((w-.42f)*i*.25f,1.34f,.364f),new(.076f,2.28f,.135f),green,yaw);
        _m.Box(at(0,.64f,.49f),new(w-.38f,.76f,.412f),green,yaw);
        _m.Box(at(0,1.03f,.5f),new(w-.33f,.058f,.411f),White,yaw,range:2);
        if (slot is 16 or 29)
        {
            for (int j = -3; j <= 3; ++j)
            {
                float x = (j+.5f)*w*.118f;
                _m.Box(at(x,1.136f,.535f),new(.29f,.184f,.17f),Ink,yaw,range:2);
                _m.Box(at(x,1.163f,.637f),new(.227f,.104f,.04f),j%2==0 ? White : new("6dabb6"),yaw,Finish.Glass,2);
                if (slot == 29) _m.Ball(at(x,1.15f,.658f),new(.123f,.123f,.086f),Ink,3);
            }
        }
        else
            _m.Board(at(0,1.82f,.399f),yaw,new(Math.Min(w*.42f,3.5f),.45f,.114f),White,slot);
    }
}
