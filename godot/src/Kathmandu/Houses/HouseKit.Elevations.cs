using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Houses;

internal sealed partial class HouseKit
{
    // The top floor opens to the lane through a wide, three-light timber frame.
    // Keep the smaller lattice lights below, with their exposed joist ends at shop level.
    private void TimberStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float half = s.Wide / 2;
        if (j != _storeys.Count - 1)
        {
            int bays = Math.Max(2, (int)(s.Wide / 1.72f));
            var lower = Columns(-half, half, bays, .44f, j == 0 ? .73f : .92f,
                _ => new(s.Y + .76f, j == 0 ? .86f : 1.05f, Part.Lattice));
            Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, lower, 1.9f);
        }
        else
        {
            float span = Min(4.6f, s.Wide * (.64f + .04f * (_plan.Detail % 3)));
            float centre = (half + span / 2) / 2;
            var main = new Hole(s.Y + .6f, 1.36f, Part.CarvedRow);
            var small = new Hole(s.Y + .78f, .96f, Part.Lattice);
            (float, float, Hole[])[] lights = half - span / 2 > 1.98f
                ? [(-centre, .66f, [small]), (0, span, [main]), (centre, .66f, [small])]
                : [(0, span, [main])];
            Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, lights, 1.95f);
            foreach (float x in new[] { -.5f, -.19f, .19f, .5f })
                Put(Part.Strut, side, x * span, s.Y + .46f, 0, .105f, .39f, .27f, _frame, _frame);
        }
        NewarBand(j, s, side);
    }

    // Paired sashes in lime render, with a pilaster between each pair and a deep
    // string course over the lintels. The old shop plinth and rooftop cornice remain.
    private void PairedStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float half = s.Wide / 2;
        int groups = Math.Max(2, (int)(s.Wide / 3.15f));
        float pitch = s.Wide / groups, sash = Min(1.24f, (pitch - 1.42f) / 2);
        var windows = new (float, float, Hole[])[groups * 2];
        for (int i = 0; i < windows.Length; i++)
        {
            float mid = -half + (i / 2 + .5f) * pitch;
            float x = mid + (i % 2 == 0 ? -1 : 1) * (sash + .38f) / 2;
            windows[i] = (x, sash, [new(s.Y + .58f, j == 0 ? 1.97f : 1.79f, Part.WhiteCase)]);
        }
        Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, windows, 1.84f);
        for (int i = 0; i <= groups; i++)
        {
            float x = Math.Clamp(i * pitch - half, .255f - half, half - .255f);
            Put(Part.Pilaster, side, x, s.Y + s.High / 2, 0, .21f, s.High - .27f, 1, _trim, _trim);
        }
        Put(Part.Belt, side, 0, s.Y, 0, s.Wide - 2 * Tuck, 1, 1, _trim, _trim);
        if (j == 0) RanaBalustrade(s, side);
        if (j < _storeys.Count - 1)
            Block(side, Tuck - half, half - Tuck, s.Top - .26f, s.Top - .16f, -.03f, .23f, _trim, Skin.Plaster);
    }

    // The red tiled rain sheds along New Road run from one end of a storey to the other.
    private void TiledStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float half = s.Wide / 2;
        int n = Math.Clamp(_plan.Bays, 2, (int)(s.Wide / 1.65f));
        bool wide = j == 0 && s.Wide > 6;
        var windows = Columns(-half, half, n, wide ? .75f : .56f, wide ? 2.25f : 1.4f,
            _ => wide ? new(s.Y + .72f, 1.54f, Part.Pane, 3) : new(s.Y + .76f, 1.43f, Part.WhiteCase));
        Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, windows, 1.93f);
        Floor(j, j == 0 ? Lip - s.Front : .09f, _trim, Skin.Plaster);
        Color tiles = _plan.Detail % 2 == 0 ? new("954438") : new("ae5139");
        float reach = .52f + .07f * (_plan.Detail % 3);
        Put(Part.Skirt, side, 0, s.Y + 2.46f, 0, s.Wide - 2 * Tuck, .17f, reach, tiles, _trim);
        _parts.Roofs.Add(side.At(0, s.Y + 2.46f, reach / 2), side.Turn, s.Wide - 2 * Tuck, reach, .17f);
        for (int i = 0; i <= n; i++)
        {
            float x = Math.Clamp(s.Wide * i / n - half, .21f - half, half - .21f);
            Put(Part.Bracket, side, x, s.Y + 2.41f, 0, .13f, .32f, reach * .72f, _trim, _trim, HouseParts.Near);
        }
        Coolers(side, windows, s.Y);
    }

    // On one side of the house, a tall strip of screened landing lights. The other
    // rooms get a white reveal and a shared concrete sunshade, as in the Thamel lanes.
    private void ScreenedStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float half = s.Wide / 2, bay = StairWidth;
        bool left = StairLeft;
        float x = (left ? -1 : 1) * (half - bay / 2);
        float a = left ? bay - half : -half, b = left ? half : half - bay;
        float outer = bay / 2 - Tuck;
        var clay = _skin == Skin.Facing ? _trim : new Color(_plan.Detail % 3 == 0 ? "964733" : "b56648");
        var face = _skin == Skin.Facing ? Skin.Plaster : Skin.Facing;
        Floor(j, j == 0 ? Lip - s.Front : .18f, _trim, Skin.Plaster);
        var rooms = Columns(a, b, Math.Max(1, (int)Round((b - a) / 2.45f)), .62f, 1.83f,
            _ => new(s.Y + .82f, 1.44f, Part.WhiteCase));
        Wall(side, a, b, Foot(j), s.Top, _wall, _skin, rooms, 1.87f);
        Put(Part.Chajja, side, (a + b) / 2, s.Y + 2.52f, 0, b - a - .18f, 1, .51f, _trim, _trim);
        if (!(j == 2 && _plan.Storeys > 4 && _plan.Detail % 4 == 0)) Coolers(side, rooms, s.Y);
        float tall = s.High - .57f;
        Wall(side, x - bay / 2, x + bay / 2, Foot(j), s.Top, clay, face,
            [(x, bay - .68f, [new(s.Y + .32f, tall, Part.StairLight)])]);
        foreach (int e in new[] { -1, 1 })
        {
            float mid = x + e * (outer - .095f);
            Block(side, mid - .095f, mid + .095f, s.Y + .02f, s.Top - .13f, -.04f, .31f, clay, face);
        }
        Block(side, x - outer, x + outer, s.Top - .13f, s.Top, 0, .37f, _trim, Skin.Plaster);
    }

    // A run of setback doors, then a narrower stack of windows beside it. In Thamel
    // the metal frame wraps several floors. A domestic veranda has separate posts,
    // lintels and spandrels at each floor, with a low pierced or iron guard.
    private void BalconyStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float half = s.Wide / 2, reach = Reach(j);
        bool hotel = _elevation == Elevation.Hotel;
        bool last = j == _storeys.Count - 1 || Attic(j + 1);
        var (a, b) = _plan.BalconySpan(s.Wide);
        bool left = _plan.Detail % 2 == 0;
        float pier = hotel ? .36f : .23f, span = b - a - 2 * pier;
        Color edge = hotel ? new Color(_plan.Detail % 3 == 0 ? "b4babe" : "e4e2db") : _trim;
        Skin surface = hotel ? Skin.Enamel : Skin.Plaster;
        Floor(j, reach, edge, surface);

        // On taller hotels the last level becomes a glazed dining room across the whole width.
        if (hotel && last && j >= 2 && _plan.Detail % 3 != 1)
        {
            int panes = Math.Max(4, (int)Round((s.Wide - .9f) / .88f));
            Wall(side, -half, half, Foot(j), s.Top, _wall, _skin,
                [(0, s.Wide - .9f, [new(s.Y + .45f, s.High - .92f, Part.Pane, panes)])]);
            Railing(side.Shift(0, s.Y + .02f, 0), Tuck - half, half - Tuck, reach, Part.GlassRail, Iron);
            Block(side, .1f - half, half - .1f, s.Top - .37f, s.Top - .05f, 0, reach, edge, surface);
            for (int i = 0; i <= 2; i++)
            {
                float x = (i - 1) * (half - .2f);
                Block(side, x - .065f, x + .065f, s.Y + .02f, s.Top - .37f, reach - .22f, reach - .09f, edge, surface);
            }
            return;
        }

        float start = left ? b : -half, end = left ? half : a;
        int n = Math.Max(1, (int)Round((end - start) / 2.25f));
        var rooms = Columns(start, end, n, .61f, 1.7f, _ =>
            new(s.Y + .84f, 1.52f, hotel ? Part.Casement : Part.WhiteCase));
        Wall(side, start, end, Foot(j), s.Top, _wall, _skin, rooms, 1.91f);
        Put(Part.Chajja, side, (start + end) / 2, s.Y + 2.58f, 0, end - start - .26f, 1, .39f, edge, edge);
        Coolers(side, rooms, s.Y);

        int bays = Math.Max(1, (int)Round(span / 2.36f));
        var doors = Columns(a + pier, b - pier, bays, .82f, 2.25f, i =>
            i == (left ? bays - 1 : 0) || hotel ? new(s.Y + .04f, 2.24f, Part.BalconyDoor)
                : new(s.Y + .68f, 1.6f, Part.Slider));
        float x0 = left ? -half : a, x1 = left ? b : half;
        var brick = hotel && _skin != Skin.Facing ? new Color("994c3c") : _wall;
        Wall(side, x0, x1, Foot(j), s.Top, brick, hotel ? Skin.Facing : _skin, doors, 1.98f);
        float head = s.Top - (hotel && last ? .48f : .27f);
        foreach (float x in new[] { a + pier / 2, b - pier / 2 })
        {
            if (hotel)
                Put(Part.CladPier, side, x, (s.Y + .02f + head) / 2, reach / 2, pier, head - s.Y - .02f, reach, edge, edge);
            else
            {
                Block(side, x - pier / 2, x + pier / 2, s.Y + .02f, head, reach - .32f, reach - .06f, edge, surface);
                Put(Part.Bracket, side, x, head, .02f, .16f, .45f, reach - .15f, edge, edge, HouseParts.Near);
            }
        }
        Block(side, a, b, head, s.Top - .13f, -.05f, reach, edge, surface);
        if (last) Block(side, a - .04f, b + .04f, s.Top - .13f, s.Top - .03f, -.05f, reach + .05f, edge, surface);
        var rail = RailPart(j);
        if (hotel)
        {
            Block(side, a + pier, b - pier, s.Y + .02f, s.Y + .51f, reach - .18f, reach, edge, surface);
            Railing(side.Shift(0, s.Y + .51f, 0), a + pier, b - pier, reach, Part.Pipes, Iron, false, .53f);
        }
        else Railing(side.Shift(0, s.Y + .02f, 0), a + pier, b - pier, reach - .07f, rail.Part, rail.Paint);
        BalconyLife(side, a + pier, b - pier, s.Y, reach);
    }
}
