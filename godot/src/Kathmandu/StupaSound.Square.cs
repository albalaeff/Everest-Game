using System;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Shrine;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

// The square itself: flags and awnings that rustle with the gusts that move them, steps on the stone some way off, and people
// talking where they stop. Along the quiet stretches there is little of it.
internal sealed partial class StupaSound
{
    // How far along the path the steps are heard before and behind the ear, as an angle round the stupa.
    private const float Off = 20 / BoudhaPlan.Kora;

    private readonly Choir _flags, _cloth, _talk;
    private readonly AudioStreamPlayer3D[] _steps;
    private readonly Vector3[] _awnings;
    // How loud each would be at the ear.
    private readonly float[] _swaying, _rustling, _talking = new float[BoudhaSquare.Gatherings.Length];
    private float _nextLook;

    // Where a line hangs nearest to the ear. Near its ends, where it is tied, it hardly moves.
    private Vector3 Hangs(in FlagLines.String line)
    {
        const int parts = 12;
        const float from = .15f, to = .92f;
        Vector3 last = Stupa + line.On(from), best = last;
        for (int i = 1; i <= parts; i++)
        {
            var next = Stupa + line.On(Mathf.Lerp(from, to, (float)i / parts));
            var at = Geometry3D.GetClosestPointToSegment(_ear, last, next);
            if (at.DistanceSquaredTo(_ear) < best.DistanceSquaredTo(_ear)) best = at;
            last = next;
        }
        return best;
    }

    // Cloth is still in a lull, and the harder it blows the more of it flaps.
    private float Rustle(Vector3 at)
    {
        var day = _valley.Day;
        float speed = Sqrt(day.WindX * day.WindX + day.WindZ * day.WindZ);
        float gust = _valley.Boudhanath.Gust(at) * (.78f + .065f * Min(10, speed));
        return Mathf.LinearToDb(.06f + .94f * Min(1, gust * gust)) - 2 * day.Wetness;
    }

    private void Wind(float dt)
    {
        var lines = _valley.Boudhanath.Lines;
        if ((_nextLook -= dt) < 0)
        {
            _nextLook = .2f;
            for (int i = 0; i < lines.Count; i++) _swaying[i] = 1 / Max(1, Hangs(lines[i]).DistanceTo(_ear));
        }
        _flags.Step(dt, _swaying);
        for (int v = 0; v < _flags.Players.Length; v++)
        {
            if (_flags.On(v) is not (>= 0 and var i)) continue;
            var at = Hangs(lines[i]);
            _flags.Place(v, at, -11 + Rustle(at) + _muffle, .94f + .13f * (i % 5) / 4 - .08f * _valley.Day.Wetness);
        }
        for (int i = 0; i < _awnings.Length; i++)
        {
            float away = _awnings[i].DistanceTo(_ear);
            _rustling[i] = away > 20 ? 0 : 1 / Max(1, away);
        }
        _cloth.Step(dt, _rustling);
        for (int v = 0; v < _cloth.Players.Length; v++)
            if (_cloth.On(v) is >= 0 and var i) _cloth.Place(v, _awnings[i], -16 + Rustle(_awnings[i]) + _muffle, .9f + .22f * (i % 7) / 6);
    }

    private void People(float dt, CityDay day)
    {
        float crowd = Mathf.LinearToDb(Sqrt(day.Activity(true)));
        var all = BoudhaSquare.Gatherings;
        Vector3 Where(int i) => Stupa + new Vector3(all[i].X, 1.5f, all[i].Z);
        for (int i = 0; i < all.Length; i++) _talking[i] = Sqrt(all[i].People / 8f) / Max(1, Where(i).DistanceTo(_ear));
        _talk.Step(dt, _talking);
        for (int v = 0; v < _talk.Players.Length; v++)
            if (_talk.On(v) is >= 0 and var i) _talk.Place(v, Where(i), -13 + 10 * Log10(all[i].People / 8f) + crowd + _muffle, .92f + .16f * (i * 3 % 7) / 6);
        // Those who walk ahead round the stupa and those who follow.
        float bearing = Atan2(_ear.X - Stupa.X, _ear.Z - Stupa.Z);
        for (int i = 0; i < _steps.Length; i++)
        {
            _steps[i].Position = Stupa + Shrine.Kit.Way(bearing + (i == 0 ? Off : -Off)) * BoudhaPlan.Kora + Vector3.Up * .1f;
            Choir.Level(_steps[i], -11 + crowd + _muffle);
            _steps[i].PitchScale = i == 0 ? 1 : .94f;
        }
    }
}
