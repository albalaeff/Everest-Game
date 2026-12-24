using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Houses;

internal sealed partial class HouseKit
{
    private void Cap()
    {
        var s = _storeys[^1];
        float top = s.Top;
        if (_plan.Style == Facade.Villa && _plan.Top == Roof.Tile)
        {
            const float over = .7f;
            float reach = Max(0, _plan.Layout is Layout.HalfBay ? .92f : 0);
            float deep = s.Front - s.Back + 2 * over + reach;
            Block(Front(s.Middle, s.Front), -s.Wide / 2 - .3f, s.Wide / 2 + .3f, top - .12f, top + .02f, s.Back - s.Front - .3f, reach + .3f, _trim, Skin.Plaster);
            Put(Part.Hip, Front(s.Middle, s.Front), 0, top + .12f + .13f * deep, (s.Back - s.Front + reach) / 2, s.Wide + 2 * over, .26f * deep, deep,
                Pick(new Color("9c4b34"), new("a85a3a"), new("8b4a3a"), new("6f5248")), _trim, HouseParts.Always, 1, Skin.Roof);
            return;
        }
        if (_plan.Top == Roof.Tile) { Gabled(s, top); return; }
        Flat(s, top);
    }

    // Two tiled slopes, the ridge along the street, eaves carried on struts.
    private void Gabled(in Storey s, float top)
    {
        bool old = _plan.Style == Facade.Lattice;
        float deep = s.Front - s.Back, rise = deep * .21f, over = (old ? 1.02f : .55f) + .025f * (_plan.Detail % 5), w = s.Wide;
        var tile = Pick(new Color("8f5038"), new("9a5a3e"), new("7f4733"), new("a5603f"));
        var side = Front(s.Middle, s.Front);
        Put(Part.Gable, side, 0, top + rise / 2, -deep / 2, w - .02f, rise, deep, _wall, _wall, HouseParts.Always, 1, _skin);
        foreach (int e in new[] { 1, -1 })
        {
            float run = deep / 2 + over, fall = rise * run / (deep / 2), length = Sqrt(run * run + fall * fall);
            var tilt = side.Turn * new Basis(Vector3.Right, e * Atan2(fall, run));
            // Ragged courses where the old mud bed has crept: each slope is laid in strips that sag a little differently.
            int strips = old ? 3 : 1;
            for (int i = 0; i < strips; i++)
            {
                float x = ((i + .5f) / strips - .5f) * (w + .24f), sag = old ? .03f * Sin(_plan.Detail + i * 2.1f) : .02f * (_plan.Detail % 4);
                _parts.Add(Part.Block, side.At(x, top + rise - fall / 2 + .1f + sag, -deep / 2 + e * run / 2), new((w + .24f) / strips + .01f, .15f, length), tilt, tile, tile,
                    HouseParts.Always, _seed, 1, Skin.Roof);
            }
            _parts.Add(Part.Block, side.At(0, top + rise - fall + .02f, -deep / 2 + e * (run - .03f)), new(w + .24f, .17f, .07f), side.Turn, old ? _frame : _trim, _frame,
                Seen(HouseParts.Street), _seed, 1, old ? Skin.Carved : Skin.Timber);
        }
        Block(side, -w / 2 - .14f, w / 2 + .14f, top + rise + .1f, top + rise + .28f, -deep / 2 - .15f, -deep / 2 + .15f, tile.Lightened(.08f), Skin.Ceramic, HouseParts.Always);
        if (old)
        {
            int n = Math.Max(2, (int)Round(w / 1.3f));
            float drop = rise * over / (deep / 2);
            for (int i = 0; i <= n; i++)
                Put(Part.Strut, side, Math.Clamp(-w / 2 + w * i / n, -w / 2 + .12f, w / 2 - .12f), top - drop * .8f, .03f, .13f, .85f, over * .82f, _frame, _frame);
            return;
        }
        Put(Part.Cornice, side, 0, top - .12f, 0, w, 1, 1, _trim, _trim);
    }

