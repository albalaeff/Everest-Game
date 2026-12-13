using Everest.Core.Ropework;
using Everest.Simulation;
using Xunit;
using static Everest.Tests.Ropework.Today;

namespace Everest.Tests.Ropework;

/// <summary>The hands' jobs on the rope (#455, today's <c>RopeWork</c>): through the scripted climb
/// of clips, unclips, the jumar slid, a tug, a hang, a lower, a haul and a slide down, each hand's
/// job and how far through it, where each device is, the gate, the tug, the haul and the sounds,
/// frame by frame the same as today's.</summary>
public class RopeWorkTests
{
    [Fact]
    public void EveryFrameIsTodays()
    {
        var work = new RopeWork();
        var script = new Script(Json.GetProperty("whole"));
        var frames = Json.GetProperty("work").EnumerateArray().ToList();
        var t = 0.0;
        var frame = 0;
        for (; t < script.Seconds; frame += 1)
        {
            var seconds = SecondsOf(frame);
            t += seconds;
            var s = script.At(t);
            var moment = new RopeMoment(
                seconds,
                s.First,
                s.Second,
                s.Clipping,
                s.JumarHeld,
                s.Lowering,
                s.Hanging,
                s.Hauling,
                s.Way < 0 && !s.Falling,
                s.HeldBack,
                true);
            work.Advance(moment);
            var recorded = frames[frame];
            var was = recorded.GetProperty("moment");
            Assert.Equal(was[0].GetDouble(), seconds);
            Assert.Equal(was[3].ValueKind == System.Text.Json.JsonValueKind.Null ? null : was[3].GetString(), s.Clipping is { } clipping ? Lower(clipping) : null);
            var hands = recorded.GetProperty("hands");
            for (var side = 0; side < 2; side += 1)
            {
                var hand = work.Both[side];
                Assert.Equal(hands[side * 3].GetString(), Lower(hand.Job));
                Assert.Equal(hands[side * 3 + 1].GetDouble(), hand.Progress, 1e-9);
                Assert.Equal(hands[side * 3 + 2].GetDouble(), hand.Out, 1e-9);
            }
            Assert.Equal(recorded.GetProperty("jumar").GetString(), Lower(work.Jumar));
            Assert.Equal(recorded.GetProperty("carabiner").GetString(), Lower(work.Carabiner));
            Assert.Equal(recorded.GetProperty("eight").GetBoolean(), work.Eight);
            Assert.Equal(recorded.GetProperty("gate").GetDouble(), work.Gate, 1e-9);
            Assert.Equal(recorded.GetProperty("tug").GetDouble(), work.Tug, 1e-9);
            Assert.Equal(recorded.GetProperty("haul").GetDouble(), work.Haul, 1e-9);
            Assert.Equal(
                recorded.GetProperty("sounds").EnumerateArray().Select(sound => sound.GetString()),
                work.Sounds.Select(sound => $"{sound.Hand}{Lower(sound.Kind)}"));
        }
        Assert.Equal(frames.Count, frame);
    }
}
