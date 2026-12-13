using System;
using System.Collections.Generic;

namespace Everest.Core.Climbers;

/// <summary>
/// A climber walking the route in their own prints (#403), as a body walks: today's gait, which
/// Albalaeff found robotic, has the hips sway and roll away from the foot they stand on, the feet
/// flat until they're in the air, no time with both feet down and the arms a quarter of a stride
/// early. Here each boot comes down heel first on its print, rolls flat onto it and stays put while
/// the body goes over it, then its heel lifts, the knee bending, and it rolls off its toe (a stiff
/// boot's front points), swings through low over the snow, quick at first and slowing, and comes
/// down heel first on its next print; both boots are down a moment between steps. The hips ride
/// highest over the foot they stand on and lowest between steps, sway over that foot, drop a little
/// on the side that swings and turn forward with the leg that swings, the shoulders against them;
/// each arm swings with the other leg, a moment late, the elbow bending as it comes forward.
/// Everything follows from how far along the route the body is, so the boots meet their prints at
/// any pace, and how much of a walk it is, so a body slowing down puts its boots down flat. The
/// prints are <see cref="Footfalls"/>' own, where the walker presses them; where there are none (on
/// a ladder or steep ground), the boots go where they would have been.
/// </summary>
public sealed class Walking
{
    /// <summary>How far ahead of the body a boot comes down, and how far behind it the boot leaves
    /// its print, in steps (a step: from a print to the other foot's next): together more than one,
    /// so both boots are down a while between steps.</summary>
    public const double Land = 0.42;
    public const double Leave = 0.7;

    /// <summary>Where a walker stops, through a step: the boot they stand on under them and the
    /// other put down beside it, half way through its swing.</summary>
    public const double Rests = (Leave - Land) / 2;

    /// <summary>How much sooner a boot leaves its print, and further ahead the next comes down,
    /// for each metre the ground climbs in one: up a slope a body steps up onto a bent leg rather
    /// than reach far down behind; down one it puts its boots down under it.</summary>
    private const double Uphill = 0.5;

    /// <summary>Through a boot's time on its print, as a share of it: by when it has rolled flat
    /// off its heel, and from when its heel lifts.</summary>
    private const double Flat = 0.15;
    private const double HeelLifts = 0.58;

    /// <summary>How far the toes point up as a heel comes down, and the heel is up as the toe
    /// leaves, in radians, at a full pace.</summary>
    private const double ToesUp = 0.28;
    private const double HeelUp = 0.75;

    /// <summary>The boot from its ankle, along the sole: how far behind it the heel is, and how far
    /// in front of it a stiff boot rolls off its front points.</summary>
    private const double Heel = 0.104;
    private const double Toe = 0.17;

    /// <summary>How high a boot is lifted over the snow between prints, and how far out it swings.</summary>
    private const double Clearance = 0.085;
    private const double Wide = 0.02;

    /// <summary>The hips at a full pace: how far they ride down between steps, sway over the foot
    /// they stand on, and turn with the leg that swings; how straight a leg on the ground goes at
    /// the most (a knee never locks), and how softly the hips come down to what the legs let them.</summary>
    private const double Bob = 0.035;
    private const double Sway = 0.028;
    private const double Turn = 0.08;
    private const double Straightest = 0.99;
    private const double HipDown = 0.04;
    private const double Softly = 0.008;

    /// <summary>The arms: how far a hand swings forward and back at a full pace, and how far behind
    /// the leg it swings with, a share of a stride.</summary>
    private const double Swing = 0.13;
    private const double Late = 0.04;

    /// <summary>How far along the line the way ahead is judged, either way, for a body's heading:
    /// a body walks round the line's bends, not along its corners.</summary>
    private const double Bend = 1.2;

    private readonly Route _route;
    private readonly Footfalls.Gait _gait;
    private readonly double _sink;
    private readonly Dictionary<long, Footfalls.Footfall> _prints = [];

