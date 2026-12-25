using System.Numerics;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Traffic;
using Everest.Kathmandu;
using Xunit;

namespace Everest.Tests.Traffic;

/// <summary>The streets as a graph, who may drive where, and single drivers in plain situations.</summary>
public class RoadRulesTests
{
    private static readonly RoadMap City = Streets.TrafficMap();

    // Four wide arms that meet in the middle, without police.
    private static RoadMap Cross(float width = 12) => new([
        new(new(0, -160), default, width, RoadUse.Main), new(default, new(0, 160), width, RoadUse.Main),
        new(new(-160, 0), default, width, RoadUse.Main), new(default, new(160, 0), width, RoadUse.Main)], []);

    private static CityTraffic Empty(RoadMap map) => new(map, new CityDay(), 0, _ => 0, []);

    private static Vehicle Put(CityTraffic city, string machine, float s, float speed, params Way[] route) => Put(city, machine, s, speed, city.Vehicles.Count + 5, route);

    private static Vehicle Put(CityTraffic city, string machine, float s, float speed, int seed, params Way[] route)
    {
        var m = Machine.Of(machine);
        var v = new Vehicle(city.Vehicles.Count, m, new Driver(m, new Random(seed)));
        city.Vehicles.Add(v);
        (v.Route, v.Leg, v.Goal) = ([.. route], 0, route[^1].End - 20);
        v.Put(route[0], s, route[0].File(m, .5f), speed);
        return v;
    }

    private static Way From(RoadMap map, float x, float y) => map.Ways.Single(w => Vector2.Distance(w.From.Middle, new(x, y)) < 1);
    private static Way To(RoadMap map, float x, float y) => map.Ways.Single(w => Vector2.Distance(w.To.Middle, new(x, y)) < 1);

    [Fact]
    public void LeftIsOnTheLeft()
    {
        // Heading north, west is on the left.
        var north = To(Cross(), 0, -160);
        Assert.True(north.Along.Y < -.99f && north.Left.X < -.99f);
        foreach (var way in City.Ways.Where(w => w.Back != null))
            foreach (var m in Machine.All.Where(m => City.Allowed(way, m)))
                foreach (float side in new[] { 0f, .5f, 1f })
                    Assert.True(way.File(m, side) - m.Half > 0, $"{m.Name} over the middle of way {way.Index}");
    }

    [Fact]
    public void HasMainRoadsStreetsLanesAndOneWayStreets()
    {
        foreach (var use in Enum.GetValues<RoadUse>()) Assert.Contains(City.Ways, w => w.Use == use);
        Assert.Contains(City.Ways, w => w.Back == null);
        foreach (var lane in City.Ways.Where(w => w.Use == RoadUse.Lane))
            Assert.Equal(["Moto", "Roadster", "Scooter", "Trishaw"], Machine.All.Where(m => City.Allowed(lane, m)).Select(m => m.Name).Order());
    }

    // Some corners are too tight for the big ones. They keep out of the streets they couldn't leave again.
    [Theory]
    [InlineData("Moto", 1)]
    [InlineData("Rank", 1)]
    [InlineData("Volt", .9)]
    [InlineData("Local", .9)]
    [InlineData("Freight", .95)]
    [InlineData("Bus", .85)]
    public void WhereverTheyGoTheyGetAwayAgain(string machine, double share)
    {
        var m = Machine.Of(machine);
        var ways = City.Round(m).OrderBy(w => w.Index).ToList();
        Assert.True(ways.Count >= City.Ways.Count(w => City.Allowed(w, m)) * share, $"{machine}: only {ways.Count} streets");
        foreach (var from in ways)
            foreach (var to in ways.Where((_, i) => i % 5 == from.Index % 5 && ways[i] != from))
                Assert.True(City.Route(m, from, to, _ => 1).Count > 1, $"{machine}: no way from {from.Index} to {to.Index}");
        // And there are places for them to go.
        if (m.Service) Assert.Contains(ways, w => w.Stops.Count > 0);
    }

