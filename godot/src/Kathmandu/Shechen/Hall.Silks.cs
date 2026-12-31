using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Hall
{
    // Cloth is cut flat. Keep its metre coordinates even where it gathers
    // below the rail, instead of projecting the embroidery onto each pleat.
    private static ArrayMesh Woven(int across, int up, Vector2 cut, Func<float,float,Vector3> fold,
        Func<float,float,Color> colour, bool sheet = false, bool fringe = false)
    {
        int stride = across + 1, sides = sheet ? 2 : 1;
        var at = new Vector3[stride * (up + 1) * sides + (fringe ? 1 : 0)];
        var normals = new Vector3[at.Length];
        var coords = new Vector2[at.Length];
        var tones = new Color[at.Length];
        for (int side = 0; side < sides; side++)
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= across; i++)
                {
                    float u = (float)i / across, v = (float)j / up;
                    float l = u - .0001f, r = u + .0001f;
                    var du = fold(sheet ? Min(1,r) : r, v) - fold(sheet ? Max(0,l) : l, v);
                    var dv = fold(u, Min(1,v+.0001f)) - fold(u, Max(0,v-.0001f));
                    var normal = du.Cross(dv).Normalized();
                    int index = (j + side * (up + 1)) * stride + i;
                    normals[index] = side == 0 ? normal : -normal;
                    coords[index] = new(3 + cut.X*u,cut.Y*v);
                    tones[index] = colour(u,v);
                    at[index] = fold(u,v);
                }

        if (fringe)
        {
            // The tuft is dense right through to the core when seen from below.
            at[^1] = new(0,-.483f,0);
            normals[^1] = Vector3.Down;
            coords[^1] = new(3+cut.X*.5f,0);
            tones[^1] = colour(.5f,0);
        }
        // Reuse the same hems and folds when reducing the rows seen
        // from the courtyard. Never take a shortcut across a seam.
        int[] Faces(int du,int dv)
        {
            int n = 0;
            var faces = new int[(across / du) * (sides * (up / dv) * 6 + (fringe ? 3 : 0))];
            if (fringe)
                for (int i = 0; i < across; i += du)
                {
                    faces[n++] = i; faces[n++] = i+du; faces[n++] = at.Length-1;
                }
            for (int side = 0; side < sides; side++)
                for (int j = dv; j <= up; j += dv)
                    for (int i = du; i <= across; i += du)
                    {
                        int d = (j + side * (up + 1)) * stride + i;
                        int a = d - stride * dv - du, b = a + du, c = d - du;
                        if (side == 1) (b,c) = (c,b);
                        faces[n++] = a; faces[n++] = c; faces[n++] = b;
                        faces[n++] = b; faces[n++] = c; faces[n++] = d;
                    }
            return faces;
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = coords;
        arrays[(int)Mesh.ArrayType.Color] = tones;
        arrays[(int)Mesh.ArrayType.Index] = Faces(1,1);
        using var lods = new Godot.Collections.Dictionary();
        if (across % 2 == 0)
            lods[.018f] = Faces(2, up >= 16 && up % 2 == 0 ? 2 : 1);
        if (across % 4 == 0 && up % 4 == 0)
            lods[.061f] = Faces(4,4);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,null,lods);
        return mesh;
    }

    private static readonly Color SaffronSilk = new("ffb52e"), RubySilk = new("d81c36"),
        IndigoSilk = new("30235e"), GoldenSilk = new("ffda73"), PearlSilk = new("ffe6bc");

    private static ArrayMesh GatheredSilk()
    {
        Vector3 Fold(float u, float v)
        {
            float waist = Exp(-79 * (v-.298f) * (v-.298f));
            float reach = .389f + .028f * Cos(PI*v) - .216f * waist;
            float a = Tau * 6 * u + (1-waist) * (.63f*Sin(7*v+4*u)+.51f*Cos(13*v-5*u));
            float x = reach * (u-.5f) + .009f * Sin(8*v);
            float z = (.054f-.021f*waist) * (Cos(a) + .21f*Sin(2*a)) + .023f*Sin(11*v-2*u);
            // Pass in front of the return beads on the lintel and sill.
            float lintel = Exp(-224*(v-.846f)*(v-.846f));
            z = z*(1-.52f*lintel) + .028f*lintel + .029f*Exp(-410*v*v);
            return new(x,3.137f*v + .025f*Cos(a)*(1-v) + .018f*Sin(5*u),z);
        }
        Color Border(float u,float v)
        {
            float edge = Min(u,1-u);
            if (edge < .017f || v < .012f) return GoldenSilk;
            if (edge < .125f || v < .028f) return RubySilk;
            if (edge < .152f || v < .05f) return GoldenSilk;
            return SaffronSilk;
        }
        return Woven(72,48,new(1.362f,3.14f),Fold,Border,true);
    }

    private static ArrayMesh ScallopedSilk()
    {
        // Three gathered swags above each reveal. The lowest pink hem is
        // above the opening even at the middle of the scallop.
        Vector3 Fold(float u,float v)
        {
            float a = 3 * Tau * u;
            float sag = (1-Cos(a))*.5f, curl = (1-Cos(a*5))*.5f;
            float fold = Cos(a*12 + .77f*(1-v)*Sin(a*3));
            float low = .141f*(1-sag)+.037f*(1-curl);
            return new(3.094f*(u-.5f),low+(.54f-low)*v,
                .051f*fold + .096f*sag*(1-v) + .015f*Sin(a*5-1.9f*v));
        }
        Color Stripe(float u,float v)
        {
            float rise = v + .052f*Sin(Tau*15*u);
            if (v < .022f) return GoldenSilk;
            if (rise < .17f) return new("ff8986");
            if (rise < .235f) return RubySilk;
            if (rise < .271f) return GoldenSilk;
            if (v < .683f) return new("228874");
            if (v < .76f) return SaffronSilk;
            return RubySilk;
        }
        return Woven(216,28,new(4.16f,.54f),Fold,Stripe,true);
    }

    private readonly Mesh _gather = GatheredSilk(), _swags = ScallopedSilk();

    private void HangWindow(int side,float z)
    {
        float yaw = -side * PI/2;
        var frame = new Basis(Vector3.Up,yaw);
        Vector3 At(float x,float y,float depth) => new Vector3(side*12.825f,0,z) + frame * new Vector3(x,y,depth);
        // Gather the two lengths against the jambs. The centre is open
        // between the sill at 1.25 and the lintel at 3.90.
        foreach (int end in new[] {-1,1})
        {
            float x = end*1.329f;
            Block(At(x,2.854f,0),new(.328f,3.17f,.438f));
            Piece(At(x,4.397f,-.105f),new(.133f,.187f,.214f),_ox,Skin.Timber,yaw:yaw);
            Piece(At(x,1.316f,0),Vector3.One,Colors.White,Skin.Silk,_gather,yaw);
            Piece(At(x,2.25f,0),new(.246f,.126f,.181f),IndigoSilk,Skin.Brocade,_disc,yaw);
            foreach (int edge in new[] {-1,1})
                Piece(At(x,2.25f+edge*.059f,0),new(.252f,.014f,.188f),GoldenSilk,Skin.Silk,_disc,yaw);
            Piece(At(x,2.25f,.088f),new(.088f,.099f,.078f),RubySilk,Skin.Silk,_bud);
            for (int i = 0; i < 2; i++)
            {
                float u = x+end*(.027f-.054f*i), y = 2.158f-i*.062f;
                Piece(At(u,(y+2.245f)/2,.09f),new(.012f,2.246f-y,.012f),GoldenSilk,Skin.Silk);
                Piece(At(u,y,.09f),new(.034f,.053f,.034f),GoldenSilk,Skin.Leaf,_bud);
                Piece(At(u,y-.091f,.09f),new(.047f,.145f,.046f),RubySilk,Skin.Silk,_brush);
            }
        }
        Piece(At(0,4.45f,.069f),new(3.125f,.116f,.325f),IndigoSilk,Skin.Brocade,yaw:yaw);
        Piece(At(0,4.51f,.068f),new(3.157f,.021f,.339f),GoldenSilk,Skin.Leaf,yaw:yaw);
        Piece(At(0,3.936f,.157f),Vector3.One,Colors.White,Skin.Brocade,_swags,yaw);
        Block(At(0,4.224f,.106f),new(.441f,.606f,3.166f));
        for (int i = 0; i <= 3; i++)
        {
            float x = (i-1.5f)*1.028f;
            Piece(At(x,4.227f,.205f),new(.045f,.402f,.035f),RubySilk,Skin.Silk,yaw:yaw);
            for (int j = 0; j < 6; j++)
                Piece(At(x,4.367f-j*.053f,.222f),new(.038f,.046f,.037f),GoldenSilk,Skin.Silk,_bud);
            Piece(At(x,4.049f,.218f),new(.063f,.074f,.047f),GoldenSilk,Skin.Leaf,_bud);
            Piece(At(x,3.992f,.213f),new(.08f,.127f,.073f),RubySilk,Skin.Silk,_brush);
        }
    }

    private static ArrayMesh Flute()
    {
        Vector3 Fold(float u,float v)
        {
            float a = Tau*u + .09f*Sin(5*v);
            float flute = Cos(12*Tau*u+.46f*Sin(Tau*v));
            float r = (.432f+.047f*flute) * (1-.10f*v+.036f*Sin(11*v+3*a));
            return new(r*Sin(a), v-.5f+.029f*(1-v)*Cos(8*a), r*Cos(a));
        }
        Color Trim(float u,float v)
        {
            if (v < .022f) return GoldenSilk;
            if (v < .087f) return IndigoSilk;
            if (v < .11f) return GoldenSilk;
            return Colors.White;
        }
        return Woven(72,24,new(5/2.16f,.751f),Fold,Trim,sheet:true);
    }

    private static ArrayMesh Brush()
    {
        Vector3 Fold(float u,float v)
        {
            float a = u * Tau;
            float r = (.475f-.36f*v+.091f*Sin(PI*v)) * (.9f+.11f*Cos(a*8));
            return new(r*Sin(a),v-.5f+.047f*Cos(a*8)*(1-v),r*Cos(a));
        }
        return Woven(24,5,new(.14f,.14f),Fold,(_,v) => v>.79f ? GoldenSilk : Colors.White,fringe:true);
    }
}