    /// <summary>A walker on <paramref name="route"/> with <paramref name="gait"/>'s prints, their
    /// soles <paramref name="sink"/> metres down into the snow where they stand.</summary>
    public Walking(Route route, Footfalls.Gait gait, double sink = 0.03)
    {
        _route = route;
        _gait = gait;
        _sink = sink;
    }

    public Footfalls.Gait Gait => _gait;

    /// <summary>Where a walker <paramref name="distance"/> metres along stands: on the route's
    /// line, facing the way it goes round its bends, turned further by <paramref name="turn"/>
    /// (to the left positive). The frame <see cref="At"/>'s stance is in.</summary>
    public Affine Root(double distance, double turn = 0)
    {
        var at = _route.At(distance);
        return Affine.Compose(new V3(at.X, at.Y, at.Z), Quat.FromEuler(0, Heading(distance) + turn, 0, EulerOrder.Yxz), V3.One);
    }

    /// <summary>The way the line goes at <paramref name="distance"/>, a yaw (0 up the valley, −z).</summary>
    public double Heading(double distance)
    {
        var (back, ahead) = (_route.At(distance - Bend), _route.At(distance + Bend));
        var (x, z) = (ahead.X - back.X, ahead.Z - back.Z);
        return x * x + z * z < 1e-6 ? _route.At(distance).Heading : Math.Atan2(-x, -z);
    }

    /// <summary>The nearest place at or before <paramref name="distance"/> where a walker stops
    /// well: on one boot, the other beside it (<see cref="Rests"/>, as the ground's slope there
    /// changes it).</summary>
    public double RestBefore(double distance)
    {
        var count = Math.Floor(distance / _gait.Step - Rests) + 1;
        var at = Rest(count);
        // A slope moves a rest by less than a step: one or two back is the one.
        for (var tries = 0; tries < 3 && at > distance + 1e-9; tries++)
        {
            at = Rest(--count);
        }
        return Math.Max(at, 0);
    }

    /// <summary>The nearest place at or after <paramref name="distance"/> where a walker stops well.</summary>
    public double RestAfter(double distance)
    {
        var count = Math.Floor(distance / _gait.Step - Rests) - 1;
        var at = Rest(count);
        for (var tries = 0; tries < 4 && at < distance - 1e-9; tries++)
        {
            at = Rest(++count);
        }
        return at;
    }

    /// <summary>The rest on print <paramref name="count"/>: where the body is as it stands on that
    /// print with the other boot beside it, found again where the slope changes it.</summary>
    private double Rest(double count)
    {
        var step = _gait.Step;
        var at = (count + Rests) * step;
        for (var again = 0; again < 4; again++)
        {
            var (land, leave) = Timing(at);
            at = (count + (leave - land) / 2) * step;
        }
        return at;
    }

    /// <summary>How far through its time on its print a boot is (0 the left, 1 the right), 0 coming
    /// down to 1 leaving it; below 0 while it swings.</summary>
    public double OnPrint(int foot, double distance)
    {
        var step = _gait.Step;
        var (land, leave) = Timing(distance);
        var count = 2 * Math.Floor((distance / step + land - foot) / 2) + foot;
        var share = (distance / step - (count - land)) / (land + leave);
        return share < 1 ? share : -1;
    }

    /// <summary>When boots come down and leave their prints here, in steps (<see cref="Land"/>,
    /// <see cref="Leave"/>), as the ground's slope changes them.</summary>
    private (double Land, double Leave) Timing(double distance)
    {
        var shift = Math.Clamp(Uphill * Math.Tan(Slope(distance)), -0.22, 0.22);
        return (Land + shift, Leave - shift);
    }

