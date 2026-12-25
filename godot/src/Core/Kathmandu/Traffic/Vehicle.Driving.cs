using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

internal sealed partial class Vehicle
{
    /// <summary>Something near, laid out along the way this driver is going: how far ahead of the front axle it begins
    /// and ends, between which offsets, and how it moves.</summary>
    private struct Sight
    {
        internal float From, To, Right, Left, Mid, Ahead, Across;
        /// <summary>How far its nearer half reaches to the sides: less than all of it when it stands aslant.</summary>
        internal float Righter, Lefter;
        internal Vehicle? Vehicle;
        /// <summary>It won't move on by itself, so go round it.</summary>
        internal bool Still, Soft;
        internal Footprint Box;
        internal Vector2 Going;
        internal readonly bool Beside(Machine m) => From < m.Nose + .15f && To > -m.Wheelbase - m.Tail - .15f;
    }

    // One driver looks at a time.
    [ThreadStatic] private static List<Sight>? _shared;
    private static List<Sight> Sights => _shared ??= [];

    private float Here => Crossing ? _ease : Left;
    private float There => Crossing ? 0 : Line;
    private int _aimed = -1;
    private float _aim, _settled;

    private (float Along, float Left, Vector2 Way) Locate(Vector2 p)
    {
        float before, lane = 0;
        if (!Crossing)
        {
            var (s, left) = Way.Local(p);
            if (Pass == null || s <= Way.End) return (s - S, left, Way.Along);
            before = Way.End - S;
            lane = Pass.In;
        }
        else before = -S;
        var track = Pass!.Track;
        var (t, off) = track.Local(p, Crossing ? S - 12 : 0);
        if (t <= track.Length) return (before + t, lane + off, track.Way(t));
        var to = Pass.Turn.To;
        var (on, side) = to.Local(p);
        return (before + track.Length + on - to.Start, lane + side - Pass.Out, to.Along);
    }

    private void Add(Footprint box, Vector2 going, Vehicle? vehicle, bool still, bool soft)
    {
        var (mid, _, way) = Locate(box.Middle);
        Span<Vector2> points = stackalloc Vector2[8];
        box.Outline(points);
        var sight = new Sight { From = 1e9f, To = -1e9f, Right = 1e9f, Left = -1e9f, Righter = 1e9f, Lefter = -1e9f, Mid = mid, Vehicle = vehicle, Still = still, Soft = soft, Box = box, Going = going };
        float reach = box.Reach + 1.5f;
        foreach (var p in points)
        {
            var (along, left, _) = Locate(p);
            // A corner that lies on another part of the way than the rest of it says nothing.
            if (MathF.Abs(along - mid) > reach) continue;
            sight.From = Math.Min(sight.From, along);
            sight.To = Math.Max(sight.To, along);
            sight.Right = Math.Min(sight.Right, left);
            sight.Left = Math.Max(sight.Left, left);
            if (along > mid + box.Wide) continue;
            sight.Righter = Math.Min(sight.Righter, left);
            sight.Lefter = Math.Max(sight.Lefter, left);
        }
        if (sight.To < sight.From) return;
        sight.Ahead = Vector2.Dot(going, way);
        sight.Across = Vector2.Dot(going, new Vector2(way.Y, -way.X));
        Sights.Add(sight);
    }

    private void Look(CityTraffic city)
    {
        Sights.Clear();
        float reach = Math.Min(48, 13 + Speed * 3.4f);
        var middle = Front + Heading * (reach / 2 - 3);
        foreach (var other in city.Near(middle, reach / 2 + 7))
            if (other != this) Add(other.Box, other.Velocity, other, other.Dwell > 0 || other.Backing > 0, false);
        foreach (var passer in city.Passers)
            // Whoever is beside the door already drives on, and the next one leaves it room.
            if (Vector2.DistanceSquared(passer.Box.Middle, middle) < (reach / 2 + 7) * (reach / 2 + 7) && (passer.Kind != PasserKind.Door || Box.Into(passer.Box) < 0))
                // An animal that rests there is driven round like anything else that stays where it is.
                Add(passer.Box, passer.Going, null, passer.Going.LengthSquared() < .04f, passer.Kind is not (PasserKind.Car or PasserKind.Door) && !passer.Rests);
        void Fixed(Way way, float before, float lane)
        {
            foreach (var f in way.Fixtures)
                if (f.To + before > -8 && f.From + before < reach)
                    Sights.Add(new() { From = f.From + before, To = f.To + before, Mid = (f.From + f.To) / 2 + before, Right = f.Right + lane, Left = f.Left + lane, Righter = f.Right + lane, Lefter = f.Left + lane, Still = true, Box = way.Box(f) });
        }
        if (!Crossing) Fixed(Way, -S, 0);
        if (Pass != null)
            Fixed(Pass.Turn.To, (Crossing ? -S : Way.End - S) + Pass.Track.Length - Pass.Turn.To.Start, (Crossing ? 0 : Pass.In) - Pass.Out);
    }

