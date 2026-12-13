using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class FigurePoseTests
{
    /// <summary>The frames <c>climber-fixtures.ts</c> poses today's figure through, made again: the
    /// same walk and stops, the same places and turns, the same points looked at.</summary>
    [Fact]
    public void AFigureMovesAsTodays()
    {
        var recorded = Today.Json.GetProperty("figure").EnumerateArray().ToDictionary(frame => frame.GetProperty("frame").GetInt32());
        var figure = new FigurePose();
        var gait = new ClimberGait();
        var walked = 0.0;
        var compared = 0;
        for (var frame = 0; frame < 420; frame++)
        {
            var seconds = 1.0 / 60 + 0.004 * Math.Sin(frame * 0.7);
            var speed = frame < 150 || (frame >= 300 && frame < 360) ? 1.1 : 0;
            var stance = gait.Next(new GaitFrame(speed * seconds, seconds, GaitMode.Ground, _ => 0));
            walked += speed * seconds;
            var heading = 0.4 + 0.002 * frame;
            var x = 3 - Math.Sin(heading) * walked;
            var z = -5 - Math.Cos(heading) * walked;
            var y = frame is >= 250 and < 252 ? 0.5 : 0.1 * Math.Sin(frame * 0.01);
            var lying = frame is >= 380 and < 390 ? 0.3 : 0;
            figure.Place(x, y, z, heading, lying);
            if (frame == 200)
            {
                figure.HideHand(0, true);
            }
            if (frame == 260)
            {
                figure.SwapHand(1, true);
            }
            if (frame == 320)
            {
                figure.HideHand(0, false);
            }
            V3? lookAt = frame % 3 == 0 ? null : new V3(x + 3 * Math.Sin(frame * 0.05), 1.7, z - 4 * Math.Cos(frame * 0.03));
            Gaze? look = frame % 7 == 0 ? new Gaze(0.3, -0.2) : null;
            var grips = new Pair<double>(0.5 + 0.5 * Math.Sin(frame * 0.1), 0.2);
            figure.Pose(stance, seconds, lookAt, grips, look);
            if (!recorded.TryGetValue(frame, out var today))
            {
                continue;
            }
            const double Within = 1e-6;
            var what = $"frame {frame}";
            var place = today.GetProperty("place");
            Today.Near(place[0].GetDouble(), x, Within, $"{what}: x");
            Today.Near(place[2].GetDouble(), z, Within, $"{what}: z");
            var eyes = today.GetProperty("eyes");
            Today.Near(Today.V(eyes[0]), figure.Eyes(0, 0), Within, $"{what}: eyes ahead");
            Today.Near(Today.V(eyes[1]), figure.Eyes(0.5, -0.8), Within, $"{what}: eyes turned");
            for (var side = 0; side < 2; side++)
            {
                Today.Near(Today.V(today.GetProperty("hands")[side]), figure.Hand(side), Within, $"{what}: hand {side}");
                Today.Near(Today.V(today.GetProperty("fists")[side]), figure.Fist(side), Within, $"{what}: fist {side}");
                var frameOf = today.GetProperty("handFrames")[side];
                var hand = figure.HandFrame(side);
                // three.js keeps a matrix by its columns.
                for (var column = 0; column < 4; column++)
                {
                    var axis = column switch { 0 => hand.Ax, 1 => hand.Ay, 2 => hand.Az, _ => hand.Origin };
                    Today.Near(new V3(frameOf[column * 4].GetDouble(), frameOf[column * 4 + 1].GetDouble(), frameOf[column * 4 + 2].GetDouble()), axis, Within, $"{what}: hand frame {side}, column {column}");
                }
            }
            var skin = new float[ClimberRig.Count * 12];
            figure.Skin(skin);
            var bones = today.GetProperty("skin");
            for (var bone = 0; bone < ClimberRig.Count; bone++)
            {
                var expected = bones[bone];
                var actual = figure.Skin(bone);
                for (var row = 0; row < 3; row++)
                {
                    var name = $"{what}: {ClimberRig.Names[bone]}'s bend, row {row}";
                    Today.Near(expected[row * 4].GetDouble(), actual.Ax[row], Within, name);
                    Today.Near(expected[row * 4 + 1].GetDouble(), actual.Ay[row], Within, name);
                    Today.Near(expected[row * 4 + 2].GetDouble(), actual.Az[row], Within, name);
                    Today.Near(expected[row * 4 + 3].GetDouble(), actual.Origin[row], Within, name);
                    for (var column = 0; column < 4; column++)
                    {
                        Today.Near(expected[row * 4 + column].GetDouble(), skin[bone * 12 + row * 4 + column], 1e-5, $"{name} as drawn");
                    }
                }
            }
            compared++;
        }
        Assert.Equal(recorded.Count, compared);
    }

    [Fact]
    public void AHiddenHandShrinksIntoItsWrist()
    {
        var figure = new FigurePose();
        figure.Place(0, 0, 0, 0);
        figure.Pose(ClimberRig.RestStance);
        var wrist = figure.Rig.Places[ClimberRig.HandL];
        var fingertip = figure.Rig.From(ClimberRig.HandL, 0, -0.18, 0);
        figure.HideHand(0, true);
        var rest = ClimberRig.Rest();
        var restTip = rest.From(ClimberRig.HandL, 0, -0.18, 0);
        var shrunk = figure.Skin(ClimberRig.HandL).Point(restTip);
        Assert.True(shrunk.DistanceTo(wrist) < 1e-3 * 0.2, $"the fingertip of a hidden hand is in its wrist: {shrunk} against {wrist}");
        figure.HideHand(0, false);
        Assert.True(figure.Skin(ClimberRig.HandL).Point(restTip).DistanceTo(fingertip) < 1e-9);
        Assert.Equal(1, figure.Size(ClimberRig.HandR));
    }

    [Fact]
    public void AWholeSkinKeepsAHandSwappedForAGlove()
    {
        // The coarse figure that casts the player's shadow keeps the hands the gloves are drawn in.
        var figure = new FigurePose();
        figure.Place(0, 0, 0, 0);
        figure.Pose(ClimberRig.RestStance);
        var shown = new float[ClimberRig.Count * 12];
        figure.Skin(shown);
        figure.SwapHand(1, true);
        var whole = new float[ClimberRig.Count * 12];
        var swapped = new float[ClimberRig.Count * 12];
        figure.Skin(whole, whole: true);
        figure.Skin(swapped);
        Assert.Equal(shown, whole);
        Assert.NotEqual(shown.AsSpan(ClimberRig.HandR * 12, 12).ToArray(), swapped.AsSpan(ClimberRig.HandR * 12, 12).ToArray());
        Assert.Equal(shown.AsSpan(ClimberRig.HandL * 12, 12).ToArray(), swapped.AsSpan(ClimberRig.HandL * 12, 12).ToArray());
    }
}
