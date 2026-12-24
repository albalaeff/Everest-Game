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
}
