using System;

namespace Everest.Core.Climbers;

/// <summary>
/// How Pemba keeps ahead of the player (#403): today's Pemba was held a fixed way ahead, so he
/// started and stopped dead with the player and walked backwards when they did. Here he walks at
/// his own pace a little short of the place the player's way ahead puts him, eases into his walk
/// and out of it, a moment after the player starts and stops, and stops well, on one boot with the
/// other beside it (<see cref="Walking.RestBefore"/>); he never walks back. Waiting, he turns to
/// look back down the trail for the player now and then, and up it; walking, he watches the trail
/// in front of his boots and glances about. He never goes past where his prints are pressed
/// (<c>pressed</c>, the furthest the player's way ahead has reached), so each boot he lifts leaves
/// its print behind it. Where the climb's core walks him (#451), he goes where it has him
/// (<see cref="Follow"/>): his walk, his stops and his looks drawn from how it moves him.
/// </summary>
public sealed class Leading
{
    /// <summary>How far short of the place ahead he walks, metres: more than a step, so he can
    /// always stop well before it.</summary>
    public const double Short = 1.0;

    /// <summary>His own easy pace, metres a second; how fast he gets into it and out of it.</summary>
    private const double Easy = 1.0;
    private const double Speeding = 0.9;
    private const double Braking = 1.4;

    /// <summary>How long he takes to see the player has started or stopped, seconds.</summary>
    private const double Notices = 0.45;

    /// <summary>How far the player can jump in a frame before he's put where he should be, metres.</summary>
    private const double Jump = 2.5;

    /// <summary>How far round he turns, and his head with it, to look back down the trail, radians.</summary>
    private const double TurnBack = 0.55;
    private const double HeadBack = 1.1;

    private readonly Walking _walking;
    private readonly double _end;
    private double _player = double.NaN;
    private double _coming;
    private double _sinceMoved;
    private double _stopped;
    private double _clock;
    private uint _seed;
    private double _glanceAt;
    private double _glanceUntil;
    private Gaze _glance;
    private double _lookBackUntil;
    private double _lookAheadUntil;

    public Leading(Walking walking, double end, uint seed = 403)
    {
        _walking = walking;
        _end = end;
        _seed = seed;
        _glanceAt = 4;
    }

    /// <summary>How far along the route he is, metres.</summary>
    public double Distance { get; private set; }

    /// <summary>How fast he walks, metres a second: back down the route below nought, where the
    /// core walks him there.</summary>
    public double Speed { get; private set; }

    /// <summary>How far his boots have gone from his prints to stand together under him, 0 to 1:
    /// where the core stops him wherever he is, not on one boot with the other beside it.</summary>
    public double Settled { get; private set; }

    /// <summary>How much of a walk it is, 0 standing to 1 at his easy pace.</summary>
    public double Pace { get; private set; }

    /// <summary>How far round from the trail's way he has turned, radians (to the left positive).</summary>
    public double Turn { get; private set; }

    /// <summary>Where his head looks, from the way his chest faces.</summary>
    public Gaze Look { get; private set; } = new(0, -0.3);

    /// <summary>Whether he stands waiting.</summary>
    public bool Waiting => Speed == 0 && _stopped > 0;

    /// <summary>
    /// A frame <paramref name="seconds"/> long, the player <paramref name="player"/> metres along,
    /// <paramref name="ahead"/> metres the way ahead he keeps to, and his prints pressed as far as
    /// <paramref name="pressed"/>. A player who jumps (a new place, the first frame) has him put
    /// where he would be standing.
    /// </summary>
    public void Next(double player, double ahead, double pressed, double seconds)
    {
        var time = Math.Clamp(seconds, 0, 0.1);
        _clock += time;
        var goal = Math.Min(Math.Min(player + ahead, pressed), _end);
        if (double.IsNaN(_player) || Math.Abs(player - _player) > Jump)
        {
            Distance = Math.Min(_walking.RestBefore(goal), goal);
            (Speed, Pace, Turn, _coming, _sinceMoved, _stopped) = (0, 0, 0, 0, Notices, 1);
            _player = player;
            Look = new Gaze(0, -0.3);
            return;
        }
        // Whether the player is coming on, as he sees it a moment late.
        var moved = player - _player > 1e-5;
        _player = player;
        _sinceMoved = moved ? 0 : _sinceMoved + time;
        _coming += ((_sinceMoved < Notices ? 1.0 : 0.0) - _coming) * Math.Min(time / Notices * 3, 1);
        var coming = _coming > 0.5;
        var playerSpeed = PlayerSpeed(time, moved);

        // As hard as he brakes at the most, the nearest he could stand.
        var soonest = Distance + Speed * Speed / (4 * Braking);
        // Walking on, a little short of the place ahead, where that keeps him walking; stopping
        // otherwise, and well: on a rest, at or before the place ahead where he can brake for one.
        var stopping = !coming || goal - Short < soonest;
        var target = Math.Max(stopping ? Stop(goal, soonest, pressed) : goal - Short, Distance);
        var left = target - Distance;
        // His easy pace, or the player's if they go faster, and a little more to catch up.
        var cruise = coming ? Math.Max(Easy, playerSpeed) + Math.Min(0.5 * Math.Max(left - 0.3, 0), 0.6) : Easy;
        var wanted = Math.Min(cruise, Math.Sqrt(2 * Braking * Math.Max(left, 0)));
        // A walk starts a moment after he sees he should, and from standing.
        if (Speed == 0 && left < 0.05)
        {
            wanted = 0;
        }
        Speed = wanted > Speed
            ? Math.Min(Speed + Speeding * time, wanted)
            : Math.Max(Speed - 2 * Braking * time, wanted);
        Distance = Math.Min(Math.Min(Distance + Speed * time, target), pressed);
        if (Distance >= target - 1e-6 && stopping)
        {
            Speed = 0;
        }
        Pace += (Math.Min(Speed / Easy, 1) - Pace) * Math.Min(time * 8, 1);
        _stopped = Speed == 0 ? _stopped + time : 0;
        Looks(time, player);
    }