    /// <summary>Where the front bumper waits when it isn't its turn. Those on two wheels wait in front of the rest.</summary>
    internal float Halt => Way.End - (Machine.Slight || Way.To.Bend ? .15f : 2.7f);

    // The kerb a vehicle has pulled up at, or is about to: how far to it, if there's one ahead.
    private float? Kerb()
    {
        if (Crossing || Pass != null || Dwell > 0) return null;
        if (Next == null && Goal - S > -1.5f) return Goal - S;
        if (!Machine.Service) return null;
        foreach (float at in Way.Stops)
            if (at - S > -1.5f && at > _served + 5 && at - S < 60) return at - S;
        return null;
    }

    private float _served = -100;

    /// <summary>A new route: look again for the best place to be on this street.</summary>
    internal void Aim() => (_aimed, _served) = (-1, _aimed == Leg ? _served : -100);

    private float Wish(CityTraffic city)
    {
        float wish = Way.Limit * Machine.Pace * Driver.Haste * city.Weather;
        if (Machine.Rank == Rank.Bicycle) wish = Math.Min(wish, 10 * Machine.Pace * Driver.Haste);
        return wish;
    }

    private float Habit(float? kerb)
    {
        if (kerb is < 45) return Way.High(Machine);
        if (_aimed != Leg)
        {
            _aimed = Leg;
            float side = Machine.Service || Machine.Rank == Rank.Bicycle || Machine.Name == "Freight" ? .93f : Driver.Side;
            _aim = Way.File(Machine, side);
        }
        var turn = Next == null ? null : Way.To.To(Way, Next);
        if (turn == null || Way.End - S > 70) return _aim;
        float wanted = turn.Left ? Way.File(Machine, .95f) : turn.Right ? Way.File(Machine, Machine.Bike ? .02f : .1f) : _aim;
        return turn.Entry(Machine, wanted);
    }

