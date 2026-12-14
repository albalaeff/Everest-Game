using System;
using System.Linq;
using Everest.Core;
using Everest.Core.Debrief;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The route as a strip (#488): its parts end to end, each as long as it is on the ground, between the
/// dots of the camp it sets off from and the camp it's bound for. What's behind the climber is the
/// ice's blue, what's ahead a faint line, the part they're in lit up to where they are, and where they
/// are a dot of the rope's orange: on the place banner it says how far the climb has come, and on the
/// debrief how far it got.
/// </summary>
public sealed partial class RouteStrip : Control
{
    private readonly RoutePlaces _places;
    private readonly double _along;

    public RouteStrip(RoutePlaces places, double along)
    {
        _places = places;
        _along = along;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var line = GetThemeConstant("line", GameTheme.Debriefing);
        var dot = Size.Y * 0.27f;
        var y = Size.Y / 2;
        var gap = line * 2.5f;
        var from = dot * 2 + gap;
        var to = Size.X - dot * 2 - gap;
        var (start, end) = (_places.Start, _places.End);
        float X(double along) => from + (float)((along - start) / Math.Max(1e-9, end - start)) * (to - from);
        var ice = Palette.Ice.Paint();
        var ahead = Palette.Snow.WithAlpha(0.22).Paint();
        var thick = line * 2.6f;

        // The parts after the first camp's ground, each a bar with a gap at its ends.
        var first = _places.Camps[0];
        foreach (var part in _places.Parts.Where(part => part.To > first.To + 1e-9))
        {
            var a = X(Math.Max(part.From, first.To)) + gap / 2;
            var b = X(part.To) - gap / 2;
            if (b <= a)
            {
                continue;
            }
            Bar(a, b, y, thick, ahead);
            var lit = Math.Clamp(X(_along), a, b);
            if (lit > a)
            {
                Bar(a, lit, y, thick, ice);
            }
        }
        // The camps at the ends: a ring, filled once reached.
        Camp(new Vector2(dot, y), dot, true, ice);
        var arrived = _along >= _places.Destination.From;
        Camp(new Vector2(Size.X - dot, y), dot, arrived, arrived ? Palette.Rope.Paint() : ahead);
        if (arrived)
        {
            return;
        }
        // Where they are.
        var at = new Vector2(X(Math.Clamp(_along, start, end)), y);
        DrawCircle(at, dot * 1.15f, Palette.Night.WithAlpha(0.85).Paint());
        DrawCircle(at, dot * 0.78f, Palette.Rope.Paint());
    }

    private void Bar(float a, float b, float y, float thick, Color colour)
    {
        DrawLine(new Vector2(a, y), new Vector2(b, y), colour, thick, true);
        DrawCircle(new Vector2(a, y), thick / 2, colour);
        DrawCircle(new Vector2(b, y), thick / 2, colour);
    }

    private void Camp(Vector2 at, float radius, bool filled, Color colour)
    {
        if (filled)
        {
            DrawCircle(at, radius, colour);
            return;
        }
        DrawArc(at, radius - 1, 0, Mathf.Tau, 32, colour, Math.Max(1.5f, radius / 3), true);
    }
}
