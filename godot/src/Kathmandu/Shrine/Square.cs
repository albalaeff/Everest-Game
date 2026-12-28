using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>What stands in the square and by the way in, where BoudhaSquare says: niches and shrines with their figures and
/// what is laid before them, the bells, the hut where lamps are lit, benches, the statue makers' tables.</summary>
internal sealed partial class Precinct
{
    // Whom a niche holds, and how the years have dealt with it. No two are alike.
    private readonly record struct Guest(string Who, Coat Coat, float Wear, float Dust);

    private static readonly Guest[] AtCorners =
    [
        new(Figures.Shakya, Coat.Bronze, .35f, .30f), new(Figures.Fearless, Coat.Painted, .30f, .25f), new(Figures.Gilt, Coat.Gilt, .75f, .20f), new(Figures.Amitabha, Coat.Bronze, .55f, .35f),
        new(Figures.Giving, Coat.Painted, .60f, .40f), new(Figures.Teaching, Coat.Clay, .35f, .20f), new(Figures.Shakya, Coat.Gilt, .45f, .45f), new(Figures.Amitabha, Coat.Painted, .40f, .30f)
    ];

    private static readonly Guest[] ByTheTerrace =
    [
        new(Figures.Teaching, Coat.Clay, .45f, .35f), new(Figures.Giving, Coat.Painted, .55f, .45f), new(Figures.Fearless, Coat.Painted, .35f, .30f), new(Figures.Shakya, Coat.Bronze, .60f, .25f),
        new(Figures.Amitabha, Coat.Painted, .50f, .35f), new(Figures.Gilt, Coat.Gilt, .55f, .30f), new(Figures.Giving, Coat.Painted, .30f, .60f), new(Figures.Fearless, Coat.Bronze, .45f, .15f),
        new(Figures.Shakya, Coat.Painted, .70f, .40f), new(Figures.Teaching, Coat.Clay, .65f, .25f)
    ];

    private readonly List<Transform3D> _cups = [];

    private static Transform3D Ring(float slot, float away)
    {
        float bearing = slot * BoudhaSquare.House;
        return new(new Basis(Vector3.Up, bearing + PI), Kit.Way(bearing) * away);
    }

    private void Block(Transform3D place, Vector3 middle, Vector3 size) =>
        _solid.AddChild(new CollisionShape3D { Transform = place * new Transform3D(Basis.Identity, middle), Shape = new BoxShape3D { Size = size } });

