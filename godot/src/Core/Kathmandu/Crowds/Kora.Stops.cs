using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>What one stops for: what stands in the square, a niche of the wheel wall, and room to talk, to look in at a window
/// or to take a picture.</summary>
internal enum Reason { Lamps, Shrine, Figurines, Shop, Bench, GreatWheel, Wheel, Talk, Window, Photo }

/// <summary>A place to stop at: where each one stands, what they look at, and who is there.</summary>
internal sealed class Halt(Reason reason, Vector2[] spots, Vector2 look, float high)
{
    internal readonly Reason Reason = reason;
    internal readonly Vector2[] Spots = spots;
    internal readonly Vector2 Look = look, Middle = spots.Aggregate(Vector2.Zero, (a, b) => a + b) / spots.Length;
    internal readonly float High = high;
    internal readonly Soul?[] Who = new Soul?[spots.Length];
    /// <summary>Between the wheel wall and the stupa, where one comes by the way in on the north side.</summary>
    internal readonly bool Within = BoudhaPlan.FromWall(look.X, look.Y) < -1 && BoudhaPlan.FromWall(spots[0].X, spots[0].Y) < 0;
}

internal sealed partial class Kora
{
    /// <summary>From the wall's face to one who stands before its wheels and sets them turning.</summary>
    internal const float Before = .5f;

    private readonly List<Halt> _halts = [];
    internal IReadOnlyList<Halt> All => _halts;

    // Things to keep clear of: which way along the ring, how far out, and half their size.
    private static readonly (float Sin, float Cos, float Out, float Wide, float Deep)[] Solids =
    [
        .. BoudhaSquare.Racks.Select(s => Solid(s, BoudhaSquare.RackOut, 1.2f, .33f)), .. BoudhaSquare.Statues.Concat(BoudhaSquare.Goods.Select(g => g.At)).Select(s => Solid(s, BoudhaSquare.TableOut, 1.05f, .46f)),
        .. BoudhaSquare.Benches.Select(s => Solid(s, BoudhaSquare.BenchOut, .83f, .22f)), Solid(BoudhaSquare.LampHut, BoudhaSquare.LampHutOut, 1.55f, .75f)
    ];

    private static (float, float, float, float, float) Solid(float slot, float far, float wide, float deep) => (Sin(slot * BoudhaSquare.House), Cos(slot * BoudhaSquare.House), far, wide, deep);

    // The way from the nearest of them to a place, no longer than a metre.
    private static Vector2 Off(Vector2 at)
    {
        var least = new Vector2(1, 0);
        if (at.LengthSquared() < 54 * 54) return least;
        foreach (var (sin, cos, far, wide, deep) in Solids)
        {
            float x = at.X * cos - at.Y * sin, y = at.X * sin + at.Y * cos - far;
            if (Abs(x) > wide + 1 || Abs(y) > deep + 1) continue;
            x = CopySign(Max(0, Abs(x) - wide), x);
            y = CopySign(Max(0, Abs(y) - deep), y);
            if (x * x + y * y < least.LengthSquared()) least = new(x * cos + y * sin, y * cos - x * sin);
        }
        return least;
    }

    /// <summary>Whether there is room for a body somewhere on the square, by the plan: off the wall, the houses, the lanes and what
    /// stands there.</summary>
    internal static bool Open(Vector2 at, float room)
    {
        if (BoudhaPlan.FromWall(at.X, at.Y) < room + .08f || BoudhaPlan.OnLane(at.X, at.Y, room + .3f)) return false;
        float far = at.Length(), slot = Atan2(at.X, at.Y) / BoudhaSquare.House, off = (slot - Round(slot)) * BoudhaSquare.House;
        // Before the houses there are doorsteps.
        return far * Cos(off) <= BoudhaPlan.Fronts - .3f - room && Off(at).Length() >= room;
    }

