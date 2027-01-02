using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    private readonly StreetMesh _m;
    private readonly int _streetRange;
    private readonly Node3D _root;
    private Random _random = new(8848);
    private readonly List<Vector3> _plots = [];
    private readonly Color[] _banners = [new("265798"), White, new("b83230"), new("228260"), Gold];
    private float R(float min, float max) => float.Lerp(min, max, _random.NextSingle());
    private static Vector3 Y(float by) => Vector3.Up * by;
    internal readonly List<(Vector3 A, Vector3 B)> Walks = [];
    private readonly List<Vector3> _trees = [];
    internal CityDay Day { get; } = new();
    internal ValleySky Sky { get; }
    internal ValleyTerrain Terrain { get; }
    private readonly ValleyFlora _flora;
    internal ValleyBirds Birds { get; }
    internal RoadGrade Grade { get; }
    internal RainCover Roofs => _parts.Roofs;
    internal Kathmandu.Asan.Tole Asan { get; }
    private readonly NewarCourt.Lamps? _courtLamps;
    internal StaticBody3D GateDoor { get; private set; } = null!;

    public Valley(Node3D root, Graphics graphics)
    {
        _root = root;
        _streetRange = graphics.ShadowSplits >= 4 ? 235 : graphics.ShadowSplits == 2 ? 165 : 116;
        _m = new(root, _streetRange);
        _parts = new(root, _streetRange, _m.Grain);
        Sky = new ValleySky(root, graphics, Day) { Square = true };
        var data = FileAccess.GetFileAsBytes("res://terrain/kathmandu.bin");
        // The original DEM mesh drew one tint from the city RNG per sample.
        // Preserve its exact stream so existing plots, houses and trees stay put.
        for (int i = 0; i < 216 * 192; i++) _random.NextSingle();
        Grade = new RoadGrade();
        Grade.Build(root, _m);
        Sky.Ground = Grade.Height;
        foreach (var s in new[] { -1, 1 })
        {
            // Step the perimeter footings along the same surface as the plots.
            for (int i = -590; i < 590; i += 10)
                Boundary(P(s * 758, i + 5), new(1, 0, 10));
            for (int i = -760; i < 760; i += 10)
                if (s > 0 || i is < 440 or >= 600)
                    Boundary(P(i + 5, s * 571), new(10, 0, 1));
        }
        // Continue the perimeter around the two mapped Shechen blocks.
        for (int x = 445; x < 600; x += 10) Boundary(P(x, -731), new(10, 0, 1));
        for (int z = -576; z > -731; z -= 10)
            foreach (int x in new[] { 440, 600 }) Boundary(P(x, z), new(1, 0, 10));
        foreach (var road in Roads)
            if (Redrawn(road) is { } draws)
            {
                // The rest of the city keeps the houses it had before these streets made room for the stupa.
                var city = _random;
                _random = new((int)(road.A.X * 31 + road.B.Z));
                Block(road);
                _random = city;
                for (int i = 0; i < draws; i++) city.NextSingle();
            }
            else Block(road);
        foreach (var (index, name) in _newSigns)
        {
            var front = Fronts[index];
            Fronts[index] = (front.Wall, front.Normal, name, front.Open);
        }
        _newSigns.Clear();
        GD.Print($"Kathmandu: {Stores.Count} neighbourhood shops");
        AirportHall();
        foreach (var shop in Shops) Outfitter(shop);
        Monuments();
        Bazaar();
        SquareEdges();
        BoudhaRing();
        Asan = new Kathmandu.Asan.Tole(root, Grade, _m);
        _m.Level(Grade.Height(CityRelief.Court));
        _courtLamps = NewarCourt.Build(root, _m, _plots);
        CourtPassage();
        _m.Level(0);
        Civic.Build(_m, Grade, _plots, _root);
        Quarters();
        Gaps();
        Leftovers();
        BoudhaLanes();
        ShechenLane();
        _shechen = new(_root, _m, Grade, Roofs);
        // Keep volunteer plants out of the brick court and off the ghat steps.
        for (int a = -18; a <= 18; a += 9)
            for (int b = -18; b <= 18; b += 9)
                _plots.Add(Krishna + P(a,b));
        foreach (int side in new[] {-1,1})
        {
            _plots.Add(Pashupati + P(7,side*7));
            _plots.Add(EastBank + P(0,side*7));
        }
        Grade.Pave(Lanes());
        Raise();
        Drops();
        if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_SEAMS") != "") CheckSeams();
        _m.Flush();
        _parts.Flush();
        Terrain = new ValleyTerrain(root, data, _plots, _trees, Grade);
        _flora = new ValleyFlora(root, Terrain, _streetRange, _m.Plantings);
        Birds = new ValleyBirds(root, Grade, Terrain.Water, _posts.Select(p => (p.At + Y(7.1f), p.Along, p.Face)));
        GD.Print($"Kathmandu: {Roads.Count} links, {Roads.Sum(r => r.Length):F0} m, {_plots.Count} plots, {_m.Pieces} instances");
    }

    private readonly Shechen.Precinct _shechen;
    internal StaticBody3D ShechenSteps => _shechen.Treads;

    private Vector3? _lastPlayer;

    internal void Step(float dt, Vector3 camera, Vector3 player)
    {
        // Predict travel from feet or chassis, never from a swinging camera.
        // A jump has no approach direction. The lens keeps its own buffer.
        var move = (player - (_lastPlayer ?? player)) with { Y = 0 };
        _lastPlayer = player;
        var lead = dt > 0 && move.LengthSquared() < 20 * 20 && camera.DistanceSquaredTo(player) < 15 * 15
            ? (move * (1.5f / dt)).LimitLength(10) : Vector3.Zero;
        // Populate tills before the keepers are submitted for this same view.
        VisitFronts(camera, lead);
        var lane = Geometry3D.GetClosestPointToSegment(camera, Ason, Indra) with { Y = camera.Y };
        Sky.Lanes = 1 - Mathf.SmoothStep(40, 110, lane.DistanceTo(camera));
        Asan.Step(dt, Day);
        _courtLamps?.Step(dt, camera);
        Sky.Step(dt);
        UpdateShades(dt, camera);
        StepSacredFlags(dt, camera);
        Boudhanath.Step(dt, camera, Day);
        BoudhaBirds.Step(dt, camera, Day);
        _shechen.Step(camera, Day);
        foreach (var surface in new[] { _m.Surface, _parts.Surface })
        {
            surface.SetShaderParameter("dusk", 1f - Mathf.SmoothStep(.06f,.55f,Day.Daylight));
            surface.SetShaderParameter("outage", Day.Outage ? 1f : 0f);
            surface.SetShaderParameter("rainfall", Day.Rain);
        }
        _flora.Step(camera, Sky.Cloud, lead);
        Terrain.Weather(Sky.Cloud);
        Birds.Step(dt, camera, Day.Rain, Sky.Hour);
    }

    private void Boundary(Vector3 p, Vector3 size)
    {
        // Keep the original wall on its foundations underneath the walkable bank.
        p.Y = Grade.Height(p) - CityRelief.Embankment(p.X, p.Z);
        _m.Sill = p.Y;
        _m.Box(p + Y(.8f), size + Y(3.6f), Red, kind: Finish.Brick, solid: true);
        _m.Sill = 0;
    }

    private static bool Reserved(Vector3 p) => (p.X > 603 && Math.Abs(p.Z - 150) < 55)
        || Boudha(p, 72, 5) || p.DistanceTo(Durbar) < 48
        || (p.X - Durbar.X is > 0 and < 42 && p.Z - Durbar.Z is > -41 and < 0) || p.DistanceTo(Park) < 42
        || Shops.Any(s => s.Inside.DistanceTo(p) < 12)
        || (p.X > 462 && p.X < 491 && p.Z > -148 && p.Z < 310);

    private void Block(Street road)
    {
        if (road.A == Ason && road.B == Indra) { MarketRow(); return; }
        if (road.A == Makhan && road.B == Durbar) return; // the palace forecourt
        float len = road.Length, edge = road.Width / 2;
        var d = road.Dir;
        float yaw = Mathf.Atan2(d.X, d.Z);
        var side = d.Cross(Vector3.Up);
        var mid = (road.A + road.B) / 2;
        // Paving is part of the ground mesh. Preserve the old asphalt colour RNG draw.
        R(0, .003f);
        foreach (int dir in new[] { -1, 1 })
        {
            var across = side * dir;
            var face = -across;
            var angle = Mathf.Atan2(face.X, face.Z);
            var foot = mid + across * (edge + .92f);
            if (len > 55 && !(mid.X > 603 && Math.Abs(mid.Z - 150) < 30))
                Walks.Add((foot - d * (len / 2 - 14), foot + d * (len / 2 - 14)));
            _block++;
            Vector3? last = null;
            for (float i = 14; i < len - 10; i += 26)
            {
                var pole = road.A + i * d + across * (edge + 1.67f);
                if (Reserved(pole) || Roads.Any(r => r != road && r.Distance(pole) < r.Width / 2 + 1)) { last = null; continue; }
                // Slide the service run along the kerb, clear of the two villa gates.
                if (pole.DistanceTo(P(-282,-316)) < 6 || pole.DistanceTo(P(-35,-338)) < 6)
                    pole += d * 6.5f;
                // Keep the Chittadhar sweet shop's central aisle open. Carry
                // the service line on the same footway beside the door jamb.
                if (road.A == Chittadhar && road.B == Ason && dir < 0 && i == 66)
                    pole -= d * 1.65f;
                // Posts and trees stand at the kerb, so the houses behind can lean out over the walk.
                pole -= across * 1.3f;
                pole.Y = Grade.Height(pole);
                if (dir < 0 && road.Width > 9 && _random.Next(3) == 0) { Tree(pole, d); continue; }
                bool renewed = CityArchitecture.At(pole.X,pole.Z) == District.NewRoad;
                _m.Box(pole + Y(3.55f), new(.18f, 7.1f, .18f), renewed ? Ink : new("807c70"), solid: true);
                _m.Beam(pole + Y(6.7f), pole + Y(6.7f) + face * 1.35f, .07f, Ink);
                _m.Box(pole + Y(6.68f) + face * 1.37f, new(.58f, .12f, .29f), White, yaw);
                if (last is { } prev)
                {
                    for (int cable = 0; cable < 4; cable++) _wiring[cable] = R(.32f,1.14f);
                    if (!renewed) Wires(prev, pole);
                }
                if (!renewed) _posts.Add((pole, d, face));
                if (renewed)
                {
                    Vector3 Bend(float a) => pole + Y(6.7f-.465f*(1-Mathf.Cos(a))) + face*(.465f+.465f*Mathf.Sin(a));
                    for (int j = 0; j < 8; j++)
                        _m.Beam(Bend(j*Mathf.Pi/8),Bend((j+1)*Mathf.Pi/8),.079f,Ink,1);
                    _m.Drum(pole+Y(6.13f)+face*.465f,.24f,.21f,Ink);
                    _m.Ball(pole+Y(5.93f)+face*.465f,new(.37f,.4f,.37f),White,1,Finish.Lamp);
                }
                if (dir > 0 && pole.X < -390 && _random.Next(3) != 0)
                    StringLine(pole + Y(6.3f), pole + Y(6.1f) + face * (road.Width + 3.75f), 1.2f, true, renewed);
                last = pole;
            }
            float cursor = 9;
            while (cursor < len - 11)
            {
                bool old = mid.X < -397;
                float width = old ? R(5.2f, 9.1f) : R(8, 13), depth = old ? 8 : 11;
                float along = cursor + width / 2;
                cursor += width + R(.02f, .46f);
                var p = road.A + d * along + across * (edge + 2.1f + depth / 2);
                if (Reserved(p) || Roads.Any(r => r != road && r.Distance(p) < r.Width / 2 + depth * .7f)
                    || _plots.Exists(q => q.DistanceSquaredTo(p) < 30)) continue;
                // The backs of these three houses form the west court passage.
                if (road.A == Chittadhar && road.B == Ason && dir == 1 && len - along < 34) continue;
                _plots.Add(p);
                // Step adjacent houses independently. Keep each storey plumb and put
                // the sill above the high end of its walk, extending into the rear lot.
                var front = p + face * (depth / 2);
                var half = d * (width / 2);
                p.Y = Math.Max(Grade.Height(front), Math.Max(Grade.Height(front - half), Grade.Height(front + half)));
                _m.Sill = p.Y;
                // The last Kanti plot backs onto Asan Handloom at an angle.
                // Keep the front and the plot centre used to seed both houses.
                float setback = road.A == Kanti && road.B == Thamel && dir < 0 && len - along < 19 ? 3.65f : 0;
                // Mountain Tea meets two back walls on the diagonal. Keep its
                // doorway centred and finish the two returns with brick piers.
                if (road.A == Thamel && road.B == Chittadhar && dir < 0 && along is > 38 and < 44 && width > 5.4f)
                {
                    float pier = (width - 5.4f) / 2;
                    foreach (int end in new[] { -1, 1 })
                        _m.Box(front + d * (end * (2.7f + pier / 2)) + across * 2 + Y(p.Y + 1.50f),
                            new(pier, 3.08f, 4), Red, angle, Finish.Brick, 0, true);
                    width = 5.4f;
                }
                House(p, width, depth, angle, old, road.Width, setback);
                _m.Sill = 0;
            }
        }
    }

    private void House(Vector3 p, float w, float depth, float angle, bool old, float road, float setback = 0)
    {
        // Keep the plot and stock streams aligned through the last named shop.
        // Consume legacy draws even where a landmark approach now cuts a lane.
        _random.Next(3, old ? 6 : 8);
        _random.Next(old ? 6 : 10);
        var banner = _banners[_random.Next(5)];
        if (old)
        {
            if (_detail.Next(5) >= 3) _detail.Next(3, 10);
        }
        else _random.Next(3);
        _random.Next(3);
        bool signed = old || _random.Next(4) == 0;
        int slot = signed ? _random.Next(StreetNames.Length) : -1;
        var flat = p with { Y = 0 };
        var district = CityArchitecture.At(p.X, p.Z);
        var plan = CityArchitecture.Plan(district, Mathf.RoundToInt(p.X), Mathf.RoundToInt(p.Z), w);
        if (SacredReserve(flat) || Civic.Reserved(flat) || Kathmandu.Asan.Plan.Taken(flat)) return;
        // Narrow breaks expose the surviving party walls. Never remove an old-town shop.
        if (!old && !signed && (district == District.Bhaktapur && plan.Detail%2 == 0 ||
            plan.Detail%29 == 0)) return;

        var normal = Vector3.Back.Rotated(Vector3.Up, angle);
        var front = p + normal * (depth*.5f);
        if (old)
        {
            Footing(p, w, depth, angle);
            var house = new HouseKit(_parts, _m, plan, front, w, depth, angle, true) { Eaved = district == District.Indra };
            var dressing = Frontage(p, w, depth, angle, old, house.Lip, banner, slot, house.At);
            if (dressing == Dressing.Bare)
                house.Signs = ShopsUnder(house, district, road, Array.IndexOf(StreetNames, Fronts[^1].Sign), new(plan.Detail));
            Lay(house, dressing == Dressing.Room, dressing == Dressing.Display);
            _built.Add(plan);
            return;
        }
        // The dressing's random stream still runs its course here, unseen: later streets depend on it.
        _m.Mute = true;
        Frontage(p, w, depth, angle, old, .63f, banner, slot, (x,y,z) => front + new Vector3(x,y,z).Rotated(Vector3.Up,angle));
        _m.Mute = false;
        int first = signed ? Array.IndexOf(StreetNames, Fronts[^1].Sign) : -1;
        // The ring round the stupa takes this ground, and faces the other way.
        if (Lots.Outside(new(p.X, p.Z, w / 2, depth / 2, angle, 0), Stupa.X, Stupa.Z) < BoudhaPlan.Backs + .5f) return;
        Newer(p, w, depth, angle, plan, first, road, setback);
    }

    // The stone that houses stand on. It is laid as they are raised, because a later house may still take an earlier one's place.
    private readonly List<(Vector3 At, Lot Under, float Sill)> _footings = [];
    private void Footing(Vector3 p, float w, float depth, float angle) =>
        _footings.Add((p, new(p.X, p.Z, w / 2, depth / 2, angle, 0), _m.Sill));

    private void StringLine(Vector3 a, Vector3 b, float sag, bool flags, bool hidden = false)
    {
        int n = flags ? (int)(a.DistanceTo(b) / .58f) : 6;
        Vector3 last = a;
        for (int i = 1; i <= n; i++)
        {
            float t = (float)i / n;
            var p = a.Lerp(b, t) - Y(4 * sag * t * (1 - t));
            if (!hidden) _m.Beam(last, p, .027f, Ink);
            if (flags)
            {
                var basis = Basis.LookingAt(p - last, Vector3.Up).Rotated((p - last).Normalized(), R(-.36f, .42f));
                if (!hidden) _m.Add(_flag, (last + p) / 2 - basis.Y * .25f, new(.018f, .51f, .47f), _banners[i % 5], basis, Finish.Paint, 1);
            }
            last = p;
        }
    }
    private readonly BoxMesh _flag = new();

    private void Tree(Vector3 p, Vector3 along = default)
    {
        _trees.Add(p);
        float h = R(4, 8);
        // Only the two rows placed by AirportHall. Keep the same wall and city seed below.
        bool approach = (p.Z is 130 or 170) && (p.X is 600 or 611 or 622 or 633 or 644);
        if (approach)
        {
            int slot = (int)(p.X - 600) / 11 + (p.Z == 170 ? 5 : 0);
            using var generator = (GodotObject)GD.Load<GDScript>("res://src/Kathmandu/ApproachTree.gd").New();
            var tree = generator.Call("build", slot, _streetRange).As<Node3D>();
            tree.Position = p + Y(_m.Offset);
            _root.AddChild(tree);
        }
        else _m.Plant(p, h, along: along);
        _m.Wall(p + Y(1.5f), new(.34f, 3, .34f));
        // Seven former crown clusters took seven draws each. Keep every subsequent
        // shop, wire, plot and street obstacle in the same place.
        for (int i = 0; i < 49; i++) _random.NextSingle();
    }
}