    private void Square()
    {
        for (int i = 0; i < BoudhaSquare.Corners.Length; i++)
        {
            float bearing = (BoudhaSquare.Corners[i] + .5f) * Tau / BoudhaPlan.Sides;
            var place = new Transform3D(new Basis(Vector3.Up, bearing), Kit.Way(bearing) * BoudhaSquare.PierOut);
            Seat(AtCorners[i], place * new Vector3(0, BoudhaSquare.NicheSill, -.17f), bearing, .345f, .22f);
            if (i % 3 != 1) Cup(place * new Vector3(.12f, BoudhaSquare.NicheSill, .01f), .9f);
            if (i % 3 == 1) Lay("Incense", place * new Transform3D(Basis.FromScale(Vector3.One * .7f), new(-.115f, BoudhaSquare.NicheSill, -.005f)));
            SetCups();
        }
        // The niches, the shrine and the bells stand against the north face of the first terrace.
        Transform3D Facing(float x, float off = 0) => new(new Basis(Vector3.Up, PI), new(x, 0, -BoudhaPlan.Plinths[0].Out - off));
        for (int i = 0; i < BoudhaSquare.Niches.Length; i++)
        {
            var place = Facing(BoudhaSquare.Niches[i]);
            Put("Niche", place, 14, 45, 260);
            Block(place, new(0, 1.05f, .25f), new(1.1f, 2.1f, .5f));
            Stand(place, .32f, .64f, .32f, .35f, .45f);
            Seat(ByTheTerrace[i], place * new Vector3(0, BoudhaSquare.NicheSill, .31f), PI, .50f, .26f, .004f);
            // Somebody has been to most of them this morning, and to some not. The ledge is narrow: what lies on it keeps clear of
            // the painted frame, 33 cm from the middle, and of the lotus.
            if (i % 5 != 3) Cup(place * new Vector3(.40f, BoudhaSquare.NicheSill, .55f), 1);
            if (i % 5 is 1 or 4) Lay("Plate", place * new Transform3D(new Basis(Vector3.Up, i).Scaled(Vector3.One * .58f), new(-.215f, BoudhaSquare.NicheSill, .522f)));
            if (i % 5 is 0 or 2) Lay("Incense", place * new Transform3D(new Basis(Vector3.Up, i * 2), new(-.235f, BoudhaSquare.NicheSill, .54f)));
            if (i % 4 == 1) Lay("Garland", place * new Transform3D(Basis.Identity, new(0, 1.83f, .51f)));
            if (i % 3 == 1) Lay("Strewn", place * new Transform3D(new Basis(Vector3.Up, i), new(.05f, 0, .95f)));
        }
        SetCups();
        Shrine(Facing(BoudhaSquare.Ajima));
        var bells = Facing(BoudhaSquare.Bells, BoudhaSquare.BellsOut);
        Put("Bells", bells, 14, 45, 260);
        Block(bells, new(0, .23f, 0), new(2.7f, .46f, .75f));
        Stand(bells, 0, 1.36f, .38f, .35f, .45f);
        for (int i = 0; i < 6; i++) Block(bells, new((i / 2 - 1) * .86f + (i % 2 - .5f) * .62f, 1.2f, 0), new(.16f, 1.5f, .16f));

        foreach (float slot in BoudhaSquare.Benches)
        {
            var place = Ring(slot, BoudhaSquare.BenchOut);
            Put("Bench", place, 14, 130);
            Block(place, new(0, BoudhaSquare.Seat / 2, 0), new(1.66f, BoudhaSquare.Seat, .44f));
            Stand(place, 0, .72f, .17f, .32f, .5f);
        }
        var hut = Ring(BoudhaSquare.LampHut, BoudhaSquare.LampHutOut);
        Put("Hut", hut, 16, 50, 200);
        _fires.Rack(hut * new Transform3D(Basis.Identity, new(0, 0, .28f)));
        Block(hut, new(0, .5f, .28f), new(2.4f, 1, .68f));
        Block(hut, new(0, 1.2f, -1.05f), new(3, 2.4f, .1f));
        foreach (int s in new[] { 1, -1 })
        {
            Block(hut, new(s * 1.5f, .6f, -.63f), new(.1f, 1.2f, .84f));
            Block(hut, new(s * 1.5f, 1.2f, .72f), new(.1f, 2.4f, .1f));
        }
        for (int i = 0; i < BoudhaSquare.Statues.Length; i++) Table(Ring(BoudhaSquare.Statues[i], BoudhaSquare.TableOut), i);
        for (int i = 0; i < BoudhaSquare.Goods.Length; i++) Goods(Ring(BoudhaSquare.Goods[i].At, BoudhaSquare.TableOut), BoudhaSquare.Goods[i].Sold, i);
        Hall();
    }

    /// <summary>The tables of goods, and which way they face. Whoever knows how light the day is tells them.</summary>
    internal List<(Node3D Stall, float Yaw)> Stalls { get; } = [];