    // The offset to steer for: the one that gets it furthest in the next few seconds, near the one it likes.
    private void Choose(CityTraffic city, float wish, float habit, float stop, float dt)
    {
        const float soon = 4;
        var m = Machine;
        float low = Way.Low(m), high = Way.High(m), step = m.Bike ? .24f : .3f;
        // Over the middle line only round something that stands there, or on two wheels past something slow.
        float over = low;
        bool begun = Left < low - .3f;
        // This near a junction only for what isn't going to move, after a moment to be sure of it.
        bool sure = _round || begun || Waited > 2.5f;
        if (Way.Back != null && Way.Use != RoadUse.Lane && (Way.End - S > 24 || sure))
        {
            Sight? slow = null;
            // What stands in its own half, whether or not it has begun to go round it, or leaves too little beside it.
            float own = Math.Max(Line, low);
            foreach (var k in Sights)
            {
                float tight = !m.Bike ? .33f + .02f * Speed : k.Still && k.Vehicle == null ? .19f + .02f * Speed : 0;
                if ((k.Mid > 0 || begun && k.To > -m.Wheelbase - m.Tail - 1) && k.From < 26 && k.Right < own + m.Half + tight && k.Left > own - m.Half - tight
                    && (k.Still || begun && k.Vehicle?.Way == Way && k.Ahead < wish * .6f || m.Bike && k.Vehicle is { } o && o.Way == Way && (k.Ahead > .5f || o.Waited > 3 && o.Cause is Cause.Thing or Cause.Passer) && k.Ahead < wish * .6f)) slow = k;
            }
            bool room = slow is { } last && Way.End - S > 24 && last.To < Way.End - S - 14;
            _round = !room && sure && slow is { Still: true, Vehicle: null or { Dwell: > 0 } };
            if ((room || _round) && Oncoming(slow!.Value.To + m.Length + 5, wish)) over = -m.Half - .5f;
        }
        else if (Way.Use == RoadUse.Lane) over = -.4f;
        // Out there already, with something beside it: straight on until it is past.
        if (Boxed) over = Math.Min(over, Left);
        float best = Line, most = -1e9f;
        int n = (int)MathF.Ceiling((high - over) / step);
        float bold = Waited > 3 ? .35f : 1;
        // At a crawl the wheels turn further, and from here it can still slow down to one.
        float agile = Speed < 5 ? Turning(0) : Sharp;
        for (int i = -1; i <= n; i++)
        {
            float y = i < 0 ? Math.Clamp(Line, over, high) : Math.Min(high, over + i * step);
            float gain = wish;
            foreach (var k in Sights)
            {
                if (k.From - m.Nose > stop && Pass == null) continue;
                float room = (m.Bike ? k.Still && k.Vehicle == null ? .18f : .1f : k.Box.Long > 0 && k.Vehicle == null ? .32f : .16f) + .02f * Speed;
                if (k.Ahead < -1) room += .15f;
                if (k.Still) room += Shy;
                float right = k.Right - room, left = k.Left + room;
                if (k.Vehicle is { } o && !o.Crossing && !Crossing && k.Mid > -2)
                {
                    // Where it is going to be, if it is moving over.
                    float shift = (o.Line - o.Left) * (o.Way == Way ? 1 : o.Way == Way.Back ? -1 : 0);
                    right += Math.Min(0, shift);
                    left += Math.Max(0, shift);
                }
                if (k.Soft && !k.Still) (right, left) = (right + Math.Min(0, k.Across * 1.5f) - .2f, left + Math.Max(0, k.Across * 1.5f) + .2f);
                bool there = y - m.Half < left && y + m.Half > right;
                if (k.Beside(m))
                {
                    // Not through what is alongside.
                    bool now = Left - m.Half < left && Left + m.Half > right;
                    float middle = (k.Left + k.Right) / 2;
                    if (now ? (y - middle) * (Left - middle) < 0 || MathF.Abs(y - middle) < MathF.Abs(Left - middle) - .01f
                        : there || (y - Left) * (middle - Left) > 0 && MathF.Abs(y - Left) > MathF.Abs(middle - Left)) gain = -50;
                    continue;
                }
                if (k.Mid > 0)
                {
                    float gap = k.From - m.Nose;
                    if (!there)
                    {
                        // Far enough off to have moved over by then?
                        // One that has begun to go round keeps at it.
                        float reach = Math.Max(0, gap - Lag) * agile + (i < 0 ? .25f : 0), shift = Math.Clamp(y - Left, -reach, reach);
                        if (Left + shift - m.Half >= left || Left + shift + m.Half <= right) continue;
                        // Too close to steer round. Behind something that isn't going anywhere, that takes a step back first.
                        gain = Math.Min(gain, k.Still && Waited > (k.Soft ? 6 : 1.5f) ? 3.2f : Math.Max(0, gap - .3f) / soon - .1f);
                        continue;
                    }
                    // Straight on is no use behind what stays there.
                    gain = Math.Min(gain, sure && k.Still && k.Vehicle is null or { Dwell: > 0 } ? -3 : Math.Max(-1, (gap - Driver.Gap + Math.Max(k.Ahead, -8) * soon) / soon));
                    // It would have to stand on the brake there.
                    float closing = Speed - k.Ahead;
                    if (closing > 0 && closing * closing > 6 * Math.Max(.1f, gap - .3f)) gain -= 12;
                }
                else if (there && MathF.Abs(y - Line) > .25f && !(Left - m.Half < left && Left + m.Half > right))
                {
                    // Somebody behind would have to brake.
                    float gap = -m.Wheelbase - m.Tail - k.To, closing = Math.Max(0, k.Ahead - Speed);
                    float claim = k.Vehicle is { } o2 && o2.Machine.Rank < m.Rank ? .7f : 1;
                    if (gap < (.5f + closing * (1.7f - .7f * Driver.Nerve)) * bold * claim) gain = -50;
                }
            }
            float score = gain - (m.Bike ? .13f : .34f) * MathF.Abs(y - habit) - (m.Bike ? .15f : .3f) * MathF.Abs(y - Line) - (y < low ? .5f + low - y : 0);
            if (score > most) (best, most) = (y, score);
        }
        _settled -= dt;
        // Stay with a choice for a moment, unless it has gone wrong.
        if (MathF.Abs(best - Line) < .02f || _settled > 0 && most > -20 && Speed > 1) return;
        if (MathF.Abs(best - Line) > .8f && Speed > 4.5f) Sound(city, HornReason.Passing, .4f);
        Line = best;
        _settled = m.Bike ? .35f : .9f;
    }

