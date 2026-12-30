using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Houses;

internal sealed partial class HouseKit
{
    private void Dress(int j)
    {
        // A reduced top room has its own terrace, coping, rail and access.
        if (!Attic(j))
        {
            switch (_elevation)
            {
                case Elevation.CarvedRow: TimberStorey(j); return;
                case Elevation.Paired: PairedStorey(j); return;
                case Elevation.TileBands: TiledStorey(j); return;
                case Elevation.Hotel:
                case Elevation.Veranda: BalconyStorey(j); return;
                case Elevation.StairScreen: ScreenedStorey(j); return;
            }
        }
        switch (_plan.Style)
        {
            case Facade.Lattice: NewarStorey(j); break;
            case Facade.Shutters: TownStorey(j); break;
            case Facade.Arcade: RanaStorey(j); break;
            case Facade.Curtain: GlassStorey(j); break;
            case Facade.Ledge: LedgeStorey(j); break;
            default: PillarStorey(j); break;
        }
    }

    private bool Attic(int j) => j > 0 && j == _storeys.Count - 1 && _plan.Crown != Crown.Level;

    /// <summary>Openings spread over a stretch of wall, the middle ones a little wider on some houses.</summary>
    private (float X, float W, Hole[] Holes)[] Columns(float x0, float x1, int n, float share, float most, Func<int, Hole> hole)
    {
        Span<float> widths = stackalloc float[n];
        float sum = 0, swell = _plan.Detail % 3 == 0 && n > 2 ? .35f : 0;
        for (int i = 0; i < n; i++) sum += widths[i] = 1 + swell * (i > 0 && i < n - 1 ? 1 : 0);
        var columns = new (float, float, Hole[])[n];
        float x = x0;
        for (int i = 0; i < n; i++)
        {
            float w = widths[i] / sum * (x1 - x0);
            columns[i] = (x + w / 2, Min(most, w * share), [hole(i)]);
            x += w;
        }
        return columns;
    }

