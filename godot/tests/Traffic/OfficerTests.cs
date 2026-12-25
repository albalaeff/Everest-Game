using System.Numerics;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Traffic;
using Xunit;

namespace Everest.Tests.Traffic;

/// <summary>The policeman in the middle of a big junction: what he shows, when a street opens and shuts by it, and
/// that whoever drives there does as he says.</summary>
public class OfficerTests
{
    // Four wide arms with a policeman where they meet.
    private static RoadMap Chowk() => new([
        new(new(0, -160), default, 12, RoadUse.Main), new(default, new(0, 160), 12, RoadUse.Main),
        new(new(-160, 0), default, 12, RoadUse.Main), new(default, new(160, 0), 12, RoadUse.Main)], [default]);

    private static Way From(RoadMap map, float x, float y) => map.Ways.Single(w => Vector2.Distance(w.From.Middle, new(x, y)) < 1);
    private static Way To(RoadMap map, float x, float y) => map.Ways.Single(w => Vector2.Distance(w.To.Middle, new(x, y)) < 1);

    private static Vehicle Put(CityTraffic city, string machine, float s, float speed, params Way[] route)
    {
        var m = Machine.Of(machine);
        var v = new Vehicle(city.Vehicles.Count, m, new Driver(m, new Random(city.Vehicles.Count + 5)));
        city.Vehicles.Add(v);
        (v.Route, v.Leg, v.Goal) = ([.. route], 0, route[^1].End - 20);
        v.Put(route[0], s, route[0].File(m, .5f), speed);
        route[0].Riders.Add(v);
        return v;
    }

    private static (RoadMap, CityTraffic, Officer) Morning()
    {
        var map = Chowk();
        var day = new CityDay();
        day.Advance((float)((9 - day.LocalHour + 24) % 24 * 300));
        var city = new CityTraffic(map, day, 0, _ => 0, []);
        return (map, city, map.Crossroads.Single(c => c.Officer != null).Officer!);
    }

    private static void Run(CityTraffic city, float seconds, Action<float> look)
    {
        for (int t = 0; t < seconds * 60; t++)
        {
            city.Passers.Clear();
            city.Step(new(4000, 0));
            look(t / 60f);
        }
    }

    // A column on every arm that goes straight on.
    private static void Fill(RoadMap map, CityTraffic city, int each)
    {
        Vector2[] ends = [new(0, -160), new(160, 0), new(0, 160), new(-160, 0)];
        foreach (var end in ends)
        {
            var (way, on) = (From(map, end.X, end.Y), To(map, -end.X, -end.Y));
            for (int i = 0; i < each; i++) Put(city, i % 3 == 1 ? "Kite" : "Moto", way.End - 8 - i * 9, 4, way, on);
        }
    }

    [Fact]
    public void AStreetOpensWhenHeBeckonsItAndShutsWhenHisPalmIsUp()
    {
        var (map, city, officer) = Morning();
        Fill(map, city, 12);
        var was = new List<Way>();
        int opened = 0, shut = 0;
        Run(city, 90, t =>
        {
            foreach (var way in officer.Waved.Except(was))
            {
                if (t < .1f) continue;
                opened++;
                bool coming = way.Riders.Exists(v => !v.Crossing && v.Halt - v.S - v.Nose is > -1.5f and < 34);
                Assert.True(!coming || new[] { officer.Left, officer.Right }.Any(a => a.Sign == Gesture.Come && a.Plain && a.To == way), $"{t:F1} s: open without a sign");
            }
            foreach (var way in was.Except(officer.Waved))
            {
                shut++;
                bool coming = way.Riders.Exists(v => !v.Crossing && v.Halt - v.S - v.Nose is > -1.4f and < 33);
                Assert.True(!coming || officer.Palm(way), $"{t:F1} s: shut without a sign");
            }
            was = [.. officer.Waved];
        });
        Assert.True(opened >= 3 && shut >= 3, $"{opened} opened, {shut} shut");
        Assert.All(city.Vehicles.Where(v => v.Index % 12 < 6), v => Assert.True(v.Leg > 0 || v.Crossing || !v.Active, $"{v.Machine.Name}{v.Index} never got across"));
    }

