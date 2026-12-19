using Everest.Agents;
using Everest.Content;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Core.IceTools;
using Everest.Physics;
using Everest.Saves;
using Everest.Simulation;
using Everest.Tests.Climb;
using Xunit;

namespace Everest.Tests.IceTools;

/// <summary>The ice tools' coach (<see cref="IceCoach"/>) at the Icefall's first face of ice: asking at
/// its foot, the body waiting for the answer, the card ticking the steps of a face climbed by hand.</summary>
public class IceCoachTests
{
    private const string Player = "player";
    private const double Frame = 1.0 / 60;

    private sealed class Nowhere : IExpeditionStore
    {
        public ExpeditionSave? Load() => null;

        public void Store(ExpeditionSave save)
        {
        }
    }

    /// <summary>The climb alone from <paramref name="along"/> on: the body's footwork up the route, held
    /// while the coach holds it, when the player's own hands (a careful climber's footwork of their
    /// own, as if they climbed it well) climb instead, if they chose to.</summary>
    private sealed class Rig
    {
        private bool _hold;

        public Rig(double along)
        {
            Icefall.Physics.Stand(Player, along, clipped: true);
            Climb = new SoloClimb(Icefall.Expedition, new ActionQueue(), new Nowhere(), Player);
            var body = new Footwork(Icefall.Physics, Player);
            var hands = new Footwork(Icefall.Physics, Player);
            Coach = new IceCoach(Icefall.Physics, Player);
            Climb.Assist = () => !_hold ? body.Actions(RouteWay.Up) : Myself ? hands.Actions(RouteWay.Up) : [];
        }

        public TestIcefall Icefall { get; } = new(alone: true);

        public SoloClimb Climb { get; }

        public IceCoach Coach { get; }

        /// <summary>Whether the player's own hands climb while the coach holds the body.</summary>
        public bool Myself { get; set; }

        public SlopePhysics Physics => Icefall.Physics;

        public FaceEnds Face => Physics.BareFaces[0];

        public double Along => Physics.Along(Player);

        public ClimberView View => Physics.Climber(Player);

        public IceCoaching Step(bool assisted = true)
        {
            Climb.Advance(Frame);
            var coaching = Coach.Frame(Frame, assisted);
            _hold = coaching.Hold;
            return coaching;
        }

        /// <summary>Frames until <paramref name="until"/> holds, or <paramref name="seconds"/> pass; each frame's coaching.</summary>
        public List<IceCoaching> Run(double seconds, Func<IceCoaching, bool>? until = null, bool assisted = true)
        {
            var frames = new List<IceCoaching>();
            for (var frame = 0; frame < seconds / Frame; frame++)
            {
                var coaching = Step(assisted);
                frames.Add(coaching);
                if (until?.Invoke(coaching) == true)
                {
                    break;
                }
            }
            return frames;
        }
    }

    [Fact]
    public void Asks_once_near_the_foot_of_a_face_come_to_from_below_and_the_body_waits_there_for_the_answer()
    {
        var rig = new Rig(80);
        var face = rig.Face;
        var frames = rig.Run(60, coaching => coaching.Ask);
        Assert.True(frames[^1].Ask, $"asked by {rig.Along}");
        Assert.InRange(rig.Along, face.Foot - IceCoach.Near, face.Foot + IceCoach.AtFace);
        Assert.Equal(face, rig.Coach.Asking);
        // Unanswered: the body walks on to the foot and waits there, off the ice, asked no more.
        var waiting = rig.Run(10);
        Assert.All(waiting, coaching => Assert.Equal(new IceCoaching(false, true, null), coaching));
        Assert.False(rig.View.OnIce);
        Assert.InRange(rig.Along, face.Foot - IceCoach.Near, face.Foot + IceCoach.AtFace);
        // The body's to climb it: on up it on the tools, and asked nothing more on the way.
        rig.Coach.Answer(myself: false);
        var on = false;
        var after = rig.Run(60, coaching =>
        {
            on |= rig.View.OnIce;
            return rig.Along > face.Top + 1;
        });
        Assert.True(on, "the body climbed on the ice");
        Assert.True(rig.Along > face.Top + 1, $"up past the lip: {rig.Along}");
        Assert.All(after, coaching => Assert.Equal(default, coaching));
    }

