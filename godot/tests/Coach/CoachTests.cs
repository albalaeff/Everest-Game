using Everest.Core.Coach;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Coaching;

/// <summary>The coach (#192), ported from today's src/interface/coach.ts with its tests: one thing at a
/// time, where the route first needs it, the warnings whenever they matter; and what the Godot game
/// changes: the faces of ice left to the ice tools' coach (#456), and nothing said or learnt of what the
/// body does while it climbs for the player.</summary>
public class CoachTests
{
    private static CoachTip? After(Coach coach, FakeWorld world, double seconds = 0.1) => coach.Tip(world, seconds);

    private static (Coach Coach, Kept Kept) Fresh()
    {
        var kept = new Kept();
        return (new Coach(kept), kept);
    }

    /// <summary>A coach that has learnt the walk.</summary>
    private static (Coach Coach, FakeWorld World) Walked()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Walking(4) };
        After(coach, world);
        return (coach, world);
    }

    private static Injury Leg(InjuryKind kind, InjuryPart part = InjuryPart.Leg, bool splinted = false) =>
        new(part, kind, 1, false, splinted, 0);

    [Fact]
    public void Starts_with_the_walk_and_lets_it_go_once_the_climber_has_walked_a_few_metres()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld();

        Assert.Equal(CoachTip.Walk, After(coach, world));
        world.View = Made.Walking(4);
        Assert.Null(After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Shows_the_clip_by_a_rope_within_reach_and_lets_it_go_once_both_cowstails_are_on_one()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(12) };
        After(coach, world);

        Assert.Equal(CoachTip.Clip, After(coach, world));
        // One cowstail on isn't clipped in: the tip stays for the other.
        world.View = Made.Standing(12) with { Second = "one" };
        Assert.Equal(CoachTip.Clip, After(coach, world, Coach.LeastSeconds));
        world.View = Made.Standing(12) with { First = "one", Second = "one" };
        Assert.NotEqual(CoachTip.Clip, After(coach, world, Coach.LeastSeconds));
        // Learnt: it doesn't come back at the next rope.
        world.View = Made.Standing(25);
        Assert.NotEqual(CoachTip.Clip, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Shows_the_changeover_past_an_anchor_until_both_cowstails_are_on_the_next_rope()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(20.5) with { First = "one", Second = "one", Walking = Direction.Right } };

        Assert.Equal(CoachTip.Anchor, After(coach, world));
        Assert.Equal(new Point(20, 0), coach.Changeover!.Anchor);
        Assert.Equal(("one", "two"), (coach.Changeover.From, coach.Changeover.Next));
        // It stays through each step, one cowstail at a time.
        foreach (var (first, second) in new (string?, string?)[] { ("one", null), ("one", "two"), (null, "two") })
        {
            world.View = Made.Standing(20.5) with { First = first, Second = second };
            Assert.Equal(CoachTip.Anchor, After(coach, world, Coach.LeastSeconds));
        }
        world.View = Made.Standing(20.5) with { First = "two", Second = "two" };
        Assert.NotEqual(CoachTip.Anchor, After(coach, world, Coach.LeastSeconds));
        Assert.Null(coach.Changeover);
    }

    [Fact]
    public void Shows_the_changeover_unasked_only_before_the_first_is_done_and_after_that_where_the_rope_holds_the_player()
    {
        var kept = new Kept { Text = """["walk","clip","anchor"]""" };
        var learnt = new Coach(kept);
        var world = new FakeWorld { View = Made.Standing(20.5) with { First = "one", Second = "one" } };
        var passing = After(learnt, world);
        world.View = Made.Standing(20.6) with { First = "one", Second = "one", Walking = Direction.Right, HeldBack = HeldBack.Rope };

        Assert.Null(passing);
        Assert.Equal(CoachTip.Anchor, After(learnt, world));
        world.View = Made.Standing(20.6) with { First = "one" };
        Assert.Equal(CoachTip.Anchor, After(learnt, world, Coach.LeastSeconds));
    }

    [Fact]
    public void At_a_ropes_end_with_no_next_rope_where_it_holds_the_player_has_both_cowstails_off()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(30.7) with { First = "two", Second = "two", Walking = Direction.Right } };
        var going = After(coach, world);
        world.View = Made.Standing(30.8) with { First = "two", Second = "two", Walking = Direction.Right, HeldBack = HeldBack.Rope };
        var held = After(coach, world, Coach.LeastSeconds);
        var change = coach.Changeover;
        world.View = Made.Standing(30.8) with { First = "two" };
        var halfway = After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(30.8);

        Assert.NotEqual(CoachTip.RopeEnd, going);
        Assert.Equal(CoachTip.RopeEnd, held);
        Assert.Equal((new Point(30, 0), "two", (string?)null), (change!.Anchor, change.From, change.Next));
        Assert.Equal(CoachTip.RopeEnd, halfway);
        Assert.NotEqual(CoachTip.RopeEnd, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Lets_a_changeover_go_once_the_player_walks_away_from_its_anchor()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(20.5) with { First = "one", Second = "one" } };
        After(coach, world);
        world.View = Made.Standing(16) with { First = "one", Second = "one", Moving = true, Walking = Direction.Left };

        Assert.NotEqual(CoachTip.Anchor, After(coach, world, Coach.LeastSeconds));
        Assert.Null(coach.Changeover);
    }

    [Fact]
    public void Shows_the_jumar_whenever_its_grip_holds_a_walking_climber_back_learnt_or_not()
    {
        var (coach, _) = Fresh();
        var held = Made.Standing(15) with { First = "one", Second = "one", Walking = Direction.Right, HeldBack = HeldBack.Jumar };
        var world = new FakeWorld { View = held };

        Assert.Equal(CoachTip.Jumar, After(coach, world));
        world.View = Made.Standing(15.5) with { First = "one", Second = "one", JumarHeld = true, Moving = true };
        Assert.NotEqual(CoachTip.Jumar, After(coach, world, Coach.LeastSeconds));
        world.View = held with { X = 18 };
        Assert.Equal(CoachTip.Jumar, After(coach, world, Coach.LeastSeconds));
        world.View = held with { X = 18, HeldBack = null };
        Assert.NotEqual(CoachTip.Jumar, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Shows_the_ladder_up_a_wall_at_its_foot_and_the_crossing_at_a_ladder_over_a_crevasse()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(39.5) };
        Assert.Equal(CoachTip.LadderUp, After(coach, world));
        world.View = Made.Standing(49.5);
        Assert.Equal(CoachTip.Crossing, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Warns_of_blue_ice_ahead_and_of_seracs_overhead()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Walking(67) };
        Assert.Equal(CoachTip.Ice, After(coach, world));
        world.View = Made.Walking(92);
        Assert.Equal(CoachTip.Seracs, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Keeps_whats_done_and_teaches_it_no_more()
    {
        var (coach, kept) = Fresh();
        var world = new FakeWorld { View = Made.Walking(4) };
        After(coach, world);
        world.View = Made.Standing(12) with { First = "one", Second = "one" };
        After(coach, world, Coach.LeastSeconds);
        var again = new Coach(kept);
        world.View = Made.Standing(0);

        Assert.Equal("""["clip","walk"]""", kept.Text);
        Assert.Null(again.Tip(world, 0.1));
        world.View = Made.Standing(12);
        Assert.Null(again.Tip(world, 0.1));
    }

    [Fact]
    public void Reads_a_kept_file_it_cant_make_sense_of_as_nothing_learnt()
    {
        var coach = new Coach(new Kept { Text = "{not a list" });
        var named = new Coach(new Kept { Text = """["walk","no-such-tip"]""" });
        var world = new FakeWorld();

        Assert.Equal(CoachTip.Walk, coach.Tip(world, 0.1));
        Assert.True(named.Learnt(CoachTip.Walk));
        Assert.Null(named.Tip(world, 0.1));
    }

    private sealed class UnreadableStorage(Exception error) : ICoachStorage
    {
        public string? Written { get; private set; }

        public string? Load() => throw error;

        public void Store(string kept) => Written = kept;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Keeps_teaching_without_replacing_unreadable_progress(bool accessDenied)
    {
        Exception error = accessDenied ? new UnauthorizedAccessException() : new IOException();
        var storage = new UnreadableStorage(error);
        var coach = new Coach(storage);
        var world = new FakeWorld();

        Assert.Equal(CoachTip.Walk, After(coach, world));
        world.View = Made.Walking(4);
        Assert.Null(After(coach, world, Coach.LeastSeconds));
        Assert.True(coach.Learnt(CoachTip.Walk));
        Assert.Null(storage.Written);
    }

    [Fact]
    public void Holds_a_tip_a_few_seconds_at_least_so_it_can_be_read()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld();
        After(coach, world);
        world.View = Made.Walking(4);

        Assert.Equal(CoachTip.Walk, After(coach, world, Coach.LeastSeconds / 2));
    }

    [Fact]
    public void Tells_a_hanging_climber_how_to_climb_back_before_anything_else()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(52) with { Falling = true, Hanging = true, First = "one", Second = "one" } };

        Assert.Equal(CoachTip.Hanging, After(coach, world));
    }

    [Fact]
    public void Tells_a_climber_whose_steps_are_careless_on_blue_ice_or_a_ladder_to_take_care_and_not_on_snow()
    {
        var (coach, world) = Walked();
        world.View = Made.Walking(75) with { Second = "one", SlipChance = 0.05 };
        var onIce = After(coach, world, Coach.LeastSeconds);
        world.View = Made.Walking(30) with { SlipChance = 0.05 };
        var onSnow = After(coach, world, Coach.LeastSeconds);
        world.View = Made.Walking(75) with { Second = "one", SlipChance = 0.01 };
        var careful = After(coach, world, Coach.LeastSeconds);

        Assert.Equal(CoachTip.Careless, onIce);
        Assert.NotEqual(CoachTip.Careless, onSnow);
        Assert.NotEqual(CoachTip.Careless, careful);
    }

    [Fact]
    public void Warns_an_unclipped_climber_by_a_crevasses_ladder_a_rope_within_reach()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { Ropes = ["one", "two", "crevasse-rope"], View = Made.Standing(49), Within = () => "crevasse-rope" };

        Assert.Equal(CoachTip.Unclipped, After(coach, world));
    }

    [Fact]
    public void Warns_a_climber_who_stops_under_the_seracs_and_not_one_who_keeps_moving()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Walking(95) };
        After(coach, world);
        After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(95);

        Assert.Equal(CoachTip.StoppedUnderSeracs, After(coach, world, Coach.StoppedSeconds + 0.1));
    }

    [Fact]
    public void Tells_a_climber_whose_crampon_came_loose_to_refit_it_until_they_kneel_to()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(30) with { CramponLoose = true };
        var loose = After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(30) with { CramponLoose = true, Refitting = true };

        Assert.Equal(CoachTip.CramponLoose, loose);
        Assert.NotEqual(CoachTip.CramponLoose, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Drops_the_manual_crampon_tip_immediately_on_hand_back_to_assisted_climbing()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(30) with { OnIce = true, CramponLoose = true };
        Assert.Equal(CoachTip.CramponLoose, After(coach, world));

        world.Assisted = true;
        Assert.NotEqual(CoachTip.CramponLoose, After(coach, world));

        world.Assisted = false;
        Assert.Equal(CoachTip.CramponLoose, After(coach, world));
    }

    [Fact]
    public void Says_the_headlamp_has_died_as_the_dark_comes_for_a_while_not_all_the_way_to_dawn()
    {
        var (coach, world) = Walked();
        world.View = Made.Walking(30);
        world.Dark = true;
        var died = After(coach, world, Coach.LeastSeconds);
        var later = After(coach, world, Coach.DarkSeconds);

        Assert.Equal(CoachTip.Lamp, died);
        Assert.NotEqual(CoachTip.Lamp, later);
    }

    [Fact]
    public void Says_the_serac_is_cracking_at_once_whatever_else_it_was_saying()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(12) };
        After(coach, world);
        world.View = Made.Walking(86);
        world.Going = HazardKind.Serac;

        Assert.Equal(CoachTip.SeracCrack, After(coach, world));
        world.Going = null;
        Assert.NotEqual(CoachTip.SeracCrack, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Says_the_ladder_under_the_player_creaks()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Walking(53) with { Ladder = "crevasse" } };
        world.Conditions["crevasse"] = LadderCondition.Creaking;

        Assert.Equal(CoachTip.LadderCreak, After(coach, world));
    }

    [Fact]
    public void Says_a_gust_is_coming_at_once()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Walking(60) };
        After(coach, world);
        world.Jolting = JoltKind.Gust;

        Assert.Equal(CoachTip.Gust, After(coach, world));
        world.Jolting = null;
        Assert.NotEqual(CoachTip.Gust, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Says_the_players_lashed_ladder_is_twisting_and_only_to_one_on_it()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Walking(53) with { Ladder = "crevasse" }, Jolting = JoltKind.Twist };
        var onIt = After(coach, world);
        world.View = Made.Walking(45);
        var offIt = After(coach, world, Coach.LeastSeconds);

        Assert.Equal(CoachTip.LadderTwist, onIt);
        Assert.NotEqual(CoachTip.LadderTwist, offIt);
    }

    [Fact]
    public void Tells_the_player_someone_is_passing_them_on_their_rope()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(15) with { Second = "one" }, Passer = true };

        Assert.Equal(CoachTip.Passing, After(coach, world));
    }

    [Fact]
    public void Says_a_bouncing_ladder_is_no_place_to_stand_and_a_front_point_stand_held_too_long()
    {
        var (coach, _) = Fresh();
        var bounced = new FakeWorld { View = Made.Standing(53) with { Ladder = "crevasse", StillChance = 0.2 } };
        var onPoints = new FakeWorld { View = Made.Standing(45) with { OnIce = true, StillChance = 0.02 } };
        var brief = After(coach, onPoints, Coach.StanceSeconds / 2);
        var held = After(coach, onPoints, Coach.StanceSeconds);

        Assert.Equal(CoachTip.LadderBounced, After(Fresh().Coach, bounced));
        Assert.NotEqual(CoachTip.FrontPoints, brief);
        Assert.Equal(CoachTip.FrontPoints, held);
    }

    [Fact]
    public void Says_to_wait_at_the_end_of_a_ladder_someones_on_until_the_player_has_waited_and_crossed_one_alone()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(49.5) with { First = "one", Second = "one" };
        world.On["crevasse"] = 1;
        var taken = After(coach, world, Coach.LeastSeconds);
        var still = After(coach, world, Coach.LeastSeconds);
        world.On.Clear();
        world.View = Made.Walking(52) with { Ladder = "crevasse" };
        After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(39.5);
        world.On["wall"] = 1;
        var again = After(coach, world, Coach.LeastSeconds);

        Assert.Equal(CoachTip.LadderWait, taken);
        Assert.Equal(CoachTip.LadderWait, still);
        Assert.NotEqual(CoachTip.LadderWait, again);
    }

    [Fact]
    public void Warns_the_player_on_a_ladder_with_someone_else_on_it_before_its_bounce()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(53) with { Ladder = "crevasse", StillChance = 0.2 } };
        world.On["crevasse"] = 1;
        var shared = After(coach, world);
        world.On.Clear();
        var alone = After(coach, world, Coach.LeastSeconds);
        world.On["crevasse"] = 1;

        Assert.Equal(CoachTip.LadderShared, shared);
        Assert.True(Coach.IsWarning(CoachTip.LadderShared));
        Assert.Equal(CoachTip.LadderBounced, alone);
        Assert.Equal(CoachTip.LadderShared, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Says_a_broken_ladder_is_to_be_set_back_by_one_waiting_at_its_end()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(50.5);
        world.Conditions["crevasse"] = LadderCondition.Broken;

        Assert.Equal(CoachTip.LadderBroken, After(coach, world, Coach.LeastSeconds));
        world.Conditions.Clear();
        Assert.NotEqual(CoachTip.LadderBroken, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Tells_the_player_a_partner_hangs_on_the_rope_until_they_are_hauling()
    {
        var (coach, world) = Walked();
        world.Partner = true;
        world.View = Made.Standing(49);

        Assert.Equal(CoachTip.Haul, After(coach, world));
        world.View = Made.Standing(49) with { Hauling = true, HaulHeld = true };
        Assert.NotEqual(CoachTip.Haul, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Says_nothing_to_the_dead()
    {
        var (coach, _) = Fresh();
        var world = new FakeWorld { View = Made.Standing(52) with { Dead = true, Falling = true } };

        Assert.Null(After(coach, world));
    }

    [Fact]
    public void Leaves_the_faces_of_ice_climbed_on_the_tools_to_the_ice_tools_coach()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(60);
        world.Wall = IceWallEnd.Foot;
        var atTheFoot = After(coach, world, Coach.LeastSeconds);
        world.Wall = null;
        world.View = Made.Standing(60) with { OnIce = true, PickPoor = true };
        var onIt = After(coach, world, Coach.LeastSeconds);

        Assert.Null(atTheFoot);
        Assert.Null(onIt);
    }

    [Fact]
    public void Says_whats_been_learnt_climbing_on_the_tools_once_a_face_is_climbed_and_theyre_off_it()
    {
        var (coach, world) = Walked();
        var before = coach.Learnt(CoachTip.OnIce);
        world.View = Made.Standing(60) with { OnIce = true, Picks = [new Point(60, 2)] };
        After(coach, world, Coach.LeastSeconds);
        var onIt = coach.Learnt(CoachTip.OnIce);
        world.View = Made.Standing(60);
        After(coach, world, Coach.LeastSeconds);

        Assert.False(before);
        Assert.False(onIt);
        Assert.True(coach.Learnt(CoachTip.OnIce));
    }

    [Fact]
    public void Teaches_the_step_down_onto_the_ice_at_a_lip_with_no_ladder()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(60);
        world.Wall = IceWallEnd.Lip;

        Assert.Equal(CoachTip.IceDown, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Still_teaches_the_step_down_after_a_wall_climbed_up_and_lets_it_go_once_theyve_stepped_down()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(60);
        world.Wall = IceWallEnd.Foot;
        After(coach, world, Coach.LeastSeconds);
        world.Wall = null;
        world.View = Made.Standing(60) with { OnIce = true };
        After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(64);
        After(coach, world, Coach.LeastSeconds);
        world.Wall = IceWallEnd.Lip;
        var atALip = After(coach, world, Coach.LeastSeconds);
        world.Wall = null;
        world.View = Made.Standing(64) with { OnIce = true };
        After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(64);
        After(coach, world, Coach.LeastSeconds);
        world.Wall = IceWallEnd.Lip;

        Assert.Equal(CoachTip.IceDown, atALip);
        Assert.NotEqual(CoachTip.IceDown, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Teaches_the_rope_down_a_step_of_ice_and_lets_it_go_once_theyve_lowered_themselves()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(60);
        world.Wall = IceWallEnd.Rope;
        var atTheLip = After(coach, world, Coach.LeastSeconds);
        world.Wall = null;
        world.View = Made.Standing(60) with { Lowering = true };
        After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(64);
        After(coach, world, Coach.LeastSeconds);
        world.Wall = IceWallEnd.Rope;

        Assert.Equal(CoachTip.Rappel, atTheLip);
        Assert.NotEqual(CoachTip.Rappel, After(coach, world, Coach.LeastSeconds));
    }

    [Fact]
    public void Tells_one_who_hangs_what_gets_them_out_the_jumar_on_the_rope_the_jumar_to_clip_on_or_the_tools()
    {
        var (coach, world) = Walked();
        var hanging = Made.Standing(52) with { Falling = true, Hanging = true, Second = "one" };
        world.View = hanging with { First = "one" };
        var onTheJumar = After(coach, world);
        world.View = hanging;
        var onACarabiner = After(coach, world);
        world.View = hanging with { Gear = new Gear(false, 1) };

        Assert.Equal(CoachTip.Hanging, onTheJumar);
        Assert.Equal(CoachTip.HangingCarabiner, onACarabiner);
        Assert.Equal(CoachTip.HangingNoJumar, After(coach, world));
    }

    [Fact]
    public void Tells_one_alive_down_a_crevasse_off_the_rope_to_climb_out_on_their_tools()
    {
        var (coach, world) = Walked();
        world.View = Made.Standing(52);
        world.DeadEnd = true;

        Assert.Equal(CoachTip.CrevasseFloor, After(coach, world));
    }

    [Fact]
    public void Tells_a_player_with_a_broken_leg_to_lie_still_and_one_with_a_broken_arm_what_it_cant_hold()
    {
        var world = new FakeWorld();
        var coach = new Coach(null);
        world.View = Made.Standing(30) with { Down = true, Injuries = [Leg(InjuryKind.Fracture)] };
        var brokenLeg = coach.Tip(world, 1);
        world.View = Made.Standing(30) with { Down = true, Injuries = [Leg(InjuryKind.OpenFracture, InjuryPart.Arm)] };
        var brokenArm = coach.Tip(world, 1);

        Assert.Equal(CoachTip.BrokenLeg, brokenLeg);
        Assert.Equal(CoachTip.BrokenArm, brokenArm);
        Assert.True(Coach.IsWarning(CoachTip.BrokenLeg));
    }

    [Fact]
    public void Says_theyre_hauled_up_and_carried_over_anything_else_where_they_lie()
    {
        var world = new FakeWorld { DeadEnd = true };
        var coach = new Coach(null);
        world.View = Made.Standing(30) with { Down = true, Hauled = true, Injuries = [Leg(InjuryKind.Fracture)] };
        var hauled = coach.Tip(world, 1);
        world.View = Made.Standing(30) with { CarriedBy = "pemba", Injuries = [Leg(InjuryKind.Fracture)] };
        var carried = coach.Tip(world, 1);

        Assert.Equal(CoachTip.HauledUp, hauled);
        Assert.Equal(CoachTip.Carried, carried);
    }

    [Fact]
    public void Says_what_a_sprain_means_for_a_few_seconds_and_lets_it_go_once_its_wrapped()
    {
        var world = new FakeWorld();
        var coach = new Coach(null);
        world.View = Made.Standing(30) with { Injuries = [Leg(InjuryKind.Sprain)] };
        var first = coach.Tip(world, 1);
        var later = coach.Tip(world, Coach.SprainSeconds);
        world.View = Made.Standing(30) with { Injuries = [Leg(InjuryKind.Sprain, splinted: true)] };
        var wrapped = coach.Tip(world, 1);

        Assert.Equal(CoachTip.Sprained, first);
        Assert.NotEqual(CoachTip.Sprained, later);
        Assert.NotEqual(CoachTip.Sprained, wrapped);
    }

    [Fact]
    public void Tells_a_rescuer_each_next_thing_to_do_for_a_partner_who_lies_hurt()
    {
        var world = new FakeWorld { View = Made.Standing(30) };
        var coach = new Coach(null);
        var said = Enum.GetValues<CasualtyStage>().Select(stage =>
        {
            world.Hurt = stage;
            return coach.Tip(world, Coach.LeastSeconds);
        }).ToList();
        world.Hurt = null;
        world.View = Made.Standing(30) with { Carrying = "anna" };
        var carrying = coach.Tip(world, 1);

        Assert.Equal(
            new CoachTip?[]
            {
                CoachTip.CasualtyAid,
                CoachTip.CasualtyNoFirstAid,
                CoachTip.CasualtyAnchor,
                CoachTip.CasualtyNoRescueKit,
                CoachTip.CasualtyRopeDown,
                CoachTip.CasualtyRopeUp,
                CoachTip.CasualtyHaul,
                CoachTip.CasualtyCarry,
            },
            said);
        Assert.Equal(CoachTip.Carrying, carrying);
    }

    [Fact]
    public void Says_nothing_of_a_partner_to_one_who_lies_hurt_themselves()
    {
        var world = new FakeWorld { Hurt = CasualtyStage.Aid, View = Made.Standing(30) with { Down = true, Injuries = [Leg(InjuryKind.Fracture)] } };
        var coach = new Coach(null);

        Assert.Equal(CoachTip.BrokenLeg, coach.Tip(world, 1));
    }

    [Fact]
    public void While_the_body_climbs_for_the_player_says_nothing_of_what_it_does_and_learns_none_of_it()
    {
        var (coach, kept) = Fresh();
        var world = new FakeWorld { Assisted = true, View = Made.Walking(4) };
        After(coach, world);
        world.View = Made.Standing(12);
        var atARope = After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(12) with { First = "one", Second = "one" };
        After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(49.5) with { First = "one", Second = "one" };
        var atACrossing = After(coach, world, Coach.LeastSeconds);
        world.View = Made.Standing(52) with { Falling = true, Hanging = true, First = "one", Second = "one" };
        var hanging = After(coach, world);

        Assert.Null(atARope);
        Assert.Null(atACrossing);
        Assert.Null(hanging);
        Assert.Equal("""["walk"]""", kept.Text);
        Assert.False(coach.Learnt(CoachTip.Clip));
    }

    [Fact]
    public void While_the_body_climbs_still_warns_of_what_the_player_does_stop_go_back_hold_F()
    {
        var (coach, world) = Walked();
        world.Assisted = true;
        world.View = Made.Walking(86);
        world.Going = HazardKind.Serac;
        var crack = After(coach, world);
        world.Going = null;
        world.Jolting = JoltKind.Gust;
        var gust = After(coach, world);
        world.Jolting = null;
        world.Partner = true;
        world.View = Made.Standing(49);
        var haul = After(coach, world);
        world.Partner = false;
        world.Hurt = CasualtyStage.Aid;
        var aid = After(coach, world);

        Assert.Equal(new CoachTip?[] { CoachTip.SeracCrack, CoachTip.Gust, CoachTip.Haul, CoachTip.CasualtyAid }, [crack, gust, haul, aid]);
    }

    [Fact]
    public void Names_every_tip_as_content_names_it()
    {
        Assert.Equal("serac-crack", Coach.Name(CoachTip.SeracCrack));
        Assert.Equal("casualty-no-first-aid", Coach.Name(CoachTip.CasualtyNoFirstAid));
        Assert.Equal(Enum.GetValues<CoachTip>().Length, Coach.Order.Distinct().Count());
    }
}
