using Everest.Core.Coach;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Coaching;

/// <summary>A changeover at a rope's end (#247), ported from today's changeover.test.ts.</summary>
public class ChangeoverTests
{
    private static ClimberView At(string? first = null, string? second = null, Cowstail? clipping = null) =>
        Made.Standing(20.6) with { First = first, Second = second, Clipping = clipping };

    private static Dictionary<ChangeoverStep, StepState> States(Changeover change, ClimberView view) =>
        change.Steps.ToDictionary(step => step, step => change.State(step, view));

    private static readonly Changeover Across = new(new Point(20, 0), "lower", "upper");

    [Fact]
    public void Moves_the_carabiner_over_first_then_the_jumar_a_step_at_a_time_never_both_off()
    {
        Assert.Equal([ChangeoverStep.CarabinerOff, ChangeoverStep.CarabinerOn, ChangeoverStep.JumarOff, ChangeoverStep.JumarOn], Across.Steps);
        Assert.Equal(
            new Dictionary<ChangeoverStep, StepState>
            {
                [ChangeoverStep.CarabinerOff] = StepState.Now,
                [ChangeoverStep.CarabinerOn] = StepState.Later,
                [ChangeoverStep.JumarOff] = StepState.Later,
                [ChangeoverStep.JumarOn] = StepState.Later,
            },
            States(Across, At("lower", "lower")));
        Assert.Equal(
            new Dictionary<ChangeoverStep, StepState>
            {
                [ChangeoverStep.CarabinerOff] = StepState.Done,
                [ChangeoverStep.CarabinerOn] = StepState.Now,
                [ChangeoverStep.JumarOff] = StepState.Later,
                [ChangeoverStep.JumarOn] = StepState.Later,
            },
            States(Across, At("lower")));
        Assert.Equal(
            new Dictionary<ChangeoverStep, StepState>
            {
                [ChangeoverStep.CarabinerOff] = StepState.Done,
                [ChangeoverStep.CarabinerOn] = StepState.Done,
                [ChangeoverStep.JumarOff] = StepState.Now,
                [ChangeoverStep.JumarOn] = StepState.Later,
            },
            States(Across, At("lower", "upper")));
        Assert.Equal(ChangeoverStep.JumarOn, Across.Now(At(null, "upper")));
    }

    [Fact]
    public void Is_over_once_both_cowstails_are_on_the_next_rope_and_not_before()
    {
        Assert.False(Across.Over(At("lower", "upper")));
        Assert.True(Across.Over(At("upper", "upper")));
        Assert.Null(Across.Now(At("upper", "upper")));
    }

    [Fact]
    public void Puts_a_cowstail_that_came_off_first_back_on_before_anything_else_the_carabiner_before_the_jumar()
    {
        Assert.Equal(ChangeoverStep.JumarOn, Across.Now(At(null, "lower")));
        Assert.Equal(ChangeoverStep.CarabinerOn, Across.Now(At()));
    }

    [Fact]
    public void Says_which_carabiner_is_going_on_while_the_hands_are_at_it()
    {
        Assert.Equal(StepState.Going, Across.State(ChangeoverStep.CarabinerOn, At("lower", null, Cowstail.Second)));
        Assert.Equal(StepState.Going, Across.State(ChangeoverStep.JumarOn, At(null, "upper", Cowstail.First)));
    }

    [Fact]
    public void Says_how_far_the_player_is_from_its_anchor()
    {
        Assert.Equal(0.6, Across.Away(20.6, 0), 9);
    }

    [Fact]
    public void Takes_both_cowstails_off_a_rope_with_no_next_one_the_carabiner_first()
    {
        var change = new Changeover(new Point(30, 0), "last", null);

        Assert.Equal([ChangeoverStep.CarabinerOff, ChangeoverStep.JumarOff], change.Steps);
        Assert.Equal(
            new Dictionary<ChangeoverStep, StepState> { [ChangeoverStep.CarabinerOff] = StepState.Now, [ChangeoverStep.JumarOff] = StepState.Later },
            States(change, At("last", "last")));
        Assert.Equal(
            new Dictionary<ChangeoverStep, StepState> { [ChangeoverStep.CarabinerOff] = StepState.Done, [ChangeoverStep.JumarOff] = StepState.Now },
            States(change, At("last")));
        Assert.True(change.Over(At()));
        Assert.Null(change.Going(At(clipping: Cowstail.Second)));
    }
}
