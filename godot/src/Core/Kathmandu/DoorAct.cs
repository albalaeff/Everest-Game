using System;

namespace Everest.Core.Kathmandu;

/// <summary>When each thing happens as the traveller gets into the 4×4, or out of it. Seconds from the hand's
/// first move. What the hands hold, where the feet stand and what is heard all read the same clock.</summary>
internal sealed class DoorAct
{
    /// <summary>One hand on one thing: it reaches, holds and lets go.</summary>
    internal readonly record struct Hold(float Reach, float Has, float Leaves, float Gone)
    {
        internal float At(float t) => Ease(Reach, Has, t) * (1 - Ease(Leaves, Gone, t));
    }

    /// <summary>One step of one foot.</summary>
    internal readonly record struct Pace(float Lifts, float Lands)
    {
        internal float At(float t) => Ease(Lifts, Lands, t);
    }

    internal static readonly DoorAct In = new()
    {
        Entering = true, Length = 3.10f, Latch = .40f, Slam = 2.54f, Engine = 2.82f,
        Outer = new(.02f, .34f, .74f, .98f), Pull = new(1.02f, 1.36f, 2.62f, 2.82f),
        Left = new(1.42f, 1.84f, 9, 9.1f), Right = new(2.66f, 3.06f, 9, 9.1f),
        LeftSteps = [new(.70f, 1.02f), new(1.24f, 1.74f)], RightSteps = [new(.96f, 1.30f), new(1.56f, 2.14f)],
        Walk = new((.68f, 0), (1.30f, 1)), Sit = new((1.28f, 0), (2.12f, 1)),
        Turn = new((.6f, 0), (1.32f, 1)), Roll = new((1.22f, 0), (1.62f, .30f), (2.06f, -.24f), (2.30f, -.18f), (2.62f, 0)),
        Pitch = new((.05f, 0), (.36f, .10f), (1.1f, .08f), (1.62f, .30f), (2.2f, .23f)),
        Yaw = [(.36f, .72f), (.95f, .52f), (1.36f, .06f), (1.72f, -.24f), (2.10f, -.62f), (2.46f, -.62f), (3.10f, 0)],
        Tilt = [(.36f, -.78f), (.95f, -.62f), (1.36f, -.56f), (1.72f, -.40f), (2.14f, -.46f), (2.50f, -.42f), (3.10f, 0)],
        _opens = new((.42f, 0), (.70f, .46f), (1.14f, 1)), _draws = new((1.38f, 0), (1.92f, 1)), _swings = 2.14f
    };

    internal static readonly DoorAct Out = new()
    {
        Length = 3.26f, Latch = .40f, Slam = 2.94f, Engine = .04f,
        Lever = new(.10f, .36f, .50f, .64f), Pull = new(.52f, .68f, .86f, 1.02f), Push = new(2.10f, 2.42f, 2.68f, 3.0f),
        Left = new(-1, -.9f, .92f, 1.26f), Right = new(-1, -.9f, .02f, .24f),
        LeftSteps = [new(1.34f, 1.84f), new(2.10f, 2.46f)], RightSteps = [new(.72f, 1.36f), new(1.80f, 2.16f)],
        Walk = new((1.80f, 1), (2.48f, 0)), Sit = new((.74f, 1), (1.62f, 0)),
        Turn = new((1.72f, 1), (2.44f, 0)), Roll = new((.46f, 0), (.92f, -.26f), (1.60f, 0)),
        Pitch = new((.0f, .23f), (.7f, .22f), (1.12f, .34f), (1.75f, .02f), (2.42f, .06f), (2.7f, .09f), (3.24f, 0)),
        Yaw = [(.34f, -.62f), (.80f, -.74f), (1.30f, -.46f), (1.80f, -.16f), (2.30f, -.06f), (2.60f, .20f), (2.98f, .70f), (3.26f, .80f)],
        Tilt = [(.34f, -.40f), (.80f, -.36f), (1.25f, -.58f), (1.80f, -.42f), (2.35f, -.56f), (2.84f, -.52f), (3.26f, -.065f)],
        _opens = new((.42f, 0), (.80f, .36f), (1.34f, 1)), _draws = new((0, 0), (1, 0)), _swings = 2.40f
    };

    internal bool Entering { get; private init; }
    internal float Length { get; private init; }
    /// <summary>The latch lets go, the door meets its frame, the engine starts or stops.</summary>
    internal float Latch { get; private init; }
    internal float Slam { get; private init; }
    internal float Engine { get; private init; }
    /// <summary>The right hand on the door: its outer handle, the lever inside, the loop on its lining, its paint.</summary>
    internal Hold Outer { get; private init; }
    internal Hold Lever { get; private init; }
    internal Hold Pull { get; private init; }
    internal Hold Push { get; private init; }
    /// <summary>Each hand on the steering wheel.</summary>
    internal Hold Left { get; private init; }
    internal Hold Right { get; private init; }
    internal Pace[] LeftSteps { get; private init; } = [];
    internal Pace[] RightSteps { get; private init; } = [];
    /// <summary>From beside the car (0) into the angle of the open door (1), and the body's turn on the way.</summary>
    internal Keyed Walk { get; private init; } = null!;
    internal Keyed Turn { get; private init; } = null!;
    /// <summary>From standing there (0) to the seat (1).</summary>
    internal Keyed Sit { get; private init; } = null!;
    /// <summary>The back's lean towards the car's middle, and forwards.</summary>
    internal Keyed Roll { get; private init; } = null!;
    internal Keyed Pitch { get; private init; } = null!;
    private (float, float)[] Yaw { get; init; } = [];
    private (float, float)[] Tilt { get; init; } = [];
    private Keyed _opens = null!, _draws = null!;
    private float _swings;

    /// <summary>How far the hand draws the door along as one sits down: the arm reaches no farther from the seat,
    /// and the second foot still comes in past it.</summary>
    internal const float Ajar = .355f;

    /// <summary>How far open the door stands, in radians, where it has so much room. It goes home gathering speed,
    /// so that it meets the frame at its fastest.</summary>
    internal float Open(float t, float room)
    {
        float open = _opens.At(t) * (room + (Math.Min(room, Ajar) - room) * _draws.At(t));
        float s = Math.Clamp((t - _swings) / (Slam - _swings), 0, 1);
        return open * (1 - MathF.Pow(s, Entering ? 1.7f : 2.1f));
    }

    /// <summary>Where the eyes turn, from where they looked when it began.</summary>
    internal (Keyed Yaw, Keyed Pitch) Gaze(float yaw, float pitch) =>
        (new([(0, yaw), .. Yaw]), new([(0, pitch), .. Tilt]));

    internal static float Ease(float from, float to, float t)
    {
        float s = Math.Clamp((t - from) / (to - from), 0, 1);
        return s * s * (3 - 2 * s);
    }
}
