using System.Numerics;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

/// <summary>Shoes stay where they are put, and get there one at a time (#711).</summary>
public class CrowdFootingTests
{
    private const float Dt = 1 / 60f;
    private static readonly Footing.Shoe Left = new(new(.1f, 0), .12f, true), Right = new(new(-.1f, 0), -.12f, true);

    private sealed class Watch
    {
        internal readonly Footing Feet = new();
        private readonly Vector2[] _was = new Vector2[2];
        private readonly float[] _toe = new float[2];
        private readonly bool[] _down = new bool[2];
        internal float Slid, Spun;
        internal int Steps, Flying;
        private bool _seen;

        internal void Tick(Vector2 hips, float yaw, Vector2 velocity, float gait = 0, Footing.Shoe? left = null, Footing.Shoe? right = null)
        {
            Feet.Step(Dt, hips, yaw, velocity, gait, left ?? Left, right ?? Right);
            for (int i = 0; i < 2; i++)
            {
                var f = Feet.Feet[i];
                if (_seen && _down[i] && f.Down)
                {
                    Slid = MathF.Max(Slid, Vector2.Distance(f.At, _was[i]));
                    Spun = MathF.Max(Spun, MathF.Abs(Body.Between(_toe[i], f.Way + f.Turn)));
                }
                if (_seen && _down[i] && !f.Down) Steps++;
                (_was[i], _toe[i], _down[i]) = (f.At, f.Way + f.Turn, f.Down);
            }
            if (!Feet.Feet[0].Down && !Feet.Feet[1].Down) Flying++;
            _seen = true;
        }
    }

    [Fact]
    public void AWeightShiftLeavesBothShoesWhereTheyAre()
    {
        var w = new Watch();
        for (int i = 0; i < 240; i++)
        {
            float t = i * Dt;
            w.Tick(new(.05f * MathF.Sin(t * 2.6f), 0), .15f * MathF.Sin(t * 1.7f), new(.13f * MathF.Cos(t * 2.6f), 0));
        }
        Assert.Equal(0, w.Steps);
        Assert.True(w.Slid < 1e-4f);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(.7f, -.7f)]
    public void AHalfStepAsideIsTwoSteps(float x, float y)
    {
        var w = new Watch();
        var way = Vector2.Normalize(new(x, y));
        Vector2 at = default, was = default;
        for (int i = 0; i < 180; i++)
        {
            float t = Math.Clamp(i * Dt / .55f, 0, 1);
            at = way * (.28f * t * t * (3 - 2 * t));
            w.Tick(at, 0, (at - was) / Dt);
            was = at;
        }
        Assert.InRange(w.Steps, 2, 4);
        Assert.True(w.Slid < 1e-3f, $"slid {w.Slid}");
        Assert.Equal(0, w.Flying);
        foreach (var f in w.Feet.Feet) Assert.True(f.Shift.Length() < .045f, $"left {f.Shift.Length():F3} m off");
    }

    [Theory]
    [InlineData(90)]
    [InlineData(-140)]
    [InlineData(35)]
    public void TurningOnTheSpotIsStepped(float degrees)
    {
        var w = new Watch();
        float most = 0;
        for (int i = 0; i < 240; i++)
        {
            float t = Math.Clamp(i * Dt / MathF.Max(.7f, MathF.Abs(degrees) / 80), 0, 1);
            w.Tick(default, degrees * MathF.PI / 180 * t * t * (3 - 2 * t), default);
            foreach (var f in w.Feet.Feet) most = MathF.Max(most, MathF.Abs(f.Turn));
        }
        Assert.InRange(w.Steps, 2, 8);
        Assert.True(w.Spun < 1e-3f, $"spun {w.Spun}");
        Assert.True(most < 1.05f, $"a hip twisted by {most * 57:F0} degrees");
        foreach (var f in w.Feet.Feet) Assert.True(MathF.Abs(f.Turn) < .2f);
    }

    [Fact]
    public void FirstPlantAfterLandingHonoursTheChosenSupport()
    {
        var feet = new Footing(player: true);
        var swing = Right with { Down = false, Guided = true };
        feet.Step(Dt, default, 0, default, 1, Left, swing);
        Assert.True(feet.Feet[0].Down);
        Assert.False(feet.Feet[1].Down);
        feet.Reset();
        feet.Step(Dt, default, 0, default, 1, Left with { Down = false }, Right);
        Assert.False(feet.Feet[0].Down);
        Assert.True(feet.Feet[1].Down);
        feet.Reset();
        feet.Step(Dt, default, 0, default, 0, Left, Right);
        Assert.All(feet.Feet, foot => Assert.True(foot.Down));
    }

    [Fact]
    public void StoppingFromAnUnobservedTakeoffUsesTheForwardShoe()
    {
        var feet = new Footing(player: true);
        feet.Step(Dt, default, 0, new(0, 5), 1,
            Left with { Spot = new(.1f, -.22f), Down = false, Guided = true },
            Right with { Spot = new(-.1f, .18f), Down = false, Guided = true });
        feet.Step(.05f, default, 0, default, 0, Left, Right);
        Assert.True(feet.Feet[1].Down);
        Assert.False(feet.Feet[0].Down);
    }

