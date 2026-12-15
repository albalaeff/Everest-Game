using System;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>What works a push out into a walk where the climber stands: <see cref="RouteSteering"/> does.</summary>
public interface ISteering
{
    Direction Way(string climber, bool forward, int lookWay);
}

/// <summary>Where the player stands across the glacier, as the physics has them, and the glacier's
/// ground around them as the picture has it (today's `PlayerFooting`).</summary>
public interface IFooting
{
    /// <summary>Held on the route's line: on a ladder, a face, the rope or in the air.</summary>
    bool OnLine { get; }

    /// <summary>Off the trail, where the route's walls and ladders aren't theirs.</summary>
    bool OffTrail { get; }

    /// <summary>Whether a step along the route <paramref name="way"/> is clear where they stand across it.</summary>
    bool ClearAlong(int way);

    /// <summary>How far to the right of the trail's middle a walk across it <paramref name="way"/> goes
    /// before something's in the way, a few metres on at the most.</summary>
    double Reach(int way);
}

/// <summary>Where a tool goes where the player looks: which tool, and the point of the slope.</summary>
public readonly record struct Aimed(ToolKind Which, double X, double Y);

/// <summary>What the sink reads of the picture: which way along the route the player's body faces,
/// where the head is turned, the way the route heads where they stand, and where they stand across it.</summary>
public interface IFirstPersonView
{
    /// <summary>1 facing up the route, −1 down it.</summary>
    int Way { get; }

    /// <summary>Where the head is turned about the vertical, as a yaw.</summary>
    double LookYaw { get; }

    /// <summary>The way the route heads up where the player stands, as a yaw.</summary>
    double Heading { get; }

    IFooting Footing { get; }

    /// <summary>The tool the player's hand goes to where they look, and the point of the slope it's
    /// put at: the ice axe at the ice in front of them, the crampons at their feet; none where they
    /// look at nothing in reach. A swing of <paramref name="hand"/>'s goes in as far to the side as
    /// they look (#344).</summary>
    Aimed? Aim(Hand? hand);
}

/// <summary>
/// The player's actions in first person, between the controls and the game (today's
/// `FirstPersonSink`, #311): W, A, S and D walk where the climber looks and to the sides, the mouse
/// looks. A push is split where the climber stands: what goes along the route is the walk the game
/// hears (<see cref="ISteering"/>), sent again each time that changes while the push is held, on the
/// ground, onto a ladder, up it; what goes across it is the walk across the glacier the game hears
/// (<see cref="Across"/>, #338), off the trail and back, as far as the picture's ground finds the way
/// clear: the physics walks both, so a save keeps where they stand. Its share is sent again when the
/// way they look turns it, and how far it goes when the ground ahead of them changes. Off the trail a
/// tower, a crevasse or a step too steep for the feet stops them, and so do the route's walls and
/// ladders, which are the trail's. On a ladder, a face or the rope, forward is up it and back is down,
/// as ever. A turn to face the viewer has nobody to face, and does nothing. A tool goes where they
/// look: the ice axe into the ice in front of them, the crampons at their feet, with the hand the
/// mouse's button named (#344). Everything else goes on as it is.
/// </summary>
public sealed class FirstPersonSink(Action<GameAction> next, ISteering steering, string climber, IFirstPersonView view)
{
    /// <summary>How much of a push must go along the route for the climber to walk it: less, and they
    /// walk across it alone.</summary>
    private const double Along = 0.5;
    /// <summary>The steps a walk's share across goes in, and the least share that walks across at all:
    /// a look a hair off the route walks along it.</summary>
    private const double Shares = 16;
    private const double Least = 0.1;
    /// <summary>Assisted, the least share across that walks across: the sine of how far, about 20°, the
    /// look may turn off the route with W still walking along it alone, so the body keeps to the route
    /// round its bends while they look roughly along it, and walks off it where they look well away
    /// from it or press A or D (#338).</summary>
    public const double KeptOn = 0.34;
    /// <summary>How much further the way across is clear, in metres, before it's sent again; any
    /// nearer, it is at once.</summary>
    private const double Further = 1;
    private const double Nearer = 0.05;

    /// <summary>The push held: forward (1) or back (−1), and to the right (1) or the left (−1).</summary>
    private int _forward;
    private int _strafe;
    private Direction _sent = Direction.Stop;
    /// <summary>The walk across last sent: its share, and how far it goes.</summary>
    private double _sentShare;
    private double _sentTo;

    /// <summary>Whether the sink sends the walk along the route itself: false where the body's own
    /// footwork walks it (the assisted climb, #338), which reads <see cref="Going"/> instead.</summary>
    public bool WalksAlong { get; set; } = true;

    /// <summary>Whether the push keeps to the route while the look is roughly along it
    /// (<see cref="KeptOn"/>): the assisted climb's.</summary>
    public bool Keeps { get; set; }

