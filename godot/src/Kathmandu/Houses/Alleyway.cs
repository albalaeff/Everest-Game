using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu.Houses;

/// <summary>One of the narrow ways out between the houses of the square. No two are alike: one is hung with cables and a hotel's
/// sign, one goes under a room, one through a brick gateway, one under flowers. x is to the right as one looks in, z out
/// towards the stupa from the line of the fronts.</summary>
internal sealed class Alleyway
{
    // Their boards, by number in boudha_signs.jpg.
    private const int Hotel = 30, School = 24;
    private static readonly Color Iron = new("33312f"), Dark = new("3a2a22"), Clay = new("a8593a"), Mortar = new("cfc6b4");
    private readonly HouseParts _parts;
    private readonly StreetMesh _mesh;
    private readonly BoudhaHouses.Passage _way;
    private readonly Vector3 _origin;
    private readonly Basis _turn;
    private readonly float _seed;

    private Alleyway(HouseParts parts, StreetMesh mesh, int number, Vector3 origin)
    {
        (_parts, _mesh, _way, _origin) = (parts, mesh, BoudhaHouses.Alleys[number], origin);
        (_turn, _seed) = (new(Vector3.Up, _way.Bearing + MathF.PI), .17f + .23f * number);
    }

    /// <summary>All four, on the pavement round the stupa.</summary>
    internal static void Build(HouseParts parts, StreetMesh mesh, Vector3 stupa, Func<Vector3, float> ground)
    {
        for (int i = 0; i < BoudhaHouses.Alleys.Length; i++)
        {
            float bearing = BoudhaHouses.Alleys[i].Bearing;
            var origin = stupa + new Vector3(MathF.Sin(bearing), 0, MathF.Cos(bearing)) * BoudhaPlan.Fronts;
            origin.Y = mesh.Sill = parts.Sill = ground(origin);
            var alley = new Alleyway(parts, mesh, i, origin);
            Action dress = i switch { 0 => alley.Wired, 1 => alley.Roofed, 2 => alley.Gated, _ => alley.Grown };
            dress();
        }
        mesh.Sill = parts.Sill = 0;
    }

    // Where the walls stand so far back.
    private float Left(float z) => -_way.Wide / 2 - _way.Left * MathF.Max(0, -z - .14f);
    private float Right(float z) => _way.Wide / 2 + _way.Right * MathF.Max(0, -z - .14f);
    private Vector3 At(float x, float y, float z) => _origin + _turn * new Vector3(x, y, z);

    private void Put(Part part, float x, float y, float z, Vector3 size, Color first, Color second, int reach = HouseParts.Street, float turn = 0, float shade = 1, Skin skin = Skin.Plaster, float? seed = null) =>
        _parts.Add(part, At(x, y, z), size, _turn * new Basis(Vector3.Up, turn), first, second, reach, seed ?? _seed, shade, skin);

