using Everest.Core.Kathmandu;
using Godot;
using static Everest.Core.Kathmandu.Neighbour;

namespace Everest.Kathmandu.Shechen;

/// <summary>Closed buildings in the lanes off the north kora. Use the street
/// batches for all elevations. The near range adds bars, catches and fittings.</summary>
internal sealed partial class LaneHouse
{
    private static readonly Color Lime = new("efe6d2"), Cream = new("dab990"), Rust = new("983e33"),
        Iron = new("424043"), Silver = new("b9b9ab"), Wood = new("67372a"), Ink = new("32292a"),
        Grey = new("9b9386"), Blue = new("4f8aa2"), Ochre = new("d3954a"), Jade = new("44756d");
    private readonly StreetMesh _m;
    private readonly RainCover _roofs;
    private readonly Neighbour _kind;
    private readonly float _w, _d, _yaw, _height;
    private readonly Basis _axes;
    private readonly Vector3 _front;
    private readonly Color _trim;
    private const float Course = 3.1f;

    internal LaneHouse(StreetMesh mesh, RainCover roofs, Vector3 centre, Lot lot, Neighbour kind)
    {
        (_m, _roofs, _kind, _yaw) = (mesh, roofs, kind, lot.Yaw);
        (_w, _d) = (lot.HalfWidth * 2, lot.HalfDepth * 2);
        _axes = new Basis(Vector3.Up, _yaw);
        _front = centre + _axes.Z * lot.HalfDepth;
        var (floors, wall, finish, trim) = kind switch
        {
            Annex => (2, new Color("dfba75"), Finish.Stucco, Rust),
            GuestHouse => (3, Lime, Finish.Stucco, Rust),
            Loggia => (4, new Color("b5785c"), Finish.Brick, Lime),
            Balcony => (3, new Color("90b8c7"), Finish.Stucco, Lime),
            Terrace => (3, new Color("e7d391"), Finish.Stucco, Blue),
            Clinic => (3, new Color("d48658"), Finish.Brick, Cream),
            Workshop => (3, new Color("c18569"), Finish.Brick, Wood),
            Laphing => (4, new Color("a36050"), Finish.Brick, Lime),
            Lodge => (5, new Color("e8bb5e"), Finish.Stucco, Rust),
            Yard => (2, new Color("b68062"), Finish.Brick, Cream),
            _ => (2, new Color("e4cfac"), Finish.Stucco, Jade)
        };
        _height = floors * Course;
        _trim = trim;
        var mid = centre + Vector3.Up * ((_height - .35f) / 2);
        var size = new Vector3(_w, _height + .35f, _d);
        _m.Box(mid, size, wall, _yaw, finish, 0);
        // Include the low window guards, projecting sills and drain collars
        // in the body's clearance without a separate collider for every bar.
        _m.Wall(mid,size+new Vector3(.48f,0,.48f),_yaw);
        _m.Occlude(mid, size, _yaw);
        Box(0, 0, -_d/2, _w+.12f, .67f, _d+.12f, Grey, Finish.Stone);
        bool shops = kind is Clinic or Workshop or Grocer or Laphing;
        if (shops) Shop();
        else Entry();
        for (int f = 0; f < floors; f++)
        {
            float floor = f * Course;
            // Bands wrap round the returns, with brick spandrels on the older guesthouse.
            float band = kind == GuestHouse ? .72f : .21f;
            Box(0, floor+Course-.04f, -_d/2, _w+.18f, band, _d+.18f, trim,
                kind == GuestHouse ? Finish.Brick : Finish.Paint);
            Box(0, floor+Course-band/2-.073f, -_d/2, _w+.23f, .085f, _d+.23f,
                kind is Annex or GuestHouse ? Lime : Grey, range: 2);
            if (f > 0) Upper(f);
            Returns(f);
        }
        Roof();
        Drain(_w/2-.19f);
        if (kind == Lodge) LodgeFront();
        if (kind == Yard) YardGate();
    }

    private Vector3 At(float x, float y, float z) => _front + _axes * new Vector3(x,y,z);

