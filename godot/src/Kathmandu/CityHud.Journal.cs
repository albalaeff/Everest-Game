using Godot;
using System;
using static Everest.Kathmandu.City;

namespace Everest.Kathmandu;

public partial class CityHud
{
    private void Journal()
    {
        float origin = 525;
        var paper = new Color("efe6ce");
        var ink = new Color("392825");
        var wash = new Color("bf7553");
        Rect(0,0,_width,720,new("0b121bd4"));
        Rect(30,40,996,634,_dark);
        Text("OLD KATHMANDU     /     ON FOOT", 59,88,16,_orange,true);
        Text("Field journal",58,146,42,_white,true);
        _rowY = 194;
        for (int i = 0; i < Notes.Length; ++i)
        {
            float y = _rowY + i * Row;
            if (Game.Selection == i)
            {
                Rect(56,y,438,Row-2,new("30404a"));
                Rect(56,y,3,Row-2,_orange);
            }
            Text($"0{i+1}",74,y+29,16,_ice);
            Text(Game.Recorded(i) ? Notes[i].Title : Notes[i].Place,124,y+29,19,_white,true);
            if (Game.Recorded(i)) DrawCircle(new(468,y+22),4,_orange);
        }
        Text(Game.Delivery switch { 0 => "Parcel desk", 1 => "For the tailor", _ => "Parcel delivered" },59,469,22,_orange,true);
        string[] directions = Game.Delivery switch
        {
            0 => ["Leave Durbar Square to the north.", "Look for a parcel on the wooden counter", "on the left, just before the turn."],
            1 => ["Go north past the palace and turn right.", "Follow the bend at Indra Chowk. Beyond the", "cloth stalls on your right, find a teal door", "under a carved diamond lattice."],
            _ => ["Cross the street and head towards Asan.", "Look left for a brass flower above a passage", "beside the sweet shop. Turn left at the lamps", "and speak to the resident."]
        };
        for (int i = 0; i < directions.Length; i++) Text(directions[i],60,502+25*i,17,_white);
        Text("↑ ↓   Browse         J   Close         E   Return to walk",59,640,15,_ice);
        Rect(origin,63,478,584,paper);
        int page = Game.Selection;
        var note = Notes[page];
        Text($"STUDY    /    0{page+1}",origin+32,111,15,ink,true);
        Text(note.Place,origin+32,158,29,ink,true);
        Rect(origin+32,179,414,2,wash);
        if (!Game.Recorded(page))
        {
            Text("Still to discover",origin+32,323,25,ink,true);
            Text(page switch { 0 => "Face the palace entrance from the square.",
                1 => "Look into the open pavilion from the north.",
                2 => "Look up beneath the pavilion’s east eave.",
                3 => "Look above the paired guardians.",
                _ => "Find the covered passage near Asan." },origin+32,364,17,ink);
            Text("Press E nearby to record a field note.",origin+32,406,17,ink);
            return;
        }

        // Draw the load-bearing members in dark ink, the supported work in clay.
        Vector2 At(float x,float y) => new(origin+239+x,321+y);
        void Stroke(float a,float b,float c,float d,float w=3,bool clay=false) =>
            DrawLine(At(a,b),At(c,d),clay ? wash : ink,w,true);
        if (page == 3)
        {
            for (int i = -3; i <= 3; i++)
            for (int j = -1; j <= 1; j++)
            foreach (int side in new[]{-1,1})
            {
                float x = i*38, y = j*42;
                Stroke(x-19,y,x,y+21*side,2,true);
                Stroke(x+19,y,x,y+21*side,2,true);
            }
            foreach (int s in new[]{-1,1})
            {
                Stroke(-154,66*s,154,66*s,8);
                Stroke(-166,79*s,166,79*s,4);
                Stroke(137*s,-66,137*s,66,8);
                Stroke(56*s,-66,56*s,66,6);
            }
        }
        else if (page is 2 or 4)
        {
            Stroke(-86,-63,-86,88,12);
            Stroke(-126,-82,139,-2,13,true);
            Stroke(-126,-68,139,12,4);
            Stroke(-86,66,76,-6,9);
            Stroke(-101,-52,32,-52,6);
            for (int i = 0; i < 10; ++i) Stroke(-117+i*26,-96+i*7.85f,-121+i*26,-83+i*7.85f,4,true);
            if (page == 4) Stroke(-124,89,10,89,10,true);
        }
        else
        {
            foreach (int s in new[]{-1,1})
            {
                float x = (page == 0 ? 59 : 103)*s;
                Stroke(x,-53,x,77,11);
                Stroke(x-21,81,x+21,81,8,true);
                Stroke(x-17,-47,x+17,-47,9);
                Stroke(x,6,x+43*s,-51,6);
                if (page == 0)
                    for (int i = 0; i < 8; ++i) Stroke(74*s,-41+i*16,167*s,-41+i*16,2,true);
            }
            Stroke(-170,-60,170,-60,11);
            Stroke(-183,-78,183,-78,6,true);
            Stroke(-175,89,175,89,3);
        }
        Text(note.Title,origin+32,478,27,ink,true);
        for (int i = 0; i < note.Lines.Length; i++) Text(note.Lines[i],origin+32,519+28*i,18,ink);
    }
}
