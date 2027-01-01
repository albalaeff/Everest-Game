using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static Everest.Core.Kathmandu.ShechenPlan;
using static Everest.Kathmandu.Shechen.Site;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // Reserve the walk after the seed-dependent districts are complete. Do not add
    // a motor road, reroll the shops or repurpose either gompa on the square.
    private void ShechenLane()
    {
        var rows = new List<Lot>();
        for (int i = 1; i <= Approach.Length - 3; i++)
        {
            var a = Shechen.Site.World(Approach[i-1]);
            var b = Shechen.Site.World(Approach[i]);
            var along = a.DirectionTo(b);
            float length = a.DistanceTo(b);
            var mid = (a + b) / 2;
            Clear(new(mid.X, mid.Z, HalfWidth(i) + 1.25f, length / 2 + 1.35f,
                Mathf.Atan2(along.X, along.Z), 0));
            for (float t = 0; t < length; t += 6) _plots.Add(a + along * t);
        }

        // Reserve full footprints before the procedural rows, including their
        // returns. The plants and walls from earlier districts also use this plan.
        foreach (var (kind, site) in Buildings)
        {
            var centre = Shechen.Site.World(new(site.X, site.Z));
            var lot = site with { X = centre.X, Z = centre.Z, Block = ++_block };
            var reserve = lot with { HalfWidth = lot.HalfWidth+1.28f, HalfDepth = lot.HalfDepth+1.43f };
            Clear(reserve);
            rows.Add(reserve);
            _lots.Add(lot);
            _plots.Add(centre);
            var axes = new Basis(Vector3.Up,lot.Yaw);
            float level = Grade.Height(centre);
            foreach (int s in new[] {-1,1})
                foreach (int t in new[] {-1,1})
                    level = Math.Max(level, Grade.Height(centre+axes*new Vector3(
                        s*lot.HalfWidth,0,t*lot.HalfDepth)));
            centre.Y = _m.Sill = level;
            Footing(centre,lot.HalfWidth*2,lot.HalfDepth*2,lot.Yaw);
            if (kind == Neighbour.Garden) _ = new Shechen.GardenHouse(_m,Roofs,centre,lot.Yaw);
            else _ = new Shechen.LaneHouse(_m,Roofs,centre,lot,kind);
        }
        _m.Sill = 0;

        // Reface the two sides independently, leaving real gaps at corners and at
        // street crossings. Only the compound has a straight, paired frontage.
        for (int i = 1; i <= Approach.Length - 3; i++)
        {
            var a = Shechen.Site.World(Approach[i-1]);
            var b = Shechen.Site.World(Approach[i]);
            var along = a.DirectionTo(b);
            float length = a.DistanceTo(b);
            int count = Math.Max(1, Mathf.RoundToInt(length / 7.1f));
            foreach (int side in new[] { -1, 1 })
            {
                _block++;
                var face = along.Cross(Vector3.Up) * side;
                float yaw = Mathf.Atan2(face.X, face.Z);
                for (int n = 0; n < count; n++)
                {
                    float w = length / count - .12f;
                    if (w < 4.8f) continue;
                    var front = a.Lerp(b, (n + .5f) / count) - face * (HalfWidth(i) + .72f);
                    if (front.Z > -497 || front.X < 450) continue;
                    float depth = 6.3f + ((i * 7 + n + side) % 4) * .61f;
                    var centre = front - face * (depth / 2);
                    var lot = new Lot(centre.X, centre.Z, w / 2, depth / 2, yaw, _block);
                    // A house can turn its back into traffic even when the front
                    // stands well clear. Reserve both kerbs and the whole footprint.
                    if (Streets.Roads.Exists(road =>
                    {
                        var c = (road.A+road.B)/2;
                        return Lots.Gap(lot,new(c.X,c.Z,road.Width/2+2.5f,road.Length/2+2.5f,
                            Mathf.Atan2(road.Dir.X,road.Dir.Z),0)) < .02f;
                    })) continue;
                    if (rows.Exists(other => Lots.Gap(lot,other) < .03f) ||
                        _trees.Exists(p => Lots.Outside(lot, p.X, p.Z) < .75f)) continue;
                    bool clear = true;
                    for (int j = 1; j < Approach.Length; j++)
                    {
                        var start = Shechen.Site.World(Approach[j-1]);
                        var end = Shechen.Site.World(Approach[j]);
                        var mid = (start + end) / 2;
                        if (Lots.Gap(lot, new(mid.X, mid.Z, HalfWidth(j) + .52f,
                            start.DistanceTo(end) / 2, Mathf.Atan2(end.X-start.X, end.Z-start.Z), 0)) < 0)
                            clear = false;
                    }
                    if (!clear) continue;
                    // The back boundary of the lower garden closes this view.
                    if (Local(new(centre.X - Streets.Stupa.X, centre.Z - Streets.Stupa.Z)) is { X: < 29, Y: < 78 }) continue;
                    Clear(lot with { HalfWidth = w / 2 + .15f, HalfDepth = depth / 2 + .15f });
                    rows.Add(lot);
                    var design = CityArchitecture.Plan(District.Boudha, (int)front.X, (int)front.Z, w);
                    var half = along * (w / 2);
                    front.Y = centre.Y = _m.Sill = Math.Max(Grade.Height(front), Math.Max(Grade.Height(front - half), Grade.Height(front + half)));
                    Footing(centre, w, depth, yaw);
                    var kit = new HouseKit(_parts, _m, design, front, w, depth, yaw, false);
                    if ((n + i + side) % 4 == 0) kit.Signs = [Trade(front, new Random(design.Detail))];
                    Lay(kit);
                    _plots.Add(centre);
                }
            }
        }
        _m.Sill = 0;
        BehindShechen(rows);
        // Test poles against the walls, not the setback around them.
        for (int i=0;i<Buildings.Length;i++)
            rows[i] = rows[i] with { HalfWidth = Buildings[i].Site.HalfWidth, HalfDepth = Buildings[i].Site.HalfDepth };
        LanePosts(rows);
        LaneDrains();
    }

    private void BehindShechen(List<Lot> rows)
    {
        // The old perimeter used to stop the second row here. Retain the
        // dense residential backdrop along the new edge of the playable area.
        for (int r = 0; r < 8; r++)
            for (int j = 0; j < 13; j++)
            {
                var at = Streets.P(449 + j*11 + 1.7f*Mathf.Sin(r*3+j), -580 - r*12);
                var q = Local(new(at.X - Streets.Stupa.X,at.Z - Streets.Stupa.Z));
                if (q.X is > -34 and < 34 && q.Y < 81 || OnWay(at, 7.4f)) continue;
                float width = 6.3f + (j*13+r*3)%5 * .58f;
                const float depth = 8.2f;
                float yaw = (r%2)*Mathf.Pi + .11f*Mathf.Sin(j*4+r);
                var block = new Lot(at.X,at.Z,width/2,depth/2,yaw,++_block);
                if (!_lots.Free(block,.6f) || rows.Exists(other => Lots.Gap(other,block) < .63f)) continue;
                var design = CityArchitecture.Plan(District.Boudha,(int)at.X,(int)at.Z,width);
                var front = at + Vector3.Back.Rotated(Vector3.Up,yaw) * (depth / 2);
                front.Y = at.Y = _m.Sill = Math.Max(Grade.Height(at),Grade.Height(front));
                Footing(at,width,depth,yaw);
                Lay(new HouseKit(_parts,_m,design,front,width,depth,yaw,false));
                _plots.Add(at);
            }
        _m.Sill = 0;
    }

    private void LaneDrains()
    {
        // Follow the actual grade a cover at a time. Leave the ends clear of
        // crossing streets and stop before the two stone gutters at the gate.
        Color lip = new("8b8276"), seam = new("4c443e");
        for (int i=4;i<Approach.Length-3;i++)
        {
            var a = Shechen.Site.World(Approach[i-1]);
            var b = Shechen.Site.World(Approach[i]);
            var d = a.DirectionTo(b);
            var across = d.Cross(Vector3.Up);
            var side = across * (i is 5 or 8 or 13 ? -1 : 1);
            var near = a + side*(HalfWidth(i)-.08f);
            var length = a.DistanceTo(b)-3.6f;
            int count = Math.Max(1,Mathf.RoundToInt(length/.89f));
            var pitch = length/count;
            for (int j=0;j<count;j++)
            {
                var at = near+d*(1.8f+j*pitch);
                var end = at+d*pitch;
                at.Y = Grade.Height(at);
                end.Y = Grade.Height(end);
                _m.Beam(at-Y(.036f),end-Y(.036f),.395f,seam,1,.085f);
                if ((j+i)%8 == 1)
                {
                    for (int k=0;k<12;k++)
                    {
                        var p = at.Lerp(end,(k+.5f)/12)+Y(.011f);
                        _m.Beam(p-.193f*side,p+.193f*side,pitch/18,Iron,2,.017f);
                    }
                }
                else _m.Beam(at+d*.012f-Y(.011f),end-d*.012f-Y(.011f),.35f,
                    (i+j)%5==1 ? new("a69d8a") : lip,1,.059f);
                _m.Beam(at+side*.19f,end+side*.19f,.048f,lip,1,.048f);
            }
        }
    }

    private void LanePosts(List<Lot> rows)
    {
        // Carry a short bundle along each straight run. The wire stops at a
        // corner rather than taking a shortcut through a bay window.
        for (int i=4; i<Approach.Length-3; i++)
        {
            var a = Shechen.Site.World(Approach[i-1]);
            var b = Shechen.Site.World(Approach[i]);
            float length = a.DistanceTo(b);
            if (length < 14) continue;
            var d = a.DirectionTo(b);
            var side = d.Cross(Vector3.Up);
            var off = side * (HalfWidth(i) - .58f);
            var first = a + d*2.5f + off;
            var last = b - d*2.5f + off;
            if (rows.Exists(lot => Lots.Outside(lot,first.X,first.Z) < .7f ||
                Lots.Outside(lot,last.X,last.Z) < .7f)) continue;
            first.Y = Grade.Height(first);
            last.Y = Grade.Height(last);
            foreach (var p in new[] { first,last })
            {
                _m.Drum(p+Y(3.61f),.186f,7.22f,new("89847c"));
                _m.Wall(p+Y(2.5f),new(.19f,5,.19f));
                _posts.Add((p,d,-side));
            }
            for (int t=0;t<4;t++) _wiring[t] = .47f+.095f*t;
            Wires(first,last);
            if (i is 4 or 5 or 8 or 12)
            {
                float yaw = Mathf.Atan2(-d.X,-d.Z);
                // Project towards the lane, clear of nearby balconies. The
                // bracket meets the back of the board, leaving its face clear.
                var board = first - d*.159f - side*.94f + Y(3.94f);
                _m.Wall(board,new(2.27f,.51f,.11f),yaw);
                _m.Box(board,new(2.25f,.5f,.077f),new("86241d"),yaw);
                _m.Sign(board-d*.045f,yaw,"Shechen Monastery",.157f,new("f9efda"),29);
                foreach (int s in new[] {-1,1})
                {
                    _m.Box(board+Y(s*.241f),new(2.27f,.026f,.098f),new("e3b97c"),yaw);
                    _m.Box(board+Y(s*.155f)+d*.085f,new(2.2f,.048f,.1f),Iron,yaw);
                    foreach (int edge in new[] {-1,1})
                        _m.Ball(board+side*(edge*1.043f)+Y(s*.155f)-d*.039f,Vector3.One*.034f,Iron,2);
                }
            }
        }
    }
}