    private void Flat(in Storey s, float top)
    {
        var side = Front(s.Middle, s.Front);
        float w = s.Wide, half = w / 2, deep = s.Front - s.Back;
        bool bare = _plan.Style == Facade.Frame, rana = _plan.Style is Facade.Arcade or Facade.Shutters;
        bool attic = Attic(_storeys.Count - 1);
        float reach = attic ? .1f : _plan.Layout is Layout.HalfBay or Layout.TwinBays or Layout.Round ? .92f : _plan.Layout == Layout.Balconies ? .5f : .14f;
        if (rana) reach = .1f;
        // The slab covers the bays and balconies below it.
        Block(side, -half - .06f, half + .06f, top - .03f, top + .13f, -deep - .08f, reach + .08f, bare ? Cement : _trim, bare ? Skin.Concrete : Skin.Plaster, HouseParts.Always);
        Block(side, -half + .1f, half - .1f, top + .1f, top + .15f, -deep + .1f, -.1f, Pick(Slab, new("9a6a50"), new("8f8a80")), Skin.Floor, HouseParts.Always);
        top += .13f;
        if (rana)
        {
            Put(Part.Cornice, side, 0, top - .2f, 0, w + .2f, 1, 1, _trim, _trim);
            for (int i = 0; i < (int)w; i++) Put(Part.Dentils, side, -w / 2 + (i + .5f) * w / (int)w, top - .29f, 0, w / (int)w, 1, 1, _trim, _trim, HouseParts.Near);
        }
        // Edge of the roof: balustrade, pierced blocks, plain wall or nothing yet.
        float wall = attic ? .35f : .92f;
        var kind = rana ? Part.Balusters : (_plan.Detail % 5) switch { 0 => Part.Jali, 1 => Part.Bars, 2 => Part.Balusters, _ => Part.Block };
        float line = reach > .4f ? reach : 0;
        float sides = line;
        if (!bare || _plan.Top == Roof.Tank)
        {
            if (kind == Part.Block || attic)
            {
                sides -= .13f;
                Block(side, -half, half, top, top + wall, line - .13f, line, _wall, _skin == Skin.Facing ? Skin.Facing : Skin.Plaster, HouseParts.Always);
                Block(side, -half - .04f, half + .04f, top + wall, top + wall + .08f, line - .17f, line + .05f, _trim, Skin.Plaster);
            }
            else Railing(side.Shift(0, top, 0), -half + .02f, half - .02f, line, kind, kind == Part.Bars ? Iron : _trim, false);
        }
        foreach (int e in new[] { -1, 1 })
            Block(side, e < 0 ? -half : half - .12f, e < 0 ? -half + .12f : half, top, top + (attic ? .35f : .8f), -deep, sides, _party, _partySkin, HouseParts.Always);
        Block(side, -half, half, top, top + (attic ? .35f : .8f), -deep, -deep + .12f, _party, _partySkin, HouseParts.Always);
        if (attic)
        {
            // Tanks go on the top slab, whatever else is up there.
            Tanks(side, R(-half * .4f, half * .4f), top, -deep * .55f, 0);
            if (_plan.Top == Roof.Dish) Put(Part.Dish, side, half * .6f, top, -deep * .3f, 1, 1, 1, new("d9d9d4"), Iron, HouseParts.Street);
            if (_plan.Top is Roof.Solar) Put(Part.Heater, side, -half * .3f, top + .02f, -deep * .3f, 1, 1, 1, new("d8dadb"), Iron, HouseParts.Street);
            return;
        }
        RoofLife(side, w, deep, top);
    }

    private void Tanks(in Side side, float x, float y, float z, float stand)
    {
        int n = _plan.Storeys > 4 ? 2 : 1;
        var paint = _plan.Detail % 6 == 0 ? new Color("2f62a0") : _plan.Detail % 6 == 1 ? new("c7c9c8") : new("1b1c1f");
        for (int i = 0; i < n; i++)
        {
            float dx = (i - (n - 1) * .5f) * 1.45f;
            if (stand > 0) Put(Part.Stand, side, x + dx, y + stand / 2, z, 1.35f, stand, 1.35f, Iron, Iron, HouseParts.Street);
            Put(Part.Tank, side, x + dx, y + stand + .68f, z, 1.25f, 1.36f, 1.25f, paint, paint, HouseParts.Always);
        }
    }

    private void RoofLife(in Side side, float w, float deep, float top)
    {
        float half = w / 2;
        int turn = _plan.Detail % 2 == 0 ? -1 : 1;
        bool stair = _plan.Top is not (Roof.Sheet or Roof.Extension);
        // The stair comes up inside a small room at one corner, tanks on its roof.
        float room = Min(w * .46f, 2.9f), rx = turn * (half - room / 2), rz = -deep + 1.7f;
        if (stair)
        {
            Block(side, rx - room / 2, rx + room / 2, top, top + 2.4f, rz - 1.6f, rz + 1.2f, _party, _partySkin, HouseParts.Always);
            Block(side, rx - room / 2 - .2f, rx + room / 2 + .2f, top + 2.4f, top + 2.54f, rz - 1.75f, rz + 1.55f, _trim, Skin.Plaster, HouseParts.Always);
            Put(Part.HouseDoor, side, rx - turn * room * .15f, top + 1.05f, rz + 1.38f, .85f, 2, 1, _party, _frame, HouseParts.Near);
            Tanks(side, rx, top + 2.54f, rz - .2f, _plan.Detail % 3 == 0 ? .9f : 0);
        }
        float x = -turn * w * .2f;
        switch (_plan.Top)
        {
            case Roof.Solar:
                Put(Part.Heater, side, x, top + .02f, -deep * .45f, 1, 1, 1, new("d8dadb"), Iron, HouseParts.Street);
                if (w > 7) Put(Part.Heater, side, x + turn * 2.3f, top + .02f, -deep * .45f, 1, 1, 1, new("d8dadb"), Iron, HouseParts.Street);
                break;
            case Roof.Dish:
                Put(Part.Dish, side, x, top, -deep * .3f, 1.3f, 1.3f, 1.3f, new("d9d9d4"), Iron, HouseParts.Street);
                break;
            case Roof.Garden:
                for (int i = 0; i < 3; i++) Put(Part.Pots, side, (i - 1) * w * .27f, top, -.45f, 1.3f, 1.3f, 1.3f, Clay, Garment(), HouseParts.Street);
                Put(Part.Vine, side, x, top + .85f, 0, 1.2f, 1.2f, 1.2f, Clay, Clay);
                Put(Part.Tulsi, side, x, top, -deep * .5f, 1, 1, 1, Clay, Clay, HouseParts.Near);
                break;
            case Roof.Terrace:
                Put(Part.Canopy, side, x, top + 1.25f, -deep * .36f, w * .5f, 2.5f, deep * .42f, SheetPaint(), Iron, HouseParts.Always);
                Put(Part.Tulsi, side, x - turn * w * .2f, top, -deep * .75f, 1, 1, 1, Clay, Clay, HouseParts.Near);
                break;
            case Roof.Sheet:
                // A light storey under sheet metal, half walled, waiting for a proper one.
                Block(side, -half + .15f, half - .15f, top, top + 1.7f, -deep + .15f, -deep * .42f, Raw, Skin.Brick, HouseParts.Always);
                Put(Part.Canopy, side, 0, top + 1.3f, -deep * .58f, w * .94f, 2.6f, deep * .8f, SheetPaint(), Iron, HouseParts.Always);
                Tanks(side, turn * half * .55f, top, -deep * .16f, .8f);
                break;
            case Roof.Extension:
                Unfinished(side, w, deep, top);
                break;
            case Roof.Tank:
                if (Chance(2)) Put(Part.Washing, side, x, top + 1.9f, -deep * .4f, 1.3f, 1, 1, Garment(), Garment(), HouseParts.Street);
                break;
        }
        if (_plan.Detail % 4 == 2) Put(Part.Aerial, side, x + turn * .6f, top, -deep * .7f, 1, 1, 1, Iron, Iron, HouseParts.Street);
    }

