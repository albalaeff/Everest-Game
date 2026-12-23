using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using Skin = Everest.Kathmandu.Houses.Skin;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // Poles on streets whose wires still hang in the air: where they stand, along the road, and towards it.
    private readonly List<(Vector3 At, Vector3 Along, Vector3 Face)> _posts = [];
    private readonly float[] _wiring = new float[4];

    /// <summary>Power lines on their arms, and below them the black sheaf of cable and fibre every street here carries.</summary>
    private void Wires(Vector3 a, Vector3 b)
    {
        var random = new Random(Mathf.RoundToInt(b.X * 7 + b.Z * 13));
        var across = (b - a).Cross(Vector3.Up).Normalized();
        for (int i = 0; i < 4; i++) _parts.Cable(a + Y(6.1f + i * .24f), b + Y(6.1f + i * .24f), _wiring[i] * .7f);
        int sheaf = CityArchitecture.At(b.X, b.Z) switch
        {
            District.Thamel or District.Asan or District.Indra or District.Basantapur or District.Boudha => 9,
            District.Baluwatar => 3,
            _ => 6
        };
        for (int i = 0; i < sheaf; i++)
        {
            float low = 5.15f + .5f * random.NextSingle(), sag = .45f + .75f * random.NextSingle();
            var aside = across * (.22f * random.NextSingle() - .11f);
            _parts.Cable(a + Y(low) + aside, b + Y(low + .14f * random.NextSingle()) + aside, sag, HouseParts.Near);
        }
    }

    /// <summary>What hangs on the poles, and the lines from them into the houses.</summary>
    private void Drops()
    {
        const float cell = 16;
        var near = _sites.Where(s => s.Kit.Street).Select(s => s.Kit).ToLookup(k => (Mathf.FloorToInt(k.Origin.X / cell), Mathf.FloorToInt(k.Origin.Z / cell)));
        var random = new Random(5521);
        foreach (var (pole, along, face) in _posts)
        {
            float yaw = Mathf.Atan2(face.X, face.Z);
            var turn = new Basis(Vector3.Up, yaw);
            _parts.Add(Part.Block, pole + Y(6.46f), new(.09f, .09f, 1.1f), turn, Iron, Iron, HouseParts.Street, given: Skin.Enamel);
            if (random.Next(3) != 0)
                _parts.Add(Part.Coil, pole + Y(5.2f) + face * .16f, Vector3.One, turn, Iron, Iron, HouseParts.Near, random.NextSingle());
            if (random.Next(3) == 0)
                _parts.Add(Part.Block, pole + Y(3.1f + random.NextSingle()) + face * .17f, new(.34f, .46f, .2f), turn, Fuse, Fuse, HouseParts.Near, random.NextSingle(), given: Skin.Enamel);
            if (random.Next(9) == 0)
                _parts.Add(Part.Transformer, pole + Y(4.1f) + along * .52f, Vector3.One, turn, Iron, Iron, HouseParts.Street, random.NextSingle());
            int x = Mathf.FloorToInt(pole.X / cell), z = Mathf.FloorToInt(pole.Z / cell);
            var fronts = new List<Vector3>();
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    foreach (var kit in near[(x + i, z + j)])
                        fronts.Add(kit.Eave(.15f + .7f * random.NextSingle()));
            foreach (var to in fronts.Where(f => (f - pole).Dot(f - pole) is > 4 and < 260).OrderBy(f => f.DistanceSquaredTo(pole)).Take(5))
                for (int i = 0; i < 1 + random.Next(2); i++)
                    _parts.Cable(pole + Y(5.6f + .5f * random.NextSingle()), to + along * (.2f * i), .25f + .6f * random.NextSingle(), HouseParts.Near);
        }
    }

    private static readonly Color Iron = new("3b3d3d"), Fuse = new("8c8f86");
}
