using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;

namespace Everest.Physics.Tests;

/// <summary>A player at the keys: after each frame that took a step, they look at their climber and
/// press what they'd press. They let go of the walking key when their climber slips, and press it
/// again once they're on their feet, unless the fall has shaken them.</summary>
internal abstract class Player(string id)
{
    private bool _walking;
    private bool _shaken;

    public string Id { get; } = id;

    public List<GameAction> Look(ClimberView climber)
    {
        var pressed = Choose(climber);
        _shaken = _shaken || climber.Falls.Any(fall => fall.Drop > 5);
        var walking = !climber.Falling && !_shaken;
        if (walking != _walking)
        {
            _walking = walking;
            pressed.Add(Walk(Id, walking ? Direction.Right : Direction.Stop));
        }
        return pressed;
    }

    protected abstract List<GameAction> Choose(ClimberView climber);
}

/// <summary>The page's loop: each frame turns real time into steps, and sends what the players
/// pressed.</summary>
/// <param name="sureness">How sure-footed each climber is, where it isn't 1: a care no action sets
/// here, with no body to set it.</param>
internal sealed class Page
{
    private const double FrameSeconds = 1.0 / 60;
    private readonly SlopeSettings _settings;
    private readonly IReadOnlyList<(string Id, double Share)> _sureness;
    private readonly StepPacer _pacer = new(100);

    public Page(SlopeSettings settings, SlopeLayout layout, double seed, IReadOnlyList<(string Id, double Share)>? sureness = null)
    {
        _settings = settings;
        _sureness = sureness ?? [];
        Physics = new SlopePhysics(settings);
        Expedition = Expedition.Start(TestMountain.Scenario(seed, layout), [Physics]);
        Sure(Physics, _sureness);
    }

    public SlopePhysics Physics { get; }

    public Expedition Expedition { get; }

    private static void Sure(SlopePhysics physics, IReadOnlyList<(string Id, double Share)> sureness)
    {
        foreach (var (id, share) in sureness)
        {
            physics.Sureness(id, share);
        }
    }

    /// <summary>Plays until <paramref name="over"/> says so, or ten minutes, with
    /// <paramref name="watch"/> looking on after every step.</summary>
    public void Play(IReadOnlyList<Player> players, Func<bool> over, Action? watch = null)
    {
        List<GameAction> pressed = [];
        while (!over() && Expedition.Seconds < 600)
        {
            var due = _pacer.Due(FrameSeconds);
            for (var done = 0; done < due; done += 1)
            {
                Expedition.Advance(pressed);
                pressed = [];
                watch?.Invoke();
            }
            if (due > 0)
            {
                pressed = [.. players.SelectMany(player => player.Look(Physics.Climber(player.Id)))];
            }
        }
    }

    /// <summary>The debrief: the same climb played again from the save, with no screen.</summary>
    public (SlopePhysics Physics, Expedition Expedition) Debrief()
    {
        var save = Expedition.Save();
        var physics = new SlopePhysics(_settings);
        var expedition = Expedition.Start(save.Scenario, [physics]);
        Sure(physics, _sureness);
        new HeadlessRunner(expedition, new ActionLog(save.Actions)).Play(save.Step);
        return (physics, expedition);
    }
}

public class TwoSherpasCrossALadderOverACrevasseOneOfThemUnclippedAsIn2012Tests
{
    /// <summary>Clipped to the rope beside the ladder before stepping onto it, or not.</summary>
    private sealed class Crossing(string id, bool clipsIn) : Player(id)
    {
        private bool _ready;

        protected override List<GameAction> Choose(ClimberView climber)
        {
            List<GameAction> pressed = clipsIn && !_ready ? [Clip(Id, Cowstail.Second)] : [];
            _ready = true;
            return pressed;
        }
    }

    [Fact]
    public void HoldsTheOneClippedInOverTheCrevasseAndTheOtherFallsToItsBottom()
    {
        // The crevasse is 3 m wide and 30 m deep, with a ladder across and a rope beside it, and
        // the ice of the ladder's rungs is bad: a slip about once a second on it.
        var handline = new RopeLayout("handline", 19, 84, 5.2);
        var layout = TestMountain.Crevasse.Layout(
            [new ClimberLayout("lhakpa", 19.5), new ClimberLayout("dorje", 19.5)],
            [handline],
            [new LadderLayout("bridge", 20, 83)]);
        var page = new Page(TestMountain.IcyLadders, layout, 2012);
        Player[] players = [new Crossing("lhakpa", true), new Crossing("dorje", false)];
        var slipped = new HashSet<string>(StringComparer.Ordinal);

        page.Play(
            players,
            () => slipped.Count == players.Length && page.Expedition.Seconds > 30,
            () =>
            {
                foreach (var player in players)
                {
                    if (page.Physics.Climber(player.Id).Falling)
                    {
                        slipped.Add(player.Id);
                    }
                }
            });
        var lhakpa = page.Physics.Climber("lhakpa");
        var dorje = page.Physics.Climber("dorje");

        // Both slipped on the ladder. Dorje went to the bottom, 30 m down.
        Assert.Equal(-30, dorje.Y);
        Assert.False(dorje.Falling);
        Assert.Null(dorje.Second);
        Assert.Single(dorje.Falls);
        Expect.Close(30, dorje.Falls[0].Drop, 6);

        // Lhakpa hangs on the rope, a couple of metres into the crevasse.
        Assert.True(lhakpa.Falling);
        Assert.Equal("handline", lhakpa.Second);
        Assert.True(lhakpa.Y < -1);
        Assert.True(lhakpa.Y > -2.4);

        // The debrief sees the same.
        var debrief = page.Debrief();
        Expect.SameJson(lhakpa, debrief.Physics.Climber("lhakpa"));
        Expect.SameJson(dorje, debrief.Physics.Climber("dorje"));
        Expect.SameJson(page.Expedition.Save(), debrief.Expedition.Save());
    }
}

