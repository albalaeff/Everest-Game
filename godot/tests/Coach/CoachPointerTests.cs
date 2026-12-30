using Everest.Core.Coach;
using Everest.Physics;
using Xunit;

namespace Everest.Tests.Coaching;

/// <summary>Where the coach's tip points (#233), ported from today's coach-pointer.test.ts: in the Godot
/// game the places themselves are ringed in the world (<see cref="Pointing.AtThePlace"/>), and the way to
/// go is the card's to say.</summary>
public class CoachPointerTests
{
    /// <summary>Today's pointer tests' route: the first rope has a point in its middle, and a clip takes
    /// a rope within 0.8 m of its ends, past an anchor the next one.</summary>
    private sealed class Route : FakeWorld
    {
        public Route()
        {
            Shapes["one"] = [new Point(10, 0), new Point(15, 0), new Point(20, 0)];
        }

        public override string? RopeWithin()
        {
            var x = View.X;
            double Away(string id)
            {
                var (from, to) = (Shapes[id][0].X, Shapes[id][^1].X);
                return x < from ? from - x : x > to ? x - to : 0;
            }
            return Ropes
                .Where(id => Away(id) <= 0.8)
                .OrderBy(Away)
                .ThenBy(id => id, x > 20 ? Comparer<string>.Create((a, b) => -string.CompareOrdinal(a, b)) : StringComparer.Ordinal)
                .FirstOrDefault();
        }
    }

    [Fact]
    public void Points_nowhere_with_no_tip_or_for_a_tip_about_no_place()
    {
        var world = new Route();

        Assert.Null(CoachPointer.Point(null, world));
        Assert.Null(CoachPointer.Point(CoachTip.Gust, world));
        Assert.Null(CoachPointer.Point(CoachTip.Seracs, world));
        Assert.Null(CoachPointer.Point(CoachTip.Careless, world));
    }

    [Fact]
    public void Points_ahead_of_the_climber_for_the_walk_not_at_a_place()
    {
        var world = new Route { View = Made.Standing(3) };
        var walk = CoachPointer.Point(CoachTip.Walk, world)!;

        Assert.Equal((PointerWay.Right, false, PointerSays.Walk), (walk.Way, walk.AtThePlace, walk.Says));
        Assert.True(walk.At.X > 4);
        Assert.True(walk.At.Y > 0.8);
    }

    [Fact]
    public void Points_at_the_exact_place_on_the_rope_a_carabiner_goes_the_ropes_point_nearest_the_climber()
    {
        var world = new Route { View = Made.Standing(12.4) };

        Assert.Equal(new Pointing(new Point(12.4, 0), PointerWay.Up, true, PointerSays.ClipSecond), CoachPointer.Point(CoachTip.Clip, world));
        world.View = Made.Standing(9.5);
        Assert.Equal(new Point(10, 0), CoachPointer.Point(CoachTip.Clip, world)!.At);
    }

    [Fact]
    public void Names_the_second_cowstail_first_then_the_jumars_and_points_nowhere_once_both_are_on()
    {
        var world = new Route { View = Made.Standing(12) with { Second = "one" } };
        Assert.Equal((PointerSays.ClipFirst, new Point(12, 0)), (CoachPointer.Point(CoachTip.Clip, world)!.Says, CoachPointer.Point(CoachTip.Clip, world)!.At));

        world.View = Made.Standing(12) with { First = "one", Second = "one" };
        Assert.Null(CoachPointer.Point(CoachTip.Clip, world));
    }

    [Fact]
    public void Points_at_no_rope_out_of_reach_nor_for_a_climber_falling_past_one()
    {
        var world = new Route { View = Made.Standing(5) };
        Assert.Null(CoachPointer.Point(CoachTip.Clip, world));

        world.View = Made.Standing(12) with { Falling = true };
        Assert.Null(CoachPointer.Point(CoachTip.Unclipped, world));
    }

    [Fact]
    public void Points_at_the_rope_for_an_unclipped_climber_by_a_crevasse_and_on_a_creaking_ladder()
    {
        var world = new Route { View = Made.Standing(18) };

        Assert.Equal(PointerSays.ClipSecond, CoachPointer.Point(CoachTip.Unclipped, world)!.Says);
        Assert.Equal(PointerSays.ClipSecond, CoachPointer.Point(CoachTip.LadderCreak, world)!.Says);
        world.View = Made.Standing(18) with { First = "one", Second = "one" };
        Assert.Null(CoachPointer.Point(CoachTip.LadderCreak, world));
    }

