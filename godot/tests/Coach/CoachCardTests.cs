using Everest.Content;
using Everest.Core;
using Everest.Core.Coach;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Coaching;

/// <summary>What the coach shows for its tip (#192): the card's words in both languages, what it's about
/// and its glyph, the changeover's steps and the clip's gear lines ticked as they're done, the warning's
/// red, and the things marked in the world; and the coach on the real Icefall, read from the C# core.</summary>
public class CoachCardTests
{
    private static readonly TextFile Coaching = TextFile.Parse(Repository.Text("content/coach.json"));
    private static readonly TextFile Hud = TextFile.Parse(Repository.Text("content/hud.json"));

    private static (Texts Said, Texts Hud) In(Language language) => (Coaching.In(language), Hud.In(language));

    /// <summary>A coach showing <paramref name="tip"/>'s card, as the world stands.</summary>
    private static Coach Showing(FakeWorld world)
    {
        var coach = new Coach(null);
        coach.Tip(world, 0.1);
        return coach;
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public void Every_tip_has_what_its_about_a_glyph_and_its_words_the_body_climbing_or_not(string code)
    {
        var (said, hud) = In(code == "ru" ? Language.Russian : Language.English);
        foreach (var tip in Enum.GetValues<CoachTip>())
        {
            var (topic, glyph) = CoachCard.Topic(tip);
            Assert.True(hud.Has(topic), $"{tip}: {topic}");
            Assert.True(File.Exists(Path.Combine(GodotFolder, "icons", "ui", $"{glyph}.svg")), $"{tip}: {glyph}");
            foreach (var assisted in new[] { false, true })
            {
                var (own, name) = CoachCard.WordsOf(tip, assisted);
                Assert.True((own ? hud : said).Has(name), $"{tip}: {name}");
            }
        }
    }

    [Fact]
    public void Says_the_first_person_games_keys_for_the_walk_and_what_the_body_does_while_it_climbs()
    {
        var (said, hud) = In(Language.English);
        var world = new FakeWorld();
        var manual = CoachCard.Of(Showing(world), world, said, hud)!;
        world.Assisted = true;
        var assisted = CoachCard.Of(Showing(world), world, said, hud)!;

        Assert.Equal((CoachTip.Walk, false, "Walking", "walk"), (manual.Tip, manual.Warning, manual.Topic, manual.Glyph));
        Assert.StartsWith("Hold W to walk where you look", manual.Words);
        Assert.StartsWith("Hold W to walk on along the route", assisted.Words);
        Assert.Contains("climbs the ladders for you", assisted.Words);
        Assert.Empty(manual.Steps);
    }

    [Theory]
    [InlineData("en", "Gamepad: Start pauses; use keyboard and mouse to climb")]
    [InlineData("ru", "Геймпад: Start — пауза; для восхождения нужны клавиатура и мышь")]
    public void Beginner_walk_explains_the_gamepad_limit(string code, string gamepad)
    {
        var (said, hud) = In(code == "ru" ? Language.Russian : Language.English);
        var world = new FakeWorld { Assisted = true };
        var card = CoachCard.Of(Showing(world), world, said, hud)!;
        Assert.Equal(CoachTip.Walk, card.Tip);
        Assert.Contains(gamepad, card.Words);
    }

    [Theory]
    [InlineData("en", false, "Click to look around.")]
    [InlineData("en", true, "Click to look around.")]
    [InlineData("ru", false, "Щёлкни, чтобы осмотреться.")]
    [InlineData("ru", true, "Щёлкни, чтобы осмотреться.")]
    public void Beginner_walk_explains_how_to_look(string code, bool assisted, string cue)
    {
        var (said, hud) = In(code == "ru" ? Language.Russian : Language.English);
        var world = new FakeWorld { Assisted = assisted };
        var card = CoachCard.Of(Showing(world), world, said, hud)!;
        Assert.Equal(CoachTip.Walk, card.Tip);
        Assert.Contains(cue, card.Words);
    }

    [Theory]
    [InlineData("en", "Danger of falling ice.")]
    [InlineData("ru", "Опасность падения льда.")]
    public void Warns_without_asking_for_a_turn_only_while_the_body_climbs_the_ice(string code, string alert)
    {
        var (said, hud) = In(code == "ru" ? Language.Russian : Language.English);
        var world = new FakeWorld { Going = HazardKind.Serac, Assisted = true, View = Made.Walking(86) };
        var coach = Showing(world);
        CardView Card() => CoachCard.Of(coach, world, said, hud)!;

        var ground = Card();
        Assert.Equal(CoachTip.SeracCrack, ground.Tip);
        Assert.Equal(said.Say("serac-crack.pc"), ground.Words);
        world.View = world.View with { OnIce = true };
        var ice = Card();
        Assert.Equal((ground.Tip, true, ground.Topic, "serac", alert), (ice.Tip, ice.Warning, ice.Topic, ice.Glyph, ice.Words));
        Assert.Empty(ice.Steps);

        world.Assisted = false;
        Assert.Equal(ground.Words, Card().Words);
        world.View = world.View with { OnIce = false };
        Assert.Equal(ground.Words, Card().Words);
        world.Assisted = true;
        Assert.Equal(ground.Words, Card().Words);
    }

    [Theory]
    [InlineData("en", "A gust could knock you off balance.")]
    [InlineData("ru", "От порыва ветра можно потерять равновесие.")]
    public void Gust_only_drops_the_stop_instruction_while_the_body_climbs_ice(string code, string alert)
    {
        var (said, hud) = In(code == "ru" ? Language.Russian : Language.English);
        string Words(bool assisted, bool onIce)
        {
            var (own, name) = CoachCard.WordsOf(CoachTip.Gust, assisted, onIce);
            return (own ? hud : said).Say(name);
        }

        // On high-pitch the same warning stays up as the climber steps over the lip.
        Assert.Equal(alert, Words(assisted: true, onIce: true));
        Assert.Equal(said.Say("gust.pc"), Words(assisted: true, onIce: false));
        Assert.Equal(said.Say("gust.pc"), Words(assisted: false, onIce: true));
        Assert.Equal(said.Say("gust.pc"), Words(assisted: false, onIce: false));
    }

    [Fact]
    public void Gust_remains_an_assisted_warning_below_serac_crack_and_above_haul()
    {
        Assert.True(Coach.IsWarning(CoachTip.Gust));
        Assert.DoesNotContain(CoachTip.Gust, Coach.BodyDoes);
        Assert.Equal([CoachTip.SeracCrack, CoachTip.Gust, CoachTip.Haul],
            Coach.Order.Where(tip => tip is CoachTip.SeracCrack or CoachTip.Gust or CoachTip.Haul));
    }

    [Theory]
    [InlineData("en", "Step left with {A}")]
    [InlineData("ru", "Нажми {A} и шагни влево")]
    public void Guides_the_manual_climber_back_onto_the_trail_before_the_first_ladder_rope(string code, string step)
    {
        var (said, hud) = In(code == "ru" ? Language.Russian : Language.English);
        var off = Made.Standing(39.4) with { First = "approach", Second = "approach", Side = 1.35, OnTrail = false };
        var world = new FakeWorld { View = off, Within = () => "approach", Ladders = ["block"], Ropes = ["approach", "block"] };
        world.Shapes["approach"] = [new Point(27, 0), new Point(39, 0)];
        world.Shapes["block"] = [new Point(40, 0), new Point(40, 3)];
        var coach = Showing(world);
        CardView Card() => CoachCard.Of(coach, world, said, hud)!;

        var cue = Card();
        Assert.Equal(CoachTip.LadderUp, cue.Tip);
        Assert.Contains(step, cue.Words);
        Assert.Empty(cue.Steps);
        Assert.Empty(CoachCard.Marks(coach, world, said));
        world.View = off with { Second = null };
        Assert.Equal(cue.Words, Card().Words);

        // The card can stay up while the player steps back in line or reaches the next rope.
        var usual = said.Say("ladder-up.pc");
        world.View = off with { OnTrail = true, Side = 1 };
        Assert.Equal(usual, Card().Words);
        world.View = off with { Side = -off.Side };
        Assert.Equal(usual, Card().Words);
        world.View = off with { First = null, Second = null };
        Assert.Equal(usual, Card().Words);
        world.View = off;
        world.Assisted = true;
        Assert.Equal(usual, Card().Words);
        world.Assisted = false;
        world.Within = () => "block";
        Assert.Equal(usual, Card().Words);
        world.View = off with { X = 39.6, OnTrail = true, Side = 1 };
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, Coach.LeastSeconds));
        Assert.Equal(said.Say("anchor.pc"), Card().Words);
        Assert.Equal("R", CoachCard.Marks(coach, world, said)[1].Key);
    }

    private static (Coach Coach, FakeWorld World) ApproachingLadder(string from = "approach", string next = "block")
    {
        var view = Made.Walking(39.4) with { First = from, Second = from };
        var world = new FakeWorld { View = view, Within = () => from, Ladders = [next], Ropes = [from, next] };
        world.Shapes[from] = [new Point(27, 0), new Point(39, 0)];
        world.Shapes[next] = [new Point(40, 0), new Point(40, 3)];
        var coach = new Coach(new Kept { Text = """["walk"]""" });
        Assert.Equal(CoachTip.LadderUp, coach.Tip(world, 0.1));
        world.View = view with { X = 39.6 };
        world.Within = () => next;
        return (coach, world);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public void Shows_the_first_ladder_changeover_from_the_first_available_clip_through_the_last_step(string code)
    {
        var (said, hud) = In(code == "ru" ? Language.Russian : Language.English);
        var (coach, world) = ApproachingLadder();
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, 0.1));
        var card = CoachCard.Of(coach, world, said, hud)!;
        Assert.Equal(said.Say("anchor.pc"), card.Words);
        Assert.Equal(["R", "R", "E", "E"], card.Steps.Select(step => CoachCard.Key(step.Words).Key));
        Assert.Equal([null, "R"], CoachCard.Marks(coach, world, said).Select(mark => mark.Key));

        world.View = world.View with { Second = "block", Ladder = "block" };
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, 0.1));
        Assert.Equal(ChangeoverStep.JumarOff, coach.Changeover!.Now(world.View));
        world.View = world.View with { First = null, Clipping = Cowstail.First };
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, 0.1));
        Assert.Equal(ChangeoverStep.JumarOn, coach.Changeover!.Going(world.View));
        Assert.Equal("E", CoachCard.Marks(coach, world, said)[1].Key);
        Assert.False(coach.Learnt(CoachTip.Anchor));

        world.View = world.View with { First = "block", Clipping = null };
        Assert.Null(coach.Tip(world, 0.1));
        Assert.Null(CoachCard.Of(coach, world, said, hud));
        Assert.Empty(CoachCard.Marks(coach, world, said));
        Assert.True(coach.Learnt(CoachTip.Anchor));
    }

    [Fact]
    public void Completing_the_changeover_before_stepping_on_the_ladder_returns_to_the_ladder_tip()
    {
        var (coach, world) = ApproachingLadder();
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, 0.1));
        world.View = world.View with { First = "block", Second = "block" };
        Assert.Equal(CoachTip.LadderUp, coach.Tip(world, 0.1));
    }

    [Fact]
    public void Finishing_the_first_changeover_does_not_hide_another_one_that_is_due()
    {
        var (coach, world) = ApproachingLadder();
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, 0.1));
        world.Ropes = [.. world.Ropes, "next"];
        world.Shapes["next"] = [new Point(40, 3), new Point(50, 3)];
        world.View = world.View with { X = 40, Y = 3, First = "block", Second = "block", HeldBack = HeldBack.Rope };
        world.Within = () => "next";
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, 0.1));
        Assert.Equal(("block", "next"), (coach.Changeover!.From, coach.Changeover.Next));
        Assert.Equal(ChangeoverStep.CarabinerOff, coach.Changeover.Now(world.View));
    }

    [Theory]
    [InlineData("approach-2", "block")]
    [InlineData("approach", "block-2")]
    [InlineData("popcorn-drop", "tower")]
    public void Other_rope_pairs_keep_the_reading_time_of_both_cards(string from, string next)
    {
        var (coach, world) = ApproachingLadder(from, next);
        Assert.Equal(CoachTip.LadderUp, coach.Tip(world, 0.1));
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, Coach.LeastSeconds));
        world.View = world.View with { First = next, Second = next, Ladder = next };
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, 0.1));
        Assert.Null(coach.Tip(world, Coach.LeastSeconds));
    }

    [Fact]
    public void A_remembered_changeover_alone_cannot_cut_the_ladder_card_short()
    {
        var (coach, world) = ApproachingLadder();
        var aligned = world.View;
        world.View = aligned with { OnTrail = false, Side = 1.35 };
        Assert.Equal(CoachTip.LadderUp, coach.Tip(world, 0.1));
        world.View = aligned;
        world.Within = () => "approach";
        Assert.Equal(CoachTip.LadderUp, coach.Tip(world, 0.1));
        world.Within = () => "block";
        world.View = aligned with { X = 41 };
        Assert.Equal(CoachTip.LadderUp, coach.Tip(world, 0.1));
        world.View = aligned with { First = null, Second = "block" };
        Assert.Equal(CoachTip.LadderUp, coach.Tip(world, 0.1));
    }

    [Fact]
    public void A_warning_still_interrupts_the_first_ladder_and_keeps_its_reading_time()
    {
        var (coach, world) = ApproachingLadder();
        world.Going = HazardKind.Serac;
        Assert.Equal(CoachTip.SeracCrack, coach.Tip(world, 0.1));
        world.Going = null;
        Assert.Equal(CoachTip.SeracCrack, coach.Tip(world, 0.1));
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, Coach.LeastSeconds));
    }

    [Fact]
    public void Completing_the_first_transfer_does_not_cut_short_a_warning_that_replaced_the_anchor()
    {
        var (coach, world) = ApproachingLadder();
        Assert.Equal(CoachTip.Anchor, coach.Tip(world, 0.1));
        world.Going = HazardKind.Serac;
        Assert.Equal(CoachTip.SeracCrack, coach.Tip(world, 0.1));
        world.Going = null;
        world.View = world.View with { First = "block", Second = "block", Ladder = "block" };
        Assert.Equal(CoachTip.SeracCrack, coach.Tip(world, 0.1));
        Assert.Null(coach.Tip(world, Coach.LeastSeconds));
    }

    [Fact]
    public void Lists_under_the_clip_the_carabiner_and_the_jumar_ticked_as_each_goes_on()
    {
        var (said, hud) = In(Language.English);
        var world = new FakeWorld { View = Made.Standing(12) with { Second = "one" } };
        var card = CoachCard.Of(Showing(world), world, said, hud)!;

        Assert.Equal(CoachTip.Clip, card.Tip);
        Assert.Equal("Fixed rope", card.Topic);
        Assert.Equal(2, card.Steps.Count);
        Assert.StartsWith("{R} Carabiner", card.Steps[0].Words);
        Assert.StartsWith("{E} Jumar", card.Steps[1].Words);
        Assert.Equal([true, false], card.Steps.Select(step => step.Done));
    }

    [Fact]
    public void Lists_a_changeovers_steps_ticked_as_theyre_done_and_marks_its_anchor_and_the_step_to_do_now()
    {
        var (said, hud) = In(Language.English);
        var world = new FakeWorld { View = Made.Standing(20.5) with { First = "one", Second = "two", FirstAt = new Point(20, 0), SecondAt = new Point(20.5, 0) } };
        var coach = new Coach(null);
        world.View = world.View with { Second = "one", SecondAt = new Point(20, 0) };
        coach.Tip(world, 0.1);
        world.View = world.View with { Second = "two", SecondAt = new Point(20.5, 0) };
        coach.Tip(world, Coach.LeastSeconds);
        var card = CoachCard.Of(coach, world, said, hud)!;
        var marks = CoachCard.Marks(coach, world, said);

        Assert.Equal(CoachTip.Anchor, card.Tip);
        Assert.Equal(["{R} Unclip the carabiner", "{R} Clip the carabiner to the next rope", "{E} Unclip the jumar", "{E} Clip the jumar to the next rope"], card.Steps.Select(step => step.Words));
        Assert.Equal([true, true, false, false], card.Steps.Select(step => step.Done));
        Assert.Equal(
            [
                new WorldMark(new Point(20, 0), Slope.RopeSide, "Anchor", null),
                new WorldMark(new Point(20, 0), Slope.RopeSide, "Unclip the jumar", "E"),
            ],
            marks);
    }

    [Fact]
    public void Puts_a_warning_on_the_red_and_marks_the_edge_to_stand_at_where_the_player_is()
    {
        var (said, hud) = In(Language.Russian);
        var world = new FakeWorld { View = Made.Standing(47) with { Side = 0.3 }, Partner = true, Lift = new Point(50, 0) };
        var coach = Showing(world);
        var card = CoachCard.Of(coach, world, said, hud)!;

        Assert.Equal((CoachTip.Haul, true, "Спасработы"), (card.Tip, card.Warning, card.Topic));
        Assert.Equal([new WorldMark(new Point(50, 0), 0.3, "Встань здесь, держи F", null)], CoachCard.Marks(coach, world, said));
    }

    [Fact]
    public void Marks_no_place_for_a_tip_that_only_shows_the_way_to_go()
    {
        var (said, _) = In(Language.English);
        var world = new FakeWorld();

        Assert.Empty(CoachCard.Marks(Showing(world), world, said));
    }

    [Fact]
    public void Reads_the_key_words_open_with_and_takes_the_braces_off_the_rest()
    {
        Assert.Equal(("R", "Carabiner on, here"), CoachCard.Key("{R} Carabiner on, here"));
        Assert.Equal(((string?)null, "Hold Space: the jumar slides with you"), CoachCard.Key("Hold {Space}: the jumar slides with you"));
        Assert.Equal(((string?)null, "Click here"), CoachCard.Key("Click here"));
    }

    [Fact]
    public void On_the_real_icefall_teaches_the_clip_at_the_first_rope_by_hand_and_the_walk_while_the_body_climbs()
    {
        var climb = new Icefall();
        var rope = climb.Physics.Ropes[0];
        // On their feet at the rope's start, unclipped.
        climb.Physics.Stand(Section.Player, climb.Physics.Terrain.Nearest(climb.Physics.Rope(rope)[0]).Along + 0.3, false);
        var manual = new CoachedClimb(climb.Physics, climb.Rules.Hazards, climb.Rules.Lamps, Section.Player, climb.Rules.Jolts, climb.Mountain.Route.Base?.To ?? 0, () => false);
        var assisted = new CoachedClimb(climb.Physics, climb.Rules.Hazards, climb.Rules.Lamps, Section.Player, climb.Rules.Jolts, climb.Mountain.Route.Base?.To ?? 0, () => true);

        Assert.NotNull(manual.RopeWithin());
        Assert.Equal(CoachTip.Clip, new Coach(null).Tip(manual, 0.1));
        Assert.Equal(CoachTip.Walk, new Coach(null).Tip(assisted, 0.1));
        Assert.Null(manual.Casualty());
        Assert.False(manual.PartnerHangs());
    }

    /// <summary>The godot folder, where the glyphs are.</summary>
    private static string GodotFolder { get; } = FindGodot();

    private static string FindGodot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "project.godot")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("The tests run outside the Godot project");
    }

    /// <summary>A new climb alone on the Icefall with its Sherpa.</summary>
    private sealed class Icefall
    {
        public Icefall(double seed = 7)
        {
            Mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
            Rules = Mountain.Rules();
            Expedition.Start(Mountain.Scenario(seed, training: false, alone: true), Rules.All);
        }

        public Mountain Mountain { get; }

        public ExpeditionRules Rules { get; }

        public SlopePhysics Physics => Rules.Physics;
    }
}