    private void Goods(Transform3D place, string kind, int first)
    {
        var script = GD.Load<GDScript>("res://src/Kathmandu/SquareTable.gd");
        string table = script.GetScriptConstantMap()["ON"].AsGodotDictionary()[kind].AsString();
        Put(table, place, 9, 30, 160);
        Block(place, new(0, .42f, -.02f), new(BoudhaSquare.TableLong, BoudhaSquare.TableHigh, .92f));
        Stand(place, 0, 1.03f, .45f, .35f, .5f);
        var laid = script.New().As<Node3D>();
        laid.Transform = place;
        laid.Call("build", kind, first);
        _root.AddChild(laid);
        Stalls.Add((laid, place.Basis.GetEuler().Y));
        foreach (var child in laid.GetChildren())
            if (child is MultiMeshInstance3D { VisibilityRangeBegin: 0, Multimesh: { } many } && child.IsInGroup("shop_goods"))
                Rest(many, place, table == "Stall" ? [.70f, .88f] : [.76f]);
    }

    // The shade of whatever rests on a table's steps. What hangs, or lies on something else, has none.
    private void Rest(MultiMesh goods, Transform3D table, ReadOnlySpan<float> steps)
    {
        var whole = goods.Mesh.GetAabb();
        for (int i = 0; i < goods.InstanceCount; i++)
        {
            var one = goods.GetInstanceTransform(i);
            var box = one * whole;
            foreach (float step in steps)
            {
                if (Abs(box.Position.Y - step) > .012f) continue;
                // What stands is turned about its own middle; of what has been laid on its side the box will do.
                bool stands = one.Basis.Y.Normalized().Y > .9f;
                var size = stands ? new(whole.Size.X * one.Basis.X.Length(), whole.Size.Z * one.Basis.Z.Length()) : new Vector2(box.Size.X, box.Size.Z);
                var turn = new Basis(Vector3.Up, stands ? one.Basis.GetEuler().Y : 0);
                _shades.Under(table * new Transform3D(turn, box.GetCenter() with { Y = step }), size * .42f, Mathf.Clamp(box.Size.Y * .35f, .02f, .05f), .5f, .5f);
            }
        }
    }

    // What stands in the room of the great wheel (HouseKit.Hall): the wheel with its bell, and on the shelf behind it three
    // figures with their lamps.
    private void Hall()
    {
        _great.Transform = Ring(BoudhaSquare.WheelRoom, BoudhaSquare.WheelRoomOut);
        _root.AddChild(_great);
        _kit.Put(_great, "GreatWheel", Transform3D.Identity, 14, 45, 160);
        Put("Striker", _great.Transform, 8, 40);
        Pillar(_great.Position, BoudhaSquare.GreatWheel + .1f, 2.6f);
        const float high = Houses.HouseKit.Shelf, back = BoudhaPlan.Fronts + Houses.HouseKit.HallDeep;
        var shelf = Ring(BoudhaSquare.WheelRoom, back) * new Transform3D(Basis.Identity, new(0, high, 0));
        float turn = shelf.Basis.GetEuler().Y;
        _shades.Lit = true;
        Seat(new(Figures.Gilt, Coat.Gilt, .30f, .10f), shelf * new Vector3(0, 0, .17f), turn, .62f, .25f);
        Seat(new(Figures.Teaching, Coat.Bronze, .40f, .15f), shelf * new Vector3(-.62f, 0, .16f), turn, .40f, .26f);
        Seat(new(Figures.Giving, Coat.Painted, .35f, .20f), shelf * new Vector3(.62f, 0, .16f), turn, .42f, .26f);
        Lay("Waters", shelf * new Transform3D(Basis.Identity, new(-.72f, 0, .35f)));
        Lay("Plate", shelf * new Transform3D(new Basis(Vector3.Up, 1), new(1.02f, 0, .22f)));
        Lay("Incense", shelf * new Transform3D(Basis.Identity, new(-1.08f, 0, .18f)));
        foreach (float x in new[] { .30f, .42f, .54f, .66f, .78f }) Cup(shelf * new Vector3(x, 0, .36f), 1);
        SetCups();
        _shades.Lit = false;
        _fires.Glow(shelf * new Vector3(0, .5f, .55f), 3.4f, .55f);
    }

    private readonly Node3D _great = new() { Name = "GreatWheel" };
    private float _angle, _spin, _drive, _push;