    private void Halts(Func<Vector2, float, bool> free)
    {
        foreach (var place in BoudhaSquare.Places)
        {
            // Behind the hearths by the way in there is little room to come and go.
            if (place.Z > -BoudhaPlan.Wall && place.Z < -40 && Abs(place.X) < 20 && Abs(place.X) > 9.6f) continue;
            Vector2 look = new(place.LookX, place.LookZ), out_ = Vector2.Normalize(look), way = new(out_.Y, -out_.X);
            Vector2[] spots = [.. Enumerable.Range(0, place.Room).Select(i => place.Spot(i) is var (x, z) ? new Vector2(x, z) : default)];
            bool near = (spots[0] - look).Length() < 1.6f;
            var reason = place.Kind switch
            {
                // The lamps in the hut are out of reach.
                PlaceKind.Lamps => near ? Reason.Lamps : Reason.Shrine, PlaceKind.Shrine => Reason.Shrine, PlaceKind.Figurines => Reason.Figurines, PlaceKind.Bench => Reason.Bench, PlaceKind.Wheels => Reason.GreatWheel, _ => Reason.Shop
            };
            // So that a hand comes down between two lamps' middles, whichever of the places it is.
            if (reason == Reason.Lamps) for (int i = 0; i < spots.Length; i++) spots[i] -= way * (Vector2.Dot(spots[i] - look, way) is var x ? x - Round(x / .138f) * .138f : 0);
            if (reason != Reason.Bench && !spots.All(s => free(s, .15f))) continue;
            _halts.Add(new(reason, spots, look, place.LookHigh));
        }
        // Before a niche of the wheel wall, on every side but the one with the way in.
        for (int side = 0; side < BoudhaPlan.Sides; side++)
            foreach (int bay in (ReadOnlySpan<int>)[1, 4, 6])
            {
                if (side == BoudhaPlan.North) continue;
                var (sin, cos) = SinCos(side * Tau / BoudhaPlan.Sides);
                float along = (bay - (BoudhaPlan.Bays - 1) / 2f) * BoudhaPlan.Bay;
                Vector2 out_ = new(sin, cos), way = new(cos, -sin);
                _halts.Add(new(Reason.Wheel, [out_ * (BoudhaPlan.Wall + Before) + way * along], out_ * (BoudhaPlan.Wall - .3f) + way * along, 1.25f));
            }
        // Where nothing else is, by turns: a company in talk, somebody at a window, a picture of the stupa.
        float last = -9;
        int turn = 0;
        for (float slot = .6f; slot < BoudhaPlan.Houses; slot += .05f)
        {
            var (sin, cos) = SinCos(slot * BoudhaSquare.House);
            Vector2 out_ = new(sin, cos), way = new(cos, -sin);
            var reason = (turn % 5) switch { 1 or 3 => Reason.Window, 4 => Reason.Photo, _ => Reason.Talk };
            float wide = reason == Reason.Talk ? 1.25f : .75f;
            if ((slot - last) * BoudhaSquare.House * BoudhaPlan.Fronts < wide + 1.35f) continue;
            float far = reason switch { Reason.Talk => 55.95f, Reason.Window => 56.5f, _ => 55.35f }, room = reason == Reason.Talk ? .95f : .3f;
            bool Fits(Vector2 at, float r) => Open(at, r) && free(at, r);
            if (reason == Reason.Talk)
            {
                var middle = out_ * far;
                if (!Fits(middle, room)) continue;
                _halts.Add(new(reason, [middle, middle, middle, middle], middle, 1.52f));
            }
            else
            {
                Vector2[] spots = [out_ * far - way * .36f, out_ * far + way * .36f];
                // In at a window one looks where there is one: not before a door, which is in the middle of a house.
                // Nor behind a bench: one goes there and comes away straight from the path.
                if (reason == Reason.Window && Abs(slot - Round(slot)) < .17f || !spots.All(s => Fits(s, room) && Enumerable.Range(1, 6).All(i => Open(s - out_ * (.3f * i), room)))) continue;
                _halts.Add(reason == Reason.Window ? new(reason, spots, out_ * (BoudhaPlan.Fronts + .4f), 1.35f) : new(reason, spots, default, 20));
            }
            (last, turn) = (slot, turn + 1);
        }
    }