    // The back wheels cut the corner: how much sooner the front ones have to be over for them.
    private float Lag => Machine.Bike ? .2f : .35f * Machine.Wheelbase;

    /// <summary>How much further back it would have to stand to steer out past what is in front.</summary>
    internal float Short;
    /// <summary>How much more room than usual it leaves, after getting stuck beside something.</summary>
    internal float Shy;

    // How far behind something that won't move to stop, for the room to steer out past it.
    private float Berth(in Sight k)
    {
        float right = Here + Machine.Half + .2f - k.Right, left = k.Left + .2f - Here + Machine.Half;
        float shift = Here + left > Way.High(Machine) ? right : Math.Min(right, left);
        return Math.Clamp((shift + Shy) / Turning(0) + .5f + Lag, 1, Machine.Rank == Rank.Heavy ? 16 : 9);
    }

    // Going round something that stands right before the junction.
    private bool _round;

    /// <summary>Over the middle, with something beside it that keeps it from going back to its own half.</summary>
    internal bool Boxed { get; private set; }
    /// <summary>No line leads past what it stands behind.</summary>
    internal bool Walled { get; private set; }
    /// <summary>Then: who stands beside it, on the side it would have to swing out to.</summary>
    internal Vehicle? Hem { get; private set; }

    // Whether the other side is clear for as long as it takes to get past.
    private bool Oncoming(float until, float wish)
    {
        float mine = Math.Max(Speed, Math.Min(4, wish)), time = until / mine + 1.2f - .8f * Driver.Nerve;
        foreach (var o in Way.Back!.Riders)
        {
            if (o.Crossing || o.Left - o.Machine.Half > Machine.Half * 2 + .7f && o.Line - o.Machine.Half > Machine.Half * 2 + .7f) continue;
            float apart = Way.Length - o.S - o.Nose - S;
            if (apart > -2 && apart < until + Math.Max(o.Speed, 2) * time) return false;
        }
        foreach (var pass in Way.To.Passes)
            if (pass.Holder is { } o && pass.Turn.To == Way.Back && Way.End - S < until + 8 * time) return false;
        return true;
    }

