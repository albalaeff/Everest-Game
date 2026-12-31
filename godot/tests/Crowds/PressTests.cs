using System.Numerics;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

/// <summary>The player walks through people for real: keys in, positions out, sixty times a second.</summary>
public class PressTests
{
    private static readonly Vector2 North = new(0, -1), South = new(0, 1), East = new(1, 0), West = new(-1, 0);
    private static readonly Build Man = new(.115f, .15f), Woman = new(.095f, .14f);

    [Fact]
    public void TheFittedTravellerCanTurnThroughARealGap()
    {
        var build = Build.Traveller;
        Assert.InRange(2 * build.Across(0), .59f, .62f);
        Assert.InRange(2 * build.Deep, .33f, .35f);
        Assert.True(2 * build.Across(0) < Press.Passage);
        Assert.True(2 * build.Across(1.38f) < Press.Wanted);
        var walk = new Walk(new(0, 2.4f), North, Pair(.84f));
        walk.Go(North, 2.55f, 3);
        Assert.Contains(Passing.Squeeze, walk.Was);
        Assert.True(walk.Worst > -.004f && walk.At.Y < -1);
        Assert.Equal(0, walk.Press.Turn, .05f);
    }

    [Theory]
    [InlineData(-.1f, true)]
    [InlineData(-.1f, false)]
    [InlineData(.1f, true)]
    [InlineData(.1f, false)]
    public void TheShoulderOnTheOpenSideLeadsFromBothWays(float aside, bool north)
    {
        var way = north ? North : South;
        var walk = new Walk(new Vector2(aside, 0) - way * 2.4f, way, Pair(.84f));
        walk.Go(way, 2.55f, 1.05f);
        // Off to the player's right there is more room on the left, and the left shoulder goes first.
        bool right = aside > 0 == north;
        Assert.Equal(right ? -1 : 1, walk.Press.Lead);
        walk.Go(way, 2.55f, 2);
        Assert.True(Vector2.Dot(walk.At, way) > 1, "never got through");
        Assert.Contains(Passing.Squeeze, walk.Was);
        Assert.DoesNotContain(Passing.Push, walk.Was);
        Assert.True(walk.Worst > -.004f, $"in each other by {-walk.Worst * 1000:0} mm");
        Assert.Equal(0, walk.Press.Turn, .05f);
        Assert.Equal(Passing.Free, walk.Press.Passing);
    }