    private void Block(float x0, float x1, float y0, float y1, float z0, float z1, Color paint, Skin skin, int reach = HouseParts.Street, float shade = 1) =>
        Put(Part.Block, (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, new(x1 - x0, y1 - y0, z1 - z0), paint, paint, reach, 0, shade, skin);

    private void Solid(float x0, float x1, float y0, float y1, float z0, float z1) =>
        _mesh.Wall(At((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new(x1 - x0, y1 - y0, z1 - z0), _turn.GetEuler().Y);

    // Plants in their pots by the wall to the left or the right, clear of the doors that are five metres in.
    private void Plants(int side, float z, float size, Color second)
    {
        float x = side < 0 ? Left(z) + .34f : Right(z) - .34f, deep = .24f * size, wide = .6f * size;
        Put(Part.Pots, x, 0, z, Vector3.One * size, Clay, second, HouseParts.Near, -side * MathF.PI / 2);
        Solid(x - deep, x + deep, 0, .9f * size, z - wide, z + wide);
    }

    // A lamp on the wall to the left or the right.
    private void Lamp(int side, float y, float z)
    {
        float open = side < 0 ? MathF.Atan(_way.Left) : -MathF.Atan(_way.Right);
        Put(Part.Lantern, side < 0 ? Left(z) : Right(z), y, z, Vector3.One, new("3f5f57"), Iron, HouseParts.Near, -side * MathF.PI / 2 + open);
    }

    // Tiles from a ridge down to the front and the back.
    private void Tiles(float x0, float x1, float eave, float ridge, float rise, float front, float back, Color tile)
    {
        float w = x1 - x0, mid = (x0 + x1) / 2;
        int n = Math.Max(1, (int)MathF.Round(w / 1.3f));
        for (int i = 0; i < n; i++)
        {
            float x = mid + ((i + .5f) / n - .5f) * w;
            Put(Part.Pent, x, eave, ridge, new(w / n, rise, front), tile, Dark);
            Put(Part.Pent, x, eave, ridge, new(w / n, rise, back), tile, Dark, turn: MathF.PI);
        }
        Block(x0, x1, eave + rise - .05f, eave + rise + .07f, ridge - .1f, ridge + .1f, tile, Skin.Ceramic);
    }

    // Every wire of the houses behind comes through here, and a hotel says that it is down there.
    private void Wired()
    {
        for (int i = 0; i < 9; i++)
        {
            float z = .06f - .17f * i, y = 3.35f + .21f * (i * 5 % 7);
            _parts.Cable(At(Left(z) - .02f, y, z), At(Right(z) + .02f, y + .5f * MathF.Sin(i * 2.1f), z - .3f), .10f + .06f * (i % 4), HouseParts.Near);
        }
        for (int i = 0; i < 4; i++) _parts.Cable(At(Left(-.4f), 3.5f + .2f * i, -.4f), At(Left(-7.4f), 3.4f + .16f * i, -7.4f), .16f + .05f * i, HouseParts.Near);
        const float bar = 4.42f;
        Block(Left(0) - .05f, Right(0) + .05f, bar, bar + .04f, -.1f, -.06f, Iron, Skin.Enamel, HouseParts.Near);
        foreach (float x in new[] { -.3f, .3f }) Block(x - .012f, x + .012f, bar - .1f, bar, -.095f, -.065f, Iron, Skin.Enamel, HouseParts.Near);
        Put(Part.Notice, 0, bar - .24f, -.04f, new(1.56f, .26f, 1), Iron, Iron, seed: Hotel);
        Lamp(-1, 2.75f, -2.2f);
        Plants(-1, -3, .8f, new("2f5f86"));
        Plants(-1, -4.1f, .72f, new("b9b4a6"));
    }

    // A room was built across at first-floor height, on beams black with age.
    private void Roofed()
    {
        const float front = -.55f, back = -3.35f, foot = 2.62f, floor = 2.95f, top = 5.72f;
        float x0 = Left(back) - .05f, x1 = Right(back) + .05f;
        Color wall = new("b98a5e"), timber = new("4a2f22");
        Block(x0, x1, foot, floor, front - .22f, front, timber, Skin.Carved);
        Block(x0, x1, foot, floor, back, back + .22f, timber, Skin.Timber);
        for (int i = 0; i < 6; i++)
        {
            float z = front - .5f - .42f * i;
            Block(x0, x1, foot + .1f, floor - .05f, z - .06f, z + .06f, timber, Skin.Timber, HouseParts.Near, .6f);
        }
        Block(x0, x1, floor - .05f, floor + .02f, back + .22f, front - .22f, Dark, Skin.Timber, shade: .5f);
        // The front, with one window over the whole width.
        const float wide = 1.24f, sill = 3.72f, head = 5.1f;
        Block(x0, x1, floor, sill, front - .25f, front, wall, Skin.Lime);
        Block(x0, x1, head, top, front - .25f, front, wall, Skin.Lime);
        Block(x0, -wide / 2, sill, head, front - .25f, front, wall, Skin.Lime);
        Block(wide / 2, x1, sill, head, front - .25f, front, wall, Skin.Lime);
        Put(Part.Framed, 0, (sill + head) / 2, front, new(wide, head - sill, 1), wall, timber);
        Block(x0, x1, floor, top, back, back + .25f, wall, Skin.Lime);
        Put(Part.Casement, .2f, 4.4f, back, new(.9f, 1.1f, 1), wall, timber, turn: MathF.PI);
        Tiles(x0, x1, top - .1f, (front + back) / 2, .72f, (front - back) / 2 + .42f, (front - back) / 2 + .3f, new("8a4a38"));
        _parts.Roofs.Add(At((x0+x1)/2, top, (front+back)/2), _turn, x1-x0, front-back+.72f);
        Solid(x0, x1, foot, top, back, front);
        Lamp(1, 2.35f, -1.6f);
        Plants(1, -3.8f, .8f, new("8a3f34"));
    }

    // A gateway of old brick, a tiled roof on it and the painting school's board over the arch.
    private void Gated()
    {
        const float front = -.32f, thick = .42f, half = .76f, spring = 1.72f, crown = spring + half, top = 3.12f;
        float x0 = Left(front - thick) - .04f, x1 = Right(front - thick) + .04f, z0 = front - thick;
        Color brick = new("96503c"), stone = new("8e877b");
        Block(x0, -half, 0, crown, z0, front, brick, Skin.Weathered);
        Block(half, x1, 0, crown, z0, front, brick, Skin.Weathered);
        Block(x0, x1, crown, top, z0, front, brick, Skin.Weathered);
        foreach (int s in new[] { -1, 1 })
        {
            Put(Part.Vault, 0, spring + half / 2, s > 0 ? front : z0, new(2 * half, half, 1), brick, new("7f3d2d"), turn: s > 0 ? 0 : MathF.PI, skin: Skin.Weathered);
            // The arch springs from a course of stone, and the piers stand on blocks of it.
            float a = s < 0 ? x0 : half - .05f, b = s < 0 ? .05f - half : x1;
            Block(a, b, spring - .1f, spring, z0 - .05f, front + .05f, stone, Skin.Stone);
            Block(s < 0 ? x0 : half - .06f, s < 0 ? .06f - half : x1, -.3f, .34f, z0 - .06f, front + .06f, stone, Skin.Stone);
            Solid(s < 0 ? x0 : half - .06f, s < 0 ? .06f - half : x1, -.3f, top, z0 - .06f, front + .06f);
        }
        Block(x0, x1, top, top + .09f, z0 - .08f, front + .08f, new("6f3a2c"), Skin.Carved);
        Tiles(x0, x1, top + .06f, front - thick / 2, .36f, thick / 2 + .42f, thick / 2 + .42f, new("7d4636"));
        _parts.Roofs.Add(At((x0+x1)/2, top+.15f, front-thick/2), _turn, x1-x0, thick+.84f);
        Put(Part.Notice, 0, crown + .36f, front + .045f, new(1.62f, .27f, 1), Dark, Dark, seed: School);
        Lamp(-1, 2.6f, -2.6f);
        const float basil = -6.7f;
        Put(Part.Tulsi, Left(basil) + .5f, 0, basil, Vector3.One, Clay, Clay, HouseParts.Near);
        Solid(Left(basil) + .18f, Left(basil) + .82f, 0, 1, basil - .32f, basil + .32f);
        Plants(1, -3.4f, .8f, new("d2c9b5"));
    }

    // Bougainvillea has grown across from one wall to the other, on a beam put there for it.
    private void Grown()
    {
        const float beam = 3.02f;
        foreach (float z in new[] { -.35f, -1.5f }) Block(Left(z) - .05f, Right(z) + .05f, beam, beam + .1f, z - .05f, z + .05f, new("5b4030"), Skin.Timber);
        for (int i = 0; i < 4; i++)
        {
            float z = i < 2 ? -.35f : -1.5f, w = Right(z) - Left(z), x = (Left(z) + Right(z)) / 2 + (i % 2 - .5f) * w * .48f;
            Put(Part.Vine, x, beam + .12f, z + (i < 2 ? .1f : -.1f), new(.62f, .8f + .12f * (i % 3), 1.1f), Clay, Clay, HouseParts.Street, i < 2 ? .1f * i : MathF.PI);
        }
        Put(Part.Vine, Left(-.4f) + .22f, beam - .35f, -.62f, new(.5f, 1.15f, .8f), Clay, Clay, HouseParts.Near, MathF.PI / 2);
        foreach (int s in new[] { -1, 1 })
        {
            // Stones that keep motorbikes from cutting the corner.
            float x = s < 0 ? Left(.1f) + .16f : Right(.1f) - .16f;
            Block(x - .11f, x + .11f, -.1f, .46f, -.02f, .2f, Mortar, Skin.Stone, HouseParts.Near);
            Solid(x - .11f, x + .11f, 0, .5f, -.02f, .2f);
        }
        Lamp(1, 2.5f, -3.1f);
        Plants(-1, -2.6f, .85f, new("376b8c"));
        Plants(1, -3.9f, .8f, new("c9c2b2"));
    }
}
