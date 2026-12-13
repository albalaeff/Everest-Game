using System.Text.Json;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>The Icefall as <c>section.test.ts</c> reads it: the section, its ground, and the altitude
/// and the part of the route at a point along it.</summary>
internal static class Icefall
{
    public static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    public static readonly Section Section = new(Knowledge);
    public static readonly Terrain Terrain = new(Section.Layout.Terrain);
    public static readonly SectionScale Scale = new(Terrain, Section.Layout.Altitude);

    /// <summary>The file the section is read from.</summary>
    public static SectionData File => SectionData.Icefall;

    public static double AltitudeAlong(double along) => Scale.AltitudeAt(Terrain.Point(along));

    /// <summary>The part of the route a point along the ground is in.</summary>
    public static string? PartAt(double along) =>
        Section.Parts.FirstOrDefault(part => part.From <= along && along < part.To)?.Id;

    /// <summary>A ladder's length, end to end.</summary>
    public static double LengthOf(LadderLayout ladder)
    {
        var (start, end) = (Terrain.Point(ladder.From), Terrain.Point(ladder.To));
        var (x, y) = (end.X - start.X, end.Y - start.Y);
        return Math.Sqrt(x * x + y * y);
    }

    /// <summary>A slope physics on the section's scenario from seed 1.</summary>
    public static SlopePhysics Laid()
    {
        var physics = new SlopePhysics(Section.Settings);
        Expedition.Start(Section.Scenario(1), [physics]);
        return physics;
    }
}

/// <summary>The camps' tents (#258), as <c>section.test.ts</c> says.</summary>
public class SectionTentsTests
{
    private static readonly KnowledgeBase Knowledge = Icefall.Knowledge;
    private static readonly Section Section = Icefall.Section;

    [Fact]
    public void PitchesTwoTentsAtEachCampTheirDoorsInReachOfTheCampTheSherpaToSleepWhenThePlayersDo()
    {
        Assert.Equal(["pemba"], Section.Tents.Npcs);
        Assert.Equal(new[] { ("base-camp", 2), ("camp-1", 2) }, Section.Tents.Camps.Select(camp => (camp.Id, camp.Doors.Count)));
        foreach (var camp in Section.Camps)
        {
            foreach (var tent in camp.Tents ?? [])
            {
                Assert.True(tent.Door >= camp.From - 6);
                Assert.True(tent.Door <= camp.To + 6);
            }
        }
    }

    [Fact]
    public void StocksBaseCampsKitchenWithoutEndWithAGuitarAndCamp1WithTwoCanistersAndSixMealsItsWaterTheSnows()
    {
        var (low, high) = (Section.Tents.Camps[0], Section.Tents.Camps[1]);

        Assert.Equal((null, null, true), (low.Gas, low.Meals, low.Guitar));
        Assert.Equal((6.0, false), (high.Meals, high.Guitar));
        Expect.Close(2 * Knowledge.Number("gear.gas-canister") * 1000, high.Gas ?? 0, 6);
        Assert.Equal(
            new[] { ("base-camp", true), ("camp-1", false) },
            Section.Stores.Select(store => (store.Id, store.Endless.Contains(PackItem.Water))));
    }

    [Fact]
    public void PitchesTheTentsClearOfEachOtherDoorToTailAndCamp1sOnItsFlat()
    {
        var sizes = new TentFacts(Knowledge).Sizes;
        foreach (var camp in Section.Camps)
        {
            var spans = (camp.Tents ?? []).Select(tent =>
            {
                var far = tent.Door + tent.Lies * (sizes.Vestibule + sizes.Length + sizes.Tail);
                return (From: Math.Min(tent.Door, far), To: Math.Max(tent.Door, far));
            }).ToList();

            Assert.True(spans[0].To <= spans[1].From);
            foreach (var (from, to) in camp.Id == "camp-1" ? spans : [])
            {
                Expect.Close(Icefall.Terrain.Point(to).Y, Icefall.Terrain.Point(from).Y, 9);
            }
        }
    }