    /// <summary>Look round, pick an offset and decide how hard to press which pedal.</summary>
    internal void Think(CityTraffic city, float dt)
    {
        HornAfter -= dt;
        Yield = Math.Max(0, Yield - dt);
        Stay = Math.Max(0, Stay - dt);
        if (Dwell > 0)
        {
            Dwell -= dt;
            (Push, Cause, Blocker) = (Speed > 0 ? -3 : 0, Cause.Kerb, null);
            if (Dwell <= 0) city.Depart(this);
            return;
        }
        Look(city);
        var m = Machine;
        float wish = Wish(city), push = 99;
        (Cause, Blocker, Short, Walled, Hem) = (Cause.None, null, 0, false, null);
        Boxed = !Crossing && Way.Back != null && Left < Way.Low(m) - .3f
            && Sights.Exists(k => k.Still && k.Left > 0 && k.Right < Way.Low(m) + m.Half + .2f && k.From < Way.End - S && k.To > -m.Wheelbase - m.Tail - .5f);
        void Mind(float a, Cause cause, Vehicle? by = null)
        {
            if (a >= push) return;
            (push, Cause, Blocker) = (a, cause, by);
        }
        if (_squeezed)
        {
            // Let it stand for a moment, then try again.
            _squeezed = false;
            Mind(Speed > 0 ? -4 : .4f, Cause.Squeeze, _touched);
        }
        float? kerb = Kerb();
        float line = Crossing ? 1e9f : Halt - S - Nose;
        if (!Crossing)
        {
            if (Pass != null) Line = Pass.In;
            else if (_leaving == null || S > Way.Start + m.Wheelbase)
            {
                if (line > .4f || Speed < .1f) Choose(city, wish, Habit(kerb), Math.Max(line, .5f) + 3, dt);
            }
            wish = Approach(city, wish, line);
        }
        else wish = Math.Min(wish, Pass!.Track.Pace(S));
        if (Pass != null && !Crossing) wish = Math.Min(wish, MathF.Sqrt(MathF.Pow(Pass.Track.Pace(0), 2) + 3.8f * Math.Max(0, Way.End - S)));

        // Unless that one has let this one by, and stands behind it.
        if (Pass != null && Pass.Clear() is { By: { } first } way && !(Waited > 2 && first.Blocker == this))
            Mind(Driver.Follow(Speed, wish, Math.Max(.05f, way.S - (Crossing ? S : S - Way.End)), Math.Max(0, Vector2.Dot(first.Velocity, Heading)), m.Pull, .3f), Cause.Queue, first);

        // What is in front, where it will be by the time its lane is reached.
        foreach (var k in Sights)
        {
            if (k.Mid <= 0 || k.To < 0) continue;
            float gap = k.From - Nose;
            if (Pass == null && !Crossing && gap > line + 3) continue;
            float here = Here, there = There, sharp = Sharp;
            float over = Math.Max(0, k.Still ? gap - Lag : gap) * sharp;
            float y0 = here + Math.Clamp(there - here, -over, over);
            float further = (Math.Max(0, gap) + k.To - k.From + m.Length) * sharp;
            float y1 = here + Math.Clamp(there - here, -further, further);
            float right = 0, left = 0;
            if (k.Soft && !k.Still)
            {
                float time = Math.Min(1.7f, Math.Max(0, gap) / Math.Max(1.5f, Speed)) + .3f;
                right = Math.Min(0, k.Across * time) - .22f;
                left = Math.Max(0, k.Across * time) + .22f;
            }
            float clear = Math.Max(Math.Min(k.Righter - y0, k.Right - y1) + right, Math.Min(y0 - k.Lefter, y1 - k.Left) - left) - m.Half;
            float touch = k.Ahead < -1 ? .14f : .05f + .008f * Speed;
            if (clear < touch)
            {
                var cause = k.Vehicle != null ? Cause.Queue : k.Soft ? Cause.Passer : Cause.Thing;
                if (gap < 0)
                {
                    // Alongside and all but touching: creep past, or wait if it is squarely in the way.
                    if (clear < -.3f) Mind(-4, cause, k.Vehicle);
                    else wish = Math.Min(wish, Math.Max(0, k.Ahead) + .7f);
                    continue;
                }
                float keep = k.Soft ? 1.5f : k.Still ? Berth(k) : Driver.Gap;
                float a = Driver.Follow(Speed, wish, gap, Math.Max(k.Ahead, -9), m.Pull, keep);
                // Nobody sets off for half a step.
                if (Speed < .05f && k.Ahead < .4f && gap < keep + .4f + .7f * Driver.Patience) a = Math.Min(a, 0);
                if (k.Still && !k.Soft) Short = Math.Max(Short, keep + .3f - gap);
                if (k.Still && k.Vehicle == null && a < push) Walled = there - m.Half < k.Left && there + m.Half > k.Right;
                Mind(a, cause, k.Vehicle);
                if (k.Soft && gap < Speed * 2.4f + 2 && Speed > 2.5f) Sound(city, HornReason.Warning, .6f);
            }
            else if (clear < .55f && gap < Speed * 2 + 3)
            {
                float past = Math.Max(0, k.Ahead) + (m.Bike ? 2.2f : 1.5f) + clear * 8;
                wish = Math.Min(wish, MathF.Sqrt(past * past + 4 * Math.Max(0, gap)));
            }
        }
        _straight = false;
        var close = Ahead();
        if (close is { By.Mid: <= 0 } && !Crossing && Speed < 1.5f && (Vector2.Dot(Heading, Way.Left) > 0 ? Left < Way.High(m) : Left > Way.Low(m) - .3f))
        {
            _straight = true;
            if (Ahead() is not { } still) close = null;
            else if (still.Gap > close.Value.Gap + .2f) close = still;
            else _straight = false;
        }
        if (close is { } near)
        {
            float a = -Speed * Speed / (2 * Math.Max(.05f, near.Gap - .12f));
            if (near.Gap > .4f && Speed < .8f) a = Math.Max(a, Math.Min(.4f, near.Gap - .3f));
            Mind(a, near.By.Vehicle != null ? Cause.Squeeze : near.By.Soft ? Cause.Passer : Cause.Thing, near.By.Vehicle);
        }
        // Whoever it backed for swings out first, unless there is nobody in front.
        if (Stay > 0 && !Crossing && Pass == null && Sights.Exists(k => k.Vehicle is { } o && o.Way == Way && k.Mid > 0 && k.From < Nose + 7)) Mind(Speed > 0 ? -2 : 0, Cause.Queue, Blocker);
        if (kerb is { } to && to < 60)
        {
            // Somebody else stands there. Then it's here, in the road, or on to the next errand.
            bool taken = to < 18 && Speed < .1f && Waited > 3 && Blocker is null or { Dwell: > 0 } && Cause is Cause.Thing or Cause.Squeeze or Cause.Queue;
            // Pull up beside the kerb, or give it up when there's no getting there.
            if (taken || to < 1 && Speed < 1.6f || to < .3f)
            {
                _served = Math.Max(S, S + to);
                if (taken && Next == null) city.Depart(this);
                else if (taken || MathF.Abs(Left - Way.High(m)) < 1.2f || Next == null)
                {
                    city.Arrive(this);
                    Push = -3;
                    return;
                }
            }
            Mind(Driver.Follow(Speed, wish, Math.Max(.05f, to), 0, m.Pull, .1f), Cause.Kerb);
        }
        if (!Crossing && Pass == null && Next != null && line < Speed * 4 + 12)
        {
            float a = Driver.Follow(Speed, wish, Math.Max(.05f, line + .3f), 0, m.Pull, .3f);
            if (Speed < .05f && line < .5f) a = Math.Min(a, 0);
            Mind(a, _refused, Holder);
        }
        Mind(Driver.Follow(Speed, wish, 1e9f, 0, m.Pull), Cause.None);

        // Feet move from one pedal to the other in a moment, faster when it's urgent.
        push = Math.Clamp(push, -7.5f, m.Pull);
        float least = Push - (push < -3.5f ? 45 : 13) * dt, more = Push + 6 * dt;
        Push = Math.Clamp(push, least, Math.Max(more, .3f));
        if (Speed < .1f && push <= .01f) Speed = Push = 0;
        if (Speed < .25f && Cause != Cause.None) Waited += dt;
        else if (Speed > 1.2f) Waited = 0;
        if (Waited > 20 && Cause == Cause.Thing) _lock = true;
        else if (Speed > 3) _lock = false;
        if (Walled && Cause == Cause.Thing && Waited > 2)
            foreach (var k in Sights)
                if (k.Vehicle is { Speed: < .2f, Dwell: <= 0 } o && k.Beside(m) && (Hem == null || MathF.Abs(o.Left - Left) < MathF.Abs(Hem.Left - Left))) Hem = o;
        // Too much room asked for is as bad as too little.
        if (Speed > 4 || Walled && Waited > 2) Shy = 0;
        if (Cause is Cause.Queue or Cause.Exit or Cause.Zones && Waited > 5 + 9 * Driver.Patience && Waited - dt <= 5 + 9 * Driver.Patience)
            Sound(city, HornReason.Impatience, .5f);
    }

