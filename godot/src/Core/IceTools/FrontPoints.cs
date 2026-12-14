using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.IceTools;

/// <summary>
/// Which of a figure's boots kicked its front points into the ice this frame, and where (#372, #456,
/// today's footfalls on a face): on a face of ice the gait kicks each boot in a step higher as its own
/// phase comes round to 0 going up (<see cref="ClimberGait.Landed"/>), so the same is read here from
/// the phase the figure is posed with, frame to frame; nothing off the ice, coming down a face, or on
/// the first frame on it. Pure.
/// </summary>
public sealed class FrontPoints
{
    private static readonly int[] None = [];

    private double? _phase;

    /// <summary>The boots, 0 the left, kicked in since the last frame, posed in a stance of
    /// <paramref name="mode"/> at <paramref name="phase"/> through its stride.</summary>
    public IReadOnlyList<int> Kicked(GaitMode mode, double phase)
    {
        var before = _phase;
        _phase = mode == GaitMode.Ice ? phase : null;
        if (mode != GaitMode.Ice || before is not { } was)
        {
            return None;
        }
        // The way round the stride that's shorter: the phase wraps from 1 to 0.
        var advance = phase - was;
        advance -= Math.Round(advance);
        if (advance <= 0)
        {
            return None;
        }
        var kicked = new List<int>(2);
        for (var foot = 0; foot < 2; foot++)
        {
            var own = was + foot * 0.5;
            if (Math.Floor(own + advance) > Math.Floor(own))
            {
                kicked.Add(foot);
            }
        }
        return kicked.Count == 0 ? None : kicked;
    }

    /// <summary>Where boot <paramref name="foot"/> of a posed figure is: the middle of its sole, in the
    /// world, and the way the figure faces about the vertical, 0 up the valley, as
    /// <see cref="IceScars.KickedIn"/> takes them.</summary>
    public static (V3 Sole, double Heading) Boot(FigurePose pose, int foot)
    {
        var sole = pose.OnBone(foot == 0 ? ClimberRig.FootL : ClimberRig.FootR, 0, -ClimberGait.Ankle, -ClimberGait.Sole);
        // The figure faces down its own −z.
        var back = pose.Root.Az;
        return (sole, Math.Atan2(back.X, back.Z));
    }
}