    /// <summary>
    /// The walker's body <paramref name="distance"/> metres along, in the frame
    /// <see cref="Root"/> gives: <paramref name="pace"/> is how much of a walk it is, 0 standing to
    /// 1 at a full stride, and <paramref name="settled"/> how far the boots have gone from their
    /// prints to stand under the body, 0 on the prints to 1 standing with the boots together (a
    /// body that stops wherever it is, as the player's does).
    /// </summary>
    public Stance At(double distance, double pace, double turn = 0, double settled = 0)
    {
        var step = _gait.Step;
        var root = Root(distance, turn);
        var undo = root.Inverse();
        var heading = Heading(distance) + turn;
        var walk = Math.Clamp(pace, 0, 1);
        var feet = new Boot[2];
        var (land, leave) = Timing(distance);
        for (var foot = 0; foot < 2; foot++)
        {
            feet[foot] = Foot(foot, distance, walk, land, leave);
        }
        // How far through a stride: 0 over a left print, a half over a right one.
        var stride = Fraction(distance / (2 * step));
        // The legs turn the hips forward most as a heel comes down; the hips ride lowest half way
        // through both boots being down.
        var rightDown = (1 - land) / 2;
        var lowest = (leave + 1 - land) / 4;
        var hipsX = _gait.Aside - Sway * walk * Math.Cos(2 * Math.PI * stride);
        var twist = Turn * walk * Math.Cos(2 * Math.PI * (stride - rightDown));
        var wanted = ClimberGait.Hips - _sink - Bob * walk * (0.5 + 0.5 * Math.Cos(4 * Math.PI * (stride - lowest)));
        var ankles = new V3[2];
        var toes = new double[2];
        var splay = new double[2];
        for (var foot = 0; foot < 2; foot++)
        {
            var boot = feet[foot];
            var ankle = undo.Point(boot.Ankle);
            var pitch = boot.Pitch;
            var yaw = Angle(boot.Yaw - heading);
            if (settled > 0)
            {
                // Standing where the body is, the boots together under it and flat.
                var under = new V3(hipsX + (foot == 0 ? -1 : 1) * (ClimberGait.HipWidth + 0.01), ClimberGait.Ankle - _sink, 0);
                ankle = ankle.Lerp(under, settled);
                pitch += (-Slope(distance) - pitch) * settled;
                yaw *= 1 - settled;
            }
            ankles[foot] = ankle;
            toes[foot] = pitch;
            splay[foot] = yaw;
        }
        // Leaning into a climb, and back a little going down.
        var climb = Math.Tan(Slope(distance));
        var lean = 0.1 + 0.07 * walk + 0.35 * Math.Max(climb, 0) + 0.15 * Math.Min(climb, 0);
        // The rig drops the hips on the side that swings when the phase is past three quarters of
        // its turn over the left boot.
        var phase = Fraction(stride + 0.75);
        // Stopped on one boot with the other beside it, the body settles back over them.
        var hipsZ = (1 - Smooth(walk / 0.4)) * (1 - settled) * (leave - land) / 2 * step;
        // The hips as low as the legs need them to be to reach the boots, come down to softly: each
        // hip's joint where the rig turns the pelvis to put it.
        var pelvis = Quat.FromEuler(-lean * 0.3, twist, 0.04 * walk * Math.Sin(2 * Math.PI * phase), EulerOrder.Yxz);
        var lows = new List<double> { wanted };
        for (var foot = 0; foot < 2; foot++)
        {
            var joint = new V3((foot == 0 ? -1 : 1) * ClimberGait.HipWidth, -HipDown, 0).Rotated(pelvis);
            var (across, along) = (ankles[foot].X - hipsX - joint.X, ankles[foot].Z - hipsZ - joint.Z);
            var reach = (ClimberRig.Thigh + ClimberRig.Shin) * Straightest;
            var flat = Math.Max(reach * reach - across * across - along * along, 0);
            lows.Add(ankles[foot].Y - joint.Y + Math.Sqrt(flat));
        }
        var hips = new V3(hipsX, SoftLowest(lows), hipsZ);
        var hipsY = hips.Y;
        return new Stance(
            hips,
            lean,
            twist,
            new Pair<V3>(ankles[0], ankles[1]),
            new Pair<double>(toes[0], toes[1]),
            new Pair<Hold>(Arm(0, stride - rightDown, hipsY, walk), Arm(1, stride - rightDown, hipsY, walk)),
            phase,
            walk,
            null,
            new Pair<double>(splay[0], splay[1]));
    }

