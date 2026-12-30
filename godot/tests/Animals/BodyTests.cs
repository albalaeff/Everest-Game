using System.Numerics;
using Everest.Core.Kathmandu.Animals;
using Xunit;

namespace Everest.Tests.Animals;

/// <summary>The dogs' and cows' bodies: their feet stay where they are put, their bones stay whole and none of it goes through the road.</summary>
public class BodyTests
{
    private const float Tick = Kennel.Tick;

    private static Breed Of(bool cow) => cow ? Kennel.Cow : Kennel.Dog;
    private static IReadOnlyDictionary<string, Act> Acts(bool cow) => cow ? CowActs.All : DogActs.All;

    // The lowest of its skin over the road, and the bone that carries it: all of it, or what such bones carry.
    private static (float Up, Joint On) Lowest(Body body, Predicate<Joint>? only = null)
    {
        var hide = body.Breed.Shape.Levels[2];
        var rows = new float[Anatomy.Joints * 12];
        body.Rig.Write(rows, body.Root, body.Looks.Size);
        var low = (Up: 9f, On: Joint.Hips);
        for (int i = 0; i < hide.Count; i++)
        {
            if (only is not null && !only((Joint)hide.Bones[i * 4])) continue;
            float y = 0;
            for (int k = 0; k < 4; k++)
            {
                int b = hide.Bones[i * 4 + k] * 12;
                y += hide.Weights[i * 4 + k] / 255f * (rows[b + 4] * hide.Points[i * 3] + rows[b + 5] * hide.Points[i * 3 + 1] + rows[b + 6] * hide.Points[i * 3 + 2] + rows[b + 7]);
            }
            Assert.True(float.IsFinite(y), $"{(Joint)hide.Bones[i * 4]} is nowhere");
            if (y < low.Up) low = (y, (Joint)hide.Bones[i * 4]);
        }
        return low;
    }

    // An ear may be folded under its head, and a cow's paunch and udder spread on the road.
    private static bool Soft(Joint j) => j is Joint.Belly or Joint.Udder;
    private static bool Firm(Joint j) => j is not (Joint.Belly or Joint.Udder or Joint.Ear1R or Joint.Ear2R or Joint.Ear3R or Joint.Ear1L or Joint.Ear2L or Joint.Ear3L);