    // What draws whom.
    private static float Draws(Caller who, Reason what) => (who, what) switch
    {
        (Caller.Devout, Reason.Wheel or Reason.Lamps) => 3, (Caller.Devout, Reason.Shrine) => 2.6f, (Caller.Devout, Reason.GreatWheel) => 2, (Caller.Devout, Reason.Figurines) => 1.2f, (Caller.Devout, Reason.Talk) => 1, (Caller.Devout, Reason.Bench) => .5f,
        (Caller.Elder, Reason.Bench) => 4, (Caller.Elder, Reason.Wheel) => 2.6f, (Caller.Elder, Reason.Lamps or Reason.Shrine) => 2, (Caller.Elder, Reason.Talk) => 2.5f, (Caller.Elder, Reason.GreatWheel) => 1.5f,
        (Caller.Monk, Reason.Talk) => 3, (Caller.Monk, Reason.Lamps) => 2, (Caller.Monk, Reason.Wheel or Reason.Window or Reason.Shrine) => 1,
        (Caller.Tourist, Reason.Photo) => 4, (Caller.Tourist, Reason.Figurines) => 2.6f, (Caller.Tourist, Reason.Shop) => 2.2f, (Caller.Tourist, Reason.Window or Reason.Talk) => 1.4f, (Caller.Tourist, Reason.Bench) => 1, (Caller.Tourist, Reason.Lamps) => .6f,
        (Caller.Pupil, Reason.Talk) => 1.5f, (Caller.Pupil, Reason.Window) => 1,
        (Caller.Local, Reason.Talk) => 3, (Caller.Local, Reason.Shop) => 2.4f, (Caller.Local, Reason.Window) => 1.8f, (Caller.Local, Reason.Wheel) => 1.4f, (Caller.Local, Reason.Figurines or Reason.Lamps or Reason.Bench) => 1.2f, (Caller.Local, Reason.Shrine) => .8f, (Caller.Local, Reason.Photo) => .5f,
        _ => 0
    };

    /// <summary>Metres to walk from one place on the way round to where another one is, clockwise.</summary>
    internal static float Along(Vector2 from, Vector2 to)
    {
        float turn = (Atan2(from.X, from.Y) - Atan2(to.X, to.Y)) % Tau;
        return (turn < 0 ? turn + Tau : turn) * BoudhaPlan.Kora;
    }

    // Something to stop for on the next stretch of the way, with room for all of them.
    private Halt? Find(Party party, float from, float to)
    {
        var at = party.Souls[0].At;
        int size = party.Souls.Length;
        float sum = 0;
        Halt? found = null;
        bool full = party.Souls.Any(s => s.Token != Token.None);
        foreach (var halt in _halts)
        {
            float likely = Draws(party.Caller, halt.Reason);
            // Nobody puts the beads away for it.
            if (full && halt.Reason is (Reason.Lamps or Reason.Wheel or Reason.GreatWheel or Reason.Bench or Reason.Photo)) continue;
            if (likely <= 0 || halt.Who.Count(w => w is null) < size || halt.Reason == Reason.Talk && (size < 2 || halt.Who.Any(w => w is not null))) continue;
            // A stranger's place at a niche of the wall or on a bench is taken in part only when there is nothing else.
            if (Along(at, halt.Middle) is var ahead && (ahead < from || ahead > to)) continue;
            // The walls' niches are many, the others few.
            sum += likely *= halt.Reason switch { Reason.Wheel => .18f, Reason.Talk or Reason.Window or Reason.Photo => .3f, _ => 1 };
            if (_dice.NextSingle() * sum < likely) found = halt;
        }
        return found;
    }

    private void Take(Party party, Halt halt)
    {
        party.Stage = Stage.Stop;
        party.Stay = halt.Reason switch
        {
            Reason.Bench => Roll(60, 240), Reason.Talk => Roll(35, 150), Reason.Lamps or Reason.Shrine => Roll(16, 42), Reason.Shop or Reason.Figurines => Roll(12, 50), Reason.Photo => Roll(14, 34), Reason.GreatWheel => Roll(12, 30), _ => Roll(9, 26)
        };
        party.Shared = false;
        if (halt.Reason == Reason.Talk) Circle(halt, party.Souls.Length, Atan2(halt.Middle.X, halt.Middle.Y));
        var open = Enumerable.Range(0, halt.Reason == Reason.Talk ? party.Souls.Length : halt.Spots.Length).Where(i => halt.Who[i] is null).ToList();
        foreach (var s in party.Souls)
        {
            int at = open[^1];
            open.Remove(at);
            (s.Halt, s.Spot, halt.Who[at], s.Leg, s.Wait) = (halt, at, s, 0, 0);
            s.Way = halt.Within ? [new(GateIn, -BoudhaPlan.Wall - 1.5f), new(GateIn, -BoudhaPlan.Wall + BoudhaPlan.Thick + 1.5f), new(halt.Spots[at].X + .3f, Court)] : [];
        }
    }

    // Round the middle of a talk as near as people like to stand to those they know.
    private static void Circle(Halt halt, int size, float first)
    {
        float wide = size switch { 2 => .44f, 3 => .56f, _ => .66f };
        for (int i = 0; i < size; i++) halt.Spots[i] = halt.Middle + Body.Ahead(first + Tau * i / size) * wide;
    }