    [Fact]
    public void TwoWheelsAreTheMostThenCarsTaxisMicrobusesBusesAndLorries()
    {
        int Of(params string[] names) => Machine.All.Where(m => names.Contains(m.Name)).Sum(m => m.Share);
        Assert.InRange(Of("Moto", "Scooter"), 500, 700);
        int cars = Of("Kite", "Crest", "Ridge", "Volt"), taxis = Of("Rank"), micros = Of("Local", "Tempo"), buses = Of("Bus"), lorries = Of("Freight");
        Assert.True(cars > taxis && taxis > micros && micros > buses && buses > lorries);
    }

    [Fact]
    public void NoTwoDriversAreAlike()
    {
        var drivers = Enumerable.Range(0, 200).Select(i => new Driver(Machine.Of("Moto"), new Random(i))).ToList();
        foreach (Func<Driver, float> trait in new Func<Driver, float>[] { d => d.Patience, d => d.Nerve, d => d.Haste, d => d.Headway })
        {
            double mean = drivers.Average(trait), spread = Math.Sqrt(drivers.Average(d => Math.Pow(trait(d) - mean, 2)));
            Assert.True(spread > mean * .05, $"spread {spread:F3} about {mean:F2}");
        }
    }

    [Fact]
    public void TurnsLeftWithoutStoppingWhenTheWayIsClear()
    {
        var map = Cross();
        var city = Empty(map);
        // North, then west: a left turn.
        var north = map.Ways.Single(w => w.From.Middle.Y > 100);
        var car = Put(city, "Rank", north.End - 60, 7, north, To(map, -160, 0));
        float slowest = 99;
        for (int t = 0; t < 60 * 20 && car.Way.To.Middle.X > -100; t++)
        {
            city.Step(car.Front);
            slowest = Math.Min(slowest, car.Speed);
        }
        Assert.True(car.Way == To(map, -160, 0), "never got round");
        Assert.InRange(slowest, 2, 7);
    }

    [Fact]
    public void StopsForPeopleInTheRoad()
    {
        var map = Cross(8);
        var city = Empty(map);
        var way = map.Ways.Single(w => w.From.Middle.Y > 100);
        var car = Put(city, "Kite", 20, 9, way, To(map, 0, -160));
        // A family right across the carriageway: no room to go round.
        var family = Enumerable.Range(0, 7).Select(i => new Footprint(way.At(62, -3.9f + i * 1.3f), Vector2.UnitX, .3f, .3f)).ToList();
        float nearest = 99, hardest = 0, was = 9;
        for (int t = 0; t < 60 * 8; t++)
        {
            city.Passers.Clear();
            foreach (var one in family) city.Passers.Add(new(PasserKind.Player, one, default));
            city.Step(car.Front);
            nearest = Math.Min(nearest, family.Min(one => -car.Box.Into(one)));
            hardest = Math.Max(hardest, (was - car.Speed) * 60);
            was = car.Speed;
        }
        Assert.True(car.Speed < .3f, $"still doing {car.Speed}");
        Assert.InRange(nearest, .5f, 6);
        Assert.InRange(hardest, .5f, 8);
        // And goes on when they have gone.
        for (int t = 0; t < 60 * 6; t++)
        {
            city.Passers.Clear();
            city.Step(car.Front);
        }
        Assert.True(car.Speed > 3, "stands there for ever");
    }

    [Theory]
    [InlineData("Bus")]
    [InlineData("Local")]
    [InlineData("Tempo")]
    public void GoesOnWhenSomebodyHasParkedAtItsStop(string machine)
    {
        for (float off = -8; off <= 8; off += 2)
        {
            var map = Cross();
            var city = Empty(map);
            var way = map.Ways.Single(w => w.From.Middle.Y > 100);
            float stop = way.End - 75;
            way.Stops.Clear();
            way.Stops.Add(stop);
            var bus = Put(city, machine, stop - 45, 6, way, To(map, 0, -160));
            var parked = new Footprint(way.At(stop + off, 4.5f), way.Along, 2.32f, 1.02f);
            float longest = 0;
            for (int t = 0; t < 60 * 90 && bus.Way == way; t++)
            {
                city.Passers.Clear();
                city.Passers.Add(new(PasserKind.Car, parked, default));
                city.Step(bus.Front);
                longest = Math.Max(longest, bus.Waited);
                Assert.True(bus.Box.Into(parked) < 0);
            }
            Assert.True(bus.Way != way, $"{machine} never got past a car {off} m from its stop: {way.End - bus.S:F0} m to go, {bus.Cause}, left {bus.Left:F1}");
            Assert.True(longest < 25, $"{machine} waited {longest:F0} s behind a car {off} m from its stop");
        }
    }

