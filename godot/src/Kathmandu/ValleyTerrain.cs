using Godot;
using System;
using System.Collections.Generic;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu;

/// <summary>One surface for drawing, foot contact and ecological masks. All distances in
/// compressed game metres. The DEM datum is 1,400 m, positive X east, negative Z north.</summary>
internal sealed partial class ValleyTerrain
{
    // More samples at inhabited elevations. Outside the walkable rim, extend the land
    // behind the skyline so the far side of the hills doesn't end at a straight edge.
    private const int Inner = 1600, Edge = 3520, Centre = 340, Count = Centre * 2 + 1;
    private readonly record struct Site(float Y, float Trees, float Bank, float Rice, float Rock,
        float Level, float Contour);
    private readonly Site[] _grid = new Site[Count * Count];
    internal const float Waterline = CityRelief.River - .026f;
    private readonly RoadGrade _grade;
    private readonly byte[] _dem;
    private readonly Dictionary<(int, int), List<(Vector3 Centre, float Radius)>> _lots = [];

    internal ValleyTerrain(Node3D root, byte[] dem, List<Vector3> plots, List<Vector3> trees, RoadGrade grade)
    {
        _grade = grade;
        _dem = dem;
        foreach (var p in plots) Reserve(p, 9.6f);
        foreach (var p in trees) Reserve(p, 2.4f);
        foreach (var shop in Shops) Reserve(shop.Inside, 13);
        Reserve(Durbar, 54);
        // A circle reaches no further than its neighbouring cells, so the square takes a ring of them.
        Reserve(Stupa, 60);
        for (int i = 0; i < 12; i++) Reserve(Stupa + Vector3.Back.Rotated(Vector3.Up, i * Tau / 12) * 52, 24);
        // And the four lanes to it are paved out to the streets.
        for (int i = 0; i < 4; i++) Reserve(Stupa + Vector3.Back.Rotated(Vector3.Up, i * Tau / 4) * 81, 9);
        Reserve(Park, 47);
        Reserve(P(-499, -56), 30);
        // Keep streamed meadow patches off Swayambhu's stairs, the corners of
        // Krishna's plinth and the stepped river precinct on either side.
        Reserve(P(-703, -154), 34);
        Reserve(P(-55, 412), 14);
        Reserve(P(453, -113), 14);
        Reserve(P(497, -113), 13);
        for (int j = 0; j < Count; j++)
            for (int i = 0; i < Count; i++)
                _grid[j * Count + i] = Generate(Axis(i), Axis(j));
        Build(root);
    }

    private static float Axis(int i)
    {
        int n = Math.Abs(i - Centre);
        return Math.Sign(i - Centre) * (n <= 200 ? n * 8 : n <= 320 ?
            Inner + (n - 200) * 16 : Edge + (n - 320) * 64);
    }

    private static float Index(float v)
    {
        float a = Abs(v);
        return Centre + Sign(v) * (a <= Inner ? a / 8 :
            a < Edge ? 200 + (a - Inner) / 16 : 320 + Min(19.99f, (a - Edge) / 64));
    }

    private void Reserve(Vector3 p, float radius)
    {
        p.Y = 0;
        int i = (int)Floor(p.X / 64), j = (int)Floor(p.Z / 64);
        for (int z = j - 1; z <= j + 1; z++)
            for (int x = i - 1; x <= i + 1; x++)
            {
                if (!_lots.TryGetValue((x, z), out var list)) _lots[(x, z)] = list = [];
                list.Add((p, radius));
            }
    }

    internal bool Clear(float x, float z, float radius)
    {
        if (z < -560 + radius && z > -740 - radius && x > 435 - radius && x < 605 + radius) return false;
        if (Abs(x) > 875 || Abs(z) > 692) return true;
        if (x > 592 - radius && x < 699 + radius && Abs(z - 150) < 60 + radius) return false;
        if (x > 690 && x < 850 && Abs(z - 150) < 18 + radius && radius > 1) return false;
        if (Abs(Abs(x) - 758) < 1 + radius && Abs(z) < 591 + radius ||
            Abs(Abs(z) - 571) < 1 + radius && Abs(x) < 761 + radius) return false;
        if (z > -148 && z < 310 && Abs(Abs(x - 477) - 9.5f) < .45f + radius) return false;
        var p = P(x, z);
        if (_lots.TryGetValue(((int)Floor(x / 64), (int)Floor(z / 64)), out var lots))
            foreach (var (c, gap) in lots)
                if (p.DistanceSquaredTo(c) < (radius + gap) * (radius + gap)) return false;
        foreach (var r in Roads)
        {
            float gap = r.Width / 2 + 2.65f + radius;
            if (r.A == Gate && r.B == Bridge) gap = 17 + radius;
            if (r.Distance(p) < gap) return false;
        }
        return true;
    }