    /// <summary>A boot in the world: where its ankle is, how far it tips toe-down, and the way it
    /// points (a yaw).</summary>
    private readonly record struct Boot(V3 Ankle, double Pitch, double Yaw);

    /// <summary>A boot <paramref name="distance"/> metres along: on its print or swinging to the
    /// next.</summary>
    private Boot Foot(int foot, double distance, double pace, double land, double leave)
    {
        var step = _gait.Step;
        // A slow walk still rolls its boots and lifts them: only a body all but standing doesn't.
        var walk = Smooth(pace / 0.3);
        // The print this boot last came down on, by its count (the left's even): it landed there
        // as the body came Land steps short of it, and leaves it Leave steps past.
        var count = 2 * (long)Math.Floor((distance / step + land - foot) / 2) + foot;
        var landed = (count - land) * step;
        var leaves = (count + leave) * step;
        var print = Print(count);
        if (distance < leaves)
        {
            var share = (distance - landed) / (leaves - landed);
            double roll;
            if (share < Flat)
            {
                var flat = share / Flat;
                roll = -ToesUp * walk * (1 - flat * (2 - flat));
            }
            else if (share > HeelLifts)
            {
                var up = (share - HeelLifts) / (1 - HeelLifts);
                roll = HeelUp * walk * up * up * (3 - 2 * up);
            }
            else
            {
                roll = 0;
            }
            return Planted(print, roll, SlopeAt(count));
        }
        // Swinging from this print to its next, from rolled off its toe to coming down on its heel.
        var next = Print(count + 2);
        var swing = (distance - leaves) / ((count + 2 - land) * step - leaves);
        var from = Planted(print, HeelUp * walk, SlopeAt(count));
        var to = Planted(next, -ToesUp * walk, SlopeAt(count + 2));
        // Quick off the print and slowing onto the next; lifted soon, and gliding down to it.
        var along = swing * swing * swing * (10 - swing * (15 - 6 * swing));
        var lift = Math.Sin(Math.PI * (1 - Math.Pow(1 - swing, 1.6)));
        var heading = from.Yaw + Angle(to.Yaw - from.Yaw) * along;
        var outward = new V3(Math.Cos(heading), 0, -Math.Sin(heading)) * ((foot == 0 ? -1 : 1) * Wide * walk * Math.Sin(Math.PI * swing));
        // Over the ground between the prints as it rises and falls, not through a bump.
        var bump = _route.At((count + 2 * along) * step).Y - (_route.At(count * step).Y + (_route.At((count + 2) * step).Y - _route.At(count * step).Y) * along);
        var ankle = from.Ankle.Lerp(to.Ankle, along) + new V3(0, Clearance * walk * lift + bump, 0) + outward;
        // The boot unrolls off its toe in the first half, nearly level with the toes a little up,
        // and comes up onto its heel to land.
        var level = -0.5 * (SlopeAt(count) + SlopeAt(count + 2)) - 0.06 * walk;
        var pitch = swing < 0.5
            ? from.Pitch + (level - from.Pitch) * Smooth(swing / 0.5)
            : level + (to.Pitch - level) * Smooth((swing - 0.5) / 0.5);
        return new Boot(ankle, pitch, heading);
    }