    [Fact]
    public void RefusesATentPitchedAwayFromItsCampOrLyingNeitherWay()
    {
        var (low, high) = (Icefall.File.Camps[0], Icefall.File.Camps[1]);
        var away = new[] { low with { Tents = [new TentData(100, 1)] }, high };
        var askew = new[] { low with { Tents = [new TentData(3, 0)] }, high };

        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Camps = away }), "base-camp");
        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Camps = askew }), "base-camp");
    }
}

/// <summary>The Khumbu Icefall from content/route/icefall.json, as <c>section.test.ts</c> says.</summary>
public class SectionTests
{
    private static readonly KnowledgeBase Knowledge = Icefall.Knowledge;
    private static readonly Section Section = Icefall.Section;
    private static readonly Terrain Terrain = Icefall.Terrain;

    [Fact]
    public void RunsFromBaseCampToCamp1AtTheKnowledgeBasesAltitudes()
    {
        Assert.Equal("icefall", Section.Id);
        Assert.Equal(["base-camp", "camp-1"], Section.Camps.Select(camp => camp.Id));
        Assert.Equal(
            new SectionAltitude(Knowledge.Number("route.base-camp-altitude"), Knowledge.Number("route.camp-1-altitude")),
            Section.Layout.Altitude);
        Assert.Equal(("camp-1", Knowledge.Number("route.camp-1-altitude")), (Section.Destination.Id, Section.Destination.Altitude));
        Assert.Equal(Knowledge.Range("time.base-camp-to-camp-1"), Section.Hours);
        Assert.Equal(Knowledge.Number("route.icefall-length"), Section.Length);
    }

    [Fact]
    public void IsDrawnAt1RouteDrawnScaleOfLifeItsRiseWithin1PercentOfTheScaleItsWidthWithin5Percent()
    {
        var drawnScale = Knowledge.Number("route.drawn-scale");
        var width = Terrain.Point(Terrain.Length).X - Terrain.Point(0).X;

        Assert.True(Math.Abs(Icefall.Scale.Ratio / drawnScale - 1) < 0.01);
        Assert.True(Math.Abs(width / (Section.Length / drawnScale) - 1) < 0.05);
    }

    [Fact]
    public void HasAsManyLaddersAsTheIcefallDoctorsFixInASeasonEachWithItsEndsAtCorners()
    {
        var ladders = Knowledge.Range("route.icefall-ladders");
        var corners = Section.Layout.Terrain.Select(point => (point.X, point.Y)).ToHashSet();

        Assert.InRange(Section.Layout.Ladders.Count, ladders.Min, ladders.Max);
        foreach (var ladder in Section.Layout.Ladders)
        {
            foreach (var end in new[] { ladder.From, ladder.To })
            {
                var (x, y) = Terrain.Point(end);
                Assert.Contains((x, y), corners);
            }
        }
    }

    [Fact]
    public void NamesItsPartsAsTheSourcesDoInTheirOrderEndToEndFromBaseCampsMoraine()
    {
        Assert.Equal(
            ["moraine", "popcorn", "maze", "football-field", "upper-icefall", "western-cwm"],
            Section.Parts.Select(part => part.Id));
        for (var index = 0; index < Section.Parts.Count; index += 1)
        {
            Assert.Equal(index == 0 ? 0 : Section.Parts[index - 1].To, Section.Parts[index].From);
        }
        Assert.Equal(Terrain.Length, Section.Parts[^1].To);
        // The moraine ends at Crampon Point, where the first rope is fixed.
        Assert.Equal(Section.Layout.Ropes[0].From, Section.Parts[0].To);
    }