    // Once they are nearly there the places are shared out so that nobody has to cross another's way, and a circle of talk is
    // turned to suit.
    private void Share(Party party, Halt halt)
    {
        party.Shared = true;
        int size = party.Souls.Length;
        int[] best = new int[size], tried = new int[size];
        float least = float.MaxValue;
        bool talk = halt.Reason == Reason.Talk;
        float turned = 0, start = Roll(0, 1);
        for (int turn = 0; turn < (talk ? 9 : 1); turn++)
        {
            float first = (turn + start) * Tau / size / 9;
            if (talk) Circle(halt, size, first);
            Try(0, 0, 0);

            void Try(int who, int taken, float sum)
            {
                if (sum >= least) return;
                if (who == size) { (least, turned) = (sum, first); tried.CopyTo(best, 0); return; }
                for (int i = 0; i < (talk ? size : halt.Spots.Length); i++)
                {
                    if ((taken & 1 << i) != 0 || halt.Who[i] is { } o && o.Party != party) continue;
                    tried[who] = i;
                    Try(who + 1, taken | 1 << i, sum + (halt.Spots[i] - party.Souls[who].At).LengthSquared());
                }
            }
        }
        if (talk) Circle(halt, size, turned);
        for (int i = 0; i < halt.Who.Length; i++) if (halt.Who[i]?.Party == party) halt.Who[i] = null;
        for (int i = 0; i < size; i++) (party.Souls[i].Spot, halt.Who[best[i]], party.Souls[i].Stuck) = (best[i], party.Souls[i], 0);
    }

    // In by the way through the wall on its one side and out on the other, both on their left, and along the court behind it.
    private const float GateIn = .8f, GateOut = -.8f, Court = -44.7f;

    // Straight into their places, for a crowd that is found there.
    private static void Land(Soul s)
    {
        var halt = s.Halt!;
        (s.At, s.Way, s.There) = (halt.Spots[s.Spot], [], true);
        s.Sat = halt.Reason == Reason.Bench ? 1 : 0;
        s.Yaw = Body.Heading(Looks(s) - s.At);
    }

    // What they turn to at their place.
    private static Vector2 Looks(Soul s) => s.Halt is not { } halt ? s.At + Body.Ahead(s.Yaw) : halt.Reason is Reason.Talk or Reason.Lamps or Reason.Shrine or Reason.Bench or Reason.Photo ? halt.Look
        : halt.Look + halt.Spots[s.Spot] - halt.Middle;

    private void Leave(Soul s)
    {
        if (s.Halt is not { } halt) return;
        halt.Who[s.Spot] = null;
        s.Way = halt.Within ? [new(halt.Spots[s.Spot].X - .3f, Court), new(GateOut, -BoudhaPlan.Wall + BoudhaPlan.Thick + 1.5f), new(GateOut, -BoudhaPlan.Wall - 1.8f)] : [];
        (s.Halt, s.Leg, s.There) = (null, 0, false);
    }

    // ------------------------------------------------------------------ what they do

    /// <summary>What somebody is at where they stand.</summary>
    private static Deed At(Halt halt) => halt.Reason switch
    {
        Reason.Talk => Deed.Talk, Reason.Bench => Deed.Sit, Reason.Lamps => Deed.Light, Reason.Shrine => Deed.Pray, Reason.GreatWheel or Reason.Wheel => Deed.Spin, Reason.Photo => Deed.Photo, _ => Deed.Browse
    };

    // One speaks, and the others look at them. On the way round it comes and goes, standing together there are few pauses.
    private void Converse(Party party, float dt)
    {
        // Whoever has the player before them has the word.
        if (party.Souls.FirstOrDefault(s => s.Hears > 0) is { } host) (party.Speaker, party.Turn) = (host.Place, Max(party.Turn, .6f));
        else if (party.Souls.Length < 2) party.Speaker = -1;
        if (party.Souls.Length < 2) { party.Souls[0].Tells = party.Speaker == 0; return; }
        bool together = party.Stage == Stage.Stop && party.Souls.All(s => s.There);
        if ((party.Turn -= dt) <= 0)
        {
            bool talk = party.Stage != Stage.Stop || together && party.Souls[0].Halt!.Reason is Reason.Talk or Reason.Bench;
            int was = party.Speaker;
            if (!talk || was >= 0 && Chance(together ? .15f : .45f)) (party.Speaker, party.Turn) = (-1, together ? Roll(.8f, 2.5f) : Roll(4, 16));
            else
            {
                do party.Speaker = _dice.Next(party.Souls.Length); while (party.Speaker == was);
                party.Turn = Roll(2.4f, 7.5f);
            }
        }
        foreach (var s in party.Souls) s.Tells = party.Speaker == s.Place;
    }
}