    [Fact]
    public void At_a_changeover_takes_it_a_step_at_a_time()
    {
        var world = new Route();
        var change = new Changeover(new Point(20, 0), "one", "two");
        var onTheOld = Made.Standing(20.5) with { FirstAt = new Point(20, 0), SecondAt = new Point(20, 0) };
        world.View = onTheOld with { First = "one", Second = "one" };
        Assert.Equal(new Pointing(new Point(20, 0), PointerWay.Up, true, PointerSays.OffSecond), CoachPointer.Point(CoachTip.Anchor, world, change));

        world.View = onTheOld with { First = "one" };
        var on = CoachPointer.Point(CoachTip.Anchor, world, change)!;
        Assert.Equal((PointerSays.ClipSecond, new Point(20.5, 0)), (on.Says, on.At));

        world.View = onTheOld with { First = "one", Second = "two" };
        var off = CoachPointer.Point(CoachTip.Anchor, world, change)!;
        Assert.Equal((PointerSays.OffFirst, new Point(20, 0)), (off.Says, off.At));

        world.View = Made.Standing(20.5) with { Second = "two" };
        Assert.Equal(PointerSays.ClipFirst, CoachPointer.Point(CoachTip.Anchor, world, change)!.Says);

        world.View = Made.Standing(20.5) with { First = "two", Second = "two" };
        Assert.Null(CoachPointer.Point(CoachTip.Anchor, world, change));
        Assert.Null(CoachPointer.Point(CoachTip.Anchor, world));
    }

    [Fact]
    public void Points_a_little_along_the_next_rope_from_the_anchor_while_a_clip_still_takes_the_old_one()
    {
        var world = new Route { View = Made.Standing(19.6) with { First = "one" } };
        var next = CoachPointer.Point(CoachTip.Anchor, world, new Changeover(new Point(20, 0), "one", "two"))!;

        Assert.Equal((PointerWay.Up, true, PointerSays.ClipSecond), (next.Way, next.AtThePlace, next.Says));
        Assert.Equal(20.6, next.At.X, 6);
        Assert.Equal(0, next.At.Y);
    }

    [Fact]
    public void At_a_ropes_end_with_no_next_one_points_at_the_carabiner_then_the_jumar_to_take_off()
    {
        var world = new Route();
        var change = new Changeover(new Point(30, 0), "two", null);
        world.View = Made.Standing(30.7) with { First = "two", Second = "two", SecondAt = new Point(30, 0) };
        var carabiner = CoachPointer.Point(CoachTip.RopeEnd, world, change)!;
        world.View = Made.Standing(30.7) with { First = "two", FirstAt = new Point(30, 0) };

        Assert.Equal((PointerSays.OffSecond, new Point(30, 0)), (carabiner.Says, carabiner.At));
        Assert.Equal(PointerSays.OffFirst, CoachPointer.Point(CoachTip.RopeEnd, world, change)!.Says);
    }

    [Fact]
    public void Points_up_a_walls_ladder_from_its_foot_down_it_from_its_top_and_along_a_crossing()
    {
        var world = new Route { View = Made.Standing(39.5) };
        var up = CoachPointer.Point(CoachTip.LadderUp, world)!;
        Assert.Equal((PointerWay.Up, false, PointerSays.Up), (up.Way, up.AtThePlace, up.Says));
        Assert.Equal(40, up.At.X);
        Assert.True(up.At.Y > 1.9);

        world.View = Made.Standing(40.3) with { Y = 5 };
        var down = CoachPointer.Point(CoachTip.LadderDown, world)!;
        Assert.Equal((PointerWay.Down, PointerSays.Down), (down.Way, down.Says));
        Assert.InRange(down.At.Y, 4, 5);

        world.View = Made.Standing(49.5);
        var across = CoachPointer.Point(CoachTip.Crossing, world)!;
        Assert.Equal((PointerWay.Right, PointerSays.Cross), (across.Way, across.Says));
        Assert.True(across.At.X > 50);
        world.View = Made.Standing(56.4);
        Assert.Equal(PointerWay.Left, CoachPointer.Point(CoachTip.Crossing, world)!.Way);

        world.View = Made.Standing(33);
        Assert.Null(CoachPointer.Point(CoachTip.LadderUp, world));
    }

    [Fact]
    public void Points_at_the_ice_where_the_next_pick_bites_well_and_over_the_lip()
    {
        var world = new Route { Face = (new Point(60, 0), new Point(60, 3)), View = Made.Standing(59.6), PickAt = new Point(60, 1.7) };
        Assert.Equal(new Pointing(new Point(60, 1.7), PointerWay.Left, true, PointerSays.Pick), CoachPointer.Point(CoachTip.HangingNoJumar, world));

        world.View = Made.Standing(60) with { Y = 1.5, OnIce = true };
        world.PickAt = new Point(60.3, 3);
        Assert.Equal(new Pointing(new Point(60.3, 3), PointerWay.Down, true, PointerSays.PickOver), CoachPointer.Point(CoachTip.CrevasseFloor, world));
        world.PickAt = null;
        Assert.Null(CoachPointer.Point(CoachTip.CrevasseFloor, world));
    }

