using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class FigureHooksTests
{
    private sealed class Hook(int order, string name, List<string> asked, Action<FigureFrame>? posing = null, Action<FigureFrame>? posed = null)
        : IFigureHook
    {
        public int Order => order;

        public void Posing(FigureFrame frame)
        {
            asked.Add($"{name} posing");
            posing?.Invoke(frame);
        }

        public void Posed(FigureFrame frame)
        {
            asked.Add($"{name} posed");
            posed?.Invoke(frame);
        }
    }

    private static readonly Stance Standing = new(
        new V3(0, 0.95, 0), 0, 0,
        new Pair<V3>(new V3(-0.1, 0.08, 0), new V3(0.1, 0.08, 0)),
        default,
        new Pair<Hold>(new V3(-0.25, 0.9, 0), new V3(0.25, 0.9, 0)),
        0, 0);

    private static FigureFrame Frame() =>
        new(FigureOf.Own, "player", 1 / 60.0, GaitMode.Ground, new FigurePose(), Standing, default);

    [Fact]
    public void Hooks_are_asked_lowest_order_first_and_as_found_within_an_order()
    {
        var asked = new List<string>();
        var hooks = FigureHooks.Ordered([new Hook(10, "tools", asked), new Hook(0, "ropes", asked), new Hook(10, "later", asked)]);
        var frame = Frame();
        FigureHooks.Posing(hooks, frame);
        FigureHooks.Posed(hooks, frame);
        Assert.Equal(["ropes posing", "tools posing", "later posing", "ropes posed", "tools posed", "later posed"], asked);
    }

    [Fact]
    public void A_later_hook_wins_what_both_change()
    {
        var asked = new List<string>();
        var ropes = new Hook(0, "ropes", asked, frame => frame.Grips = new Pair<double>(0.5, 0.5));
        var tools = new Hook(10, "tools", asked, frame => frame.Grips = frame.Grips.With(1, 1));
        var frame = Frame();
        FigureHooks.Posing(FigureHooks.Ordered([tools, ropes]), frame);
        Assert.Equal(new Pair<double>(0.5, 1), frame.Grips);
    }

    [Fact]
    public void Both_hands_are_shown_again_before_the_hooks_are_asked_once_posed()
    {
        var asked = new List<string>();
        var frame = Frame();
        frame.Pose.HideHand(0, true);
        frame.Pose.HideHand(1, true);
        var seen = new List<bool>();
        var tools = new Hook(10, "tools", asked, posed: f =>
        {
            seen.Add(f.Pose.HandHidden(0));
            seen.Add(f.Pose.HandHidden(1));
            f.Pose.HideHand(1, true);
        });
        FigureHooks.Posed([tools], frame);
        Assert.Equal([false, false], seen);
        Assert.False(frame.Pose.HandHidden(0));
        Assert.True(frame.Pose.HandHidden(1));
    }

    [Fact]
    public void A_frame_starts_with_the_climbers_own_look_no_turn_and_no_eyes()
    {
        var frame = Frame();
        Assert.Null(frame.Look);
        Assert.Equal(0, frame.Turn);
        Assert.Null(frame.Eyes);
        Assert.Same(Standing, frame.Stance);
    }
}
