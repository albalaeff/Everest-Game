using System;
using System.Collections.Generic;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The legs of whoever rides a two-wheeler or a rickshaw: on the pegs or the pedals under way, one foot
/// on the road while it stands. Says which of the figure's rows show it.</summary>
internal sealed class Legs(FleetKind kind)
{
    /// <summary>What a roadster and a rickshaw cover in one turn of the pedals.</summary>
    private readonly float _gear = kind.Bike ? 5.4f : 4.1f;
    private readonly Clip _going = kind.Pedalled ? Clip.Cycle : kind.Name == "Scooter" ? Clip.Scoot : Clip.Ride;
    private readonly Clip _down = kind.Pedalled ? Clip.CycleDown : kind.Name == "Scooter" ? Clip.ScootDown : Clip.RideDown;
    // What was on show when the clip changed, and how much of it still is.
    private (Clip Clip, int Frame) _was;
    private float _fade, _frame, _stood, _last;
    private bool _landed;

    /// <summary>How far round the pedals are, in turns. The left one is down at none.</summary>
    internal float Turn { get; private set; }

    internal void Step(float dt, float speed, bool standing)
    {
        _stood = standing ? _stood + dt : 0;
        _fade = Math.Max(0, _fade - dt / .18f);
        if (kind.Pedalled) Pedal(dt, speed);
        _last = speed;
        // A rickshaw stands by itself. A bike that only creeps up in a queue is balanced.
        bool down = _stood > .12f && kind.Bike && (!kind.Pedalled || Turn == 0);
        if (_landed)
        {
            if (!standing)
            {
                // The foot leaves the road the way it came, from wherever the rider was looking.
                if (_frame > Acting.Landing) Cut(Acting.Landing);
                else _frame -= dt * Acting.Rate * 1.3f;
                if (_frame > 0) return;
                _landed = false;
                _frame = 0;
            }
            else if (_fade <= 0 || _frame >= Acting.Landing)
            {
                // Down, the looking about goes round and round without another landing.
                _frame += dt * Acting.Rate;
                if (_frame >= Acting.Halt) _frame -= Acting.Halt - Acting.Landing;
            }
            return;
        }
        if (down)
        {
            Cut(0);
            _landed = true;
        }
        else if (!kind.Pedalled) _frame += dt * Acting.Rate;
    }

    // On to another frame, with what was on show fading out.
    private void Cut(float frame)
    {
        (_was, _fade) = ((_landed ? _down : _going, (int)Shown()), 1);
        _frame = frame;
    }

    private float Shown() => _landed || !kind.Pedalled ? _frame : Turn * 2 * Acting.Rate;

    // Legs drive while the bike gains or holds its speed and rest while it rolls out. To stop, the left pedal goes down.
    private void Pedal(float dt, float speed)
    {
        if (speed > _last - .25f * dt && speed > .25f) Turn = (Turn + speed * dt / _gear) % 1;
        else if (speed < 1.1f) Turn = Math.Abs(Mathf.PosMod(Turn + .5f, 1) - .5f) < .7f * dt ? 0 : Mathf.PosMod(Turn + (Turn < .5f ? -.7f : .7f) * dt, 1);
    }

    /// <summary>The two rows to draw and how much of the second.</summary>
    internal (float A, float B, float Share) Shown(Dictionary<Clip, (int From, int Count)> rows)
    {
        var (from, count) = rows[_landed ? _down : _going];
        float frame = Shown();
        frame %= count;
        if (_fade <= 0) return (from + (int)frame, from + (int)frame + 1, frame % 1);
        var (old, many) = rows[_was.Clip];
        return (old + _was.Frame % many, from + (int)frame, 1 - _fade);
    }
}