    [Theory]
    [InlineData("Bus")]
    [InlineData("Freight")]
    [InlineData("Local")]
    [InlineData("Kite")]
    [InlineData("Moto")]
    public void WorksItsWayOutFromBehindAParkedCar(string machine)
    {
        for (float gap = .6f; gap < 6; gap += .9f)
        {
            var map = Cross();
            var city = Empty(map);
            var way = map.Ways.Single(w => w.From.Middle.Y > 100);
            way.Stops.Clear();
            var parked = new Footprint(way.At(way.Start + 60, 4.5f), way.Along, 2.32f, 1.02f);
            var v = Put(city, machine, way.Start + 40, 0, way, To(map, 0, -160));
            v.Put(way, way.Start + 60 - 2.32f - gap - v.Machine.Nose, way.High(v.Machine), 0);
            int t = 0;
            for (; t < 60 * 45 && v.S < way.Start + 75; t++)
            {
                city.Passers.Clear();
                city.Passers.Add(new(PasserKind.Car, parked, default));
                city.Step(v.Front);
                Assert.True(v.Box.Into(parked) < 0);
            }
            Assert.True(t < 60 * 45, $"{machine} never got out from {gap:F1} m behind: {v.Cause}, left {v.Left:F1}");
        }
    }

    // Somebody overtakes on every wide street, out over the middle line.
    [Fact]
    public void NobodyTurnsUpInTheWayOfAnOvertaker()
    {
        int joined = 0;
        for (int seed = 0; seed < 4; seed++)
        {
            var map = Streets.TrafficMap();
            var city = new CityTraffic(map, new CityDay(), 260, _ => 1, [], seed);
            var out_ = new List<Vehicle>();
            foreach (var way in map.Ways.Where(w => w.Back != null && w.Index < w.Back.Index && w.Half > 4.9f && w.End - w.Start > 90))
            {
                var v = new Vehicle(1000 + out_.Count, Machine.Of("Local"), city.Vehicles[0].Driver);
                v.Put(way, (way.Start + way.End) / 2, -2.2f, 7);
                way.Riders.Add(v);
                out_.Add(v);
            }
            city.Fill();
            foreach (var v in city.Vehicles.Where(v => v.Active))
            {
                joined++;
                foreach (var o in out_) Assert.True(v.Box.Into(o.Box) < -2, $"{v.Machine.Name} turned up {-v.Box.Into(o.Box):F1} m from an overtaker, city {seed}");
            }
        }
        Assert.True(joined > 400, $"{joined} joined");
    }

    // With somebody right behind it, a bus can't step back to swing out. So nothing may stand that near to its stop.
    [Fact]
    public void ABusLeavesEveryStopInTheCityWithoutGoingBack()
    {
        var map = Streets.TrafficMap();
        Streets.Roadside(map);
        int tried = 0;
        foreach (var way in map.Ways.Where(w => w.Stops.Count > 0 && w.Half > 4))
            foreach (float stop in way.Stops)
            {
                var m = Machine.Of("Bus");
                if (!way.Fixtures.Exists(f => f.Left > 2 && f.From > stop && f.From < stop + 40)) continue;
                var city = Empty(map);
                foreach (var w in map.Ways) w.Riders.Clear();
                var bus = Put(city, "Bus", stop, 0, way, way.To.Turns(way).First(t => t.Open(m)).To);
                bus.Put(way, stop, way.High(m), 0);
                for (int t = 0; t < 60 * 30 && bus.S < stop + 40; t++) city.Step(bus.Front);
                Assert.True(bus.S >= stop + 40 && city.Backed == 0, $"street {way.Index}, stop {stop:F0}: {bus.S - stop:F1} m on, {bus.Cause}, went back {city.Backed} times");
                tried++;
            }
        Assert.InRange(tried, 1, 200);
    }