    // Whether the bodywork would touch something close by on the way it is steering, how far on, and what.
    private (float Gap, Sight By)? Ahead()
    {
        float reach = Speed * Speed / 4.4f + .7f;
        float front = Nose + reach + .3f, back = -Machine.Wheelbase - Machine.Tail, least = Math.Min(Here, There) - Machine.Half - .6f, most = Math.Max(Here, There) + Machine.Half + .6f;
        Span<int> close = stackalloc int[10];
        int n = 0;
        for (int i = 0; i < Sights.Count && n < close.Length; i++)
            if (Sights[i] is var k && k.Box.Long > 0 && k.From < front && k.To > back && k.Right < most && k.Left > least) close[n++] = i;
        if (n == 0) return null;
        var rear = Rear;
        // Moving over just as it is going to, the wheels turning at the pace they do.
        var (left, drift, before) = (Left, Drift, 0f);
        for (float d = .2f; d <= reach; d += .3f)
        {
            float dt = (d - before) / Math.Max(1, Speed);
            before = d;
            drift = Slew(left, drift, Math.Max(1, Speed), dt);
            left += drift * dt;
            var axle = Axle(S + d, Crossing ? _ease * MathF.Exp(-d / 2.2f) : left);
            rear = axle + Vector2.Normalize(rear - axle) * Machine.Wheelbase;
            var box = Footprint.Of(Machine, axle, rear);
            float time = d / Math.Max(1, Speed);
            for (int i = 0; i < n; i++)
            {
                var k = Sights[close[i]];
                float into = box.Into(k.Box with { Middle = k.Box.Middle + k.Going * time });
                if (into > -.05f && into > Box.Into(k.Box) + 1e-3f) return (d, k);
            }
        }
        return null;
    }