    internal (float Height, float Forest, float Bank, float Paddy, float Rock) Sample(float x, float z)
    {
        if (Abs(x) <= CityRelief.East && Abs(z) <= CityRelief.SouthEdge)
            return (_grade.Height(P(x, z)), 0, Max(Abs(x - 477) - 9.5f, Max(-145 - z, z - 305)), 0, 0);
        float u = Index(x), v = Index(z);
        int i = (int)u, j = (int)v, k = j * Count + i;
        u -= i;
        v -= j;
        // The same NW–SE diagonal as the indexed mesh. Avoid bilinear hovering on slopes.
        var a = _grid[k];
        var b = _grid[k + (u > v ? 1 : Count)];
        var c = _grid[k + Count + 1];
        float Blend(float low, float mid, float high) =>
            low * (1 - Max(u, v)) + mid * Abs(u - v) + high * Min(u, v);
        return (Blend(a.Y, b.Y, c.Y), Blend(a.Trees, b.Trees, c.Trees), Blend(a.Bank, b.Bank, c.Bank),
            Blend(a.Rice, b.Rice, c.Rice), Blend(a.Rock, b.Rock, c.Rock));
    }

    private static float Ease(float a, float b, float v) => Mathf.SmoothStep(a, b, v);
    private static float Noise(float x, float z)
    {
        static float Cell(int i, int j)
        {
            uint h = (uint)i * 1597334677u ^ (uint)j * 3812015801u;
            h = (h ^ h >> 16) * 0x7feb352du;
            h = (h ^ h >> 15) * 0x846ca68bu;
            return ((h ^ h >> 16) & 65535) / 65535f;
        }
        int i = (int)Floor(x), j = (int)Floor(z);
        float u = Ease(0, 1, x - i), v = Ease(0, 1, z - j);
        return float.Lerp(float.Lerp(Cell(i, j), Cell(i + 1, j), u),
            float.Lerp(Cell(i, j + 1), Cell(i + 1, j + 1), u), v);
    }

    private float Elevation(float x, float z)
    {
        float u = Math.Clamp(108 + x / 33, 0, 214.999f), v = Math.Clamp(96 + z / 37, 0, 190.999f);
        int k = (int)v * 216 + (int)u;
        float Row(int n) => float.Lerp(BitConverter.ToInt16(_dem, n * 2),
            BitConverter.ToInt16(_dem, n * 2 + 2), u - (int)u);
        return float.Lerp(Row(k), Row(k + 216), v - (int)v);
    }

    private float Relief(float x, float z, float fine)
    {
        // Preserve the irregular COP30 spurs and ravines. Broaden the main shoulders
        // to keep a readable rim at the road map's compressed horizontal scale.
        float dem = Elevation(x, z);
        float Shoulder(float cx, float cz, float w, float d, float metres, float slant)
        {
            float dx = (x - cx) / w, dz = (z - cz + (x - cx) * slant) / d;
            return (metres - 1400) * Exp(-dx * dx - dz * dz);
        }
        float north = Shoulder(265, -2490, 1530, 666, 2727, -.03f);
        float jamacho = Shoulder(-1960, -1170, 649, 706, 2090, .15f);
        float chandragiri = Shoulder(-2466, 976, 1110, 660, 2552, -.28f);
        float phulchoki = Shoulder(2000, 2530, 984, 965, 2757, .53f);
        // Champadevi is a separate, lower spur. COP30 at 27.64601 N, 85.25407 E
        // puts its crown SE of Chandragiri, at the west side of the outlet.
        float champadevi = Shoulder(-1504, 1420, 429, 422, 2246, .39f);
        float shoulder = Max(Max(north, jamacho), Max(champadevi, Max(chandragiri, phulchoki)));
        float ridges = Max(0, dem - 1380);
        float rise = Max(ridges * .81f, shoulder * .77f + ridges * .23f);
        float radius = Sqrt(x * x + z * z);
        float outer = Ease(1600, 3260, radius) * (320 + 330 * Noise(x / 410, z / 411));
        float far = Ease(3280, 4680, Max(Abs(x), Abs(z)));
        return .335f * Max(rise, outer) + 10 * (fine - .5f) +
            far * (62 + 162 * Noise(x / 647, z / 547));
    }