    /// <summary>The way along the route the push held walks the climber this frame, on their feet on the
    /// ground: 1 up it, −1 down it, 0 not along it (standing, walking straight across, or held where
    /// something's in the way along it); on a ladder, a face or the rope, nought: the way they came
    /// onto it is theirs.</summary>
    public int Going { get; private set; }

    /// <summary>Whether the climber stands for now, the push kept but walking them nowhere: assisted,
    /// while their hands take their cowstails off the rope (#338).</summary>
    public bool Waits { get; set; }

    /// <summary>The share of the push held that goes across the glacier, whether or not it walks them
    /// there this frame (<see cref="Waits"/>): nought where it goes along the route alone.</summary>
    public double Aside { get; private set; }

    /// <summary>The push held, as the assisted climb reads its keys: <paramref name="forward"/> 1 or −1
    /// (W or S) and <paramref name="strafe"/> 1 to the right or −1 to the left (D or A), nought for none.</summary>
    public void Push(int forward, int strafe)
    {
        _forward = Math.Sign(forward);
        _strafe = Math.Sign(strafe);
    }

    public void Send(GameAction action)
    {
        if (action.Climber != climber)
        {
            next(action);
            return;
        }
        switch (action)
        {
            case Turn:
                // The old picture's push back the way they came: through their own eyes, nobody to face.
                return;
            case Tool tool:
                // A click swings the tool where the climber looks, with the hand its button named
                // (#344); looking at nothing in reach, it swings nothing.
                if (view.Aim(tool.Hand) is { } aim)
                {
                    next(tool with { Which = aim.Which, X = aim.X, Y = aim.Y });
                }
                return;
            case Walk walk:
                _forward = walk.Direction is Direction.Up or Direction.UpLeft or Direction.UpRight ? 1
                    : walk.Direction is Direction.Down or Direction.DownLeft or Direction.DownRight ? -1 : 0;
                _strafe = walk.Direction is Direction.Right or Direction.UpRight or Direction.DownRight ? 1
                    : walk.Direction is Direction.Left or Direction.UpLeft or Direction.DownLeft ? -1 : 0;
                Update();
                return;
            default:
                next(action);
                return;
        }
    }

    /// <summary>A frame: the walk along the route the push held takes, and the walk across it, as the
    /// ground the climber has come to has it, each sent if it isn't the one sent last.</summary>
    public void Update()
    {
        var (direction, way, share) = Split();
        Aside = share;
        if (Waits)
        {
            (direction, way, share) = (Direction.Stop, 0, 0);
        }
        Going = direction == Direction.Stop ? 0 : way;
        if (WalksAlong && direction != _sent)
        {
            _sent = direction;
            next(new Walk(climber, direction));
        }
        Across(share);
    }

    /// <summary>The walk across the glacier at <paramref name="share"/> of the walk, sent where it
    /// changed: as far as the way is clear, sent again once it's clear further, or at once where it's
    /// nearer.</summary>
    private void Across(double share)
    {
        if (share == 0)
        {
            if (_sentShare != 0)
            {
                _sentShare = 0;
                next(new Across(climber, 0, 0));
            }
            return;
        }
        var way = share > 0 ? 1 : -1;
        var to = view.Footing.Reach(way);
        var gained = (to - _sentTo) * way;
        if (share != _sentShare || gained < -Nearer || gained > Further)
        {
            _sentShare = share;
            _sentTo = to;
            next(new Across(climber, share, to));
        }
    }

    /// <summary>The push held, split into the walk along the route and the share of it across.</summary>
    private (Direction Direction, int Way, double Share) Split()
    {
        var footing = view.Footing;
        if (_forward == 0 && _strafe == 0)
        {
            return (Direction.Stop, 0, 0);
        }
        if (footing.OnLine)
        {
            // On a ladder, a face or the rope: forward is up it, back down, as the route goes.
            return (_forward == 0 ? Direction.Stop : steering.Way(climber, _forward > 0, view.Way), 0, 0);
        }
        // The way the push goes, as a yaw: the look's, turned to the right by a push to the right.
        var going = view.LookYaw - Math.Atan2(_strafe, _forward);
        var along = Math.Cos(going - view.Heading);
        var right = Share(-Math.Sin(going - view.Heading));
        if (Math.Abs(along) < Along)
        {
            return (Direction.Stop, 0, Math.Sign(right));
        }
        var way = along > 0 ? 1 : -1;
        var walk = steering.Way(climber, true, way);
        var level = walk is Direction.Left or Direction.Right;
        if ((footing.OffTrail && !level) || !footing.ClearAlong(way))
        {
            // Something's in the way along the route: they slide along it, across.
            return (Direction.Stop, 0, right);
        }
        return (walk, way, right);
    }

    /// <summary>A share of the walk across, in its steps: none for a hair's, or assisted, for a look
    /// roughly along the route.</summary>
    private double Share(double right) => Math.Abs(right) < (Keeps ? KeptOn : Least) ? 0 : JsMath.Round(right * Shares) / Shares;
}