    [Fact]
    public void Climbing_it_by_hand_ticks_the_steps_in_turn_and_hands_back_to_the_body_over_the_lip()
    {
        var rig = new Rig(80);
        var face = rig.Face;
        rig.Run(60, coaching => coaching.Ask);
        rig.Coach.Answer(myself: true);
        rig.Myself = true;
        Assert.Equal(face, rig.Coach.Own);
        var cards = new List<IceCoachCard>();
        var frames = rig.Run(90, coaching =>
        {
            if (coaching.Card is { } card && (cards.Count == 0 || !cards[^1].Equals(card)))
            {
                cards.Add(card);
            }
            return !coaching.Hold;
        });
        // Held, its hands climbing, till over the lip; then the body's again.
        Assert.All(frames.SkipLast(1), coaching => Assert.True(coaching.Hold));
        Assert.Equal(face.Top, rig.Along, 6);
        Assert.False(rig.View.OnIce);
        Assert.Equal(IceCoachSay.Wall, cards[0].Say);
        Assert.All(cards[0].Steps, tick => Assert.False(tick.Done));
        // The other tool's step only with a second tool to swing.
        IceCoachStep[] steps = rig.View.Gear.Tools >= 2
            ? [IceCoachStep.FirstPick, IceCoachStep.SecondPick, IceCoachStep.FeetUp, IceCoachStep.OverLip]
            : [IceCoachStep.FirstPick, IceCoachStep.FeetUp, IceCoachStep.OverLip];
        Assert.Equal(steps, cards[0].Steps.Select(tick => tick.Step));
        Assert.Contains(cards, card => card.Say == IceCoachSay.OnIce);
        // Each step ticked after the one before it, never unticked.
        var order = cards.Select(card => card.Steps.Count(tick => tick.Done)).ToList();
        Assert.Equal(order.OrderBy(done => done), order);
        Assert.Equal(IceCoachSay.Topped, cards[^1].Say);
        Assert.All(cards[^1].Steps, tick => Assert.True(tick.Done));
        // The card stays a moment, every step ticked, then goes.
        var lingering = rig.Run(IceCoach.Lingers + 0.5);
        Assert.Equal(IceCoachSay.Topped, lingering[0].Card?.Say);
        Assert.Null(lingering[^1].Card);
        Assert.False(lingering[^1].Hold);
        Assert.Null(rig.Coach.Own);
    }

    [Fact]
    public void Only_a_reachable_axe_target_prompts_a_swing_and_one_axe_never_asks_for_another_tool()
    {
        var rig = new Rig(84.25);
        var feet = rig.View;
        const double pitch = IceReach.LookSound;
        var cues = new[]
        {
            IceCue.At(feet, false, true, pitch, Bite.Sound, false),
            IceCue.At(feet, true, false, pitch, null, false),
            IceCue.At(feet, true, true, pitch, null, false),
            IceCue.At(feet, true, true, -0.3, Bite.Sound, false),
            IceCue.At(feet, true, true, 1.1, Bite.Poor, false),
            IceCue.At(feet, true, true, pitch, Bite.Sound, false),
        };
        Assert.Equal(new[] { "ice.say.capture", "ice.say.approach", "ice.say.aim", "ice.say.higher", "ice.say.weak", "ice.say.wall" },
            cues.Select(cue => cue.Words));
        Assert.Equal("W", cues[1].Key);
        Assert.All(cues.SkipLast(1), cue => Assert.DoesNotContain(cue.Key, new[] { "ice.left", "ice.right" }));
        Assert.Equal("ice.right", cues[^1].Key);

        var one = feet with { OnIce = true, PickHands = [Hand.Left], Gear = feet.Gear with { Tools = 1 } };
        var two = one with { Gear = one.Gear with { Tools = 2 } };
        IceCue Ready(ClimberView view) => IceCue.At(view, true, false, pitch, Bite.Sound, false);
        Assert.Equal(new IceCue("ice.say.single", "ice.replant", "ice.left"), Ready(one));
        Assert.Equal(new IceCue("ice.say.on-ice", "ice.replant", "ice.right"), Ready(two));
        Assert.Equal(Hand.Left, IceCue.Next(two with { PickHands = [Hand.Right, Hand.Left] }));
        var weak = one with { PickPoor = true };
        Assert.Equal("ice.say.poor", IceCue.At(weak, true, false, 1.1, Bite.Poor, false).Words);
        Assert.Equal(new IceCue("ice.say.retry", "ice.retry", "ice.left"), Ready(weak));
        Assert.Equal("ice.say.lip", IceCue.At(one, true, false, pitch, Bite.Sound, true).Words);
        var loading = Ready(two with { RisingOnPick = true });
        Assert.Equal("ice.say.loading", loading.Words);
        Assert.Null(loading.Action);
        var hud = TextFile.Parse(ContentFiles.Text("hud.json"));
        foreach (var language in Language.All)
        {
            var words = hud.In(language);
            foreach (var cue in cues.Append(Ready(one)).Append(Ready(two)).Append(loading))
            {
                Assert.NotEmpty(words.Say(cue.Words));
                if (cue.Action is { } action)
                {
                    Assert.NotEmpty(words.Say(action));
                }
            }
        }
    }