    // Turning out swings the tail the other way, and stepping back takes it there too.
    [Theory]
    [InlineData("Ridge")]
    [InlineData("Bus")]
    [InlineData("Crest")]
    public void WithItsTailAgainstSomethingItPullsStraightOnFirst(string machine)
    {
        foreach (float gap in new[] { .02f, .05f, .1f })
        {
            var map = Cross();
            var city = Empty(map);
            var way = map.Ways.Single(w => w.From.Middle.Y > 100);
            way.Stops.Clear();
            float s = way.Start + 40;
            var m = Machine.Of(machine);
            float left = 2.1f, turned = -.07f, tail = left - turned * (m.Wheelbase + m.Tail) + m.Half;
            way.Block(new("Works", s - 6, s + 3, tail + gap, tail + gap + 2));
            var v = Put(city, machine, s, 0, way, To(map, 0, -160));
            (v.Left, v.Line, v.Front) = (left, 1.4f, way.At(s, left));
            v.Rear = v.Front - m.Wheelbase * Vector2.Normalize(way.Along + way.Left * turned);
            v.Box = Footprint.Of(m, v.Front, v.Rear);
            var works = way.Box(way.Fixtures[^1]);
            for (int t = 0; t < 60 * 12 && v.S < s + 12; t++)
            {
                city.Step(v.Front);
                Assert.True(v.Box.Into(works) < 0, $"{machine} into the works");
            }
            Assert.True(v.S >= s + 12 && city.Backed == 0, $"{machine} {gap * 100:F0} cm off: {v.S - s:F1} m on, {v.Cause}, went back {city.Backed} times");
        }
    }

    // The player gets out at the lights, so to speak.
    [Theory]
    [InlineData("Bus", 12)]
    [InlineData("Local", 8)]
    [InlineData("Kite", 8)]
    [InlineData("Moto", 8)]
    public void GoesRoundACarLeftInTheLaneByAJunction(string machine, float width)
    {
        foreach (float before in new[] { 3f, 6, 9, 13, 18, 25 })
        {
            var map = Cross(width);
            var city = Empty(map);
            var way = map.Ways.Single(w => w.From.Middle.Y > 100);
            way.Stops.Clear();
            var parked = new Footprint(way.At(way.End - before, width / 4), way.Along, 2.32f, 1.02f);
            Vehicle v = Put(city, machine, way.End - 60, 6, way, To(map, 0, -160)), other = Put(city, "Rank", 60, 6, map.Ways.Single(w => w.From.Middle.Y < -100), To(map, 0, 160));
            int t = 0;
            for (; t < 60 * 60 && (v.Way == way || v.Crossing || v.S < v.Way.Start + 10); t++)
            {
                city.Passers.Clear();
                city.Passers.Add(new(PasserKind.Car, parked, default));
                city.Step(v.Front);
                Assert.True(v.Box.Into(parked) < 0 && v.Box.Into(other.Box) < 0);
            }
            Assert.True(t < 60 * 60, $"{machine} never got past the car {before:F0} m before the junction: {v.Cause}, {way.End - v.S:F1} m to go, left {v.Left:F1}, backed {city.Backed}");
            Assert.True(city.Backed < 3, $"{machine} went back and forth {city.Backed} times behind the car {before:F0} m before the junction");
        }
    }