    private void Box(float x, float y, float z, float w, float h, float d, Color c,
        Finish finish = Finish.Paint, int range = 1, bool solid = false) =>
        _m.Box(At(x,y,z), new(w,h,d), c, _yaw, finish, range, solid);

    private void Span(Vector3 a, Vector3 b, float width, Color c, int range = 2) =>
        _m.Beam(_front + _axes * a, _front + _axes * b, width, c, range);

    private void Returns(int f)
    {
        float y = f * Course + 1.6f;
        for (int s = -1; s <= 1; s += 2)
        {
            for (int j = -1; j <= 1; j += 2)
            {
                float z = -_d * (.5f + .234f * j);
                Window(s*_w/2, y, z, s*Mathf.Pi/2, 1.5f, 2, f == 0);
            }
            Window(s*_w*.243f, y, -_d, Mathf.Pi, 1.84f, 3, f == 0);
        }
    }

    private void Window(float x, float y, float z, float yaw, float width, int lights, bool barred = false)
    {
        var origin = At(x,y,z);
        var basis = new Basis(Vector3.Up, _yaw + yaw);
        void Part(float a, float b, float c, float w, float h, float d, Color tint,
            Finish material = Finish.Paint, int range = 1) =>
            _m.Box(origin + basis * new Vector3(a,b,c), new(w,h,d), tint, _yaw+yaw, material, range);
        bool white = _kind is Balcony or Loggia or Lodge;
        Color frame = white ? Lime : Wood;
        Part(0,0,.012f,width+.22f,1.86f,.105f,_kind == GuestHouse ? Ink : _trim);
        Part(0,0,.072f,width+.06f,1.73f,.09f,frame);
        float span = width / lights;
        for (int k = 0; k < lights; k++)
        {
            float a = -.5f*width + (k+.5f)*span;
            var pane = ((int)(x*4 + y*7) + k) % 4 == 0 ? new Color("87877c") : StreetMesh.Glass;
            Part(a,-.18f,.117f,span-.067f,1.214f,.043f,pane,Finish.Window);
            Part(a,.657f,.117f,span-.067f,.272f,.043f,StreetMesh.Glass,Finish.Glass,2);
            if (!barred && ((int)(x*3+y+z*2) & 3)==1 && (k==0 || k==lights-1))
            {
                // Drawn back at the outer jamb. Leave the transom clear.
                float edge = k == 0 ? -1 : 1;
                for (int i=0;i<3;i++)
                    Part(a+edge*(span/2-.079f-i*.064f),-.18f,i==1 ? .144f : .15f,.071f,1.205f,.012f,
                        i==1 ? new("a48f76") : new("d1c7b7"),range:2);
            }
        }
        Part(0,.473f,.147f,width+.056f,.083f,.076f,frame,range: 2);
        Part(0,-.956f,.106f,width+.31f,.12f,.345f,_kind == GuestHouse ? Rust : Lime);
        if (_kind is Annex or GuestHouse)
        {
            Part(0,.969f,.14f,width+.41f,.15f,.39f,Ink);
            Part(0,1.063f,.164f,width+.56f,.085f,.47f,Rust);
        }
        if (!barred) return;
        for (int k = -4; k <= 4; k++)
            Part(k*width*.112f,0,.221f,.026f,1.79f,.032f,Iron,range: 2);
        foreach (int s in new[] {-1,1})
        {
            Part(0,.63f*s,.242f,width+.1f,.036f,.04f,Iron,range: 2);
            Part(.5f*s*width,0,.171f,.048f,1.82f,.142f,Iron,range: 2);
        }
    }

    private void Upper(int f)
    {
        float floor = f*Course;
        int bays = _w > 11 ? 4 : _w > 8.2f ? 3 : 2;
        float spacing = (_w-.54f)/bays;
        bool gallery = _kind is Loggia or Terrace or Laphing or Balcony || _kind == Workshop && f == 2;
        for (int i = 0; i < bays; i++)
        {
            float x = (i - (bays-1)*.5f)*spacing;
            float width = Mathf.Min(spacing-.75f, 2.5f);
            if (gallery && i == 0) Door(x, floor+.1f, 1.26f);
            else Window(x, floor+1.59f, 0, 0, width, width > 1.97f ? 3 : 2);
        }
        if (gallery) Gallery(floor, f);
        if (_kind == Loggia)
        {
            float x = _w*.25f;
            Box(x, floor+.51f, .31f, .86f,.49f,.43f, Lime, range: 2);
            Box(x, floor+.51f, .535f, .72f,.36f,.031f, Iron, range: 2);
            for (int i = -3; i <= 3; i++)
                Box(x, floor+.51f+.046f*i, .56f, .75f,.013f,.048f, Silver, range: 3);
        }
    }