    /// <summary>The great wheel has rung its bell, there in the city.</summary>
    internal event Action<Vector3>? Struck;
    /// <summary>Where the great wheel stands in the city, and how fast it turns, in turns a second.</summary>
    internal (Vector3 At, float Speed) Great => (_great.GlobalPosition, _spin / Tau);

    // From before dawn until late somebody comes to its rail again and again, and now and then nobody is there. It is heavy: it
    // gathers speed slowly, and runs on.
    private void Roll(float dt, CityDay day)
    {
        if ((_push -= dt) < 0)
            (_push, _drive) = day.Minute is > 270 and < 1290 && (_drive == 0 || _kit.Roll(0, 1) < .75f) ? (_kit.Roll(3, 9), _kit.Roll(.4f, .85f)) : (_kit.Roll(8, 20), 0);
        _spin = Mathf.Lerp(_spin, _drive, 1 - Exp(-dt / 3));
        float before = _angle;
        _angle += _spin * dt;
        if (Floor(before / Tau) != Floor(_angle / Tau)) Struck?.Invoke(_great.GlobalPosition + Vector3.Up * 2.6f);
        if (_angle > 64 * Tau) _angle -= 64 * Tau;
        // Clockwise seen from above, as the path goes. The peg meets the bell at a full turn.
        _great.Basis = new(Vector3.Up, BoudhaSquare.WheelRoom * BoudhaSquare.House + PI + PI / 2 - _angle);
    }

    private void Lay(string part, Transform3D at)
    {
        Put(part, at, part == "Strewn" ? 5 : 4, 26);
        float size = at.Basis.Scale.X;
        if (part == "Plate") _shades.Under(at, Vector2.One * .11f * size, .05f * size);
        if (part == "Incense") _shades.Under(at, Vector2.One * .052f * size, .045f * size);
        if (part == "Waters")
            for (int i = -3; i <= 3; i++) _shades.Under(at * new Transform3D(Basis.Identity, new(i * .088f, 0, 0)), Vector2.One * .020f, .034f);
    }

    // What stands on the ground, by the middle of its foot and half its size there.
    private void Stand(Transform3D place, float ahead, float wide, float deep, float reach, float dark) =>
        _shades.Under(place * new Transform3D(Basis.Identity, new(0, .003f, ahead)), new(wide, deep), reach, dark, .1f);

    // Edge is how far it is to the edge in front of what it sits on, sunk how deep it sits in that.
    private void Seat(Guest who, Vector3 at, float turn, float high, float edge, float sunk = 0)
    {
        _figures.Put(_root, who.Who, new Figure(at, turn, high, who.Coat, who.Wear, who.Dust));
        Shade(who.Who, at + Vector3.Up * sunk, turn, high, edge);
    }

    private void Shade(string who, Vector3 at, float turn, float high, float edge)
    {
        var foot = _figures.Foot(who);
        var middle = foot.GetCenter() * high;
        var half = foot.Size * high / 2;
        // It ends where the board does.
        float reach = Mathf.Clamp(edge - middle.Y - half.Y, .02f, .34f * high);
        _shades.Under(new Transform3D(new Basis(Vector3.Up, turn), at) * new Transform3D(Basis.Identity, new(middle.X, 0, middle.Y)), half * .94f, reach);
    }

    private void Cup(Vector3 at, float size)
    {
        _cups.Add(new(new Basis(Vector3.Up, at.X * 7), at));
        _shades.Under(new(Basis.Identity, at), Vector2.One * .030f, .026f);
        _fires.Flame(at + Vector3.Up * .093f, size);
    }

    private void SetCups()
    {
        if (_cups.Count > 0) _kit.Many(_root, "Lamp", _cups, null, 9, 34);
        _cups.Clear();
    }