    /// <summary>A boot on a print, rolled back onto its heel (<paramref name="roll"/> below 0) or
    /// forward onto its front points (above 0) about where that touches the snow, on ground that
    /// climbs <paramref name="slope"/> radians the way the print points.</summary>
    private Boot Planted(Footfalls.Footfall print, double roll, double slope)
    {
        var ahead = new V3(-Math.Sin(print.Heading), 0, -Math.Cos(print.Heading));
        var middle = new V3(print.X, print.Y - _sink, print.Z);
        var pitch = -slope + roll;
        // A point of the boot, forward and up from its ankle, turned as the boot tips toe-down.
        V3 Turned(double forward, double up, double angle) =>
            ahead * (forward * Math.Cos(angle) + up * Math.Sin(angle)) + V3.Up * (-forward * Math.Sin(angle) + up * Math.Cos(angle));
        var sole = Turned(1, 0, -slope);
        var (pivot, from) = roll < 0
            ? (middle + sole * (-Heel - ClimberGait.Sole), -Heel)
            : (middle + sole * (Toe - ClimberGait.Sole), Toe);
        var ankle = pivot - Turned(from, -ClimberGait.Ankle, pitch);
        return new Boot(ankle, pitch, print.Heading);
    }

    /// <summary>An arm swinging with the other leg, <paramref name="phase"/> through the stride
    /// from the right heel coming down: forward and bent at the elbow, back and straighter.</summary>
    private static Hold Arm(int side, double phase, double hipsY, double walk)
    {
        var forward = Math.Cos(2 * Math.PI * (phase - Late)) * (side == 0 ? 1 : -1) * Swing * walk;
        var ahead = Math.Max(forward, 0) / Swing;
        var behind = Math.Max(-forward, 0) / Swing;
        var out_ = side == 0 ? -1 : 1;
        return new V3(out_ * (0.28 - 0.03 * ahead), hipsY - 0.1 + 0.07 * ahead + 0.02 * behind, -0.05 - forward);
    }

    /// <summary>The print a boot comes down on, by its count; where it would have been if the walker
    /// leaves none there.</summary>
    private Footfalls.Footfall Print(long count)
    {
        if (_prints.TryGetValue(count, out var print))
        {
            return print;
        }
        if (_prints.Count > 64)
        {
            _prints.Clear();
        }
        var step = _gait.Step;
        var distance = Math.Clamp(count * step, 0, _route.Length);
        foreach (var made in Footfalls.Walk(_route, (count - 0.5) * step, (count + 0.5) * step, _gait))
        {
            print = made;
        }
        if (print == default)
        {
            var at = _route.At(distance);
            var left = (count & 1) == 0;
            var side = _gait.Aside + (left ? -0.5 : 0.5) * _gait.Apart;
            var (rightX, rightZ) = (Math.Cos(at.Heading), -Math.Sin(at.Heading));
            print = new Footfalls.Footfall(at.X + rightX * side, at.Y, at.Z + rightZ * side, at.Heading + (left ? 1 : -1) * _gait.ToeOut, left, count * step);
        }
        _prints[count] = print;
        return print;
    }

    /// <summary>How steeply the ground climbs where print <paramref name="count"/> is, radians.</summary>
    private double SlopeAt(long count) => Slope(count * _gait.Step);

    private double Slope(double distance)
    {
        var (back, ahead) = (_route.At(distance - 0.3), _route.At(distance + 0.3));
        var run = Math.Sqrt((ahead.X - back.X) * (ahead.X - back.X) + (ahead.Z - back.Z) * (ahead.Z - back.Z));
        return Math.Clamp(Math.Atan2(ahead.Y - back.Y, Math.Max(run, 1e-6)), -0.6, 0.6);
    }

    /// <summary>The lowest of <paramref name="heights"/>, come down to softly where two meet.</summary>
    private static double SoftLowest(List<double> heights)
    {
        var lowest = double.PositiveInfinity;
        foreach (var height in heights)
        {
            lowest = Math.Min(lowest, height);
        }
        var sum = 0.0;
        foreach (var height in heights)
        {
            sum += Math.Exp(-(height - lowest) / Softly);
        }
        return lowest - Softly * Math.Log(sum);
    }

    private static double Smooth(double share)
    {
        var x = Math.Clamp(share, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static double Fraction(double value) => value - Math.Floor(value);

    private static double Angle(double turn) => Math.IEEERemainder(turn, 2 * Math.PI);
}