    [Fact]
    public void Points_down_a_face_from_its_lip_at_the_ice_to_step_down_onto_and_down_its_rope_to_lower()
    {
        var world = new Route { Face = (new Point(60, 0), new Point(60, 3)), View = Made.Standing(60.4) with { Y = 3 } };
        var step = CoachPointer.Point(CoachTip.IceDown, world)!;
        var lower = CoachPointer.Point(CoachTip.Rappel, world)!;

        Assert.Equal((PointerWay.Right, true, PointerSays.StepDown), (step.Way, step.AtThePlace, step.Says));
        Assert.Equal(60, step.At.X);
        Assert.True(step.At.Y < 3);
        Assert.Equal((PointerWay.Down, false, PointerSays.Lower), (lower.Way, lower.AtThePlace, lower.Says));
    }

    [Fact]
    public void Points_up_the_rope_over_a_hanging_climber_and_at_the_carabiner_the_jumar_goes_beside()
    {
        var world = new Route { View = Made.Standing(53) with { Y = -4, Falling = true, Hanging = true, First = "one", Second = "one" } };
        var up = CoachPointer.Point(CoachTip.Hanging, world)!;
        Assert.Equal((PointerWay.Up, false, PointerSays.ClimbRope), (up.Way, up.AtThePlace, up.Says));
        Assert.True(up.At.Y > -2);

        world.View = Made.Standing(53) with { Y = -4, Hanging = true, Second = "one", SecondAt = new Point(53, -3) };
        Assert.Equal(new Pointing(new Point(53, -3), PointerWay.Down, true, PointerSays.JumarOn), CoachPointer.Point(CoachTip.HangingCarabiner, world));
    }

    [Fact]
    public void Points_at_the_edge_to_pull_a_partner_out_and_at_a_fallen_ladders_end_to_set_it_back()
    {
        var world = new Route { View = Made.Standing(47), Lift = new Point(50, 0) };
        Assert.Equal(new Pointing(new Point(50, 0), PointerWay.Down, true, PointerSays.Haul), CoachPointer.Point(CoachTip.Haul, world));
        world.Lift = null;
        Assert.Null(CoachPointer.Point(CoachTip.Haul, world));

        world.View = Made.Standing(49);
        world.Conditions["crevasse"] = LadderCondition.Broken;
        Assert.Equal(new Pointing(new Point(50, 0), PointerWay.Down, true, PointerSays.Raise), CoachPointer.Point(CoachTip.LadderBroken, world));
    }

    [Theory]
    [InlineData(LadderCondition.Whole)]
    [InlineData(LadderCondition.Creaking)]
    public void The_repair_marker_points_at_a_broken_ladder_even_when_another_ladder_is_nearer(LadderCondition nearby)
    {
        var world = new Route { View = Made.Standing(49.2) };
        world.Shapes["wall"] = [new Point(49, 0), new Point(49, 5)];
        world.Conditions["wall"] = nearby;
        world.Conditions["crevasse"] = LadderCondition.Broken;

        var marker = CoachPointer.Point(CoachTip.LadderBroken, world);

        Assert.Equal(new Pointing(new Point(50, 0), PointerWay.Down, true, PointerSays.Raise), marker);
    }

    [Fact]
    public void Points_back_from_a_cracking_serac_on_from_a_standing_one_and_at_the_boots_of_a_loose_crampon()
    {
        var world = new Route { View = Made.Standing(70) };

        var back = CoachPointer.Point(CoachTip.SeracCrack, world)!;
        Assert.Equal((PointerWay.Left, PointerSays.BackOff), (back.Way, back.Says));
        Assert.True(back.At.X < 69);
        Assert.Equal((PointerWay.Right, PointerSays.MoveOn), (CoachPointer.Point(CoachTip.StoppedUnderSeracs, world)!.Way, CoachPointer.Point(CoachTip.StoppedUnderSeracs, world)!.Says));
        Assert.Equal(PointerSays.Refit, CoachPointer.Point(CoachTip.CramponLoose, world)!.Says);
        world.View = Made.Standing(52) with { Ladder = "crevasse" };
        Assert.Null(CoachPointer.Point(CoachTip.CramponLoose, world));
    }
}
