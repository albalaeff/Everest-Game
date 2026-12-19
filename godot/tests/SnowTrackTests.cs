using Everest.Content;
using Everest.Core;
using Everest.Core.Level;
using Everest.Core.Sound;
using Everest.Physics;
using Everest.Simulation;
using Everest.Tests.Level;
using Xunit;

namespace Everest.Tests;

public class SnowTrackTests
{
    private static readonly Route Line = Route.Parse(Repository.Text("godot/level/route.json"));
    private static readonly SkyTurn Clear = new(HazardWeather.Clear, HazardWeather.Clear, 1);
    private static PrintMap Map() => new(TodaysIcefall.Place.Trail, -3, 285);

    [Fact]
    public void TheOldTrenchAndFreshContactsRespectTheActualIcefall()
    {
        var map = Map();
        var ground = TodaysIcefall.Place.Ground.Drawn;
        Footfalls.Tread(map, Line, ground: ground);
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        Expedition.Start(mountain.Scenario(1, alone: true), rules.All);
        var tracks = new SnowTracks(map, ground, rules.Physics, rules.Weather);
        foreach (var (along, expected) in new[] { (12, Footing.Rock), (76, Footing.Ice), (390, Footing.Snow) })
        {
            var distance = Line.DistanceAt(along);
            var point = Line.At(distance);
            Assert.Equal(expected == Footing.Snow, map.DepthAtWorld(point.X, point.Z) > 0);
            tracks.Move(Line, distance - 0.75, true, false);
            tracks.Move(Line, distance + 0.5, true, true);
            Assert.NotEmpty(tracks.Contacts);
            Assert.All(tracks.Contacts, contact =>
            {
                Assert.Equal(expected, contact.Footing);
                Assert.Equal(expected == Footing.Snow, contact.Sink > 0);
            });
            Assert.Equal(expected == Footing.Snow, map.LiveCount > 0);
            tracks.Frame(0, Clear);
        }
        var bridge = Line.DistanceAt(345);
        tracks.Move(Line, bridge, true, false);
        tracks.Move(Line, bridge + 1, true, true);
        Assert.Empty(tracks.Contacts);
    }

    [Fact]
    public void ReturnStepsTurnTheToesAndExchangeFeetWithoutRepeatingStopsOrTeleports()
    {
        var line = new Route([new(0, 0, 0, 0, 0, null), new(10, 0, 0, -10, 0, null)]);
        var gait = Footfalls.Gait.Player;
        var forward = Footfalls.Crossed(line, 0, 1.24, gait).ToArray();
        var back = Footfalls.Crossed(line, 1.24, 0, gait).ToArray();
        Assert.Equal(2, forward.Length);
        Assert.Equal(2, back.Length);
        Assert.True(back[0].Distance > back[1].Distance);
        Assert.All(back, step =>
        {
            Assert.True(Math.Cos(step.Heading) < -0.95);
            Assert.Equal(step.X > 0, step.Left);
        });
        Assert.Empty(Footfalls.Crossed(line, 1.24, 1.24, gait));
        Assert.Empty(Footfalls.Crossed(line, 1, 8, gait));
    }