    private void Gallery(float y, int floor)
    {
        float w = _w - .94f;
        Color rail = _kind is Terrace or Balcony ? Silver : Iron;
        Box(0,y,.58f,w,.21f,1.24f,Lime,solid:true);
        Box(0,y-.04f,1.21f,w+.06f,.14f,.09f,_trim);
        _roofs.Add(At(0,y+.1f,.61f),_axes,w,1.23f);
        foreach (int s in new[] {-1,1})
        {
            float x = s*(w/2-.08f);
            Box(x,y+.6f,1.11f,.067f,1.03f,.069f,rail);
            for (int j=0;j<4;j++)
                Box(x,y+.28f+j*.284f,.56f,.04f,.045f,1.12f,rail,range:2);
            if (_kind is Loggia or Laphing)
                Box(x-s*.14f,y+1.56f,.89f,.22f,3.16f,.32f,Lime);
        }
        int n = Mathf.CeilToInt(w/1.22f);
        for (int i=1;i<n;i++)
            Box((i/(float)n-.5f)*(w-.16f),y+.59f,1.11f,.048f,1.02f,.052f,rail,range:2);
        if (_kind == Balcony)
        {
            Box(0,y+.22f,1.11f,w-.13f,.23f,.19f,Blue);
            for (float x=-w/2+.25f;x<w/2-.15f;x+=.26f)
            {
                Box(x,y+.65f,1.11f,.08f,.67f,.08f,Lime,range:2);
                Box(x,y+.56f,1.11f,.146f,.24f,.146f,Lime,range:2);
            }
            Box(0,y+1.03f,1.11f,w-.08f,.172f,.2f,Lime);
        }
        else
            for (int j=0;j<4;j++)
                Box(0,y+.28f+j*.284f,1.11f,w-.11f,.042f,.043f,rail,range:j==3 ? 1 : 2);
        if (_kind is Terrace or Workshop)
            for (int i = 0; i < 4; i++) Pot((i-1.45f)*1.39f,y+.11f,.78f,i+floor);
    }

    private void Pot(float x, float y, float z, int seed)
    {
        _m.Drum(At(x,y+.15f,z),.32f,.3f,Rust,2);
        _m.Drum(At(x,y+.285f,z),.378f,.07f,Ochre,2);
        _m.Drum(At(x,y+.325f,z),.31f,.023f,Ink,2);
        for (int k=0;k<7;k++)
        {
            float a = 2.4f*k + seed;
            var tip = new Vector3(x+.26f*Mathf.Cos(a),y+.55f+.093f*(k%3),z+.23f*Mathf.Sin(a));
            Span(new(x,y+.31f,z), tip, .035f, new("435629"), 3);
            _m.Ball(_front+_axes*tip, new(.19f,.13f,.18f), new(k%2==0 ? "42632f" : "64883a"),2,Finish.Leaves);
            if (k%3==1) _m.Ball(_front+_axes*tip+Vector3.Up*.073f, Vector3.One*.106f,
                seed%2==0 ? new("ec9526") : new("c63853"),3);
        }
    }

    private void Drain(float x)
    {
        float h = _height + .12f;
        _m.Drum(At(x,h/2+.14f,.217f),.105f,h,Silver);
        for (float y=.61f;y<h;y+=1.55f)
        {
            Box(x,y,.116f,.08f,.056f,.23f,Iron,range:2);
            _m.Drum(At(x,y,.217f),.135f,.082f,Iron,2);
        }
        Span(new(x,.18f,.217f),new(x,.084f,.398f),.11f,Silver);
    }
}