    private Cause _refused = Cause.Line;
    /// <summary>Who has the squares it asked for.</summary>
    internal Vehicle? Holder;

    // Up to the junction: slow down and look, and ask to cross when it could be its turn.
    private float Approach(CityTraffic city, float wish, float line)
    {
        if (Next == null) return wish;
        var node = Way.To;
        var turn = node.To(Way, Next);
        if (Pass == null)
        {
            if (!node.Bend && node.Officer is not { OnDuty: true })
            {
                float look = Way.Use == RoadUse.Main && !turn.Right ? 6.5f : 4;
                wish = Math.Min(wish, MathF.Sqrt(look * look + 3 * Math.Max(0, line)));
                // A bus lets a side street know that it is coming.
                if (Machine.Rank == Rank.Heavy && line is > 8 and < 26 && Speed > 4) Sound(city, HornReason.Presence, .5f);
            }
            if (line > (Boxed ? 1.2f : Speed * 2.6f + 3.5f) || Yield > 0) return wish;
            // First in its file? Then it's between this driver and the rest of the junction.
            foreach (var k in Sights)
                if (k.Vehicle is { Pass: null, Crossing: false } o && o.Way == Way && k.Mid > 0 && k.From > Nose - .3f
                    && k.Right < Line + Machine.Half - .05f && k.Left > Line - Machine.Half + .05f) { (_refused, Holder) = (Cause.Queue, o); return wish; }
            if (city.Clock < _again) return wish;
            _again = city.Clock + (Speed > 1 ? .1f : .3f);
            _refused = city.Ask(this, turn, line);
            if (Pass != null) Line = Pass.In;
        }
        else if (!Crossing && Pass.Age > 5 && Speed < .3f && line > -1)
            // Something keeps it from going after all. Let the others.
            Waive(1);
        if (node.Bend && MathF.Abs(turn.Angle) > .9f && Way.Half < 5 && line is > 6 and < 22) Sound(city, HornReason.Bend, Machine.Rank == Rank.Heavy ? .5f : .2f);
        return wish;
    }

    private float _again;
    /// <summary>What it asks for at the junction, kept while it stands still.</summary>
    internal Pass? Request;
    internal float Requested, Claim;
    /// <summary>The street it last looked round the junction from.</summary>
    internal Way? Looked;
    /// <summary>Which of the turn's lines it tries, and whether to try another.</summary>
    internal int Variant;
    internal bool Other, Held;
    /// <summary>It stands at the line for the policeman, and could go if he called.</summary>
    internal bool Able;
    /// <summary>It stands there, and the street it wants to is full.</summary>
    internal bool Full;

    private void Sound(CityTraffic city, HornReason reason, float likely)
    {
        if (HornAfter > 0) return;
        HornAfter = 5 + 9 * Driver.Patience;
        city.Sound(this, reason, likely * (.6f + .8f * Driver.Nerve));
    }
}