    [Fact]
    public void NobodyDrivesPastHisPalm()
    {
        var (map, city, officer) = Morning();
        Fill(map, city, 15);
        var crossing = new HashSet<Vehicle>();
        int stops = 0, through = 0;
        var up = new HashSet<Way>();
        Run(city, 240, t =>
        {
            foreach (var way in map.Crossroads.Single(c => c.Officer != null).In)
                if (!officer.Palm(way)) up.Remove(way);
                else if (up.Add(way)) stops++;
            foreach (var v in city.Vehicles)
            {
                if (!v.Crossing) { crossing.Remove(v); continue; }
                if (!crossing.Add(v)) continue;
                through++;
                // He waits until whoever is too close to brake is through, and stops the next.
                Assert.False(officer.Palm(v.Way), $"{v.Machine.Name}{v.Index} at {v.Speed:F1} m/s, {t:F1} s");
            }
        });
        Assert.True(stops > 5 && through >= 60, $"{stops} stops, {through} went through");
    }

    // As close behind each other as they come, as fast as they come: a palm put up at any moment would meet somebody
    // who can't stop.
    [Theory]
    [InlineData("Bus", 15)]
    [InlineData("Kite", 11)]
    [InlineData("Moto", 7)]
    public void HeFindsAGapInADenseStream(string machine, float apart)
    {
        var (map, city, officer) = Morning();
        var (north, south, west, east) = (From(map, 0, -160), To(map, 0, 160), From(map, -160, 0), To(map, 160, 0));
        for (int i = 0; north.End - 6 - i * apart > north.Start + 14; i++) Put(city, machine, north.End - 6 - i * apart, 8, north, south);
        for (int i = 0; i < 4; i++) Put(city, "Kite", west.End - 4 - i * 6, 0, west, east);
        var crossing = new HashSet<Vehicle>();
        bool palm = false;
        Run(city, 60, t =>
        {
            palm |= officer.Palm(north);
            foreach (var v in city.Vehicles)
                if (!v.Crossing) crossing.Remove(v);
                else if (crossing.Add(v)) Assert.False(officer.Palm(v.Way), $"{v.Machine.Name}{v.Index} at {v.Speed:F1} m/s, {t:F1} s");
        });
        Assert.True(palm);
        Assert.All(city.Vehicles.Where(v => v.Way == west || v.Way == east), v => Assert.True(v.Leg > 0 || v.Crossing));
    }

    // South is full for half a minute, so whoever comes from the north could only stand there and look at him.
    [Fact]
    public void WhoeverHeCallsSetsOffSoon()
    {
        var (map, city, officer) = Morning();
        var (north, south, west, east) = (From(map, 0, -160), To(map, 0, 160), From(map, -160, 0), To(map, 160, 0));
        for (int i = 0; i < 6; i++) Put(city, "Kite", north.End - 4 - i * 6, 0, north, south);
        for (int i = 0; i < 6; i++) Put(city, "Kite", west.End - 4 - i * 6, 0, west, east);
        foreach (float left in new[] { 1.7f, 4.6f })
            for (int i = 0; i < 5; i++)
            {
                var v = Put(city, "Kite", south.Start + 4 + i * 4.5f, 0, south);
                v.Put(south, south.Start + 4 + i * 4.5f, left, 0);
                v.Dwell = 30;
            }
        var called = new Dictionary<Way, float>();
        var before = new List<Way>();
        var crossing = new HashSet<Vehicle>();
        int calls = 0, came = 0;
        float first = 99;
        Run(city, 75, t =>
        {
            foreach (var arm in new[] { officer.Left, officer.Right })
                if (arm.Sign == Gesture.Come && arm.Plain && !before.Contains(arm.To!) && called.TryAdd(arm.To!, t)) calls++;
            before = [.. officer.Waved];
            foreach (var v in city.Vehicles)
                if (!v.Crossing) crossing.Remove(v);
                else if (crossing.Add(v))
                {
                    first = Math.Min(first, t);
                    if (called.Remove(v.Way)) came++;
                }
            foreach (var (way, at) in called) Assert.True(t - at < 4, $"nobody came from {way.Index} in 4 s after he called at {at:F1} s");
        });
        Assert.True(calls > 1 && came > 1 && first < 11, $"{calls} calls, {came} came, the first after {first:F1} s");
        Assert.All(city.Vehicles.Where(v => v.Route[0] == north || v.Route[0] == west), v => Assert.True(v.Leg > 0 || v.Crossing, $"{v.Index} still waits"));
    }