    private void Shrine(Transform3D place)
    {
        Put("Ajima", place, 16, 55, 300);
        Block(place, new(0, .09f, 1.1f), new(2.1f, .18f, 2.2f));
        Stand(place, 1.1f, 1.05f, 1.1f, .4f, .45f);
        Block(place, new(0, 1.3f, .97f), new(1.72f, 2.4f, 1.9f));
        const float sill = .58f, step = .185f;
        _shades.Lit = true;
        Lay("Garland", place * new Transform3D(Basis.FromScale(new(1.15f, 1.5f, 1.2f)), new(0, 1.50f, 1.72f)));
        Lay("Garland", place * new Transform3D(Basis.FromScale(new(1.35f, 1, 1)), new(0, 1.80f, 1.99f)));
        Lay("Plate", place * new Transform3D(new Basis(Vector3.Up, .4f).Scaled(Vector3.One * .8f), new(-.13f, sill, 1.86f)));
        Lay("Waters", place * new Transform3D(Basis.Identity, new(.02f, step, 2.10f)));
        Lay("Incense", place * new Transform3D(Basis.Identity, new(-.62f, step, 2.105f)));
        Lay("Plate", place * new Transform3D(new Basis(Vector3.Up, 2).Scaled(Vector3.One * .55f), new(.60f, step, 2.11f)));
        Lay("Strewn", place * new Transform3D(Basis.Identity, new(.1f, 0, 2.72f)));
        Lay("Strewn", place * new Transform3D(new Basis(Vector3.Up, 2.2f), new(-.5f, 0, 2.55f)));
        foreach (float x in new[] { -.37f, -.27f, .17f, .27f, .37f }) Cup(place * new Vector3(x, sill, 1.95f), 1);
        SetCups();
        _shades.Lit = false;
        _fires.Glow(place * new Vector3(0, 1.2f, 1.6f), 3.5f, .6f);
    }

    // Small ones in front, the largest at the back; each maker has a hand of his own. New work, with little wear yet.
    private void Table(Transform3D place, int maker)
    {
        Put("Table", place, 9, 30, 160);
        Block(place, new(0, .45f, -.02f), new(2, .9f, .92f));
        Stand(place, 0, 1.03f, .45f, .35f, .5f);
        string[] all = [Figures.Shakya, Figures.Gilt, Figures.Amitabha, Figures.Fearless, Figures.Giving, Figures.Teaching];
        var groups = new Dictionary<string, List<Figure>>();
        foreach (var (step, count, high, y, z) in new[] { (0, 6, .165f, .62f, .27f), (1, 5, .235f, .80f, -.05f), (2, 3, .37f, .98f, -.335f) })
            for (int i = 0; i < count; i++)
            {
                int n = maker * 5 + step * 7 + i * (step == 0 ? 1 : 5);
                string who = all[n % all.Length];
                float size = high * (1 + .16f * Sin(n * 2.4f)), x = (i - (count - 1) / 2f) * (step == 2 ? .60f : 1.8f / count) + .02f * Sin(n * 5.1f);
                var coat = ((n * 7 + step) % 5) switch { 0 or 3 => Coat.Gilt, 1 => maker == 1 ? Coat.Painted : Coat.Bronze, _ => maker == 2 ? Coat.Gilt : Coat.Bronze };
                if (who == Figures.Teaching && step == 0) coat = Coat.Bronze;
                // What is made to be painted is not gilded. It is sold in its own colours, or as a bronze.
                if (coat == Coat.Gilt && who is Figures.Fearless or Figures.Giving or Figures.Teaching) coat = Coat.Painted;
                var at = place * new Vector3(x, y, z + .02f * Sin(n * 3.3f));
                float wear = (coat == Coat.Painted ? .4f : 1) * (.10f + .22f * Abs(Sin(n * 1.3f)));
                float turn = place.Basis.GetEuler().Y + .22f * Sin(n * 4.7f);
                Shade(who, at, turn, size, .13f);
                (groups.TryGetValue(who + step, out var group) ? group : groups[who + step] = []).Add(new(at, turn, size, coat, wear, .06f));
            }
        foreach (var (key, group) in groups) _figures.Put(_root, key[..^1], group.ToArray());
    }
}