    [Fact]
    public void LaysTheFootballFieldFlatWhereTheAltimeterReadsRouteFootballFieldAltitude()
    {
        var field = Section.Parts.First(part => part.Id == "football-field");
        var altitude = Knowledge.Number("route.football-field-altitude");
        var (from, to) = (field.From, field.To);
        var heights = Enumerable.Range(0, (int)(to - from + 1)).Select(metre => Terrain.Point(from + metre).Y);

        Assert.True(to - from > 20);
        Assert.Single(heights.Distinct());
        Assert.True(Icefall.AltitudeAlong(from) < altitude);
        Assert.True(Icefall.AltitudeAlong(to) > altitude);
    }

    [Fact]
    public void PutsMostOfTheLaddersAndTheLongestPastThePopcornWhereTheWallsStandTallestAtTheTop()
    {
        var ladders = Section.Layout.Ladders;
        double Longest(string part) => ladders.Where(ladder => Icefall.PartAt(ladder.From) == part).Max(Icefall.LengthOf);
        // Up a wall or down one: a ladder that rises or falls more than it goes across.
        var upright = ladders.Where(ladder =>
        {
            var (start, end) = (Terrain.Point(ladder.From), Terrain.Point(ladder.To));
            return Math.Abs(end.Y - start.Y) > Math.Abs(end.X - start.X);
        });

        Assert.True(ladders.Count(ladder => Icefall.PartAt(ladder.From) != "popcorn") > ladders.Count / 2.0);
        Assert.True(Longest("maze") > Longest("popcorn"));
        Assert.Equal(Longest("upper-icefall"), upright.Max(Icefall.LengthOf));
        Assert.DoesNotContain(ladders, ladder => Icefall.PartAt(ladder.From) == "football-field");
    }

    [Fact]
    public void FixesARopeAlongEveryLadderInOrderAndFromTheMazeUpInOneLineOfSharedAnchors()
    {
        var (ropes, ladders) = (Section.Layout.Ropes, Section.Layout.Ladders);
        var maze = ladders.FirstOrDefault(ladder => Icefall.PartAt(ladder.From) == "maze");
        var line = ropes.Where(rope => rope.From >= (maze?.From ?? double.PositiveInfinity)).ToList();

        foreach (var ladder in ladders)
        {
            Assert.Contains(ropes, rope => rope.From <= ladder.From && rope.To >= ladder.To);
        }
        for (var index = 1; index < ropes.Count; index += 1)
        {
            Assert.True(ropes[index].From >= ropes[index - 1].To);
        }
        Assert.True(line.Count > 5);
        for (var index = 1; index < line.Count; index += 1)
        {
            Assert.Equal(line[index - 1].To, line[index].From);
        }
    }

    [Fact]
    public void HasARopeWithinACowstailsReachAtEveryLaddersFootOnceTheRopesHaveFallenIntoPlace()
    {
        foreach (var ladder in Section.Layout.Ladders)
        {
            var layout = Section.Layout with { Climbers = [new ClimberLayout("anna", ladder.From)] };
            var physics = new SlopePhysics(Section.Settings);
            var scenario = new Scenario(1, ["anna"], new Dictionary<string, JsonElement> { [SlopePhysics.RuleName] = SlopePhysics.StartState(layout) });
            var expedition = Expedition.Start(scenario, [physics]);
            for (var step = 0; step < 5 * SimulationClock.StepsPerSecond; step += 1)
            {
                expedition.Advance();
            }
            expedition.Advance([new Clip("anna", Cowstail.Second)]);
            // The clip takes the typical client its seconds (#197).
            for (var step = 0; step < Section.Settings.Clip * SimulationClock.StepsPerSecond; step += 1)
            {
                expedition.Advance();
            }

            Assert.NotEqual($"{ladder.Id}: none", $"{ladder.Id}: {physics.Climber("anna").Second ?? "none"}");
        }
    }