    [Theory]
    [InlineData(true, .62f)]
    [InlineData(true, 1.5f)]
    [InlineData(true, 2.8f)]
    [InlineData(false, 1.05f)]
    [InlineData(false, 1.75f)]
    [InlineData(false, 5)]
    public void FeetStayWhereTheyArePut(bool cow, float pace)
    {
        var body = new Body(Of(cow), new Looks(), 3);
        var (at, yaw, speed) = (Vector2.Zero, 0f, 0f);
        var was = new (Vector2 At, bool Down)[4];
        int steps = 0, late = 0;
        for (int t = 0; t < 60 * 20; t++)
        {
            // Off, along, round a bend, and to a stop.
            float wanted = t > 60 * 16 ? 0 : pace;
            speed += Math.Clamp(wanted - speed, -3 * Tick, 1.2f * Tick);
            if (t is > 60 * 8 and < 60 * 11) yaw += (cow ? .3f : .6f) * Tick;
            var heading = new Vector2(MathF.Sin(yaw), -MathF.Cos(yaw));
            at += heading * speed * Tick;
            body.Step(Tick, at, heading, speed, _ => 0);
            for (int leg = 0; leg < 4; leg++)
            {
                var (print, down) = body.Print(leg);
                if (down && was[leg].Down) Assert.True(Vector2.Distance(print, was[leg].At) < 1e-3f, $"foot {leg} slides at {t / 60f:F2} s");
                // How far short of it the leg comes.
                float missed = down ? body.Rig.Missed[leg] : 0;
                if (missed > .03f) late++;
                Assert.True(missed < (cow ? .04f : pace > 3 ? .08f : .03f), $"foot {leg} is drawn {missed:F3} m off at {t / 60f:F2} s");
                if (down && !was[leg].Down) steps++;
                was[leg] = (print, down);
            }
        }
        Assert.InRange(steps, 30, 500);
        // The longest strides of a gallop, for a moment each.
        Assert.InRange(late, 0, 60);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StaysWholeAndAboveTheRoadWhateverItDoes(bool cow)
    {
        var chance = new Random(5);
        var acts = Acts(cow).Values.ToList();
        foreach (var looks in new[] { new Looks(), cow ? Kennel.Calf : Kennel.Pup })
        {
            // However seldom it is looked at.
            foreach (float dt in new[] { Tick, .1f, .2f })
            {
                var body = new Body(Of(cow), looks, 8);
                var (at, yaw, speed) = (Vector2.Zero, 0f, 0f);
                bool walks = false;
                for (float t = 0; t < 150; t += dt)
                {
                    if (chance.NextSingle() < dt / 5)
                    {
                        walks = chance.Next(3) == 0;
                        if (walks) { body.Stop(); body.Settle(Stance.Stand); }
                        else if (chance.Next(2) == 0) body.Settle((Stance)chance.Next(cow ? 2 : 5) is var s && cow && s == Stance.Sit ? Stance.Curl : s);
                        else if (acts[chance.Next(acts.Count)] is var act && (act.From is null || act.From == body.Stance) && !body.Shifting) body.Begin(act);
                    }
                    bool up = body.Stance == Stance.Stand && !body.Shifting && body.Doing is null;
                    speed += Math.Clamp((walks && up ? cow ? 1.4f : 3 : 0) - speed, -3 * dt, 1.5f * dt);
                    if (!up) speed = 0;
                    yaw += speed > 0 ? .3f * dt : 0;
                    var heading = new Vector2(MathF.Sin(yaw), -MathF.Cos(yaw));
                    at += heading * speed * dt;
                    body.LookAt = new(at.X + 3 * MathF.Sin(t * .3f), 1.6f, at.Y + 3 * MathF.Cos(t * .3f));
                    body.Step(dt, at, heading, speed, _ => 0);
                    if ((int)(t / .1f) == (int)((t - dt) / .1f)) continue;
                    var (low, on) = Lowest(body, Firm);
                    float soft = Lowest(body, Soft).Up;
                    Assert.True(soft > (cow ? -.10f : dt > Tick ? -.065f : -.036f), $"Its belly is {soft * 1000:F0} mm under the road at {t:F2} s, {body.Stance} {body.Doing}, steps of {dt:F2} s");
                    Assert.True(low > (cow ? -.045f : dt > Tick ? -.065f : -.036f), $"{on} is {low * 1000:F0} mm under the road at {t:F2} s, {body.Stance} {body.Doing} {(body.Shifting ? "on the way" : "")} {speed:F1} m/s, steps of {dt:F2} s");
                }
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LiesOnTheRoadAndNotOverIt(bool cow)
    {
        var chance = new Random(4);
        for (int i = 0; i < 24; i++)
        {
            float L(float a, float b) => a + (b - a) * chance.NextSingle();
            var looks = i == 0 ? new Looks() : i == 1 ? cow ? Kennel.Calf : Kennel.Pup : new Looks(L(.85f, 1.1f), L(.92f, 1.1f), L(.82f, 1.15f));
            foreach (var stance in cow ? new[] { Stance.Lie, Stance.Curl } : [Stance.Lie, Stance.Flat, Stance.Curl])
            {
                var body = new Body(Of(cow), looks, i);
                body.Place(default, -Vector2.UnitY, stance, _ => 0);
                for (int t = 0; t < 180; t++)
                {
                    var was = body.Shown;
                    body.Step(Tick, default, -Vector2.UnitY, 0, _ => 0);
                    if (t > 60) Assert.True(MathF.Abs(body.Shown.Rump - was.Rump) + MathF.Abs(body.Shown.Breast - was.Breast) < .0008f, $"{stance}, {looks} does not lie still");
                }
                float chest = Lowest(body, j => j is Joint.Chest or Joint.Back or Joint.Throat or Joint.Belly or Joint.ScapulaR or Joint.ScapulaL or Joint.UpperArmR or Joint.UpperArmL).Up;
                float hocks = Lowest(body, j => j is Joint.FootR or Joint.FootL or Joint.ToeR or Joint.ToeL).Up;
                var (low, on) = Lowest(body, Firm);
                string who = $"{stance}, {looks}: chest {chest * 1000:F0}, hind feet {hocks * 1000:F0}, {on} {low * 1000:F0} mm";
                Assert.True(chest < .008f && hocks < .02f && low > (cow ? -.045f : -.025f) && Lowest(body, Soft).Up > (cow ? -.10f : -.025f), who);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GoesFromOneThingToAnotherWithoutAJerk(bool cow)
    {
        var chance = new Random(9);
        var acts = Acts(cow).Values.ToList();
        var body = new Body(Of(cow), new Looks(), 2);
        Vector3 chest = default, head = default;
        for (int t = 0; t < 60 * 240; t++)
        {
            if (t % 100 == 50)
            {
                if (chance.Next(3) == 0) body.Settle(chance.Next(2) == 0 ? Stance.Stand : Stance.Lie);
                else if (acts[chance.Next(acts.Count)] is var act && (act.From is null || act.From == body.Stance) && !body.Shifting) body.Begin(act);
            }
            body.Step(Tick, default, -Vector2.UnitY, 0, _ => 0);
            var (c, h) = (body.Rig[Joint.Chest].At, body.Rig[Joint.Head].At);
            string when = $"at {t / 60f:F2} s, {body.Stance} {body.Doing}{(body.Shifting ? " on the way" : "")}";
            if (t > 0)
            {
                Assert.True(Vector3.Distance(c, chest) * 60 < (cow ? 1.6f : 1.7f), $"the chest goes {Vector3.Distance(c, chest) * 60:F1} m/s {when}");
                Assert.True(Vector3.Distance(h, head) * 60 < 4.5f, $"the head goes {Vector3.Distance(h, head) * 60:F1} m/s {when}");
            }
            (chest, head) = (c, h);
        }
    }

    // Pups and the short-legged too: a folded leg is soon too short for a pose made for another's.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SitsAndLiesWithItsKneesBesideItAndItsTailBehind(bool cow)
    {
        Looks[] looks = [new(), cow ? Kennel.Calf : Kennel.Pup, new(Legs: .92f, Girth: 1.15f), new(Legs: 1.1f, Girth: .85f)];
        Stance[] ways = cow ? [Stance.Lie, Stance.Stand, Stance.Lie] : [Stance.Sit, Stance.Lie, Stance.Sit, Stance.Stand, Stance.Lie, Stance.Curl, Stance.Lie, Stance.Stand];
        foreach (var look in looks)
        {
            var body = new Body(Of(cow), look, 5);
            var rig = body.Rig;
            body.Place(default, -Vector2.UnitY, Stance.Stand, _ => 0);
            var from = Stance.Stand;
            foreach (var to in ways)
            {
                body.Settle(to);
                for (int t = 0; t < 60 * 5; t++)
                {
                    body.Step(Tick, default, -Vector2.UnitY, 0, _ => 0);
                    string when = $"from {from} to {to} at {t / 60f:F2} s, {look}";
                    // Rolled up it lies on them.
                    for (int side = 0; side < 2 && Stance.Curl != from && Stance.Curl != to; side++)
                    {
                        Vector3 hip = rig[Anatomy.On(Joint.ThighR, side)].At, knee = rig[Anatomy.On(Joint.ShinR, side)].At;
                        Assert.True((knee.X - hip.X) * (side == 0 ? 1 : -1) > -.025f, $"knee {side} is in its belly {when}");
                        Assert.True(to == Stance.Stand || knee.Z < hip.Z + .01f, $"knee {side} is behind it {when}");
                    }
                }
                if (!cow && to is Stance.Lie or Stance.Curl) Assert.True(rig[Joint.Tail4].At.Z > rig[Joint.Tail1].At.Z, $"its tail is under it, {to}, {look}");
                if (to == Stance.Sit)
                {
                    float rump = Lowest(body, j => j is Joint.Hips or Joint.ThighR or Joint.ThighL).Up, paws = Lowest(body, j => j is Joint.FingerR).Up;
                    Assert.True(rump is > -.015f and < .035f && paws < .01f, $"it sits {rump * 1000:F0} mm over the road, its forepaws {paws * 1000:F0}, {look}");
                }
                from = to;
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHappyDogWagsWithoutShakingTheHandOnItsHead(bool pup)
    {
        var body = new Body(Kennel.Dog, pup ? Kennel.Pup : new Looks(), 7)
        {
            Glad = 1, Lively = 1, LookAt = new(.12f, 1.1f, -.86f), Keen = .25f
        };
        body.Place(default, -Vector2.UnitY, Stance.Stand, _ => 0);
        body.Begin(DogActs.Petted);
        Vector3 last = default;
        float fastest = 0, wag = 0, lean = 0;
        for (int tick = 0; tick < 420; tick++)
        {
            body.Step(Tick, default, -Vector2.UnitY, 0, _ => 0);
            var at = body.Nap(.35f).At;
            if (tick >= 60)
            {
                fastest = Math.Max(fastest, Vector3.Distance(at, last) / Tick / body.Looks.Size);
                wag = Math.Max(wag, MathF.Abs(body.Rig[Joint.Tail6].At.X));
                lean = Math.Max(lean, MathF.Abs(body.Shown.HeadRoll));
            }
            last = at;
        }
        Assert.InRange(fastest, 0, .18f);
        Assert.True(wag > .045f && lean > .035f, "Keep the tail wag and a gentle lean into the hand");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ADogDoesNotWrenchItsNeckToWatchSomeoneGoingBehindIt(int side)
    {
        var body = new Body(Kennel.Dog, new Looks(), 7) { Lively = 1 };
        float furthest = 0, quickest = 0, last = 0;
        for (int tick = 0; tick < 360; tick++)
        {
            float angle = Math.Min(MathF.PI, tick * Tick);
            body.LookAt = new(2 * side * MathF.Sin(angle), 1.6f, -2 * MathF.Cos(angle));
            body.Step(Tick, default, -Vector2.UnitY, 0, _ => 0);
            var forward = -body.Rig[Joint.Head].Z;
            float yaw = MathF.Atan2(forward.X, -forward.Z);
            furthest = Math.Max(furthest, yaw * side);
            quickest = Math.Max(quickest, MathF.Abs(yaw - last) / Tick);
            last = yaw;
        }
        Assert.InRange(furthest, .85f, 1.48f);
        Assert.InRange(quickest, 0, 3.5f);
        Assert.InRange(MathF.Abs(last), 0, .02f);
    }

    [Fact]
    public void AHandPassingAboveAndBehindCannotPullTheMuzzleThroughTheChest()
    {
        var body = new Body(Kennel.Dog, new Looks(), 2);
        float crown = body.Breed.Shape[Joint.Head].Z;
        body.Step(Tick, default, -Vector2.UnitY, 0, _ => 0);
        var hand = new Vector3(0, .72f, .2f);
        body.Begin(DogActs.Smell(() => hand, 3));
        for (int tick = 0; tick < 150; tick++)
        {
            body.LookAt = new(.004f * MathF.Sin(tick * .15f), 1.6f, crown);
            body.Step(Tick, default, -Vector2.UnitY, 0, _ => 0);
            Assert.InRange(MathF.Abs(body.Shown.HeadTurn + body.Shown.NeckTurn), 0, .14f);
            Assert.True(body.Nose.Z < crown, $"muzzle at {body.Nose} on frame {tick}");
        }
    }

    [Fact]
    public void AHandLiesOnItsHead()
    {
        foreach (bool cow in new[] { true, false })
        {
            var body = new Body(Of(cow), new Looks(), 4);
            for (int t = 0; t < 60; t++) body.Step(Tick, default, -Vector2.UnitY, 0, _ => 0);
            var was = body.Nap(0).At;
            for (float u = .1f; u <= 1; u += .1f)
            {
                var (at, out_, on) = body.Nap(u);
                Assert.InRange(Vector3.Distance(at, was), .005f, .12f);
                Assert.True(cow ? out_.Z < -.3f : out_.Y > .3f, $"the way out of its skin is {out_} at {u:F1}");
                Assert.InRange(MathF.Abs(Vector3.Dot(out_, on)), 0, .6f);
                was = at;
            }
        }
    }
}