    [Fact]
    public void ADriverWhoCanStillBrakeGivesUpHisTurn()
    {
        var (map, city, officer) = Morning();
        Fill(map, city, 15);
        int gave = 0;
        var had = new HashSet<Vehicle>();
        Run(city, 200, t =>
        {
            foreach (var v in city.Vehicles)
                if (v.Pass != null && !v.Crossing) had.Add(v);
                else if (had.Remove(v) && v.Pass == null && officer.Palm(v.Way)) gave++;
        });
        Assert.True(gave > 0);
    }

    [Fact]
    public void ALeftTurnSlipsByUnlessThePalmGoesUpToIt()
    {
        var (map, city, officer) = Morning();
        var (north, south, west, east) = (From(map, 0, -160), To(map, 0, 160), From(map, -160, 0), To(map, 160, 0));
        var node = north.To;
        var left = node.Turns(west).Single(t => t.Left);
        // Enough from the north and the south to keep the west waiting.
        for (int i = 0; i < 9; i++)
        {
            Put(city, "Kite", north.End - 6 - i * 9, 6, north, south);
            Put(city, "Kite", From(map, 0, 160).End - 6 - i * 9, 6, From(map, 0, 160), To(map, 0, -160));
        }
        Put(city, "Moto", west.End - 60, 5, west, left.To);
        bool palm = false;
        Run(city, 40, _ =>
        {
            Assert.True(officer.Lets(left) || officer.Palm(west) || new[] { officer.Left, officer.Right }.Any(a => a.Sign == Gesture.Stop && a.To == west) || officer.Ending(west));
            palm |= officer.Palm(west);
        });
        Assert.All(city.Vehicles.Where(v => v.Machine.Bike), v => Assert.True(v.Leg > 0));
        Assert.All(node.In.SelectMany(node.Turns).Where(t => !t.Left && !officer.Waved.Contains(t.From)), t => Assert.False(officer.Lets(t)));
    }

    [Fact]
    public void HisArmsPointWhereArmsCan()
    {
        var (map, city, officer) = Morning();
        Fill(map, city, 8);
        float heading = officer.Heading, fastest = 0;
        Run(city, 120, t =>
        {
            foreach (var arm in new[] { officer.Left, officer.Right })
                if (arm.Plain) Assert.True(arm.Side * officer.Off(arm.To!, officer.Heading) is > -.75f and < 2.35f, $"{t:F1} s: {arm.Sign} {arm.Side * officer.Off(arm.To!, officer.Heading):F2}");
            // Both arms don't tell one street two things.
            Assert.False(officer.Left.Sign != Gesture.None && officer.Right.Sign != Gesture.None && officer.Left.To == officer.Right.To && officer.Left.Sign != officer.Right.Sign && officer.Left.Plain && officer.Right.Plain);
            if (t > .1f) fastest = Math.Max(fastest, MathF.Abs(officer.Heading - heading) * 60);
            heading = officer.Heading;
        });
        Assert.InRange(fastest, 0, 5.2f);
    }

    [Fact]
    public void WhoeverComesOnTooFastSeesHisPalm()
    {
        var (map, city, officer) = Morning();
        var (north, south, west, east) = (From(map, 0, -160), To(map, 0, 160), From(map, -160, 0), To(map, 160, 0));
        for (int i = 0; i < 12; i++) Put(city, "Kite", north.End - 6 - i * 10, 6, north, south);
        Put(city, "Kite", west.End - 75, 9, west, east);
        bool palm = false;
        Run(city, 12, _ => palm |= officer.Palm(west));
        Assert.True(palm);
    }

    [Fact]
    public void ThePlayersCarGetsItsTurn()
    {
        var (map, city, officer) = Morning();
        var (north, south, west) = (From(map, 0, -160), To(map, 0, 160), From(map, -160, 0));
        for (int i = 0; i < 12; i++) Put(city, "Kite", north.End - 6 - i * 10, 6, north, south);
        bool beckoned = false;
        for (int t = 0; t < 60 * 60 && !beckoned; t++)
        {
            city.Passers.Clear();
            city.Passers.Add(new(PasserKind.Car, new(west.At(west.End - 4, 1.8f), west.Along, 2.3f, .95f), default));
            city.Step(new(4000, 0));
            beckoned = new[] { officer.Left, officer.Right }.Any(a => a.Sign == Gesture.Come && a.Plain && a.To == west);
        }
        Assert.True(beckoned && officer.Waved.Contains(west));
    }
}