    [Fact]
    public void LaysEveryRopeAndLadderOnTheGroundAndTheClimbersStandingAtItsFoot()
    {
        var physics = new SlopePhysics(Section.Settings);
        var expedition = Expedition.Start(Section.Scenario(1), [physics]);

        Assert.Equal([Section.Player, "teammate", "pemba"], expedition.Scenario.Climbers);
        foreach (var id in expedition.Scenario.Climbers)
        {
            var climber = physics.Climber(id);
            Assert.False(climber.Falling);
            Assert.Null(climber.Ladder);
            Assert.True(climber.X < 20);
            Assert.Equal(physics.Terrain.Height(climber.X), climber.Y);
        }
        Assert.Equal(Section.Layout.Ropes.Select(rope => rope.Id), physics.Ropes);
        Assert.Equal(Section.Layout.Ladders.Select(ladder => ladder.Id), physics.Ladders);
    }

    [Fact]
    public void LaysTheSeracsWhereTheCollapsesKilledBetween5600And5800MAndOverTheFootballFieldTheSnowBridgesBelowAndAboveThem()
    {
        var zones = Section.Hazards.Zones;
        var seracs = zones.Where(zone => zone.Kind == HazardKind.Serac).ToList();
        var crevasses = zones.Where(zone => zone.Kind == HazardKind.Crevasse).ToList();
        var field = Section.Parts.First(part => part.Id == "football-field");
        var highestStart = Section.Layout.Climbers.Max(climber => climber.Along);

        Assert.Equal(
            [
                "crevasse in the popcorn",
                "crevasse in the maze",
                "serac in the maze",
                "serac in the football-field",
                "serac in the upper-icefall",
                "avalanche in the western-cwm",
                "crevasse in the western-cwm",
            ],
            zones.Select(zone => $"{JsonState.From(zone.Kind).GetString()} in the {Icefall.PartAt(zone.From) ?? "air"}"));
        foreach (var zone in seracs)
        {
            Assert.True(Icefall.AltitudeAlong(zone.From) > 5600);
            Assert.True(Icefall.AltitudeAlong(zone.To) < 5800);
            Assert.True(crevasses.All(crevasse => crevasse.To <= zone.From || crevasse.From >= zone.To));
        }
        Assert.Contains(seracs, zone => zone.From <= field.From && zone.To >= field.To);
        foreach (var zone in zones)
        {
            Assert.True(zone.From > highestStart);
            Assert.True(zone.To <= Terrain.Length);
        }
    }

    [Fact]
    public void PutsTheCampsOnTheFlatAtEachEndCamp1TheArrival()
    {
        var (baseCamp, camp1) = (Section.Camps[0], Section.Camps[1]);

        Assert.Equal(0, baseCamp.From);
        Assert.Equal(Terrain.Length, camp1.To);
        foreach (var camp in Section.Camps)
        {
            Assert.Equal(Terrain.Point(camp.From).Y, Terrain.Point(camp.To).Y);
        }
        Assert.Same(camp1, Section.Destination);
    }

    [Fact]
    public void LaysTheFilesSnowOnTheGroundLevelOverTheCampsTroddenFlatRoundThemAndAtTheLaddersEnds()
    {
        var snow = Icefall.Laid().Terrain;
        var file = Icefall.File.Layout.Snow!;
        var trodden = file.Trodden;
        var level = Section.Camps
            .Select(camp => new Stretch(Math.Max(camp.From - trodden, 0), Math.Min(camp.To + trodden, Terrain.Length)))
            .Concat(Icefall.File.Layout.Ice ?? [])
            .ToList();
        double Lift(double x) => snow.Height(x) - Terrain.Height(x);

        Assert.True(trodden > 0);
        Expect.SameJson(new SnowLayout(file.Waves, file.Rounding, file.Margin, file.Blend, file.Seed, level), Section.Layout.Snow);
        foreach (var (from, to) in level.Concat(Section.Layout.Ladders.Select(ladder => new Stretch(ladder.From, ladder.To))))
        {
            foreach (var along in new[] { from, (from + to) / 2, to })
            {
                var (onSnow, onLine) = (snow.Point(along), Terrain.Point(along));
                Expect.Close(onLine.X, onSnow.X, 9);
                Expect.Close(onLine.Y, onSnow.Y, 9);
            }
        }
        // The climbers set off on it, as the line has them.
        foreach (var climber in Section.Layout.Climbers)
        {
            Assert.Equal(Terrain.Point(climber.Along), snow.Point(climber.Along));
        }
        // Between them it rises and falls by tens of centimetres.
        var open = Enumerable.Range(0, 200).Select(index => Lift(64 + index * 0.12)).ToList();
        Assert.True(open.Max() - open.Min() > 0.2);
        Assert.True(open.Max(Math.Abs) < 0.8);
    }