    [Fact]
    public void ALoadIsPartOfWhoeverIsBentUnderIt()
    {
        // Facing south, the sack to the north of him and his head to the south.
        var porter = new Body(default, 0, new(.105f, .145f, .39f, .23f));
        Body You(float x, float y) => new(new(x, y), 0, Man);
        Assert.Equal(.02f, You(0, -.39f - .145f - .15f - .02f).From(porter).Gap, .001f);
        Assert.Equal(.02f, You(0, .23f + .145f + .15f + .02f).From(porter).Gap, .001f);
        for (float y = -.39f; y <= .23f; y += .03f) Assert.Equal(.02f, You(.105f + .145f + .115f + .15f + .02f, y).From(porter).Gap, .001f);
        // It is all the same who of the two asks.
        foreach (var you in new[] { You(0, -.7f), You(.1f, .5f), You(.4f, -.35f), You(-.45f, .1f) })
        {
            var (gap, away, _) = you.From(porter);
            var (same, back, _) = porter.From(you);
            Assert.Equal(gap, same, .001f);
            Assert.True(Vector2.Dot(away, back) < -.99f);
        }
        Assert.Equal(.39f + .145f, porter.Reach(North), .001f);
        Assert.Equal(.23f + .145f, porter.Reach(South), .001f);
        Assert.Equal(.25f, porter.Reach(East), .001f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NobodyWalksIntoASackOrABentHead(bool behind)
    {
        var porter = new Passer { At = default, Yaw = behind ? MathF.PI : 0, Busy = Busy.Fixed, Build = new(.105f, .145f, .39f, .23f) };
        var walk = new Walk(new(0, 2.4f), North, [porter]);
        walk.Go(North, 2.55f, 1.2f);
        Assert.True(walk.At.Y > (behind ? .39f : .23f) + .25f, $"as near as {walk.At.Y:0.00} m");
        walk.Go(North, 2.55f, 2);
        Assert.True(walk.Worst > -.004f, $"in each other by {-walk.Worst * 1000:0} mm");
    }

    [Theory]
    [InlineData(0, .675f)]
    [InlineData(MathF.PI, .515f)]
    public void TheDoorwayStartsAtTheNearEndOfALoad(float yaw, float near)
    {
        var porter = new Passer { At = new(-.4f, 0), Yaw = yaw, Busy = Busy.Fixed, Build = new(.105f, .145f, .39f, .23f) };
        var walk = new Walk(new(0, 1.05f), North, porter);

        walk.Go(North, 2.55f, 1 / 60f);

        Assert.Equal(near, Assert.IsType<Gap>(walk.Press.Doorway).Ahead, .001f);
    }

    [Theory]
    [InlineData(-.55f, MathF.PI / 2, .175f)]
    [InlineData(-.55f, -MathF.PI / 2, .015f)]
    [InlineData(.55f, -MathF.PI / 2, .175f)]
    [InlineData(.55f, MathF.PI / 2, .015f)]
    public void TheDoorwayEndsAtTheInwardSideOfALoad(float x, float yaw, float edge)
    {
        var porter = new Passer { At = new(x, 0), Yaw = yaw, Busy = Busy.Fixed, Build = new(.105f, .145f, .39f, .23f) };
        var walk = new Walk(new(0, 1.05f), North, porter);

        walk.Go(North, 2.55f, 1 / 60f);

        var gap = Assert.IsType<Gap>(walk.Press.Doorway);
        Assert.Equal(edge, x < 0 ? gap.Left : -gap.Right, .001f);
    }

    [Fact]
    public void AnOrdinaryPassageIsWalkedStraight()
    {
        var walk = new Walk(new(0, 2.4f), North, Pair(1.3f));
        walk.Go(North, 2.55f, 2.5f);
        Assert.DoesNotContain(Passing.Squeeze, walk.Was);
        Assert.True(walk.MostTurned < .1f);
        Assert.Equal(2.55f, walk.Slowest, .1f);
        Assert.All(walk.People, q => Assert.Equal(0, q.Off.Length(), .001f));
    }

    [Fact]
    public void StandingAmongPeopleTurnsNobody()
    {
        var walk = new Walk(new(0, .6f), North, Pair(.84f));
        walk.Go(default, 0, 3);
        Assert.Equal([Passing.Free], walk.Was);
        Assert.True(walk.MostTurned < .01f);
        Assert.True(walk.Moved < .001f);
    }

    [Fact]
    public void LettingGoInTheGapStopsAndTurningBackLeadsOut()
    {
        var walk = new Walk(new(0, 2.4f), North, Pair(.84f));
        while (walk.At.Y > 0) walk.Go(North, 2.55f, 1 / 60f);
        float turned = walk.Press.Turn;
        Assert.True(MathF.Abs(turned) > 1);
        walk.Go(default, 0, .2f);
        var at = walk.At;
        walk.Go(default, 0, 1.2f);
        Assert.Equal(at, walk.At);
        // No room to square up in there.
        Assert.True(MathF.Abs(walk.Press.Turn) > .5f && MathF.Sign(walk.Press.Turn) == MathF.Sign(turned));
        walk.Go(South, 2.55f, .1f);
        Assert.Equal(MathF.Sign(turned), MathF.Sign(walk.Press.Turn));
        walk.Go(South, 2.55f, 1.6f);
        Assert.True(walk.At.Y > 1);
        Assert.Equal(0, walk.Press.Turn, .05f);
        Assert.True(walk.Worst > -.004f);
    }

    [Fact]
    public void ANarrowGapSlowsButNeverPullsOrSteers()
    {
        var walk = new Walk(new(.05f, 2.4f), North, Pair(.84f));
        walk.Go(North, 2.55f, 1.9f);
        Assert.InRange(walk.Slowest, .7f, 1.6f);
        Assert.True(walk.Fastest <= 2.56f);
        // Only as far aside as a shoulder glances off somebody.
        Assert.InRange(walk.At.X, -.06f, .12f);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void RunningIntoADenseGroupIsHardWork(int seed)
    {
        var random = new Random(seed);
        var crowd = new List<Passer>();
        for (int y = 0; y < 7; y++)
            for (int x = -4; x <= 4; x++)
                crowd.Add(new()
                {
                    At = new(x * .62f + y % 2 * .3f + random.NextSingle() * .1f, -y * .6f + random.NextSingle() * .1f),
                    Yaw = random.NextSingle() * 6.28f,
                    Build = random.Next(2) == 0 ? Man : Woman,
                    Temper = .8f + random.NextSingle() * .5f
                });
        var walk = new Walk(new(.1f, 5), North, [.. crowd]);
        while (walk.Worst > .03f) walk.Go(North, 5.55f, 1 / 60f);
        walk.Go(North, 5.55f, .2f);
        Assert.True(walk.Speed < 1.6f, "kept running");
        walk.Go(North, 5.55f, 6);
        Assert.Contains(Passing.Push, walk.Was);
        Assert.True(walk.At.Y > -3.6f, "as if nobody were there");
        Assert.True(walk.Worst > -.008f, $"in each other by {-walk.Worst * 1000:0} mm");
        Assert.True(walk.Crush > -.004f, $"people pushed into each other by {-walk.Crush * 1000:0} mm");
        // A step or two each at the most, and only those within reach.
        Assert.All(crowd, q => Assert.True(q.Off.Length() < .52f));
        Assert.All(crowd, q => Assert.True(q.Reactions <= 6, $"{q.Reactions} reactions in seven seconds"));
        Assert.True(crowd.Count(q => q.Reactions == 0) > crowd.Count / 2);
        // Back out as anybody would: straight, and round whoever still stands there.
        for (int k = 0; k < 24 && walk.At.Y < 1.2f; k++)
        {
            walk.Go(South, 2.55f, .5f);
            if (walk.Speed < .2f) walk.Go(Vector2.Normalize(South + (k % 4 < 2 ? East : West) * 1.4f), 2.55f, .6f);
        }
        Assert.True(walk.At.Y > 1.2f, "could not get out again");
    }

    [Fact]
    public void TurnsToEnterANarrowPassageEvenWhenNobodyCanStepAside()
    {
        var backed = new Passer { At = default, Yaw = Body.Heading(South), Build = Man };
        var walk = new Walk(new(.03f, 3), North, backed)
        {
            Walls =
            {
                (new(-.32f, -.2f), new(-.32f, 1.1f)), (new(.32f, -.2f), new(.32f, 1.1f)),
                (new(-.32f, -.2f), new(.32f, -.2f))
            }
        };
        walk.Go(North, 2.55f, 3.2f);
        Assert.True(walk.MostTurned > .5f);
        Assert.InRange(walk.At.Y, .25f, .65f);
        Assert.Contains(Passing.Blocked, walk.Was);
        Assert.True(walk.Worst > -.004f);
        walk.Go(South, 2.55f, 1.6f);
        Assert.True(walk.At.Y > 2.75f);
        Assert.Equal(0, walk.Press.Turn, .05f);
    }

    [Fact]
    public void SomebodyAtAWallStaysOutOfIt()
    {
        var man = new Passer { At = new(-.05f, 0), Yaw = Body.Heading(West), Build = Man };
        var walk = new Walk(new(-.05f, 2.4f), North, man) { Walls = { (new(-.375f, -3), new(-.375f, 3)), (new(.215f, -3), new(.215f, 3)) } };
        walk.Go(North, 2.55f, 4);
        Assert.True(walk.At.Y > man.Here.Y && walk.At.Y > -.4f, "squeezed through where nothing fits");
        Assert.Contains(Passing.Blocked, walk.Was);
        Assert.True(walk.Wall > -.002f, $"in the wall by {-walk.Wall * 1000:0} mm");
        Assert.True(walk.Worst > -.004f);
        walk.Go(South, 2.55f, 1);
        Assert.True(walk.At.Y > 1.5f, "could not back away");
        Assert.Equal(0, walk.Press.Turn, .05f);
    }

    [Fact]
    public void APassageWithSomebodyInItIsEitherPassedOrSaidToBeBlocked()
    {
        var random = new Random(3);
        var wrong = new List<string>();
        for (int i = 0; i < 60; i++)
        {
            float half = .295f + random.NextSingle() * .065f, lean = (random.NextSingle() - .5f) * .7f;
            var build = i % 2 == 0 ? Man : Woman;
            var man = new Passer { At = new(-half + build.Deep + .02f + random.NextSingle() * .05f, 0), Yaw = Body.Heading(i % 3 == 0 ? West : East) + lean, Build = build, Open = i % 2 == 0 };
            var walk = new Walk(new((random.NextSingle() - .5f) * .1f, 2.4f), North, man) { Walls = { (new(-half, -3), new(-half, 3)), (new(half, -3), new(half, 3)) } };
            walk.Go(North, 2.55f, 8);
            string which = $"{i}: {half * 2000:0} mm wide, they at {man.At.X:0.000} turned by {lean:0.00}, at {walk.At} {walk.Press.Passing} turned {walk.Press.Turn:0.00} gave {man.Off}";
            if (walk.At.Y > -.5f && walk.Press.Passing != Passing.Blocked) wrong.Add("stood there " + which);
            if (walk.Worst < -.006f) wrong.Add($"{-walk.Worst * 1000:0} mm in each other " + which);
            if (walk.Wall < -.004f) wrong.Add($"{-walk.Wall * 1000:0} mm in the wall " + which);
            bool through = walk.At.Y < -.5f;
            walk.Go(South, 2.55f, 1.2f);
            if (!through && walk.At.Y < 1) wrong.Add("could not back away " + which);
        }
        Assert.True(wrong.Count == 0, "\n" + string.Join("\n", wrong));
    }

    [Theory]
    [InlineData(2.55f, .3f)]
    [InlineData(5.55f, .5f)]
    public void PressingOnMovesSomebodyByOneShortStep(float speed, float most)
    {
        var man = new Passer { At = default, Yaw = Body.Heading(South), Build = Man };
        var walk = new Walk(new(.02f, 3), North, man);
        walk.Go(North, speed, speed > 3 ? 1.2f : 2);
        Assert.Contains(Passing.Push, walk.Was);
        Assert.InRange(man.Off.Length(), .1f, most);
        Assert.Equal(1, walk.Voices(man, Reaction.Recover));
        walk.Go(North, speed, 1);
        Assert.True(walk.At.Y < -1, "one man is no wall");
        walk.Go(default, 0, 3);
        Assert.True(man.Off.Length() < .02f, "never went back to what they did");
        Assert.True(walk.Worst > -.004f);
    }

    [Fact]
    public void AHandAtTheWheelsStaysThere()
    {
        var pilgrim = new Passer { At = new(.42f, 0), Yaw = Body.Heading(East), Build = Woman, Busy = Busy.Wheel };
        var other = new Passer { At = new(-.4f, .1f), Yaw = Body.Heading(North), Build = Man };
        var walk = new Walk(new(0, 2.4f), North, pilgrim, other) { Walls = { (new(.8f, -3), new(.8f, 3)) } };
        walk.Go(North, 2.55f, 3);
        Assert.True(walk.At.Y < -1);
        Assert.Equal(0, pilgrim.Off.Length());
        Assert.True(walk.Twisted[pilgrim] < .25f);
        Assert.True(walk.Twisted[other] > .3f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(.2f)]
    [InlineData(-.35f)]
    public void OncomingWalkersShareTheRoom(float aside)
    {
        var man = new Passer { At = new(aside, -6), Yaw = 0, Build = Man, Busy = Busy.Walking, Errand = South * 1.2f };
        var walk = new Walk(new(0, 3), North, man);
        float side = 0, turns = 0;
        while (walk.At.Y > -4.5f && walk.Time < 6)
        {
            walk.Go(North, 2.55f, 1 / 60f);
            if (MathF.Abs(man.Drift.X) < .05f) continue;
            if (side != 0 && MathF.Sign(man.Drift.X) != side) turns++;
            side = MathF.Sign(man.Drift.X);
        }
        Assert.True(walk.Worst > -.004f, $"in each other by {-walk.Worst * 1000:0} mm");
        Assert.True(turns == 0, "danced from side to side");
        Assert.DoesNotContain(Passing.Push, walk.Was);
        Assert.InRange(walk.Aside(man), 0, .75f);
        Assert.InRange(walk.Slowest, 1.2f, 2.56f);
    }

    [Theory]
    [InlineData(.75f, -1.9f)]
    [InlineData(.75f, -2.5f)]
    [InlineData(.7f, -3.2f)]
    public void AnOncomingWalkerPassesWhereNobodyStands(float aside, float ahead)
    {
        // Somebody stands on the side to which the walker would keep.
        var man = new Passer { At = new(0, -6), Yaw = 0, Build = Man, Busy = Busy.Walking, Errand = South * 1.3f };
        var idler = new Passer { At = new(aside, ahead), Yaw = Body.Heading(West), Build = Woman };
        var walk = new Walk(new(0, 3), North, man, idler);
        while (walk.At.Y > -4.5f && walk.Time < 6) walk.Go(North, 2.55f, 1 / 60f);
        Assert.InRange(man.At.X, -.7f, -.4f);
        Assert.InRange(walk.Slowest, 2.4f, 2.56f);
        Assert.True(walk.Worst > 0 && walk.Crush > 0);
    }

    [Fact]
    public void WhoeverComesToAnAlleyLetsThePlayerOutFirst()
    {
        // It ends at -6. Both at their own pace would meet just inside.
        var woman = new Passer { At = new(0, -8.3f), Yaw = 0, Build = Woman, Busy = Busy.Walking, Errand = South * 1.2f };
        var walk = new Walk(new(0, 0), North, woman);
        walk.Walls.AddRange([(new(-.5f, 9), new(-.5f, -6)), (new(.5f, 9), new(.5f, -6))]);
        while (walk.At.Y > woman.At.Y && walk.Time < 7) walk.Go(North, 2.55f, 1 / 60f);
        Assert.InRange(woman.At.Y, -8, -6.1f);
        Assert.DoesNotContain(Passing.Squeeze, walk.Was);
        Assert.InRange(walk.Slowest, 2.4f, 2.56f);
        Assert.True(walk.Worst > 0);
    }

    [Theory]
    [InlineData(-5.2f, 1)]
    [InlineData(-5.2f, -1)]
    [InlineData(-5.8f, 1)]
    [InlineData(-5.5f, -1)]
    public void WhoeverMeetsThePlayerInAnAlleyWaitsInADoorway(float door, float side)
    {
        // An alley for one, and a doorway half a metre deep.
        var man = new Passer { At = new(0, -9), Yaw = 0, Build = Man, Busy = Busy.Walking, Errand = South * 1.3f };
        var walk = new Walk(new(0, 4), North, man);
        float a = side * .45f, b = side * .95f;
        walk.Walls.AddRange([(new(-a, 9), new(-a, -14)), (new(a, 9), new(a, door + .7f)), (new(a, door + .7f), new(b, door + .7f)), (new(b, door + .7f), new(b, door - .7f)),
            (new(b, door - .7f), new(a, door - .7f)), (new(a, door - .7f), new(a, -14))]);
        float most = 0, back = 0;
        while (walk.At.Y > man.At.Y && walk.Time < 9)
        {
            walk.Go(North, 2.55f, 1 / 60f);
            back = MathF.Max(back, most - man.At.X * side);
            most = MathF.Max(most, man.At.X * side);
        }
        Assert.InRange(man.At.Y, door - .5f, door + .5f);
        Assert.True(most > .3f, $"stood {most:0.00} m to the side");
        Assert.True(back < .05f, $"came out again by {back:0.00} m");
        Assert.InRange(walk.Slowest, 1.5f, 2.56f);
        Assert.True(walk.Worst > -.004f);
        // And on again, past the doorpost.
        walk.Go(North, 2.55f, 4);
        Assert.True(man.At.Y > door + 2.5f, $"stood still {door + 2.5f - man.At.Y:0.0} m too early");
        Assert.True(walk.Wall > -.01f, $"{-walk.Wall:0.00} m in the wall");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-.86f)]
    [InlineData(-1.1f)]
    public void NobodyWalksOverTheDogBesideThePlayer(float lane)
    {
        var dog = new Vector2(-1, 0);
        var man = new Passer { At = new(lane, -7), Yaw = 0, Build = Man, Busy = Busy.Walking, Errand = South * 1.3f };
        var walk = new Walk(new(0, 0), North, man);
        walk.Press.Dog = (dog, default);
        float near = 9;
        while (walk.Time < 9)
        {
            walk.Go(default, 0, 1 / 60f);
            near = MathF.Min(near, man.Body.From(new(dog, 0, new(0, .2f))).Gap);
        }
        Assert.True(near > -.005f, $"{-near * 1000:0} mm into the dog");
        Assert.True(man.At.Y > 3, $"got as far as {man.At.Y:0.0} m");
        Assert.InRange(walk.Aside(man), .05f, .75f);
    }

    [Fact]
    public void WhereThereIsNoRoomForBothTheyWaitForTheDog()
    {
        var man = new Passer { At = new(0, -7), Yaw = 0, Build = Man, Busy = Busy.Walking, Errand = South * 1.3f };
        var walk = new Walk(new(0, 1), North, man);
        walk.Walls.AddRange([(new(-.45f, 9), new(-.45f, -9)), (new(.45f, 9), new(.45f, -9))]);
        walk.Press.Dog = (default, default);
        walk.Go(default, 0, 7);
        Assert.InRange(man.At.Y, -1.4f, -.3f);
        // It trots off behind the player.
        for (int i = 0; i < 120; i++)
        {
            walk.Press.Dog = (new(0, i / 60f * 1.5f), South * 1.5f);
            walk.Go(default, 0, 1 / 60f);
        }
        Assert.True(man.At.Y > 0, "stands there still");
    }

    [Fact]
    public void NobodyMindsAPlayerAcrossTheSquare()
    {
        var man = new Passer { At = new(0, -8), Yaw = 0, Build = Man };
        var walk = new Walk(new(0, 0), North, man);
        walk.Go(North, 2.55f, 1.4f);
        Assert.Equal(0, man.Notice);
        walk.Go(North, 2.55f, .85f);
        Assert.True(man.Notice > .2f);
    }

    private static Passer[] Pair(float apart) =>
    [
        new() { At = new(-apart / 2, 0), Yaw = Body.Heading(North), Build = Man },
        new() { At = new(apart / 2, 0), Yaw = Body.Heading(North), Build = Man, Open = false }
    ];

    [Fact]
    public void NobodysFaceComesUpAgainstTheEyes()
    {
        foreach (var facing in new[] { North, South, East })
        {
            var man = new Passer { At = default, Yaw = Body.Heading(facing), Build = Man, Busy = Busy.Fixed };
            var walk = new Walk(new(.01f, 2), North, man);
            for (int i = 0; i < 240; i++)
            {
                walk.Go(North, 2.55f, 1 / 60f);
                var eye = walk.At + North * walk.Press.Eyes;
                Assert.True((eye - man.Here).Length() > man.Build.Deep + Body.Cheek - .002f, $"{(eye - man.Here).Length():0.000} m from the eyes");
            }
        }
    }

    [Fact]
    public void StepsGetShortAndThePaceFallsBeforeSomebodyIsReached()
    {
        var man = new Passer { At = default, Yaw = Body.Heading(South), Build = Man, Busy = Busy.Fixed };
        var walk = new Walk(new(0, 3), North, man);
        while (walk.At.Y > 1.4f) walk.Go(North, 2.55f, 1 / 60f);
        Assert.Equal(2.55f, walk.Speed, .02f);
        Assert.Equal(1, walk.Press.Stride, .02f);
        while (walk.At.Y > .62f) walk.Go(North, 2.55f, 1 / 60f);
        Assert.InRange(walk.Speed, .4f, 1.9f);
        Assert.InRange(walk.Press.Stride, .3f, .75f);
        // And long again once there is nobody ahead.
        walk.Go(South, 2.55f, 1);
        Assert.Equal(1, walk.Press.Stride, .02f);
        Assert.Equal(2.55f, walk.Speed, .02f);
    }

    [Fact]
    public void WhoeverWalksGoesOnFromWhereTheyWerePushedTo()
    {
        var man = new Passer { At = default, Yaw = Body.Heading(East), Build = Man, Busy = Busy.Walking, Errand = East * .3f };
        var walk = new Walk(new(.05f, 1.4f), North, man);
        walk.Go(North, 2.55f, 1.6f);
        Assert.True(man.At.Y < -.05f, "stands like a post");
        float moved = man.At.Y;
        walk.Go(South, 2.55f, 2);
        Assert.Equal(moved, man.At.Y, .1f);
        Assert.True(walk.Worst > -.004f);
    }

    private sealed class Walk(Vector2 at, Vector2 gaze, params Passer[] people) : IGround
    {
        internal readonly Press Press = new();
        internal readonly Passer[] People = people;
        internal readonly List<(Vector2 A, Vector2 B)> Walls = [];
        internal readonly HashSet<Passing> Was = [];
        internal readonly Dictionary<Passer, float> Twisted = people.ToDictionary(q => q, _ => 0f);
        internal Vector2 At = at;
        internal float Time, Worst = 9, Crush = 9, Wall = 9, Slowest = 9, Fastest, MostTurned, Moved;
        private readonly List<(Passer Who, Reaction What)> _reactions = [];
        private readonly Dictionary<Passer, int> _seen = people.ToDictionary(q => q, _ => 0);
        private readonly Dictionary<Passer, float> _lane = people.ToDictionary(q => q, q => q.At.X), _aside = people.ToDictionary(q => q, _ => 0f);
        private readonly float _yaw = Body.Heading(gaze);
        private Vector2 _velocity;
        private float _steady, _wide = .2f;

        internal float Speed => _velocity.Length();
        internal int Voices(Passer who, Reaction what) => _reactions.Count(r => r.Who == who && r.What == what);
        internal float Aside(Passer who) => _aside[who];

        internal void Go(Vector2 way, float speed, float seconds)
        {
            const float dt = 1 / 60f;
            for (int i = 0; i < MathF.Max(1, MathF.Round(seconds * 60)); i++, Time += dt)
            {
                foreach (var q in People)
                    if (q.Busy == Busy.Walking)
                    {
                        q.Absorb();
                        q.Going = Press.Past(q, (q.Errand * q.Pace + q.Drift) * dt, People) / dt;
                        // Along a wall, not into it.
                        if (Shut(q.At, q.Going * dt)) q.Going = !Shut(q.At, new(q.Going.X * dt, 0)) ? new(q.Going.X, 0) : !Shut(q.At, new(0, q.Going.Y * dt)) ? new(0, q.Going.Y) : default;
                        q.At += q.Going * dt;
                        _aside[q] = MathF.Max(_aside[q], MathF.Abs(q.At.X - _lane[q]));
                    }
                Vector2 wish = way * speed, change = wish - _velocity;
                _velocity = change.Length() <= dt * 22 ? wish : _velocity + Vector2.Normalize(change) * dt * 22;
                _velocity = Press.Step(dt, At, _yaw, wish, _velocity, People, this);
                var step = _velocity * dt;
                // As the engine's capsule: as narrow as the shoulders are turned, and wide again only where there is room for it.
                float want = Press.Build.Across(Press.Turn) + .02f;
                if (want <= _wide || Far(At) >= want) _wide = MathF.Min(want, _wide + .01f);
                for (int k = 0; k < 3; k++) step += Out(At + step, _wide);
                step = Press.Kept(At, At + step, People) - At;
                At += step;
                Press.Stands(At);
                _velocity = step / dt;
                Moved += step.Length();
                _steady = way == default ? 0 : _steady + dt;
                if (_steady > .3f) (Slowest, Fastest) = (MathF.Min(Slowest, _velocity.Length()), MathF.Max(Fastest, _velocity.Length()));
                MostTurned = MathF.Max(MostTurned, MathF.Abs(Press.Turn));
                Was.Add(Press.Passing);
                var you = new Body(At, _yaw + Press.Turn, Press.Build);
                foreach (var q in People)
                {
                    Worst = MathF.Min(Worst, you.From(q.Body).Gap);
                    if (Walls.Count > 0) Wall = MathF.Min(Wall, Far(q.Here) - q.Build.Deep);
                    Twisted[q] = MathF.Max(Twisted[q], MathF.Abs(q.Twist));
                    foreach (var r in People) if (r != q) Crush = MathF.Min(Crush, q.Body.From(r.Body).Gap);
                    if (q.Reactions == _seen[q]) continue;
                    _seen[q] = q.Reactions;
                    _reactions.Add((q, q.Last));
                }
            }
        }

        public float Clear(Vector2 from, Vector2 way, float far, float radius)
        {
            for (float s = .01f; s < far; s += .01f)
                if (Far(from + way * s) < radius && Far(from + way * s) < Far(from)) return s - .01f;
            return far;
        }

        private bool Shut(Vector2 from, Vector2 step) => Far(from + step) is var close && close < .2f && close < Far(from);

        private float Far(Vector2 p) => Walls.Count == 0 ? 99 : Walls.Min(w => Between(p, w).Length());

        private Vector2 Out(Vector2 p, float radius)
        {
            foreach (var wall in Walls)
                if (Between(p, wall) is var off && off.Length() < radius) return Vector2.Normalize(off) * (radius - off.Length());
            return default;
        }

        private static Vector2 Between(Vector2 p, (Vector2 A, Vector2 B) wall)
        {
            var (q, r) = Body.Nearest(p, p, wall.A, wall.B);
            return q - r;
        }
    }
}