    [Fact]
    public void SinkPaceAndHollowsGradeTogetherAndRecoverOnThePackedLine()
    {
        var map = Map();
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        Expedition.Start(mountain.Scenario(1, alone: true), rules.All);
        var physics = rules.Physics;
        var place = TodaysIcefall.Place;
        var tracks = new SnowTracks(map, place.Ground.Drawn, physics, rules.Weather);
        rules.Weather.Hold(HazardWeather.Snow);
        var at = Line.At(Line.DistanceAt(390));
        var path = new Route([new(390, at.X, at.Y, at.Z, -Math.PI / 2, null),
                              new(390, at.X + 4, at.Y, at.Z, -Math.PI / 2, null)]);
        var pack = physics.Snowpack;
        Assert.Equal(1, pack.Pace(390, 0));
        Assert.True(pack.Pace(390, 0.6) < 1);
        Assert.True(pack.Pace(390, 1.2) < pack.Pace(390, 0.6));
        Assert.Equal(1, pack.Pace(76, 1.2));
        tracks.Move(path, 0, true, true);
        tracks.Move(path, 1.3, true, true);
        Assert.Equal(2, tracks.Contacts.Count);
        var listener = new Sound.FakeListener();
        var ears = new WalkEars(Line, listener, 7);
        ears.Hear(0.1, Line.DistanceAt(390), 10, default, default, []);
        ears.Hear(0.1, Line.DistanceAt(390) + 1, 10, default, default, tracks.Contacts);
        Assert.Equal(2, listener.Steps.Count);
        Assert.Equal(tracks.Contacts[1].Sink, listener.Steps[1].Sink);
        Assert.True(listener.Steps[0].Pan * listener.Steps[1].Pan < 0);
        var shallow = tracks.Contacts[0];
        var deep = tracks.Contacts[1];
        Assert.True(deep.Sink > shallow.Sink);
        Assert.True(map.DepthAtWorld(deep.Step.X, deep.Step.Z) > map.DepthAtWorld(shallow.Step.X, shallow.Step.Z));
        Assert.True(Footsteps.Mix(deep.Heard(1, 1, 0))!.Gain > Footsteps.Mix(shallow.Heard(1, 1, 0))!.Gain);
        tracks.Frame(0.1, Clear);
        tracks.Move(path, 0.5, true, true);
        Assert.Equal(2, tracks.Contacts.Count);
        Assert.True(tracks.Contacts[1].Sink < tracks.Contacts[0].Sink);
        Assert.True(Math.Sin(tracks.Contacts[0].Step.Heading) > 0.9);
        tracks.Frame(0.1, Clear);
        tracks.Move(path, 1.25, true, false);
        tracks.Move(path, 1.26, true, true);
        Assert.Empty(tracks.Contacts);
        rules.Weather.Hold(HazardWeather.Wind);
        var scoured = tracks.Sample(390, deep.Step, true);
        Assert.InRange(scoured.Sink, 0.001, deep.Sink * 0.5);
        Assert.True(pack.Pace(390, 1.2, 0.25) > pack.Pace(390, 1.2));
    }

    [Fact]
    public void WindAndSnowFadeOverlappingMarksToTheOriginalTrenchAcrossSeams()
    {
        var map = new PrintMap(new Trail(281), 0, 30);
        var (x, z) = map.Trail.FromMap(PrintMap.Reach, PrintMap.LayerLength * 2);
        map.Press(x, z, 0, false, 0.018, 0.8);
        var initial = map.DepthAtWorld(x, z);
        map.Stamp(x, z, 0, false, 0.025);
        map.Stamp(x, z, Math.PI, true, 0.025);
        var full = map.DepthAtWorld(x, z);
        Assert.True(full > initial);
        map.TakeChanged();
        map.TakeChangedPatches();
        map.Weather(10, Clear);
        Assert.Empty(map.TakeChanged());
        Assert.Empty(map.TakeChangedPatches());
        var storm = new SkyTurn(HazardWeather.Storm, HazardWeather.Storm, 1);
        for (int i = 0; i < 13 * 60; i++) map.Weather(1.0 / 60, storm);
        Assert.InRange(map.DepthAtWorld(x, z), initial + 0.001, full - 0.001);
        for (int i = 0; i < 10 * 60; i++) map.Weather(1.0 / 60, storm);
        Assert.Equal(initial, map.DepthAtWorld(x, z));
        Assert.Equal(0, map.LiveCount);
        Assert.Equal(2, map.TakeChanged().Count);
        Assert.Equal(2, map.TakeChangedPatches().Count);
    }

    [Fact]
    public void BoundedTracksNeverRestoreAnEvictedPatchOntoItsReplacement()
    {
        var map = Map();
        for (var i = 0; i < PrintMap.MaxLive * 2; i++)
        {
            var (x, z) = map.Trail.FromMap(5 + i / 40 * 5, 1 + (i % 40) * 5.12);
            map.Stamp(x, z, 0, true, 0.04);
        }
        Assert.Equal(PrintMap.MaxLive, map.LiveCount);
        Assert.Equal(PrintMap.Patches, map.Index.Count(slot => slot != 0));
        Assert.Equal(0, map.DepthAt(5, 1));
        for (int i = 0; i < PrintMap.MaxLive + 1; i++) map.Weather(1, Clear);
        map.ResetTracks();
        Assert.Equal(0, map.LiveCount);
        Assert.All(map.Index, slot => Assert.Equal(0, slot));
        for (var i = 0; i < PrintMap.Patches; i++) Assert.DoesNotContain(map.Patch(i), b => b != 0);
    }
}