    // Cars wait on both sides of it, for it to go away.
    [Fact]
    public void ACowBetweenTheQueuesFindsAWayOut()
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var map = Cross();
            var city = Empty(map);
            var way = map.Ways.Single(w => w.From.Middle.Y > 100);
            var cow = new Stray(true, way, way.Start + 60, new Random(seed));
            city.Strays.Add(cow);
            var at = cow.At;
            float left = way.Local(at).Left;
            foreach (float side in new[] { left - 2.6f, left + 2.6f })
                for (int i = -1; i <= 1; i++)
                {
                    if (MathF.Abs(side) > 5) continue;
                    var v = Put(city, "Ridge", way.Start + 60 + 6 * i, 0, way, To(map, 0, -160));
                    v.Put(way, way.Start + 60 + 6 * i, side, 0);
                    v.Dwell = 1e6f;
                }
            cow.Shoo();
            for (int t = 0; t < 60 * 60 && Vector2.Distance(at, cow.At) < 4; t++) city.Step(at);
            Assert.True(Vector2.Distance(at, cow.At) >= 4, $"cow {seed} still stands {left:F1} m from the middle");
        }
    }

    // Cows wander for twenty minutes along a street with cars parked on both sides of it.
    [Fact]
    public void ACowNeitherWalksIntoAParkedCarNorRestsBesideIt()
    {
        for (int seed = 0; seed < 8; seed++)
        {
            var map = Cross();
            var city = Empty(map);
            var way = map.Ways.Single(w => w.From.Middle.Y > 100);
            for (float s = way.Start + 24; s < way.End - 30; s += 30)
            {
                way.Fixtures.Add(new("Kite", s, s + 3.4f, way.Half - 2, way.Half - .2f));
                way.Fixtures.Add(new("Kite", s + 14, s + 17.4f, .2f - way.Half, 2 - way.Half));
            }
            var cow = new Stray(true, way, way.Start + 36, new Random(seed));
            city.Strays.Add(cow);
            var been = cow.At;
            float far = 0;
            for (int t = 0; t < 60 * 60 * 20; t++)
            {
                city.Step(cow.At);
                far = Math.Max(far, Vector2.Distance(been, cow.At));
                foreach (var f in way.Fixtures)
                {
                    Assert.True(cow.Box.Into(way.Box(f)) < .02f, $"cow {seed} in a parked car after {t / 60} s");
                    var (s, left) = way.Local(cow.At);
                    if (cow.Gait != Gait.Walk && t > 0) Assert.False(s > f.From - 1 && s < f.To + 1 && left * f.Left > 0, $"cow {seed} rests beside a parked car after {t / 60} s");
                }
            }
            Assert.True(far > 12, $"cow {seed} went {far:F0} m");
        }
    }

    // Cars nose to tail along the street, with a cow in the gap and one more beside it.
    [Fact]
    public void ACowBetweenTwoBumpersFindsAWayOut()
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var map = Cross();
            var city = Empty(map);
            var way = map.Ways.Single(w => w.From.Middle.Y > 100);
            var cow = new Stray(true, way, way.Start + 60, new Random(seed));
            city.Strays.Add(cow);
            var at = cow.At;
            var box = cow.Box;
            float left = way.Local(at).Left, along = MathF.Abs(Vector2.Dot(box.Along, way.Along)) * box.Long + MathF.Abs(Vector2.Dot(box.Along, way.Left)) * box.Wide;
            void Park(float s, float side)
            {
                if (MathF.Abs(side) > 5) return;
                var v = Put(city, "Ridge", s, 0, way, To(map, 0, -160));
                v.Put(way, s, side, 0);
                v.Dwell = 1e6f;
            }
            var m = Machine.Of("Ridge");
            Park(way.Start + 60 - along - .15f - m.Nose, left);
            Park(way.Start + 60 + along + .15f + m.Wheelbase + m.Tail, left);
            Park(way.Start + 60, left + (left > 0 ? -3.5f : 3.5f));
            cow.Shoo();
            bool Between() => MathF.Abs(way.Local(cow.At).Left - left) < m.Half + .3f && Vector2.Distance(at, cow.At) < 4;
            for (int t = 0; t < 60 * 90 && Between(); t++)
            {
                city.Step(at);
                foreach (var v in city.Vehicles) Assert.True(cow.Box.Into(v.Box) < .3f, "through a car");
            }
            Assert.False(Between(), $"cow {seed} still stands {left:F1} m from the middle");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ARiderWalksHisMachineAsideForALongTail(int side)
    {
        var map = Cross();
        var city = Empty(map);
        var way = map.Ways.Single(w => w.From.Middle.Y > 100);
        Vehicle bus = Put(city, "Bus", 60, 0, way, To(map, 0, -160)), moto = Put(city, "Moto", 58, 0, way, To(map, 0, -160)), wall = Put(city, "Moto", 58, 0, way, To(map, 0, -160));
        bus.Put(way, 60, 2.5f, 0);
        float at = 2.5f + side * (bus.Machine.Half + moto.Machine.Half + .1f);
        moto.Put(way, 58, at, 0);
        wall.Put(way, 58, -4, 0);
        bus.Dwell = wall.Dwell = 1e6f;
        // Nobody gets past there.
        var shut = new Footprint(way.At(60 + bus.Nose + 1, 0), way.Left, 5.9f, .5f);
        for (int t = 0; t < 60 * 3; t++)
        {
            city.Passers.Clear();
            city.Passers.Add(new(PasserKind.Car, shut, default));
            if (t == 30) moto.Shuffle(bus);
            city.Step(way.At(58, 0));
        }
        Assert.InRange(side * (moto.Left - at), .2f, .35f);
        Assert.True(moto.Box.Into(bus.Box) < -.25f);
    }

    // Nothing to be done about it: they wait, and don't shuffle about.
    [Fact]
    public void StandsStillWhereThereIsNoWayPast()
    {
        var map = Cross(8);
        var city = Empty(map);
        var way = map.Ways.Single(w => w.From.Middle.Y > 100);
        way.Stops.Clear();
        var wall = new Footprint(way.At(way.End - 50, 0), way.Left, 3.9f, .5f);
        var v = Put(city, "Kite", way.End - 90, 6, way, To(map, 0, -160));
        for (int t = 0; t < 60 * 60; t++)
        {
            city.Passers.Clear();
            city.Passers.Add(new(PasserKind.Car, wall, default));
            city.Step(v.Front);
        }
        Assert.True(v.S < way.End - 50 && v.Speed == 0);
        Assert.Equal(0, city.Backed);
    }

    [Theory]
    [InlineData("Bus")]
    [InlineData("Rank")]
    [InlineData("Moto")]
    public void LeavesRoomForADoorAboutToOpen(string machine)
    {
        var map = Cross();
        var city = Empty(map);
        var way = map.Ways.Single(w => w.From.Middle.Y > 100);
        way.Stops.Clear();
        float at = way.Start + 70;
        var parked = new Footprint(way.At(at, 4.5f), way.Along, 2.32f, 1.02f);
        var door = new Footprint(way.At(at, 4.5f - 1.02f - .625f), way.Along, 1.6f, .625f);
        Vehicle beside = Put(city, machine, at, 3, way, To(map, 0, -160)), next = Put(city, machine, at - 45, 7, way, To(map, 0, -160));
        beside.Put(way, at, 3 - beside.Machine.Half, 3);
        int t = 0;
        for (; t < 60 * 30 && next.S < at + 15; t++)
        {
            city.Passers.Clear();
            city.Passers.Add(new(PasserKind.Car, parked, default));
            city.Passers.Add(new(PasserKind.Door, door, default));
            city.Step(next.Front);
            Assert.True(next.Box.Into(door) < 0, "through the open door");
            // Whoever was there first doesn't stop in the way of it.
            if (t == 60 * 5) Assert.True(beside.Box.Into(door) < 0, $"{machine} still stands beside the door: {beside.Cause}");
        }
        Assert.True(t < 60 * 30, $"{machine} never got past: {next.Cause}");
    }

    [Fact]
    public void BrakesAndSetsOffSmoothlyBehindABus()
    {
        var map = Cross(8.4f);
        var city = Empty(map);
        var way = map.Ways.Single(w => w.From.Middle.Y > 100);
        var bus = Put(city, "Freight", 70, 0, way, To(map, 0, -160));
        var car = Put(city, "Crest", 14, 9, way, To(map, 0, -160));
        (bus.Dwell, float was, float push) = (6, car.Speed, 0);
        for (int t = 0; t < 60 * 14; t++)
        {
            city.Step(car.Front);
            float now = (car.Speed - was) * 60;
            Assert.InRange(now, -7.6f, 3);
            // The pedal is not stamped on: no more than its change in three steps of thinking.
            if (t > 3) Assert.True(MathF.Abs(now - push) < 3.2f, $"{push:F1} to {now:F1} at {t / 60f:F1} s");
            (push, was) = (now, car.Speed);
            Assert.True(car.Box.Into(bus.Box) < 0);
        }
    }

    [Fact]
    public void BiggerOnesPushThrough()
    {
        // Claims grow with size, and with waiting, so that nobody waits for ever.
        Assert.True(Rank.Heavy > Rank.Van && Rank.Van > Rank.Car && Rank.Car > Rank.Bike && Rank.Bike > Rank.Bicycle);
        int first = 0;
        for (int seed = 0; seed < 12; seed++)
        {
            var map = Cross();
            var city = Empty(map);
            var north = map.Ways.Single(w => w.From.Middle.Y > 100);
            var east = map.Ways.Single(w => w.From.Middle.X < -100);
            // Both at the line at the same moment, straight across each other's way.
            Vehicle bus = Put(city, "Bus", north.End - 14, 0, seed, north, To(map, 0, -160)), bike = Put(city, "Moto", east.End - 14, 0, seed + 50, east, To(map, 160, 0));
            foreach (var v in new[] { bus, bike }) v.S = v.Halt - v.Machine.Nose - 1 - seed * .05f;
            for (int t = 0; t < 60 * 25 && !bus.Crossing && !bike.Crossing; t++) city.Step(bus.Front);
            if (bus.Crossing) first++;
        }
        Assert.InRange(first, 7, 12);
    }

    [Fact]
    public void MoreAreOutInTheRushAndWhereTheMarketsAre()
    {
        int At(float hour)
        {
            var day = new CityDay();
            day.Advance((float)((hour - day.LocalHour + 24) % 24 * 300));
            return new CityTraffic(City, day, 420, Streets.Busy, []).Wanted;
        }
        Assert.True(At(8.5f) > At(13) && At(13) > At(21) && At(21) > At(2));
        Assert.True(At(2) < 60);
        // Ratna Park, where the city's buses leave from, against the far end of a side street.
        Assert.True(Streets.Busy(Streets.Plan(Streets.Ratna)) > Streets.Busy(Streets.Plan(Streets.Dillibazar) + new Vector2(400, 0)) * 1.3f);
    }

    [Fact]
    public void ADeadlockIsBrokenUp()
    {
        // Two nose to nose in a lane too narrow to pass in.
        var map = new RoadMap([new(new(0, 0), new(0, 120), 3.2f, RoadUse.Lane), new(new(0, 120), new(90, 120), 8.4f, RoadUse.Street), new(new(0, 0), new(90, 0), 8.4f, RoadUse.Street), new(new(90, 0), new(90, 120), 8.4f, RoadUse.Street)], []);
        var city = Empty(map);
        var down = map.Ways.Single(w => w.Use == RoadUse.Lane && w.Along.Y > 0);
        Vehicle a = Put(city, "Trishaw", 40, 1, down, down.To.Out.First(w => w != down.Back)), b = Put(city, "Trishaw", 40, 1, down.Back!, down.From.Out.First(w => w != down));
        bool left = false;
        for (int t = 0; t < 60 * 150 && !left; t++)
        {
            city.Step(a.Front);
            left = a.Way != down && b.Way != down.Back;
            if (a.Active && b.Active) Assert.True(a.Box.Into(b.Box) < .02f);
        }
        Assert.True(left, $"{a.Cause} {a.Waited:F0} s and {b.Cause} {b.Waited:F0} s");
    }
}
