using System;

namespace Everest.Core.IceTools;

/// <summary>
/// The jolt a pick of the player's own gives their eyes as it strikes the ice (#344, #372, today's
/// <c>StrikeKick</c>): the head nods towards the ice and back, tips a little to the side of the hand
/// that swung, and is thrown a centimetre or so at the ice with the blow, a little more on brittle ice
/// that shatters, over a few tenths of a second, so the strike is felt as much as seen. Radians, to
/// add to the camera's own turn, and metres, to move it along the way it looks. With motion reduced,
/// the eyes stay still. Pure.
/// </summary>
public sealed class StrikeKick(bool still = false)
{
    /// <summary>How far the head nods, and tips, at a sound strike, in radians; how far it's thrown at
    /// the ice, in metres; how many times a second it swings back and forth, and how fast that dies
    /// away; how much harder a poor strike jolts.</summary>
    private const double Nod = 0.028;
    private const double Tip = 0.01;
    private const double Push = 0.012;
    private const double Hz = 7;
    private const double Dies = 0.075;
    private const double PoorStrength = 1.5;
    /// <summary>How long after a strike its jolt is over, and how long the blow takes to land, in seconds.</summary>
    private const double Over = 0.45;
    private const double Lands = 0.015;

    private double _age = double.PositiveInfinity;
    private double _strength;
    private int _side = 1;

    /// <summary>A strike, poor or sound.</summary>
    public void Strike(bool poor)
    {
        _age = 0;
        _strength = still ? 0 : poor ? PoorStrength : 1;
        _side = -_side;
    }

    /// <summary><paramref name="seconds"/> on.</summary>
    public void Advance(double seconds) => _age += seconds;

    /// <summary>How far the eyes are nodded now, up positive.</summary>
    public double Pitch => -Nod * Shake();

    /// <summary>How far the eyes are tipped now, about the way they look.</summary>
    public double Roll => Tip * _side * Shake();

    /// <summary>How far the eyes are thrown along the way they look now, in metres.</summary>
    public double Pushed
    {
        get
        {
            if (_age >= Over)
            {
                return 0;
            }
            var landed = Math.Min(_age / Lands, 1);
            return Push * _strength * landed * Math.Exp(-_age / Dies);
        }
    }

    /// <summary>Whether a jolt is under way.</summary>
    public bool Jolting => _age < Over;

    /// <summary>The jolt's swing now, a share of its most.</summary>
    private double Shake() => _age >= Over ? 0 : _strength * Math.Exp(-_age / Dies) * Math.Sin(2 * Math.PI * Hz * _age);
}