    [Fact]
    public void BaresBlueIceWhereTheFileSaysOnWalkedGroundAndDownToTheBigCrevassesLipInTheMazeWhereTheRopeRuns()
    {
        var ice = Section.Layout.Ice ?? [];
        var (ladders, ropes) = (Section.Layout.Ladders, Section.Layout.Ropes);
        var big = ladders.FirstOrDefault(ladder => ladder.Id == "big-crevasse");

        Assert.Equal(Icefall.File.Layout.Ice, ice);
        Assert.True(ice.Count >= 3);
        foreach (var (from, to) in ice)
        {
            Assert.NotEqual("moraine", Icefall.PartAt(from));
            Assert.True(ladders.All(ladder => to <= ladder.From || from >= ladder.To));
        }
        // A slip there slides into the crevasse: the rope runs over all of it.
        Assert.Contains(ice, stretch => stretch.To == big?.From);
        var ramp = ice.FirstOrDefault(stretch => stretch.To == big?.From) ?? new Stretch(0, 0);
        for (var along = ramp.From; along <= ramp.To; along += 0.5)
        {
            Assert.Contains(ropes, rope => rope.From <= along && along <= rope.To);
        }
    }

    [Fact]
    public void ClimbsThreeStepsOfIceWithNoLadderOnTheToolsThePopcornsTheMazesUnderItsTowersAndTheCruxAboveTheUpperIcefallsLastLadderEachOnItsRopeFromItsFootToPastItsLip()
    {
        var steps = Icefall.Laid().BareFaces;
        var (ladders, ropes) = (Section.Layout.Ladders, Section.Layout.Ropes);
        var crux = steps[^1];
        var below = ladders.FirstOrDefault(ladder => ladder.To <= crux.Foot && ladder.To >= crux.Foot - 3);

        Assert.Equal(["popcorn", "maze", "upper-icefall"], steps.Select(step => Icefall.PartAt(step.Foot)));
        foreach (var step in steps)
        {
            Assert.True(step.Top > step.Foot);
            Assert.Contains(ropes, rope => rope.From <= step.Foot && rope.To > step.Top);
        }
        // Up the route, walls to stand under and look up at (#290), as the Icefall's walls climbed on
        // the rope are: each taller than the one before, to the crux.
        Assert.Equal([4.625, 5, 6], steps.Select(step => Terrain.Point(step.Top).Y - Terrain.Point(step.Foot).Y));
        // The crux is above a ladder: up it to a ledge, and on up the ice.
        Assert.Equal("high-wall", below?.Id);
    }

    [Fact]
    public void LaysItsBrittleIceAcrossTheCruxAloneABandACarefulPickGoesOver()
    {
        var crux = Icefall.Laid().BareFaces[^1];
        var brittle = Section.Layout.Brittle ?? [];
        // A pick bites well from the shoulder to short of full stretch: a band thinner than that is
        // gone over by a pick placed just under it, then one just over it.
        var goneOver = Knowledge.Number("technique.pick-stretch") - Knowledge.Number("technique.pick-lock-off");

        Assert.NotEmpty(brittle);
        foreach (var (from, to) in brittle)
        {
            Assert.True(from > crux.Foot);
            Assert.True(to < crux.Top);
            Assert.True(Terrain.Point(to).Y - Terrain.Point(from).Y < goneOver);
        }
    }

