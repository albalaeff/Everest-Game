using System;
using Godot;
using static Everest.Kathmandu.City;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class CityHud
{
    private readonly GuideArt _woodcuts = new();
    private GuideGround? _ground;
    private static readonly Color Paper = new("f6eacb"), Ink = new("183e40"), Saffron = new("ffc664"),
        Lake = new("006b82"), RouteInk = new("c74622"), Cream = new("fff9e6");
    private static readonly Rect2 Accept = new(22, 611, 256, 47);
    private float _accent;
    private Vector2 _pageOffset;
    private Vector2 _guidePointer;

    private void GuideInput(InputEventMouse input)
    {
        // The restored pointer may sit over a picture. Even its first motion
        // can be off-centre when a window extends beyond the desktop.
        if (input is InputEventMouseMotion motion)
        {
            var previous = _guidePointer;
            _guidePointer = motion.Position;
            if (motion.Relative.IsZeroApprox() || previous.IsEqualApprox(motion.Position)) return;
        }
        else if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        var p = input.Position / _scale - _pageOffset;
        int place = new CityGuide(_width).Pick(p);
        if (p.X is >= 21 and < 279 && p.Y is >= 429 and < 591)
            place = CityGuide.Nearby(Game.Player)[(int)(p.Y-429)/54];
        if (place >= 0 && place != Game.Selection)
        {
            Game.Selection = place;
            _accent = 1;
            QueueRedraw();
        }
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
            && (place >= 0 || Accept.HasPoint(p)))
        {
            _accent = 1;
            Game.Select();
            GetViewport().SetInputAsHandled();
        }
    }

    private static string Metres(float m) => m >= 1000 ? $"{m / 1000:F1} km" : $"{m:F0} m";

    private void GuideText(string s, Vector2 at, int size, Color color, bool centered = false, bool halo = false)
    {
        if (centered) at.X -= _font.GetStringSize(s, fontSize: size).X / 2;
        if (halo) DrawStringOutline(_font, at, s, HorizontalAlignment.Left, -1, size, 4, Paper);
        DrawStringOutline(_font, at, s, HorizontalAlignment.Left, -1, size, 1, color);
        DrawString(_font, at, s, HorizontalAlignment.Left, -1, size, color);
    }

    private void Illustration(int i, Vector2 center, float width)
    {
        Vector2 size = new(width, width * 5/6);
        DrawTextureRect(_woodcuts[i], new Rect2(center - size/2, size), false);
    }

    private void Locator(Vector2 at, float heading, float r)
    {
        DrawCircle(at, r + 4, new("13495560"), true, -1, true);
        DrawCircle(at, r + 2, Cream, true, -1, true);
        DrawCircle(at, r, Lake, true, -1, true);
        var f = Vector2.Up.Rotated(-heading) * r;
        var s = f.Orthogonal();
        DrawColoredPolygon([at+f*.85f, at-f*.52f+s*.57f, at-f*.25f, at-f*.52f-s*.57f], Cream);
    }

    private void VehicleMark(Vector2 p)
    {
        DrawRect(new Rect2(p.X-10,p.Y-10,20,20), Cream);
        DrawRect(new Rect2(p.X-8,p.Y-8,16,16), Ink);
        GuideText("P", p+new Vector2(0,5), 13, Saffron, true);
    }

    private void Parked(Vector2 park, Vector2 player)
    {
        if (park.DistanceSquaredTo(player) < 28*28)
        {
            var badge = player + new Vector2(park.X < player.X ? -31 : 31, 0);
            DrawLine(park,badge,Ink,2,true);
            park = badge;
        }
        VehicleMark(park);
    }

    private void Margin(Vector3[] path)
    {
        int n = Game.Selection;
        var entry = CityGuide.Entry(n);
        Rect(0,0,300,720,Ink);
        Rect(296,0,4,720,new("d59a52"));
        // Double pennant over the valley.
        Text("N E P A L     /     C I T Y   G U I D E",24,31,13,Saffron,true);
        Text("Kathmandu",21,80,43,Cream,true);
        DrawLine(new(250,30),new(250,80),Saffron,2);
        DrawColoredPolygon([new(253,32),new(277,48),new(253,48)],Saffron);
        DrawColoredPolygon([new(253,45),new(281,65),new(253,65)],Saffron);
        Rect(22,102,256,141,new("f6e5bc"));
        DrawTextureRect(_woodcuts[-1],new Rect2(23,116,254,68),false);
        Illustration(n,new(150,168),148);
        DrawRect(new(26,106,248,133),new("ad784d"),false,1);
        Text($"DESTINATION     {n+1:00}   /   {Places.Length}",24,271,13,Saffron,true);
        string length = Metres(CityGuide.Length(path));
        GuideText(length,new(275-_font.GetStringSize(length,fontSize:17).X,272),17,Cream);
        int size = 31;
        while (_display.GetStringSize(entry.Title,fontSize:size).X > 253) --size;
        Text(entry.Title,22,309,size,Cream,true);
        GuideText(entry.Detail,new(24,337),17,Saffron);
        Text(entry.Hint,24,362,15,Cream);
        Rect(23,384,254,1,new("67837a"));
        Text("N E A R B Y",24,414,15,Saffron,true);
        Text("Straight line",188,414,14,new("c3d7c9"));
        int k = 0;
        foreach (int i in CityGuide.Nearby(Game.Player))
        {
            float y = 429 + 54*k++;
            if (i == n) Rect(21,y,257,52,new("2b5350"));
            Illustration(i,new(48,y+25),47);
            Text(i == 18 ? "Shechen" : CityGuide.Entry(i).Title,80,y+32,17,Cream,true);
            string distance = Metres(Flat(Game.Player).DistanceTo(Flat(Places[i].Point)));
            Text(distance,270-_font.GetStringSize(distance,fontSize:14).X,y+32,14,new("d4e7db"));
        }
        DrawRect(Accept,Saffron);
        GuideText("Enter    Set route",Accept.GetCenter()+new Vector2(0,6),18,Ink,true);
        Text("↑ ↓   Browse",23,692,15,Cream);
        Text("M / Esc   Close",163,692,15,Cream);
    }

    private void Compass(float x)
    {
        Vector2 c = new(x,85);
        GuideText("N",c+new Vector2(0,-42),17,Ink,true);
        DrawArc(c,26,0,Mathf.Tau,48,new("927445"),1.5f,true);
        DrawArc(c,22,0,Mathf.Tau,48,new("927445"),1,true);
        for (int i = 0; i < 4; i++)
        {
            var d = Vector2.Up.Rotated(i*Mathf.Pi/2);
            var w = d.Orthogonal()*6;
            DrawColoredPolygon([c+d*35,c+w,c-w],i == 0 ? RouteInk : Ink);
            DrawColoredPolygon([c+d*30,c+w*.75f,c],Cream);
        }
        DrawCircle(c,4,Ink);
    }

    private void KeyToGuide(CityGuide map)
    {
        const float x = 334, y = 683;
        Locator(new(x+4,y),0,11);
        int close = CityGuide.Nearby(Game.Player)[0];
        var d = Flat(Game.Player) - Flat(Places[close].Point);
        string location = close == 18 ? "Shechen" : CityGuide.Entry(close).Title;
        string[] directions = ["E", "SE", "S", "SW", "W", "NW", "N", "NE"];
        string bearing = directions[(Mathf.RoundToInt(d.Angle()*4/Mathf.Pi)+8)%8];
        string where = d.Length() < 10 ? location : $"{Metres(d.Length())} {bearing} of {location}";
        GuideText("You",new(x+24,y-2),15,Ink);
        Text(where,x+24,y+16,14,Ink);
        DrawLine(new(x+243,y),new(x+276,y),RouteInk,5,true);
        GuideText("Route",new(x+284,y+5),15,Ink);
        for (int j = 0; j < 5; ++j) DrawCircle(new(x+356+j*7,y),2,new("966a45"));
        GuideText("On foot",new(x+393,y+5),15,Ink);
        VehicleMark(new(x+493,y));
        GuideText("Parked 4×4",new(x+510,y+5),15,Ink);
        float w = map.Scale * 200;
        float end = _width-40;
        Rect(end-w,686,w,4,Ink);
        Rect(end-w,681,2,9,Ink);
        Rect(end-2,681,2,9,Ink);
        Rect(end-w/2,683,2,7,Ink);
        GuideText("200 m",new(end-w/2,676),13,Ink,true);
    }

    private void GuidePage(Vector2 viewport)
    {
        var map = new CityGuide(_width);
        var path = Guide(Game.Player, Places[Game.Selection].Point);
        Rect(0,0,_width,viewport.Y/_scale,Ink);
        _pageOffset = new(0,(viewport.Y/_scale-720)/2);
        DrawSetTransform(_pageOffset*_scale,0,Vector2.One*_scale);
        Rect(300,0,_width-300,720,Paper);
        DrawTextureRect(_woodcuts[-1],new Rect2(322,23,Math.Min(510,(_width-300)*.55f),87),false);
        var plate = _ground!.Plate;
        DrawTextureRect(plate,new Rect2(map.At(Vector3.Zero) - GuideGround.Origin*map.Scale, plate.GetSize()*map.Scale),false);
        DrawRect(new(312,11,_width-324,697),new("b58d5b"),false,1);
        Compass(_width-62);
        KeyToGuide(map);
        // Hairline leaders meet the arrival, never the building centre.
        for (int i=0; i<Places.Length; ++i)
        {
            Vector2 p = map.At(Places[i].Point);
            var rect = map.Picture(i);
            Vector2 end = p.Clamp(rect.Position+new Vector2(17,14),rect.End-new Vector2(17,8));
            DrawLine(p,end,new("93704e"),1.5f,true);
        }
        for (int i=0; i<Places.Length; ++i)
        {
            var r = map.Picture(i);
            var c = r.GetCenter();
            bool active = i == Game.Selection;
            if (active) DrawCircle(c-new Vector2(0,10),32,new("f6bf53"),true,-1,true);
            Illustration(i,c-new Vector2(0,11), i is 4 or 3 or 13 or 14 or 15 or 18 ? 70 : 61);
            if (active) Rect(r.Position.X,c.Y+15,r.Size.X,23,RouteInk);
            GuideText(CityGuide.Entry(i).Title,c+new Vector2(0,32),14,active ? Cream : Ink,true,!active);
        }
        Trace(path,map.At,null);
        for (int i=0; i<Places.Length; ++i)
        {
            var at = map.At(Places[i].Point);
            bool active = i == Game.Selection;
            DrawCircle(at,active ? 9 : 4,Cream,true,-1,true);
            DrawCircle(at,active ? 7 : 3,active ? RouteInk : Ink,true,-1,true);
            if (active) DrawCircle(at,3,Cream);
        }
        var player = map.At(Game.Player);
        if (!Game.Driving) Parked(map.At(Game.Vehicle.Position),player);
        Locator(player,Game.Heading,14);
        Margin(path);
    }

    private static bool Clip(ref Vector2 a, ref Vector2 b, Rect2 bounds)
    {
        float start = 0, end = 1;
        Vector2 v = b-a;
        for (int axis=0; axis<2; ++axis)
        {
            float lo = bounds.Position[axis]-a[axis], hi = bounds.End[axis]-a[axis];
            if (Math.Abs(v[axis]) < .001f) { if (lo > 0 || hi < 0) return false; continue; }
            float t = lo/v[axis], u = hi/v[axis];
            start = Math.Max(start,Math.Min(t,u));
            end = Math.Min(end,Math.Max(t,u));
        }
        if (start >= end) return false;
        b = a+v*end;
        a += v*start;
        return true;
    }

    private void Trace(Vector3[] path, Func<Vector3,Vector2> project, Rect2? crop)
    {
        // Centre-line colour is never the sole cue. White chevrons run in
        // travel order and a cream keyline separates the ink from the roofs.
        for (int pass=0; pass<2; ++pass)
        {
            bool first = true;
            for (int i=1; i<path.Length; ++i)
            {
                Vector2 a = project(path[i-1]), b = project(path[i]);
                if (crop.HasValue && !Clip(ref a,ref b,crop.Value)) continue;
                float length = a.DistanceTo(b);
                if (length < .1f) continue;
                float width = (pass == 0 ? 9 : 5) + (first ? _accent*3 : 0);
                Color ink = pass == 0 ? Cream : RouteInk;
                DrawLine(a,b,ink,width,true);
                DrawCircle(a,width/2,ink,true,-1,true);
                DrawCircle(b,width/2,ink,true,-1,true);
                if (length > 13) first = false;
                if (pass == 0 || length < 36) continue;
                var f = a.DirectionTo(b);
                var side = f.Orthogonal()*2.8f;
                int count = 1+(int)(length/95);
                for (int j=0; j<count; ++j)
                {
                    var at = a.Lerp(b,(j+.5f)/count);
                    DrawLine(at+side-f*2,at+f*2,Cream,2,true);
                    DrawLine(at-side-f*2,at+f*2,Cream,2,true);
                }
            }
        }
    }

    private void StreetGuide()
    {
        var ground = _ground!;
        Rect2 box = new(31,460,208,208);
        var center = box.GetCenter();
        float scale = Game.Driving ? .64f : 1.55f;
        var here = Flat(Game.Player);
        Vector2 At(Vector3 p) => center+(Flat(p)-here)*scale;
        DrawRect(box.Grow(5),Ink);
        DrawRect(box,Paper);
        Vector2 span = box.Size/scale;
        DrawTextureRectRegion(ground.Plate, box, new(GuideGround.Origin + here - span/2, span));
        if (!Game.Driving)
            foreach (var (wall,normal) in ground.Doors)
            {
                var p = At(wall);
                if (!box.Grow(-6).HasPoint(p)) continue;
                var d = Flat(normal).Orthogonal()*3;
                DrawLine(p-d,p+d,Ink,4,true);
                DrawLine(p-d,p+d,Saffron,2,true);
            }
        // Miniatures sit beside the threshold. Keep the true door visible
        // even when the drawing is too close to the edge of the crop.
        for (int i=0; i<Places.Length; ++i)
        {
            var p = At(Places[i].Point);
            if (!box.Grow(-5).HasPoint(p)) continue;
            bool target = Game.Collected && !Game.OnWalk && i == Game.Target;
            var above = p-new Vector2(0,21);
            if (box.Grow(-21).HasPoint(above)) Illustration(i,above,39);
            DrawCircle(p,5,Cream);
            DrawCircle(p,4,target ? RouteInk : Ink);
        }
        if (Game.Collected && !Game.OnWalk) Trace(Game.Route, At,box.Grow(-6));
        var car = At(Game.Vehicle.Position);
        if (!Game.Driving && box.Grow(-10).HasPoint(car)) Parked(car,center);
        Locator(center,Game.Heading,13);
        GuideText("N",new(222,481),14,Ink,true,true);
    }
}