    [Fact]
    public void A_slip_hides_the_axe_card_and_a_retry_starts_with_no_pick()
    {
        var rig = new Rig(80);
        rig.Run(60, coaching => coaching.Ask);
        rig.Coach.Answer(myself: true);
        rig.Myself = true;
        rig.Run(15, _ => rig.View.OnIce);
        Assert.True(rig.View.OnIce);
        Assert.True(rig.View.RisingOnPick);
        rig.Myself = false;
        rig.Physics.Upset(Player, rig.Climb.Step);
        Assert.True(rig.View.Falling);
        var recovery = rig.Coach.Frame(Frame, assisted: true);
        Assert.True(recovery.Hold);
        Assert.Null(recovery.Card);
        Assert.False(rig.View.RisingOnPick);
        rig.Physics.Stand(Player, rig.Face.Foot, clipped: true);
        var retry = rig.Step();
        Assert.Equal(IceCoachSay.Wall, retry.Card?.Say);
        Assert.All(retry.Card!.Steps, tick => Assert.False(tick.Done));
    }

    [Fact]
    public void Back_down_off_the_foot_the_face_is_given_up_to_the_body()
    {
        var rig = new Rig(80);
        rig.Run(60, coaching => coaching.Ask);
        rig.Coach.Answer(myself: true);
        Assert.True(rig.Step().Hold);
        rig.Physics.Stand(Player, rig.Face.Foot - IceCoach.Away - 0.5, clipped: true);
        var coaching = rig.Step();
        Assert.Equal(default, coaching);
        Assert.Null(rig.Coach.Own);
    }

    [Fact]
    public void Never_asks_at_a_foot_not_come_to_from_below_nor_on_the_way_down()
    {
        // Put at the foot, never below it: not asked.
        var put = new Rig(84.25 - 0.2);
        Assert.All(put.Run(3), coaching => Assert.False(coaching.Ask));
        // Over the lip, going on up: the next face is far ahead, and nothing is asked here.
        var over = new Rig(88.875 + 1.0);
        Assert.All(over.Run(2), coaching => Assert.Equal(default, coaching));
    }

    [Fact]
    public void Climbing_by_hand_the_whole_way_its_card_comes_up_at_the_foot_unasked()
    {
        var rig = new Rig(84.25 - 0.2);
        var coaching = rig.Step(assisted: false);
        Assert.False(coaching.Ask);
        Assert.False(coaching.Hold);
        Assert.Equal(IceCoachSay.Wall, coaching.Card?.Say);
        Assert.Equal(rig.Face, rig.Coach.Own);
    }

    [Fact]
    public void Handed_back_partway_up_the_body_climbs_on()
    {
        var rig = new Rig(80);
        rig.Run(60, coaching => coaching.Ask);
        rig.Coach.Answer(myself: true);
        Assert.True(rig.Step().Hold);
        rig.Coach.HandBack();
        Assert.Equal(default, rig.Step());
    }
}