    // The floor a storey stands on, run out as far as its balconies, and the terrace left in front of a stepped-back one.
    private void Floor(int j, float reach, Color edge, Skin skin)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float w = s.Wide / 2, low = j == 0 ? -.15f : Attic(j) ? -.08f : -.13f;
        Block(side, Tuck - w, w - Tuck, s.Y + low, s.Y + .02f, -.3f, reach + .06f, edge, skin);
        if (!Attic(j)) return;
        var below = _storeys[j - 1];
        var whole = Front(below.Middle, below.Front);
        float back = s.Front - below.Front;
        float half = below.Wide / 2;
        // Paving, a parapet along the edge and whatever the household keeps out here.
        Block(whole, Tuck - half, half - Tuck, s.Y - .1f, s.Y + .03f, below.Back - below.Front + .1f, .08f, edge, skin, HouseParts.Always);
        Block(whole, -half + .1f, half - .1f, s.Y - .02f, s.Y + .06f, below.Back - below.Front + .15f, 0, Clay, Skin.Floor);
        var rail = RailPart(j);
        Railing(whole.Shift(0, s.Y + .02f, 0), -half + .04f, half - .04f, .02f, rail.Part, rail.Paint, false);
        Solid(below.Left, below.Right, s.Y, s.Y + 1, below.Front, below.Front - .1f);
        if (_plan.Crown is Crown.Left or Crown.Right)
        {
            // An open terrace beside the last rooms.
            float a = _plan.Crown == Crown.Left ? s.Right : below.Left, b = _plan.Crown == Crown.Left ? below.Right : s.Left;
            int end = _plan.Crown == Crown.Left ? 1 : -1;
            var edgeSide = end > 0 ? Right(below.Right, (below.Front + below.Back) / 2) : Left(below.Left, (below.Front + below.Back) / 2);
            float deep = below.Front - below.Back;
            Block(edgeSide, -deep / 2, deep / 2, s.Y, s.Y + .85f, -.12f, 0, _party, _partySkin, HouseParts.Always);
            Block(edgeSide, -deep / 2, deep / 2, s.Y + .85f, s.Y + .92f, -.16f, .04f, edge, skin);
            Block(Back((a + b) / 2, below.Back), -(b - a) / 2, (b - a) / 2, s.Y, s.Y + .85f, -.12f, 0, _party, _partySkin, HouseParts.Always);
            Terrace((a + b) / 2, s.Y + .045f, below.Front - .5f, below.Back + .8f, b - a);
        }
        else if (back < -1.2f)
        {
            float x = R(-half * .5f, half * .5f);
            if (Chance(2)) Put(Part.Pots, whole, x, s.Y + .04f, -.35f, 1, 1, 1, Clay, Garment(), HouseParts.Near);
            if (Chance(3)) Put(Part.Washing, whole, -x, s.Y + 2.05f, back * .5f, 1, 1, 1, Garment(), Garment(), HouseParts.Near);
            if (Chance(3)) Put(Part.Vine, whole, x + 1.4f, s.Y + .95f, 0, 1, 1, 1, Clay, Clay, HouseParts.Street);
            if (Chance(3))
                Put(Part.Canopy, whole, 0, s.Y + 1.25f, back * .5f + .1f, half * 1.7f, 2.5f, -back - .1f, SheetPaint(), Iron, HouseParts.Always);
        }
    }

    private Color SheetPaint() => Pick(new Color("8a3b30"), new("3f7480"), new("5d6a6e"), new("6f8f86"), new("a9a59a"), new("35603f"));

    private (Part Part, Color Paint) RailPart(int j)
    {
        // Now and then the owner changed the railing between storeys.
        int kind = j > 1 && _plan.Detail % 7 == 0 ? _plan.Rail + 1 : _plan.Rail;
        return (kind % 6) switch
        {
            0 => (Part.Pipes, Iron),
            1 => (Part.Bars, _plan.Detail % 2 == 0 ? Iron : new("e4e0d6")),
            2 => (Part.Jali, _trim),
            3 => (Part.Balusters, _trim),
            4 => (Part.Panels, _plan.Detail % 3 == 0 ? new("7a3b2c") : _plan.Detail % 3 == 1 ? new("35566b") : Iron),
            _ => _plan.Storeys > 4 && _plan.Area != District.Bhaktapur ? (Part.GlassRail, Iron) : (Part.Bars, new("9b3a2e"))
        };
    }

    // Rendered or bricked pillar houses and unfinished frames: the city's commonest building.
    private void PillarStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float w = s.Wide, half = w / 2, y0 = s.Y, y1 = s.Top;
        bool bare = _plan.Style == Facade.Frame, attic = Attic(j);
        var edge = bare ? Cement : _trim;
        var edgeSkin = bare ? Skin.Concrete : Skin.Plaster;
        float reach = attic ? 0 : Reach(j);
        var layout = attic ? Layout.Flush : _plan.Layout;
        int n = attic ? Math.Max(1, (int)Round(w / 2.7f)) : _plan.Bays;
        float share = _plan.Opening == Opening.Slider ? .76f : .62f;
        float most = _plan.Opening switch { Opening.Arch => 1.25f, Opening.Slider => 2.6f, Opening.Leaves => 1.9f, _ => 1.65f };
        bool tall = _plan.Opening == Opening.Arch;
        Hole Window(int _) => tall ? new(y0 + .62f, 1.78f, Part.Arch) : new(y0 + .88f, 1.42f, Sash(true));
        Hole Door(int _) => new(y0 + .03f, 2.2f, Part.BalconyDoor);
        var rail = RailPart(j);
        // Where the storey itself leans out as far as a balcony would, nothing is left of it to fence.
        void Fence(float a, float b, float z, bool returns = true)
        {
            if (z > .2f) Railing(side.Shift(0, y0 + .02f, 0), a + .07f, b - .07f, z, rail.Part, rail.Paint, returns);
        }
        Floor(j, reach, edge, edgeSkin);
        float shade = layout is Layout.Balconies ? 1.72f : 1.86f;
        switch (layout)
        {
            case Layout.HalfBay:
            {
                bool left = _plan.Detail % 2 == 0;
                float cut = w * (.44f + .035f * (_plan.Detail / 7 % 4));
                var (a, b) = left ? (-half, -half + cut) : (half - cut, half);
                Bay(j, a, b, reach, cut > 3.6f ? 2 : 1, share, most, Window);
                var (c, d) = left ? (b, half) : (-half, a);
                int doors = d - c > 4.4f ? 2 : 1;
                Wall(side, c, d, Foot(j), y1, _wall, _skin, Columns(c, d, doors, .7f, 2.3f, i => i == 0 ? Door(i) : Window(i)), 1.7f);
                Fence(left ? c : d - (d - c), d, reach);
                BalconyLife(side, c, d, y0, reach);
                break;
            }
            case Layout.TwinBays:
            {
                float cut = w * .31f;
                Bay(j, -half, -half + cut, reach, 1, share + .1f, most, Window);
                Bay(j, half - cut, half, reach, 1, share + .1f, most, Window);
                Wall(side, -half + cut, half - cut, Foot(j), y1, _wall, _skin, Columns(-half + cut, half - cut, 1, .72f, 2.4f, Door), 1.6f);
                Fence(-half + cut, half - cut, reach, false);
                BalconyLife(side, -half + cut, half - cut, y0, reach);
                break;
            }
            case Layout.Round:
            {
                float swell = Min(3.6f, w * .46f), centre = _plan.Detail % 3 == 0 ? 0 : (_plan.Detail % 2 == 0 ? 1 : -1) * (half - swell / 2 - .25f);
                var holes = new List<(float, float, Hole[])>();
                if (centre - swell / 2 > -half + 1.4f)
                    holes.AddRange(Columns(-half, centre - swell / 2, centre - swell / 2 + half > 4.2f ? 2 : 1, share, most, Window));
                holes.Add((centre, Min(2.1f, swell * .66f), [Door(0)]));
                if (centre + swell / 2 < half - 1.4f)
                    holes.AddRange(Columns(centre + swell / 2, half, half - centre - swell / 2 > 4.2f ? 2 : 1, share, most, Window));
                Wall(side, -half, half, Foot(j), y1, _wall, _skin, holes.ToArray(), shade);
                Put(Part.RoundSlab, side, centre, y0 - .065f, 0, swell, .22f, reach + .1f, edge, edge);
                Put(Part.RoundRail, side, centre, y0 + .04f, 0, swell, .95f, reach + .1f, rail.Paint, rail.Paint);
                BalconyLife(side, centre - .8f, centre + .8f, y0, reach);
                Sunshades(side, j, holes.ToArray(), edge, edgeSkin);
                break;
            }
            case Layout.Balconies:
            {
                // Full width, or some bays of it, the same on each floor or changing sides.
                int kind = _plan.Detail / 11 % 4;
                int from = kind switch { 0 => 0, 1 => 0, 2 => n / 2, _ => j % 2 == 0 ? 0 : n / 2 };
                int to = kind switch { 0 => n, 1 => (n + 1) / 2, 2 => n, _ => j % 2 == 0 ? (n + 1) / 2 : n };
                var holes = Columns(-half, half, n, share, most, i => i == from + (to - from) / 2 ? Door(i) : Window(i));
                float a = kind == 0 ? -half : (from == 0 ? -half : (holes[from].X + holes[from - 1].X) / 2), b = to == n ? half : (holes[to].X + holes[to - 1].X) / 2;
                Wall(side, -half, half, Foot(j), y1, _wall, _skin, holes, shade);
                Fence(a, b, reach);
                BalconyLife(side, a, b, y0, reach);
                if (kind != 0) Sunshades(side, j, [.. Array.FindAll(holes, h => h.X < a || h.X > b)], edge, edgeSkin);
                if (rail.Part is Part.Balusters && j == 0 && _street)
                    for (int i = 0; i <= n; i++)
                        Put(Part.Bracket, side, Math.Clamp(-half + w * i / n, -half + .15f, half - .15f), y0 - .14f, 0, .17f, .42f, reach - .1f, edge, edge, HouseParts.Near);
                break;
            }
            default:
            {
                var holes = Columns(-half, half, n, share, most, Window);
                Wall(side, -half, half, Foot(j), y1, _wall, _skin, holes, 1.9f);
                if (layout == Layout.Boxed)
                {
                    // A concrete frame drawn round the whole group of windows.
                    float a = holes[0].X - holes[0].W / 2 - .3f, b = holes[^1].X + holes[^1].W / 2 + .3f, low = y0 + (tall ? .4f : .62f), high = y0 + 2.5f;
                    foreach (var (l, r, f, t) in new[] { (a, b, low - .12f, low), (a, b, high, high + .12f), (a, a + .12f, low, high), (b - .12f, b, low, high) })
                        Block(side, l, r, f, t, 0, .42f, edge, edgeSkin);
                }
                else Sunshades(side, j, holes, edge, edgeSkin);
                Coolers(side, holes, y0, attic);
                break;
            }
        }
        if (bare || _plan.Style == Facade.Brickwork)
        {
            // Posts in the brickwork: raw concrete, or pale bands that turn a brick front into a pattern.
            int posts = bare ? n + 1 : _plan.Detail % 2 == 0 ? 2 : 0;
            for (int i = 0; i < posts && layout is Layout.Flush or Layout.Balconies or Layout.Boxed; i++)
            {
                float x = Math.Clamp(-half + w * i / (posts - 1), Tuck - half + .16f, half - .16f - Tuck);
                Block(side, x - .16f, x + .16f, y0, y1, -.02f, bare ? .045f : .07f, edge, edgeSkin);
            }
            if (!bare && layout != Layout.TwinBays)
                Block(side, Tuck - half, half - Tuck, y0 + 2.46f, y0 + 2.6f, -.02f, .085f, edge, edgeSkin);
        }
        else if (_plan.Detail % 4 == 1 && layout == Layout.Flush && n > 1)
        {
            // A strip of the trim colour climbs the front between two windows.
            float x = -half + w * (_plan.Detail / 4 % 2 == 0 ? 1f / n : 1 - 1f / n);
            Block(side, x - .22f, x + .22f, y0, y1, -.02f, .1f, _trim.Lerp(_wall, .2f), Skin.Plaster);
        }
    }

    // A room that stands out over the street through every storey, its own small window on the balcony's side.
    private void Bay(int j, float a, float b, float reach, int windows, float share, float most, Func<int, Hole> window)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front + reach);
        bool attic = Attic(_storeys.Count - 1);
        int last = _storeys.Count - (attic ? 2 : 1);
        if (j == 0)
        {
            float top = _storeys[last].Top;
            Body(s.Middle + a, s.Middle + b, Deck, top, s.Front + reach - Skinned, s.Front - Skinned, windows, false, false);
            Solid(s.Middle + a, s.Middle + b, Deck, top, s.Front + reach, s.Front - .1f);
        }
        Wall(side, a, b, Foot(j), s.Top, _wall, _skin, Columns(a, b, windows, Min(.8f, share + .08f), most, window), 1.88f);
        // The skin's ends show on a bay. Close them with its corner posts.
        Sunshades(side, j, Columns(a, b, windows, Min(.8f, share + .08f), most, window), _trim, Skin.Plaster);
    }

    private void Sunshades(in Side side, int j, ReadOnlySpan<(float X, float W, Hole[] Holes)> columns, Color edge, Skin skin)
    {
        if (columns.Length == 0) return;
        int kind = (_plan.Detail / 5 + (_plan.Style == Facade.Frame ? 1 : 0)) % 5;
        var first = columns[0];
        var last = columns[^1];
        float head = first.Holes[0].Sill + first.Holes[0].High;
        if (first.Holes[0].Part == Part.Arch) return;
        switch (kind)
        {
            case 0: // One ledge for them all.
                Block(side, first.X - first.W / 2 - .25f, last.X + last.W / 2 + .25f, head + .06f, head + .14f, 0, .42f, edge, skin);
                break;
            case 1:
            case 2:
                foreach (var (x, w, holes) in columns)
                    Put(Part.Chajja, side, x, holes[0].Sill + holes[0].High + .08f, 0, w + .36f, 1, kind == 1 ? .48f : .36f, edge, edge);
                break;
            case 3:
                foreach (var (x, w, holes) in columns)
                    Put(Part.Hood, side, x, holes[0].Sill + holes[0].High + .05f, 0, w + .3f, 1, 1, edge, edge);
                break;
            default: // A small tiled hood, a hotel's touch.
                if (_plan.Area is District.Bhaktapur || _plan.Style == Facade.Frame) goto case 1;
                foreach (var (x, w, holes) in columns)
                    Put(Part.Skirt, side, x, holes[0].Sill + holes[0].High + .12f, 0, w + .4f, .24f, .42f, Clay, _trim);
                break;
        }
    }

    // Outdoor units under the windows of shops and offices.
    private void Coolers(in Side side, ReadOnlySpan<(float X, float W, Hole[] Holes)> columns, float y, bool terrace = false)
    {
        if (!_street || _plan.Area is District.Bhaktapur or District.Swayambhu or District.Patan or District.Basantapur) return;
        foreach (var (x, w, holes) in columns)
            if (Chance(_plan.Storeys > 4 ? 3 : 6) && holes[0].Sill - y > .7f && !terrace)
                Put(Part.Aircon, side, x + R(-.2f, .2f) * w, y + .12f, .04f, 1, 1, 1, _wall, Iron, HouseParts.Near);
    }

    private void BalconyLife(in Side side, float a, float b, float y, float reach)
    {
        float w = b - a, x = (a + b) / 2;
        if (w < 1.3f) return;
        switch (_random.Next(7))
        {
            case 0:
            case 1:
                Put(Part.Washing, side, x, y + 2.2f, reach - .25f, Min(1, w / 2.2f), 1, 1, Garment(), Garment(), HouseParts.Near);
                break;
            case 2:
            case 3:
                Put(Part.Pots, side, a + .7f, y + .02f, reach - .3f, 1, 1, 1, Clay, Garment(), HouseParts.Near);
                if (w > 3) Put(Part.Pots, side, b - .7f, y + .02f, reach - .3f, 1, 1, 1, Clay, Garment(), HouseParts.Near);
                break;
            case 4:
                Put(Part.Vine, side, a + 1.1f, y + .9f, reach, 1, 1, 1, Clay, Clay, HouseParts.Street);
                break;
            default:
                break;
        }
    }

    // Concrete of the sixties and seventies: ledges run the whole front, fins cut it into bays, windows fill what is left.
    private void LedgeStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float w = s.Wide, half = w / 2, y0 = s.Y;
        int n = Math.Max(2, _plan.Bays);
        Floor(j, .15f, _wall, _skin);
        var holes = Columns(-half, half, n, .86f, 2.9f, _ => new(y0 + .95f, 1.35f, Sash(true)));
        Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, holes, 1.8f);
        foreach (float y in new[] { y0 + .84f, y0 + 2.36f })
            Block(side, -half, half, y, y + .09f, 0, .46f, _trim, Skin.Plaster);
        int fins = _plan.Detail % 2 == 0 ? n : 2 * n;
        for (int i = 0; i <= fins; i++)
        {
            float x = Math.Clamp(-half + w * i / fins, -half + .06f, half - .06f);
            Block(side, x - .06f, x + .06f, y0 + (_plan.Detail % 3 == 0 ? 0 : .84f), _plan.Detail % 3 == 0 ? s.Top : y0 + 2.45f, 0, .4f, _trim, Skin.Plaster);
        }
        Coolers(side, holes, y0);
    }

    // Offices and showrooms behind bolted glass between two solid strips.
    private void GlassStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float w = s.Wide, half = w / 2, strip = Attic(j) ? .3f : w * (.08f + .05f * (_plan.Detail % 3));
        bool one = _plan.Detail % 2 == 0;
        float a = -half + strip, b = half - (one ? strip : .3f);
        Floor(j, .17f, _trim, Skin.Plaster);
        var glass = new Color(_plan.Detail % 5 == 0 ? "3c5a50" : "2f5f82");
        int n = Math.Max(1, (int)Round((b - a) / 2.6f));
        for (int i = 0; i < n; i++)
            Put(Part.GlassWall, side, a + (i + .5f) * (b - a) / n, (s.Y + s.Top) / 2, .02f, (b - a) / n, s.High, 1, glass, _frame, seed: _random.NextSingle());
        Block(side, a, b, s.Y, s.Top, -Skinned, -.06f, glass, Skin.Enamel);
        var clad = _plan.Detail % 3 == 0 ? Skin.Ceramic : _plan.Detail % 3 == 1 ? Skin.Facing : Skin.Plaster;
        var paint = clad == Skin.Facing ? new Color("a24c38") : _wall;
        Block(side, -half, a, s.Y, s.Top, -Skinned, .16f, paint, clad);
        Block(side, b, half, s.Y, s.Top, -Skinned, .16f, paint, clad);
        if (j == _storeys.Count - 1)
        {
            Block(side, -half, half, s.Top - .55f, s.Top + .5f, 0, .24f, paint, clad);
            if (_street) _mesh.Board(side.At(0, s.Top - .02f, .3f), _front.Turn.GetEuler().Y, new(Min(w * .7f, 6.4f), .8f, .1f), new("2a2c2e"), _random.Next(32));
        }
    }

    // A white front of the Rana years: paired casements, pilasters through each floor, a deep cornice.
    private void RanaStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float w = s.Wide, half = w / 2;
        int n = Math.Max(2, _plan.Bays);
        bool arch = _plan.Opening == Opening.Arch || j == _storeys.Count - 1 && _plan.Detail % 2 == 0;
        var holes = Columns(-half, half, n, .5f, 1.15f, _ => arch ? new(s.Y + .6f, 2.05f, Part.Arch) : new(s.Y + .45f, 2.2f, Part.French));
        Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, holes, 1.85f);
        for (int i = 0; i <= n; i++)
            Put(Part.Pilaster, side, Math.Clamp(-half + w * i / n, -half + .2f, half - .2f), s.Y + s.High / 2 + .03f, 0, .38f, s.High - .2f, 1, _trim, _trim);
        Put(Part.Belt, side, 0, s.Y, 0, w, 1, 1, _trim, _trim);
        if (j == 0) RanaBalustrade(s, side);
    }

    private void RanaBalustrade(in Storey s, in Side side)
    {
        float half = s.Wide / 2;
        Block(side, Tuck - half, half - Tuck, s.Y - .16f, s.Y - .02f, -.2f, .5f, _trim, Skin.Plaster);
        Railing(side.Shift(0, s.Y - .02f, 0), -half + .05f, half - .05f, .42f, Part.Balusters, _trim, true, .52f);
    }

    // Lime-washed town houses: shutters, thin string courses, a timber balcony on brackets.
    private void TownStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float w = s.Wide, half = w / 2;
        int n = Attic(j) ? 2 : _plan.Bays;
        var part = Sash(true);
        float high = part == Part.French ? 1.95f : 1.5f, sill = part == Part.French ? .4f : .72f;
        bool balcony = _plan.Layout == Layout.Balconies && j == 0;
        if (Attic(j)) Floor(j, .05f, _trim, Skin.Plaster);
        var holes = Columns(-half, half, n, part == Part.Leaves ? .62f : .46f, part == Part.Leaves ? 1.7f : 1.05f, i => new(s.Y + sill, high, part));
        Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, holes, 1.86f);
        if (j == 0) Block(side, Tuck - half, half - Tuck, s.Y - .16f, s.Y - .02f, -.2f, .4f, new("5a3a2a"), Skin.Timber);
        else Put(Part.Belt, side, 0, s.Y, 0, w, 1, 1, _trim, _trim);
        if (_plan.Detail % 3 == 0)
            for (int i = 0; i <= n; i++)
                Block(side, Math.Clamp(-half + w * i / n - .13f, Tuck - half, half - .26f), Math.Clamp(-half + w * i / n + .13f, -half + .26f, half - Tuck), s.Y, s.Top, 0, .09f, _trim, Skin.Plaster);
        if (!balcony) return;
        var timber = new Color("5a3a2a");
        Block(side, -half + .1f, half - .1f, s.Y - .04f, s.Y + .06f, 0, .85f, timber, Skin.Timber);
        Railing(side.Shift(0, s.Y + .06f, 0), -half + .12f, half - .12f, .82f, Part.Bars, timber);
        for (int i = 0; i <= n; i++)
            Put(Part.Strut, side, Math.Clamp(-half + w * i / n, -half + .2f, half - .2f), s.Y - .06f, .02f, .13f, .62f, .7f, timber, timber);
        BalconyLife(side, -half, half, s.Y + .06f, .85f);
    }

    // Newar brick: small lattices low down, a leaning bay in the middle, an open gallery under the eaves.
    private void NewarStorey(int j)
    {
        var s = _storeys[j];
        var side = Front(s.Middle, s.Front);
        float w = s.Wide, half = w / 2;
        int last = _storeys.Count - 1;
        var wood = _frame;
        if (j == last && w > 4.2f && _plan.Detail % 4 != 0)
        {
            Block(side, -half, half, Foot(j), s.Top, -Skinned, 0, _wall, _skin);
            int bays = (int)Round(w / 1.3f);
            float wide = w - .3f;
            for (int i = 0; i < bays; i++)
                Put(Part.GalleryBay, side, -wide / 2 + (i + .5f) * wide / bays, s.Y + 1.18f, 0, wide / bays, 2.1f, 1, wood, wood);
        }
        else if (j == last - 1 && w > 4.8f)
        {
            float span = Min(3.4f, w * .5f);
            var holes = w > 6 ? new (float, float, Hole[])[] { (-half + (half - span / 2) * .46f, .72f, [new(s.Y + .72f, 1.02f, Part.Lattice)]), (half - (half - span / 2) * .46f, .72f, [new(s.Y + .72f, 1.02f, Part.Lattice)]) } : [];
            Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, holes, 1.9f);
            Put(Part.BayWindow, side, 0, s.Y + 1.25f, 0, span, 1.38f, 1, Clay, wood);
        }
        else
        {
            var holes = Columns(-half, half, Math.Max(2, (int)Round(w / 2)), .42f, j == 0 ? .68f : .9f,
                i => j == 0 ? new(s.Y + .8f, .8f, Part.Lattice) : new(s.Y + .7f, 1.15f, Part.Lattice));
            Wall(side, -half, half, Foot(j), s.Top, _wall, _skin, holes, 1.9f);
        }
        NewarBand(j, s, side);
    }

    private void NewarBand(int j, in Storey s, in Side side)
    {
        float half = s.Wide / 2;
        var wood = _frame;
        if (j == 0)
        {
            Block(side, Tuck - half, half - Tuck, s.Y - .16f, s.Y + .06f, -.2f, .16f, wood, Skin.Carved);
            for (float x = -half + .15f; x < half; x += .46f) Block(side, x - .06f, x + .06f, s.Y - .28f, s.Y - .14f, -.1f, .34f, wood, Skin.Timber, HouseParts.Near);
        }
        else Block(side, Tuck - half, half - Tuck, s.Y - .06f, s.Y + .05f, -.02f, .07f, _wall.Darkened(.1f), Skin.Facing);
    }
}
