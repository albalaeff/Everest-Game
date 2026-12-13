using Everest.Simulation;
using Xunit;

namespace Everest.Physics.Tests;

/// <summary>
/// The lamps (#196): a headlamp the climber didn't check before setting off dies an hour out, and
/// they're in the dark until first light, less sure of their feet; a checked one lasts.
/// </summary>
public class LamplightHeadlampNotCheckedTests
{
    private const double Hour = 60 * 60;

    private static readonly Kit Unchecked = Climber.Checked with { Lamp = false };

    /// <summary>A climber standing still in <paramref name="kit"/>, keeping the sure-footedness the
    /// lamps hand on.</summary>
    private sealed class Standing(Kit kit) : IKittedLegs
    {
        public double Handed { get; private set; } = 1;

        public Whereabouts Climber(string id) => new(5400, false, 0);

        public Kit KitOf(string id) => kit;

        public void Stride(string id, double share)
        {
            // Standing: nothing to stride.
        }

        public void Kill(string id, int step)
        {
            // Standing in the warm of a test: nobody dies of the cold.
        }

        public void Sureness(string id, double share) => Handed = share;
    }

    /// <summary>The lamps on a climber in <paramref name="kit"/>, a lamp lasting an hour, first light
    /// at 05:00 and the dark halving the footing, on a clock from 03:00.</summary>
    private static (Lamplight Lamps, Standing Legs, MountainClock Clock) LampsOn(Kit kit)
    {
        var clock = new MountainClock(36);
        clock.Load(MountainClock.StartState(new ClockStart("2026-04-20", "03:00")));
        var legs = new Standing(kit);
        var lamps = new Lamplight(legs, clock, new LampSettings(Hour, 5 * Hour, 0.5));
        return (lamps, legs, clock);
    }

    [Fact]
    public void DiesAnHourOutAndLeavesItsClimberInTheDarkUntilFirstLight()
    {
        var (lamps, _, clock) = LampsOn(Unchecked);
        clock.Skip(0.5 * Hour);
        var before = (lamps.Lit("anna"), lamps.InTheDark("anna"));
        clock.Skip(0.75 * Hour);
        var dead = (lamps.Lit("anna"), lamps.InTheDark("anna"));
        clock.Skip(Hour);
        var dawn = (lamps.Lit("anna"), lamps.InTheDark("anna"));

        Assert.Equal((true, false), before);
        Assert.Equal((false, true), dead);
        Assert.Equal((false, false), dawn);
    }

    [Fact]
    public void HalvesTheClimbersFootingInTheDarkAndLeavesItAsTheBodyMakesItByLight()
    {
        var (lamps, legs, clock) = LampsOn(Unchecked);
        lamps.Sureness("anna", 0.8);
        var lit = legs.Handed;
        clock.Skip(1.5 * Hour);
        lamps.Sureness("anna", 0.8);

        Assert.Equal(0.8, lit);
        Assert.Equal(0.4, legs.Handed);
    }

    [Fact]
    public void LastsTheNightIfCheckedAndACampsNightPutsFreshBatteriesInOneThatWasnt()
    {
        var wasChecked = LampsOn(Climber.Checked);
        wasChecked.Clock.Skip(1.5 * Hour);
        var notChecked = LampsOn(Unchecked);
        notChecked.Clock.Skip(24 * Hour);

        Assert.True(wasChecked.Lamps.Lit("anna"));
        Assert.False(wasChecked.Lamps.InTheDark("anna"));
        Assert.True(notChecked.Lamps.Lit("anna"));
        Assert.False(notChecked.Lamps.InTheDark("anna"));
    }

    [Fact]
    public void RefusesADarkThatLeavesNoShareOfTheFooting()
    {
        var clock = new MountainClock(36);
        Expect.Throws<ArgumentException>(
            () => _ = new Lamplight(new Standing(Unchecked), clock, new LampSettings(Hour, 5 * Hour, 0)),
            "The dark leaves a share of the footing, not 0");
    }
}