    /// <summary>
    /// A frame <paramref name="seconds"/> long, the climb's core having him <paramref name="distance"/>
    /// metres along (drawn between its steps) and the player <paramref name="player"/>: he walks as
    /// fast as it moves him, eases out of his walk as it stops him, his boots coming together under
    /// him, and looks about as he does on his own. A jump (the god mode's, the first frame) puts him
    /// there standing.
    /// </summary>
    public void Follow(double distance, double player, double seconds)
    {
        var time = Math.Clamp(seconds, 0, 0.1);
        _clock += time;
        var first = double.IsNaN(_player);
        _player = player;
        if (first || Math.Abs(distance - Distance) > Jump)
        {
            Distance = distance;
            (Speed, Pace, Turn, Settled, _stopped) = (0, 0, 0, 1, 1);
            Look = new Gaze(0, -0.3);
            return;
        }
        if (time <= 0)
        {
            return;
        }
        var moved = distance - Distance;
        Distance = distance;
        // How fast it moves him, over a few frames: a step's worth of the core's at a time.
        Speed += (moved / time - Speed) * Math.Min(time * 10, 1);
        if (Math.Abs(moved) < 1e-6 && Math.Abs(Speed) < 0.05)
        {
            Speed = 0;
        }
        Pace += (Math.Min(Math.Abs(Speed) / Easy, 1) - Pace) * Math.Min(time * 8, 1);
        // His boots come together as he stops, and back onto his prints in his first steps.
        Settled += ((Speed == 0 ? 1.0 : 0.0) - Settled) * Math.Min(time * (Speed == 0 ? 3 : 6), 1);
        _stopped = Speed == 0 ? _stopped + time : 0;
        Looks(time, player);
    }

    /// <summary>Where he stops: the last rest at or before <paramref name="goal"/> he can brake
    /// for, or the first he can past it, as far as his prints go.</summary>
    private double Stop(double goal, double soonest, double pressed)
    {
        var rest = _walking.RestBefore(goal);
        if (rest >= soonest - 1e-9)
        {
            return rest;
        }
        var next = _walking.RestAfter(soonest);
        return next <= pressed + 1e-9 ? next : _walking.RestBefore(pressed);
    }

    private double _playerSpeed;
    private double _playerWas = double.NaN;

    /// <summary>How fast the player is coming on, smoothed over a few frames.</summary>
    private double PlayerSpeed(double time, bool moved)
    {
        if (time <= 0)
        {
            return _playerSpeed;
        }
        var now = double.IsNaN(_playerWas) ? 0 : (_player - _playerWas) / time;
        _playerWas = _player;
        _playerSpeed += ((moved ? Math.Max(now, 0) : 0) - _playerSpeed) * Math.Min(time * 4, 1);
        return _playerSpeed;
    }

    /// <summary>Where he looks: walking, the trail in front of him and a glance about now and then;
    /// waiting, back down the trail for the player, and up it.</summary>
    private void Looks(double time, double player)
    {
        double turn;
        Gaze wanted;
        if (_stopped > 1.2 && player < Distance - 2)
        {
            // Waiting: turned to look back for the player a while, then up the trail a while.
            if (_clock >= _lookBackUntil && _clock >= _lookAheadUntil)
            {
                _lookBackUntil = _clock + 3.5 + 2.5 * Random();
                _lookAheadUntil = _lookBackUntil + 1.8 + 1.5 * Random();
            }
            var back = _clock < _lookBackUntil;
            turn = back ? -TurnBack : 0;
            wanted = back ? new Gaze(-HeadBack, -0.12) : new Gaze(0.1, 0.05);
        }
        else
        {
            _lookBackUntil = _lookAheadUntil = 0;
            turn = 0;
            // The trail a few metres in front of his boots, and a glance about now and then.
            if (_clock >= _glanceAt)
            {
                _glance = new Gaze((Random() < 0.5 ? -1 : 1) * (0.45 + 0.4 * Random()), 0.05 + 0.2 * Random());
                _glanceUntil = _clock + 0.9 + 0.8 * Random();
                _glanceAt = _glanceUntil + 4 + 5 * Random();
            }
            wanted = _clock < _glanceUntil
                ? _glance
                : new Gaze(0.08 * Math.Sin(_clock * 0.37), Speed != 0 ? -0.42 + 0.06 * Math.Sin(_clock * 0.53) : -0.15);
        }
        // A head turns quickly to look and the body slowly after it.
        var quick = Math.Min(time * 5, 1);
        Look = new Gaze(Look.Yaw + (wanted.Yaw - Look.Yaw) * quick, Look.Pitch + (wanted.Pitch - Look.Pitch) * quick);
        Turn += (turn - Turn) * Math.Min(time * 2.2, 1);
    }

    /// <summary>The next of his own random numbers, 0 to 1, the same each run.</summary>
    private double Random()
    {
        _seed = _seed * 1664525 + 1013904223;
        return (_seed >> 8) / 16777216.0;
    }
}