    [Fact]
    public void RefusesIceOffTheGround()
    {
        var layout = Icefall.File.Layout with { Ice = [new Stretch(680, 700)] };

        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Layout = layout }), "ice");
    }

    [Fact]
    public void LaysTheMorainesStonesBareOfSnowAsFarAsTheMoraineGoesAndNoneOffTheGround()
    {
        var moraine = Section.Parts.First(part => part.Id == "moraine");
        var layout = Icefall.File.Layout with { Stones = [new Stretch(680, 700)] };

        Assert.Equal([new Stretch(moraine.From, moraine.To)], Section.Layout.Stones ?? []);
        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Layout = layout }), "stones");
    }

    [Fact]
    public void KeepsItsSnowBelowTheSlipFreeSteepnessWhereTheClimbersWalkSoItsHummocksSlowAClimberAndNeverThrowThem()
    {
        var points = Icefall.Laid().Terrain.Points;
        // The walls and the crevasses are crossed on their ladders, never walked.
        var crossed = Section.Layout.Ladders.Select(ladder =>
        {
            var (start, end) = (Terrain.Point(ladder.From).X, Terrain.Point(ladder.To).X);
            return (Left: Math.Min(start, end), Right: Math.Max(start, end));
        }).ToList();
        bool Walked(double x, double nextX) => !crossed.Any(ladder => ladder.Left <= x && nextX <= ladder.Right);
        var degrees = points.SelectMany((point, index) =>
        {
            var (x, y) = point;
            var (nextX, nextY) = index + 1 < points.Count ? points[index + 1] : point;
            return nextX > x && Walked(x, nextX) ? [Math.Atan(Math.Abs(nextY - y) / (nextX - x)) * 180 / Math.PI] : Array.Empty<double>();
        }).ToList();

        Assert.True(degrees.Count > 500);
        Assert.True(degrees.Max() < Knowledge.Number("technique.slip-free-steepness"));
    }

    [Fact]
    public void OpensItsCrevassesAsCracksOfTheGlacierEachNarrowerAsItGoesDownNoneOfThemAlikeNoneDeeperThanTheSourcesDeepest()
    {
        var across = Section.Layout.Ladders.Where(ladder =>
        {
            var (start, end) = (Terrain.Point(ladder.From), Terrain.Point(ladder.To));
            return Math.Abs(end.Y - start.Y) < Math.Abs(end.X - start.X);
        }).ToList();
        var shapes = across.Select(crevasse =>
        {
            var inside = Section.Layout.Terrain.Where((_, index) =>
            {
                var along = Terrain.Alongs[index];
                return along > crevasse.From && along < crevasse.To;
            }).ToList();
            var lips = Math.Min(Terrain.Point(crevasse.From).Y, Terrain.Point(crevasse.To).Y);
            var foot = inside.Min(point => point.Y);
            double Width(double y)
            {
                var xs = inside.Where(point => point.Y == y).Select(point => point.X).ToList();
                return xs.Max() - xs.Min();
            }
            return (
                Top: Math.Abs(Terrain.Point(crevasse.To).X - Terrain.Point(crevasse.From).X),
                Foot: Width(foot),
                Depth: lips - foot,
                Corners: inside.Count);
        }).ToList();

        Assert.True(across.Count >= 8);
        foreach (var (top, foot, depth, corners) in shapes)
        {
            Assert.True(foot < top / 2);
            Assert.True(corners > 6);
            Assert.True(depth > 5);
        }
        Assert.Equal(shapes.Count, shapes.Select(shape => (shape.Top, shape.Depth)).Distinct().Count());
        // Crevasses over 45 m deep, the sources say: these are among the shallower.
        Assert.True(shapes.Max(shape => shape.Depth) < 45);
    }

    [Fact]
    public void StandsEveryLadderUpAWallOrDownOneClearOfTheWallsFaceWhichLeansBackFromIt()
    {
        foreach (var ladder in Section.Layout.Ladders)
        {
            var (start, end) = (Terrain.Point(ladder.From), Terrain.Point(ladder.To));
            if (Math.Abs(end.Y - start.Y) <= Math.Abs(end.X - start.X))
            {
                continue;
            }
            var up = end.Y > start.Y;
            var face = Section.Layout.Terrain.Where((_, index) =>
            {
                var along = Terrain.Alongs[index];
                return along > ladder.From && along < ladder.To;
            });
            foreach (var (x, y) in face)
            {
                var on = start.X + (end.X - start.X) * (y - start.Y) / (end.Y - start.Y);
                // Up a wall the ice is to the ladder's right; down one, to its left.
                Assert.Equal($"{ladder.Id}: True", $"{ladder.Id}: {(up ? x >= on : x <= on)}");
            }
        }
    }

    [Fact]
    public void SetsOffAtTheSourcesHourOnTheSectionsDate()
    {
        var clock = new MountainClock(1);
        var expedition = Expedition.Start(Section.Scenario(1), [clock]);

        expedition.Advance();

        Assert.Equal(new ClockStart(Icefall.File.Date, "03:00"), Section.Clock);
        Assert.Equal(Section.Clock, clock.Start);
        Assert.Equal(0, clock.Day);
    }

    [Fact]
    public void LetsThePlayerWalkUpFromTheStartOntoTheFirstSlope()
    {
        var physics = new SlopePhysics(Section.Settings);
        var expedition = Expedition.Start(Section.Scenario(1), [physics]);
        var start = physics.Climber(Section.Player);

        expedition.Advance([new Walk(Section.Player, Direction.Right)]);
        for (var step = 1; step < 60 * SimulationClock.StepsPerSecond; step += 1)
        {
            expedition.Advance();
        }
        var later = physics.Climber(Section.Player);

        Assert.Equal((10, physics.Terrain.Height(10)), (start.X, start.Y));
        Assert.True(later.X > 21);
        Assert.True(later.Y > 0.5);
    }

    [Fact]
    public void SetsEveryClimberOfTheLayoutOffInABodyOfTheirOwnInTheLayoutsOrder()
    {
        Assert.Equal(Section.Layout.Climbers.Select(climber => climber.Id), Section.Bodies.Select(body => body.Id));
        Assert.Null(Record.Exception(() => Body.StartState(Section.Bodies)));
    }

    [Fact]
    public void SetsThePlayerOffAsTheirAnswersMakeThemAtTheirMassFitnessAndTechniqueTheOthersAsTheyWere()
    {
        var start = Section.Scenario(1, new ClimberStart(92, 0.8, 0.6)).Start;
        double Of(string rule, string id, string field) =>
            start[rule].GetProperty("climbers").EnumerateArray()
                .First(climber => climber.GetProperty("id").GetString() == id)
                .GetProperty(field).GetDouble();

        Assert.Equal((92, 0.8), (Of(Body.RuleName, Section.Player, "mass"), Of(Body.RuleName, Section.Player, "fitness")));
        Assert.Equal(0.6, Of(SlopePhysics.RuleName, Section.Player, "technique"));
        Assert.Equal((68, 1), (Of(Body.RuleName, "teammate", "mass"), Of(Body.RuleName, "teammate", "fitness")));
        Assert.Equal(1, Of(SlopePhysics.RuleName, "teammate", "technique"));
        Expect.SameJson(Section.Scenario(1), Section.Scenario(1, new ClimberStart(75, 1, 1)));
    }

    [Fact]
    public void RefusesAClimberWithNoBody()
    {
        var bodies = Icefall.File.Bodies.Where(body => body.Id != "teammate").ToList();

        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Bodies = bodies }), "teammate");
    }

    [Fact]
    public void RefusesAHazardItDoesntKnow()
    {
        var zones = new[] { new ZoneData("rockfall", "rockfall", 30, 40) };
        var route = new Section(Knowledge, Icefall.File with { Hazards = new HazardsData("clear", zones) });

        Expect.Throws<ArgumentException>(() => route.Scenario(1));
    }

    [Fact]
    public void RefusesPartsThatLeaveTheGroundOrAStretchOfItOutOfEveryPart()
    {
        var parts = Icefall.File.Parts;
        var last = parts[^1];
        var beyond = parts.Take(parts.Count - 1).Append(last with { To = last.To + 10 }).ToList();
        var gap = parts.Select((part, index) => index == 1 ? part with { From = part.From + 1 } : part).ToList();

        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Parts = beyond }), "western-cwm");
        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Parts = gap }), "popcorn");
    }

    [Fact]
    public void RefusesACampOffTheGroundAndADestinationThatIsntACamp()
    {
        var end = Terrain.Length;
        var offTheGround = Icefall.File.Camps.Take(1).Append(new CampData("camp-1", end, end + 10)).ToList();

        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Camps = offTheGround }), "camp-1");
        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { To = "camp-2" }), "camp-2");
    }

    [Fact]
    public void RefusesAPointOfTheDataThatIsntAPair()
    {
        var layout = Icefall.File.Layout with { Terrain = [[0, 0], [20, 0, 1]] };

        Expect.Throws<ArgumentException>(() => new Section(Knowledge, Icefall.File with { Layout = layout }));
    }
}

