using System;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>Where people cross a street: over the zebra at its corner, or straight across where none is painted.</summary>
internal sealed class Crossing
{
    /// <summary>Half as wide as the zebra.</summary>
    internal const float Half = 1.1f;
    internal readonly Crossroad Node;
    /// <summary>The kerbs on both sides.</summary>
    internal readonly Vector2 Left, Right;
    /// <summary>The way that comes to the junction here, or null where traffic only leaves it.</summary>
    internal readonly Way? In;

    private Crossing(Crossroad node, Way arm, float s)
    {
        Node = node;
        In = arm.To == node ? arm : arm.Back;
        (Left, Right) = (arm.At(s, arm.Half + .95f), arm.At(s, -arm.Half - .95f));
    }

    /// <summary>Across one of a junction's streets, as near its corner as leaves both ends clear of whoever cuts it.</summary>
    internal static Crossing? Over(Crossroad node, Way arm)
    {
        bool outward = arm.From == node;
        float setback = outward ? arm.Start : arm.Length - arm.End;
        // The painters put the wide streets' zebras ten metres from the corner.
        for (float off = arm.Half > 4 ? 10 : setback - 2; off < setback - 1.2f; off += .5f)
        {
            var over = new Crossing(node, arm, outward ? off : arm.Length - off);
            if (node.Outside(over.Left, arm) > 1.7f && node.Outside(over.Right, arm) > 1.7f) return over;
        }
        return null;
    }

    /// <summary>The floor somebody needs from one point to the next, let go of behind them.</summary>
    internal Zones Band(Vector2 from, Vector2 to)
    {
        var way = Vector2.Normalize(to - from);
        float length = Vector2.Distance(from, to);
        int step = 0;
        for (float s = 0; s <= length + .25f; s += Track.Step, step++) Node.Floor.Stamp(new(from + way * s, way, .45f, Half), 0, step);
        return Node.Floor.Take();
    }
}

/// <summary>Somebody crossing a street. They wait at the kerb until nobody holds the ground in front of them, which
/// drivers see to sooner the longer they have stood there, and walk over it without stopping.</summary>
internal sealed class Stroller
{
    internal readonly Crossing Over;
    private readonly Vector2 _from, _to;
    private readonly float _pace;
    private Pass? _pass;
    private Zones? _band;
    private float _gone;

    internal Vector2 At { get; private set; }
    internal Vector2 Going { get; private set; }
    /// <summary>Where they look: across the street.</summary>
    internal Vector2 Heading { get; private set; }
    internal float Waited { get; private set; }
    internal bool Walking => _pass != null;
    internal bool Done { get; private set; }
    /// <summary>Somebody stands in their way. The street stays theirs until they are over it.</summary>
    internal bool HeldUp { get; set; }
    /// <summary>The ground they wait for, and how much they are owed it.</summary>
    internal Zones? Wants { get; private set; }
    internal float Claim => .2f + .5f * Waited;

    internal Stroller(Crossing over, bool fromLeft, float pace)
    {
        (Over, _pace) = (over, pace);
        (_from, _to) = fromLeft ? (over.Left, over.Right) : (over.Right, over.Left);
        At = _from;
        Heading = Vector2.Normalize(_to - _from);
    }

    internal void Step(CityTraffic city, float dt)
    {
        if (Done) return;
        var node = Over.Node;
        if (_pass == null)
        {
            Going = default;
            Waited += dt;
            // A step back from whoever cuts the corner, and up to the kerb again behind them.
            var box = new Footprint(At, Heading, .5f, .45f);
            bool close = city.Near(At, 4).Exists(v => v.Box.Into(box) > 0);
            float back = Math.Clamp(Vector2.Distance(At, _from) + (close ? .9f : -.9f) * dt, 0, 1);
            At = _from - Heading * back;
            // Not across a street the policeman waves on or means to call next, unless nobody comes down it.
            Wants = null;
            if (node.Officer is { OnDuty: true } officer && Over.In is { } way && officer.Favours(way) && way.Riders.Exists(v => !v.Crossing && v.S > way.End - 32))
            {
                officer.Kept(Waited);
                return;
            }
            Wants = _band ??= Over.Band(_from, _to);
            // Nor in front of the first whom he is just calling.
            if (node.Officer is { OnDuty: true } man && node.Asking.Exists(v => v.Able && man.Calling(v.Way) && v.Request!.Zones.Meets(Wants))) return;
            foreach (var pass in node.Passes)
                if (pass.Zones.Meets(Wants)) return;
            _pass = new Pass(Wants);
            node.Passes.Add(_pass);
            Wants = null;
        }
        float length = Vector2.Distance(_from, _to);
        _gone = Math.Min(length, _gone + (HeldUp ? 0 : _pace * dt));
        At = Vector2.Lerp(_from, _to, _gone / length);
        Going = HeldUp ? default : Heading * _pace;
        _pass.Zones.Free((int)(_gone / Track.Step) - 1);
        if (_gone < length) return;
        Drop();
    }

    /// <summary>They gave up, or nobody is left to see them.</summary>
    internal void Drop()
    {
        _pass?.Zones.Free(int.MaxValue);
        _pass = null;
        Wants = null;
        Going = default;
        Done = true;
    }
}
