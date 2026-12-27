using System.Numerics;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Traffic;

namespace Everest.Tests.Animals;

/// <summary>A street with dogs and cows in it, and somebody who walks there.</summary>
internal sealed class Kennel
{
    internal const float Tick = CityTraffic.Tick;
    internal static readonly Breed Dog = new(new Anatomy(Repository.Bytes("godot/animals/dog.hide")), false), Cow = new(new Anatomy(Repository.Bytes("godot/animals/cow.hide")), true);
    internal static readonly Looks Pup = new(.46f, .80f, 1.16f, 1.42f, .7f, .3f, 1, 0, 1, 1), Calf = new(.56f, 1.18f, .94f, 1.24f, .3f, 0, 0, 0, .3f, 1);

    internal readonly CityTraffic City;
    internal readonly Way Street;
    internal readonly Neighbourhood Around;
    internal float Time { get; private set; }

    internal Kennel(int seed = 1, float hour = 11)
    {
        var map = new RoadMap([new(new(0, 160), new(0, 0), 12, RoadUse.Street), new(new(0, 0), new(0, -160), 12, RoadUse.Street), new(new(0, 0), new(160, 0), 12, RoadUse.Street)], []);
        City = new CityTraffic(map, new CityDay(), 0, _ => 0, [], seed);
        Street = map.Ways.First(w => w.From.Middle.Y > 100);
        Around = new Neighbourhood(City, _ => 0) { Hour = hour, Afoot = true, Eyes = new(500, 1.6f, 500) };
    }

    internal Mind Put(bool cow, float s, int seed, Stray? kin = null, bool young = false)
    {
        var chance = new Random(seed);
        var stray = kin is null ? new Stray(cow, Street, Street.Start + s, chance) : new Stray(kin, young ? cow ? .58f : .52f : 1, chance);
        City.Strays.Add(stray);
        var body = new Body(cow ? Cow : Dog, young ? cow ? Calf : Pup : new Looks(), seed);
        return cow ? new CowMind(stray, body, Around, seed) : new DogMind(stray, body, Around, seed);
    }

    /// <summary>One tick of it all, the player where they are put.</summary>
    internal void Step(Vector2? player = null, Vector2 going = default)
    {
        if (player is { } p) Around.Eyes = new(p.X, 1.6f, p.Y);
        Around.Going = going;
        City.Passers.Clear();
        City.Passers.Add(new(PasserKind.Player, new(Around.Player, Vector2.UnitX, .3f, .3f), going));
        City.Step(Around.Player);
        Around.Listen();
        foreach (var mind in Around.Minds) mind.Step(Tick);
        Time += Tick;
    }
}