    [Theory]
    [InlineData(20, 0)]
    [InlineData(20, 1)]
    [InlineData(60, 0)]
    [InlineData(60, 1)]
    [InlineData(120, 0)]
    [InlineData(120, 1)]
    public void StoppingBetweenPlantsReceivesWeightOnTheOlderSwing(int hz, int next)
    {
        float dt = 1f / hz;
        var feet = new Footing(player: true);
        var a = Left with { Spot = new(.16f, -.02f), Down = false, Guided = true };
        var b = Right with { Spot = new(-.16f, .02f), Down = false, Guided = true };
        // The last velocity deliberately points away from the receiving
        // foot. A late reversal must not undo the observed release order.
        var velocity = Vector2.UnitX * (next == 0 ? -2 : 2);
        feet.Step(dt, default, 0, velocity, 1, next == 0 ? a : Left, next == 1 ? b : Right);
        feet.Step(dt, default, 0, velocity, 1, a, b);
        var lead = feet.Feet[next];
        var trail = feet.Feet[1 - next];
        Assert.False(lead.Down || trail.Down);
        var print = lead.At;
        float lift = 1;
        for (int i = 1; i <= hz / 4; i++)
        {
            feet.Step(dt, default, 0, default, 0, Left, Right);
            Assert.True(Vector2.Distance(print, lead.At) < .001f);
            Assert.True(lead.Lift <= lift);
            lift = lead.Lift;
            if (i * dt >= .05f) Assert.True(lead.Down);
            if (i * dt <= .10f) Assert.False(trail.Down);
        }
        Assert.True(lead.Down && trail.Down);
    }

    [Fact]
    public void GuidedSwingTakesOverAtThePrintAndBrakesFromTheLastAirbornePose()
    {
        var feet = new Footing(player: true);
        feet.Step(Dt, default, 0, default, 0, Left, Right);
        var leg = feet.Feet[0];
        var print = leg.At;
        var moving = Left with { Guided = true, Down = false };
        feet.Step(Dt, new(0, .08f), 0, new(0, 2), 1, moving with { Spot = new(.1f, -.08f) }, Right);
        Assert.False(leg.Down);
        Assert.True(Vector2.Distance(print, leg.At) < .001f);
        feet.Step(Dt, default, 0, default, 1, moving with { Spot = new(.1f, .26f) }, Right);
        var at = leg.At;
        Assert.InRange(at.Y, .259f, .261f);
        feet.Step(Dt, default, 0, default, 0, Left, Right);
        Assert.True(Vector2.Distance(at, leg.At) < .04f);
        Assert.True(feet.Feet[1].Down);
        for (int i = 0; i < 15; i++) feet.Step(Dt, default, 0, default, 0, Left, Right);
        Assert.True(leg.Down);
        Assert.True(Vector2.Distance(leg.At, print) < .001f);
    }

    [Fact]
    public void TheGatheringShoeYieldsAndLocksWithoutMovingTheSupport()
    {
        var feet = new Footing(player: true);
        feet.Step(Dt, default, 0, default, 1, Left, Right);
        var plant = feet.Feet[1].At;
        var through = Left with { Spot = new(-.17f, 0), Down = false, Guided = true };
        feet.Step(Dt, default, 0, default, 1, through, Right);
        Assert.True(feet.Feet[0].At.X > plant.X + .12f);
        feet.Step(Dt, default, 0, default, 1, through with { Down = true }, Right);
        var caught = feet.Feet[0].At;
        Assert.True(caught.X > plant.X + .12f);
        feet.Step(Dt, default, 0, default, 1, Left, Right);
        Assert.True(Vector2.Distance(plant, feet.Feet[1].At) < .001f);
        Assert.True(Vector2.Distance(caught, feet.Feet[0].At) < .001f);
    }

    [Fact]
    public void AReachableSupportRemainsLockedAsTheOtherLegFinishes()
    {
        var feet = new Footing(player: true);
        feet.Step(Dt, default, 0, default, 1, Left with { Spot = new(.1f, .39f) }, Right);
        var leg = feet.Feet[0];
        var at = leg.At;
        feet.Step(Dt, default, 0, default, 1, Left, Right with { Down = false, Guided = true });
        Assert.True(Vector2.Distance(leg.At, at) < .001f);
        for (int i = 0; i < 36; i++) feet.Step(Dt, default, 0, default, 0, Left, Right);
        Assert.Equal(0f, leg.Slid);
        Assert.All(feet.Feet, foot => Assert.True(foot.Down));
    }

    [Fact]
    public void StartingWalkingTurningAndStoppingNeverDragsAShoe()
    {
        var w = new Watch();
        Vector2 at = default;
        float speed = 0, phase = .25f, yaw = 0, gait = 0;
        for (int i = 0; i < 420; i++)
        {
            float t = i * Dt, want = t is > .3f and < 4.6f ? 1.2f : 0;
            speed += Math.Clamp(want - speed, -2.6f * Dt, 2.4f * Dt);
            if (t is > 2 and < 3) yaw += 1.2f * Dt;
            gait = Math.Clamp(gait + (speed > .12f ? 4 : -4) * Dt, 0, 1);
            var v = Body.Ahead(yaw) * speed;
            at += v * Dt;
            const float stride = 1.5f;
            phase = (phase + speed * Dt / stride) % 1;
            // A plain walk: each foot goes back with the ground for six tenths of its cycle and comes forward for the rest.
            Footing.Shoe Leg(int s, float p)
            {
                float reach = stride * .3f, y = p < .6f ? reach * (1 - 2 * p / .6f) : -reach + 2 * reach * (p - .6f) / .4f;
                return new(new(s * .1f, y * gait), 0, p < .6f);
            }
            w.Tick(at, yaw, v, gait, Leg(1, (phase + .85f) % 1), Leg(-1, (phase + .35f) % 1));
        }
        Assert.True(w.Slid < .006f, $"slid {w.Slid * 1000:F1} mm in a tick");
        Assert.True(w.Feet.Feet.Max(f => f.Slid) < .02f, $"dragged {w.Feet.Feet.Max(f => f.Slid):F3} m");
        foreach (var f in w.Feet.Feet) Assert.True(f.Down && f.Shift.Length() < .045f);
    }
}