    // Columns left ready for a storey not yet paid for, some walls begun between them.
    private void Unfinished(in Side side, float w, float deep, float top)
    {
        float half = w / 2;
        for (int i = 0; i < 3; i++)
            for (int k = 0; k < 2; k++)
            {
                float x = (i - 1) * (half - .2f), z = k == 0 ? -.25f : -deep + .25f;
                bool raised = k == 1 || _plan.Detail % 3 == 0;
                if (raised) Block(side, x - .15f, x + .15f, top, top + 2.5f, z - .15f, z + .15f, Cement, Skin.Concrete, HouseParts.Always);
                Put(Part.Starters, side, x, raised ? top + 2.5f : top, z, 1, 1.35f, 1, Cement, Iron, HouseParts.Street);
            }
        float a = _plan.Detail % 2 == 0 ? -half + .1f : .1f, b = _plan.Detail % 2 == 0 ? -.1f : half - .1f;
        Block(side, a, b, top, top + R(.9f, 2.3f), -deep + .16f, -deep + .32f, Raw, Skin.Brick, HouseParts.Always);
        int e = _plan.Detail % 2 == 0 ? -1 : 1;
        Block(side, e * (half - .24f) - .08f, e * (half - .24f) + .08f, top, top + R(.7f, 1.7f), -deep + .3f, -deep * .35f, Raw, Skin.Brick, HouseParts.Always);
        Tanks(side, -e * half * .5f, top, -deep * .4f, _plan.Detail % 5 == 0 ? .9f : 0);
        if (Chance(2)) Put(Part.Washing, side, e * half * .2f, top + 1.8f, -.6f, 1.2f, 1, 1, Garment(), Garment(), HouseParts.Street);
    }

    // The open part of a roof beside the last rooms.
    private void Terrace(float middle, float y, float front, float back, float w)
    {
        var side = Front(middle, 0);
        float mid = (front + back) / 2;
        switch (_plan.Detail % 6)
        {
            case 0:
                Put(Part.Canopy, side, 0, y + 1.25f, mid + .4f, w * .85f, 2.5f, Min(3.6f, (front - back) * .5f), SheetPaint(), Iron, HouseParts.Always);
                break;
            case 1:
                Put(Part.Heater, side, 0, y, mid, 1, 1, 1, new("d8dadb"), Iron, HouseParts.Street);
                break;
            case 2:
                Put(Part.Washing, side, 0, y + 1.9f, front - .4f, 1.2f, 1, 1, Garment(), Garment(), HouseParts.Street);
                Put(Part.Pots, side, 0, y, front, 1.2f, 1.2f, 1.2f, Clay, Garment(), HouseParts.Near);
                break;
            case 3:
                Put(Part.Tulsi, side, 0, y, mid, 1, 1, 1, Clay, Clay, HouseParts.Near);
                Put(Part.Vine, side, 0, y + .95f, front + .4f, 1, 1, 1, Clay, Clay);
                break;
            case 4:
                for (int i = 0; i < 2; i++) Put(Part.Pots, side, (i - .5f) * w * .4f, y, front - .1f, 1.3f, 1.3f, 1.3f, Clay, Garment(), HouseParts.Street);
                break;
            default:
                Tanks(side, 0, y, back + .3f, .9f);
                break;
        }
    }
}