public class TwoClientsGoUpALineOfFixedRopesOnTheJumarOneCarelessAtTheAnchorTests
{
    private static double Up(double metres) => TestMountain.UpTheSlope(metres);

    private static readonly RopeLayout Lower = new("lower", Up(10), Up(30), 21);
    private static readonly RopeLayout Upper = new("upper", Up(30), Up(50), 21);
    private static readonly Point Anchor = TestMountain.Slope.Terrain.Point(Lower.To);

    /// <summary>On the jumar from the start, held, and up to the anchor; there, each their own
    /// way.</summary>
    private abstract class Jumaring(string id) : Player(id)
    {
        private bool _started;

        protected override List<GameAction> Choose(ClimberView climber)
        {
            if (!_started)
            {
                _started = true;
                return [Clip(Id, Cowstail.First), Jumar(Id, true)];
            }
            return climber.Falling ? [] : Past(climber);
        }

        /// <summary>What they press once they're on their feet, and maybe past the anchor.</summary>
        protected abstract List<GameAction> Past(ClimberView climber);
    }

    /// <summary>The second onto the next rope before the first comes off the old one.</summary>
    private sealed class Careful(string id) : Jumaring(id)
    {
        protected override List<GameAction> Past(ClimberView climber)
        {
            var atTheAnchor = climber.First == Lower.Id && climber.X > Anchor.X;
            return atTheAnchor
                ? [Clip(Id, Cowstail.Second), Unclip(Id, Cowstail.First), Clip(Id, Cowstail.First)]
                : [];
        }
    }

    /// <summary>The first off the old rope at the anchor, meaning to clip the next five metres
    /// on.</summary>
    private sealed class Careless(string id) : Jumaring(id)
    {
        protected override List<GameAction> Past(ClimberView climber)
        {
            if (climber.First == Lower.Id && climber.X > Anchor.X)
            {
                return [Unclip(Id, Cowstail.First)];
            }
            var onTheNext = climber.First is null && climber.Y > Anchor.Y;
            return onTheNext && Distance(new Point(climber.X, climber.Y), Anchor) > 5 ? [Clip(Id, Cowstail.First)] : [];
        }
    }

    [Fact]
    public void HoldsTheCarefulOnesEverySlipAtTheJumarAndTheCarelessOneSlidesOff()
    {
        var layout = TestMountain.Slope.Layout([new ClimberLayout("pasang", Up(12)), new ClimberLayout("boris", Up(12))], [Lower, Upper]);
        // The slope slips 0.15 a metre at a steady pace: Boris hurries, four times as likely to
        // slip, and Pasang takes care, half as likely (#208).
        var slope = TestMountain.Calm with { SlipChance = [new(-45, 0.2), new(-25, 0), new(25, 0), new(45, 0.2)] };
        var page = new Page(slope, layout, 2026, [("boris", 0.25), ("pasang", 2)]);
        Player[] players = [new Careful("pasang"), new Careless("boris")];
        var high = TestMountain.Slope.Terrain.Point(Up(45));
        var pasangUnclipped = false;
        var pasangClipped = false;

        page.Play(
            players,
            () =>
            {
                var (pasang, boris) = (page.Physics.Climber("pasang"), page.Physics.Climber("boris"));
                return pasang.Y > high.Y && boris.Falls.Any(fall => fall.Drop > 5) && !boris.Falling;
            },
            () =>
            {
                var pasang = page.Physics.Climber("pasang");
                var clipped = pasang.First is not null || pasang.Second is not null;
                pasangUnclipped = pasangUnclipped || (pasangClipped && !clipped);
                pasangClipped = pasangClipped || clipped;
            });
        var pasang = page.Physics.Climber("pasang");
        var boris = page.Physics.Climber("boris");

        // Pasang went past the anchor to the upper rope, never off the ropes, and each slip of
        // hers stopped at her jumar, a short way down.
        Assert.Equal(Upper.Id, pasang.First);
        Assert.Equal(Upper.Id, pasang.Second);
        Assert.True(pasang.Y > high.Y);
        Assert.False(pasangUnclipped);
        Assert.NotEmpty(pasang.Falls);
        Assert.All(pasang.Falls, fall => Assert.True(fall.Drop < 2));

        // Boris slipped while he was off the ropes, and slid all the way to the run-out.
        Assert.Null(boris.First);
        Assert.Null(boris.Second);
        Assert.False(boris.Falling);
        Expect.Close(0, boris.Y, 6);
        Assert.True(boris.Falls[^1].Drop > Anchor.Y - 1);

        // The debrief sees the same.
        var debrief = page.Debrief();
        Expect.SameJson(pasang, debrief.Physics.Climber("pasang"));
        Expect.SameJson(boris, debrief.Physics.Climber("boris"));
        Expect.SameJson(page.Expedition.Save(), debrief.Expedition.Save());
    }
}