    // Broad terrace shoulders beyond the corresponding architectural districts.
    // The COP30 neighbourhoods are 1,315 m at Patan and 1,338 m at Bhaktapur.
    // Keep their relative relief above a 1,285 m lower floodplain. Move the Patan
    // bench south of the compressed river bend, away from the city seam.
    private static float Terrace(float x, float z, float patch, float fine, float y, ref float rice)
    {
        if (z < 440 || x < -620 || x > 2690) return y;
        bool patan = x < 640;
        float dx = patan ? (x + 99) / 465 : (x - 1944) / 634;
        float dz = patan ? (z - 1256) / 345 : (z - 841) / 361;
        float r = Sqrt(dx * dx + dz * dz) + .19f * (patch - .5f);
        float weight = 1 - Ease(.53f, 1, r);
        rice *= 1 - weight;
        float bench = ((patan ? 1315 : 1338) - 1285) * .28f;
        return float.Lerp(y, bench + 1.8f * dz + .82f * dx + .68f * (fine - .5f), weight);
    }

    private Site Generate(float x, float z)
    {
        float distance = Max(Abs(x) - CityRelief.East, Abs(z) - CityRelief.SouthEdge);
        // The last ring of the street mesh tapers to zero. Only its perimeter is
        // shared. Interior ground, including the riverbed, belongs to RoadGrade.
        if (distance <= 0) return new(0, 0, River(x, z).Bank, 0, 0, -.026f, 0);

        float land = Noise(x / 310, z / 310), fine = Noise(x / 46, z / 46);
        float patch = .58f * Noise(x / 123, z / 123) + .42f * fine;
        var (shore, water, _, shelf) = River(x, z);
        float blend = Ease(0, 86, distance);
        // Broad gravel bars alternate with high cut banks. Limit the steep profile
        // to the valley floor, keeping the springs and ridgeline cuts gradual.
        float width = float.Lerp(43, 102, shelf);
        float cut = Ease(2, float.Lerp(width, 118, Ease(220, 550, distance)), shore);
        float hill = Ease(335, 1000, distance);
        float contour = (distance + 45 * land + 16 * Noise(x / 86, z / 86)) / 26;
        float rice = Ease(54, 138, distance) * (1 - Ease(390, 568, distance)) *
            Ease(.2f, .43f, land) * Ease(28, 99, shore);
        float step = Floor(contour) + Ease(.79f, 1, contour - Floor(contour));
        float plain = 1.4f + 3 * land + .54f * fine + distance * .022f;
        float y = Terrace(x, z, patch, fine, float.Lerp(plain, Relief(x, z, fine), hill), ref rice);
        y = float.Lerp(y, 1.12f * step, rice);
        float bed = water - .53f + (1.84f - .92f * shelf) * Ease(-6, 9 + 5 * shelf, shore);
        y = float.Lerp(bed, Max(y, (water + .82f) * (1 - Ease(45, 202, shore))), cut);
        // Keep the alluvial ground near the springs continuous as creeks taper out.
        y = float.Lerp(0, y, blend);
        float shade = Max(Ease(800, 1700, -z), Ease(800, 1500, x) * Ease(700, 1600, z));
        float rock = Ease(64, 190, y) * Ease(.65f, .83f, patch);
        float forest = Ease(18, 83, y) * Ease(.18f, .48f, patch + shade * .08f)
            * (.72f + .28f * shade) * (1 - rock) * (1 - rice) * Ease(12, 55, shore);
        return new(y, forest, shore, rice, rock, float.Lerp(-.026f, water, blend), contour);
    }
}
