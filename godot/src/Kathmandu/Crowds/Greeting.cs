using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu.Crowds;
using Godot;
using N2 = System.Numerics.Vector2;

namespace Everest.Kathmandu.Crowds;

/// <summary>A crowd in which some have something to tell.</summary>
internal interface IHosts
{
    /// <summary>The nearest of them who has time and whom the player <see cref="Sight.Faces"/>.</summary>
    Passer? Before(Sight sight);

    /// <summary>The player has greeted them: they turn to them. What they are called and what they say.</summary>
    (string Name, string Line) Hear(Passer who, Vector3 player);

    /// <summary>How much of the way to them has to be clear for a word to get there. Whoever keeps a shop stands inside the
    /// house, behind its open front.</summary>
    float Open(Passer who, Vector3 player) => 1;
}

/// <summary>From where and which way the player looks for somebody to talk to, and how far off the nearest is so far.</summary>
internal sealed class Sight(Passage among)
{
    private N2 _gaze;
    private float _high, _range;

    internal N2 From { get; private set; }

    internal void Look(Vector3 from, Vector3 gaze, float range) => (From, _gaze, _high, _range) = (Passage.Plan(from), N2.Normalize(Passage.Plan(gaze)), from.Y, range);

    /// <summary>Whether the player stands before somebody at a place, nearer than whoever was found before and with nobody
    /// in between. The width of a counter between them, <paramref name="over"/>, doesn't count.</summary>
    internal bool Faces(Passer who, Vector3 at, float over = 0)
    {
        var way = Passage.Plan(at) - From;
        float far = way.Length();
        if (far - over >= _range || Mathf.Abs(at.Y - _high) > 1.2f || N2.Dot(way, _gaze) < .84f * far) return false;
        foreach (var other in among.People)
            if (other != who && Hides(other.Here - From, way)) return false;
        _range = far - over;
        return true;
    }

    /// <summary>Whether the player looks towards a place a few steps off.</summary>
    internal bool Towards(N2 at)
    {
        var way = at - From;
        return way.LengthSquared() < 16 && N2.Dot(way, _gaze) > .84f * way.Length();
    }

    /// <summary>Whether one stands before the other's face, both seen from the same place.</summary>
    internal static bool Hides(N2 one, N2 other)
    {
        float far = other.Length(), along = N2.Dot(one, other) / far;
        return along > .15f && along < far - .2f && Mathf.Abs(one.X * other.Y - one.Y * other.X) / far < .17f;
    }
}

/// <summary>A word with somebody, wherever they are. They look up as the player comes to stand before them, and only then
/// can anything be said. They turn, greet and say it, and their own crowd takes them back to what they were at.
/// <paramref name="say"/> writes it on the screen, and tells for how long.</summary>
internal sealed class Greeting(Node3D player, Passage among, Mouths voices, Func<string, float> say)
{
    // Within arm's reach and a step, for so long they have to have looked, and so long it takes to find the words.
    private const float Reach = 2.4f, Look = .3f, Breath = .5f;

    internal readonly List<IHosts> Crowds = [];
    private readonly Sight _sight = new(among);
    private Passer? _who, _told;
    private IHosts? _theirs;
    private float _seen, _due, _reads;
    private string _line = "";
    private bool _asked;

    /// <summary>Whether somebody has looked up who could be asked something.</summary>
    internal bool Ready(float yaw)
    {
        Find(yaw);
        return _who is not null && _seen > Look && _line == "";
    }

    internal void Hello(float yaw)
    {
        if (_line != "") return;
        Find(yaw);
        if (_who is null) return;
        var (name, line) = _theirs!.Hear(_who, player.Position);
        (_line, _due, _told) = ($"{name}  ·  {line}", Breath, _who);
        voices.Speak(_who, Meant.Hello);
    }

    internal void Step(float dt)
    {
        _seen += dt;
        _reads -= dt;
        if (!_asked) Regard(null, null);
        _asked = false;
        if (_line == "" || (_due -= dt) > 0) return;
        _reads = say(_line);
        _line = "";
    }

    private void Find(float yaw)
    {
        _asked = true;
        var gaze = Vector3.Forward.Rotated(Vector3.Up, yaw);
        _sight.Look(player.Position, gaze, Reach);
        // One at a time: whoever has answered is listened to for as long as it can be read, unless the player turns away.
        if (_reads > 0 && _sight.Towards(_told!.Here)) { Regard(null, null); return; }
        Passer? who = null;
        IHosts? theirs = null;
        foreach (var crowd in Crowds)
            if (crowd.Before(_sight) is { } found) (who, theirs) = (found, crowd);
        // Not through a wall, nor over a parked car.
        if (who is not null)
        {
            var from = player.Position + Vector3.Up * 1.45f;
            using var between = PhysicsRayQueryParameters3D.Create(from, from.Lerp(among.World(who.Here, 1.45f), theirs!.Open(who, player.Position)), 1 | 4 | 8);
            using var hit = player.GetWorld3D().DirectSpaceState.IntersectRay(between);
            if (hit.Count > 0) who = null;
        }
        Regard(who, theirs);
    }

    private void Regard(Passer? who, IHosts? theirs)
    {
        if (who == _who) return;
        if (_who is not null) _who.Heeds = false;
        if (who is not null) who.Heeds = true;
        (_who, _theirs, _seen) = (who, theirs, 0);
    }
}