/// <summary>Training staged on the spot, by the god mode (#245), as <c>section.test.ts</c> says.</summary>
public class SectionTrainingTests
{
    private static readonly KnowledgeBase Knowledge = Icefall.Knowledge;
    private static readonly Section Section = Icefall.Section;
    private static readonly double Lead = Knowledge.Number("hazards.training-serac-lead");
    private static readonly double Length = Knowledge.Number("hazards.training-serac-length");

    /// <summary>A ladder's length, end to end.</summary>
    private static double LengthOf(string id) => Icefall.LengthOf(Section.Layout.Ladders.First(ladder => ladder.Id == id));

    [Fact]
    public void StagesASeracCollapseOverAPointAsTheSeedStagesOneTheTrainingsStretchRoundItCrackingItsLeadShort()
    {
        var end = Icefall.Terrain.Length;

        Assert.Equal(new HazardEvent("god-serac-1", HazardKind.Serac, 400 - Length / 2, 400 + Length / 2, Lead), Section.CollapseOver(400, "god-serac-1"));
        Assert.Equal((0, Length), (Section.CollapseOver(0, "at-the-foot").From, Section.CollapseOver(0, "at-the-foot").To));
        Assert.Equal((end - Length, end), (Section.CollapseOver(end, "at-the-top").From, Section.CollapseOver(end, "at-the-top").To));
    }

    [Fact]
    public void BreaksTheFirstCrossingLongEnoughToBreakThatAClimberHasntCrossedYetInItsMiddle()
    {
        Assert.Equal(new LadderBreak("popcorn-crevasse", LengthOf("popcorn-crevasse") / 2), Section.BreakAhead(10));
        Assert.Equal("popcorn-crevasse", Section.BreakAhead(100)?.Id);
        Assert.Equal("wide-crevasse", Section.BreakAhead(130)?.Id);
        Assert.Equal("top-crevasse", Section.BreakAhead(500)?.Id);
        Assert.Null(Section.BreakAhead(570));
        Assert.Equal(new LadderBreak("block", LengthOf("block") / 2), Section.BreakOf("block"));
        Expect.Throws<ArgumentException>(() => Section.BreakOf("nowhere"));
    }
}
