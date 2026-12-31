using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Hall
{
    private readonly Mesh _pillow = Cushion(), _welt = Welt();
    private readonly Mesh _flute = Flute(), _brush = Brush();

    // A rounded square with a soft, slightly uneven seam. Equal steps
    // around the centre keep the straight sections densely sampled too.
    private static Vector3 Pad(float u,float y,float radius)
    {
        float x = Sin(Tau*u), z = Cos(Tau*u);
        float w = Pow(Pow(Abs(x),9) + Pow(Abs(z),9),-1/9f);
        x *= w;
        z *= w;
        float pinch = .018f*Cos(9*x+5*z)+.009f*Cos(13*x-11*z);
        float edge = .0036f*Cos(Tau*23*u)*Min(1,radius*2);
        float weight = Min(1,10*(y+.5f));
        return new(x*(radius+edge), y + weight*pinch*radius, z*(radius+edge));
    }

    private static ArrayMesh Cushion()
    {
        using var cloth = new SurfaceTool();
        cloth.Begin(Mesh.PrimitiveType.Triangles);
        (float Y, float Radius)[] seam =
        [
            (-.5f, .44f), (-.417f, .481f), (-.31f, .492f),
            (-.23f, .495f), (-.165f, .49f), (-.119f, .497f), (-.07f, .5f),
            (-.024f, .492f), (.08f, .497f), (.32f, .482f), (.43f, .452f),
            (.476f,.41f), (.5f, .33f), (.46f, .17f), (.36f, .05f)
        ];
        const int count = 64;
        for (int j = 0; j < seam.Length; j++)
            for (int i = 0; i < count; i++)
            {
                int a = j*count+i, b = j*count+(i+1)%count;
                cloth.AddVertex(Pad((float)i/count,seam[j].Y,seam[j].Radius));
                if (j == 0) continue;
                cloth.AddIndex(a-count); cloth.AddIndex(a); cloth.AddIndex(b-count);
                cloth.AddIndex(b-count); cloth.AddIndex(a); cloth.AddIndex(b);
            }
        int top = count * (seam.Length - 1), centre = top + count;
        cloth.AddVertex(new(0,-.5f,0));
        cloth.AddVertex(new(0,.36f,0));
        for (int i = 0; i < count; i++)
        {
            int next = (i+1)%count;
            cloth.AddIndex(i); cloth.AddIndex(next); cloth.AddIndex(centre);
            cloth.AddIndex(top+next); cloth.AddIndex(top+i); cloth.AddIndex(centre+1);
        }
        cloth.GenerateNormals();
        return cloth.Commit();
    }

    private static ArrayMesh Welt()
    {
        Vector3 Cord(float u,float v) =>
            Pad(u,-.074f + .032f*Sin(Tau*v),.499f+.008f*Cos(Tau*v));
        Color Thread(float u,float v) => (int)(u*128) % 4 == 1 ? PearlSilk : new("be6735");
        return Woven(128,6,new(2.86f,.037f),Cord,Thread);
    }

    private void Pendant(float x, float z, int offset)
    {
        Color[] colours = [IndigoSilk, SaffronSilk, new("27a287"), RubySilk, PearlSilk, RubySilk, _lapis];
        // The high shoulder orbit can reach the tassels. Keep the open
        // aisle beneath them and cover the actual flare at each hem.
        Block(new(x, 3.147f, z), new(.453f, .584f, .453f));
        Block(new(x, 4.606f, z), new(.659f, 2.36f, .659f));
        Block(new(x, 7.278f, z), new(.864f, 3.028f, .864f));
        Piece(new(x, 8.96f, z), new(.041f, .36f, .041f), _gold, Skin.Leaf, _disc);
        Piece(new(x, 8.74f, z), new(.85f, .12f, .85f), _gold, Skin.Leaf, _disc);
        Piece(new(x, 8.52f, z), new(.79f, .34f, .79f), _red, Skin.Brocade, _disc);
        for (int k = 0; k < 7; k++)
        {
            float y = 8.32f - .694f * k;
            float width = .83f - k * .049f;
            float turn = .24f*k + .41f*offset;
            Piece(new(x, y - .354f, z), new(width, .743f, width), colours[(k + offset) % 7],
                k % 2 == 0 ? Skin.Brocade : Skin.Silk, _flute,turn);
            float ring = width*1.034f;
            Piece(new(x, y, z), new(ring, .063f, ring), IndigoSilk, Skin.Brocade, _disc);
            foreach (int end in new[] {-1,1})
                Piece(new(x, y+end*.033f, z), new(ring+.004f, .012f, ring+.004f), GoldenSilk, Skin.Silk, _disc);
        }
        for (int i = 0; i < 18; i++)
        {
            float a = Tau * i / 18;
            float h = .35f + .235f * Abs(Sin(a * 3));
            var knot = new Vector3(x+.166f*Cos(a),3.47f,z+.166f*Sin(a));
            float drop = h-.176f;
            Piece(knot-Vector3.Up*(drop*.5f),new(.023f,drop,.023f),SaffronSilk,Skin.Silk,_disc);
            foreach (float gap in new[] {.046f,drop-.05f,drop})
                Piece(knot-Vector3.Up*gap,new(.048f,.054f,.048f),gap == drop ? _gold : RubySilk,Skin.Leaf,_bud);
            Piece(knot-Vector3.Up*(drop+.083f),new(.076f,.189f,.073f),colours[(i+offset)%7],Skin.Silk,_brush,a);
        }
        Piece(new(x, 3.472f, z), new(.52f, .086f, .52f), SaffronSilk, Skin.Brocade, _disc);
    }

    private void Seats()
    {
        var shuffle = new Random(899);
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float z in new[] { -3, -8, -13, -18 }) HangWindow(s,z);
            foreach (float row in new[] { 2.72f, 4.54f, 8.32f, 11.54f })
            {
                float x = row * s;
                float way = (row is 2.72f or 8.32f ? -1 : 1) * s;
                Piece(new(x, .043f, -9.56f), new(.94f, .086f, 6.96f), _ox, Skin.Wool);
                Block(new(x, .133f, -9.56f), new(.94f, .266f, 6.96f));
                foreach (int edge in new[] {-1,1})
                {
                    Piece(new(x+edge*.441f,.087f,-9.56f),new(.043f,.008f,6.946f),IndigoSilk,Skin.Brocade);
                    Piece(new(x+edge*.46f,.091f,-9.56f),new(.006f,.007f,6.946f),SaffronSilk,Skin.Silk);
                    Piece(new(x,.088f,-9.56f+edge*3.437f),new(.874f,.008f,.052f),IndigoSilk,Skin.Brocade);
                }
                for (int i = 0; i < 8; i++)
                {
                    float z = -6.53f - .864f * i;
                    float y = .17f + shuffle.NextSingle() * .046f;
                    var colour = new Color("8b1b2c").Lerp(new("bb2435"), shuffle.NextSingle() * .68f);
                    var at = new Vector3(x + .046f * (shuffle.NextSingle() - .5f), .086f + y * .5f, z);
                    var size = new Vector3(.78f,y,.795f);
                    float yaw = .083f * (shuffle.NextSingle() - .5f);
                    Piece(at,size,colour,Skin.Wool,_pillow,yaw);
                    Piece(at,size,new("e99568"),Skin.Silk,_welt,yaw);
                }
                if (row > 6) continue;
                for (int i = 0; i < 4; i++)
                    ReadingDesk(x + .69f * way,-6.98f - 1.722f * i);
            }
        }
    }

    // Keep the desks empty. Thin inlaid rails, recessed red panels and
    // scroll feet sit inside the same 43 cm footprint as the timber top.
    private void ReadingDesk(float x,float z)
    {
        Block(new(x,.22f,z),new(.43f,.44f,1.66f));
        Piece(new(x,.415f,z),new(.43f,.049f,1.66f),_oak,Skin.Timber);
        Piece(new(x,.389f,z),new(.418f,.017f,1.648f),_ox);
        Piece(new(x,.379f,z),new(.409f,.009f,1.644f),_gold,Skin.Leaf);
        Piece(new(x,.367f,z),new(.387f,.019f,1.619f),_red);
        Piece(new(x,.287f,z),new(.299f,.145f,1.552f),_ox);
        foreach (int end in new[] {-1,1})
        {
            float at = z + end*.739f;
            Piece(new(x,.18f,at),new(.35f,.36f,.076f),_oak,Skin.Timber);
            Piece(new(x,.326f,at),new(.373f,.061f,.151f),_ox);
            Piece(new(x,.035f,at),new(.399f,.07f,.123f),_ox);
            Piece(new(x,.073f,at),new(.387f,.013f,.113f),_gold,Skin.Leaf);
            Piece(new(x,.085f,at),new(.37f,.022f,.096f),_red);
            Piece(new(x,.191f,at+end*.038f),new(.278f,.163f,.012f),_ox);
            Piece(new(x,.191f,at+end*.046f),new(.222f,.139f,.009f),_red);
        }
        foreach (int face in new[] {-1,1})
        {
            Vector3 Detail(float y,float along,float depth) => new(x+face*depth,y,z+along);
            Piece(Detail(.292f,0,.152f),new(.019f,.11f,1.41f),_red);
            Piece(Detail(.228f,0,.164f),new(.017f,.024f,1.41f),_pine);
            foreach (float y in new[] {.244f,.341f})
                Piece(Detail(y,0,.164f),new(.011f,.008f,1.41f),_gold,Skin.Leaf);
            for (int i = -2; i <= 2; i++)
            {
                float u = .269f*i;
                Piece(Detail(.292f,u,.161f),new(.013f,.074f,.225f),_ox);
                Piece(Detail(.292f,u,.17f),new(.046f,.046f,.018f),_gold,Skin.Leaf,yaw:PI/2,roll:PI/4);
                foreach (int side in new[] {-1,1})
                {
                    Piece(Detail(.292f,u+side*.056f,.173f),new(.061f,.019f,.018f),_yellow,Skin.Leaf,_bud,PI/2,side*.35f);
                    Piece(Detail(.292f,u+side*.099f,.172f),new(.014f,.014f,.014f),_gold,Skin.Leaf,_bud);
                }
            }
        }
    }
}
