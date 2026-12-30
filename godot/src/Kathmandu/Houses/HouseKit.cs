using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Houses;

/// <summary>An open shop under a house: the middle of its step, which way it looks, and what it sells in which look.</summary>
/// <param name="Outside">How far the posts of its door stand out from the wall, if it hangs goods there, and below zero if not.</param>
internal readonly record struct ShopFront(Vector3 At, float Yaw, float Width, int Trade, int Look, bool Glazed, float Outside = -1, bool Awning = false);

/// <summary>Puts one house together from a plan. The origin is at pavement level on the plot's front line and +Z is out over
/// the lane, so the walk-in shops below keep their rooms whatever stands on them.</summary>
internal sealed partial class HouseKit
{
    /// <summary>The first floor's level, above every shop.</summary>
    internal const float First = 3.18f;
    // Windows stand in the thickness of this skin, in front of the solid body.
    private const float Skinned = .25f;
    // No two faces that show may share a plane, or they flicker as you walk by (docs/kathmandu-houses.md). The front and back
    // walls own a house's corners, its side walls stand between them, and whatever is fixed on a wall stops this short of its end.
    // The depth buffer tells 4 cm apart at 170 metres, where the last of them are drawn, so no layer over another is thinner.
    private const float Tuck = .05f;
    // Where the ground floor's walls end and the first floor's begin, inside its slab.
    private const float Deck = First - .06f;

    // One storey's outline: its left and right ends, and how far its front and back stand out from the plot's front line.
    private readonly record struct Storey(float Y, float High, float Left, float Right, float Front, float Back)
    {
        internal float Wide => Right - Left;
        internal float Middle => (Left + Right) / 2;
        internal float Top => Y + High;
    }

    // The foot of a storey's walls.
    private float Foot(int storey) => storey == 0 ? Deck : _storeys[storey].Y;

    // One side of the house: x runs to the right along it, y up, z outwards.
    private readonly record struct Side(Vector3 Origin, Basis Turn)
    {
        internal Vector3 At(float x, float y, float z) => Origin + Turn * new Vector3(x, y, z);
        internal Side Shift(float x, float y, float z) => this with { Origin = At(x, y, z) };
    }

    // An opening, and how many of the part stand side by side in it.
    private readonly record struct Hole(float Sill, float High, Part Part, int Times = 1);

    private readonly HouseParts _parts;
    private readonly StreetMesh _mesh;
    private readonly CityArchitecture _plan;
    private readonly float _width, _depth, _seed;
    private readonly bool _street;
    private readonly Side _front;
    private readonly Random _random;
    private readonly List<Storey> _storeys = [];
    private readonly Color _wall, _trim, _frame, _party;
    private readonly Skin _skin, _partySkin;
    private static readonly Color Cement = new("aaa399"), Slab = new("b9b3a7"), Iron = new("3b3d3d"), Clay = new("a8593a"), Raw = new("a8674c");

    internal float Height => _storeys.Count == 0 ? First : _storeys[^1].Top;
    /// <summary>How far the lowest slab reaches over the pavement. Shop boards hang from its edge.</summary>
    internal float Lip { get; }
    /// <summary>Height up to which the houses beside this one hide its left and right walls.</summary>
    internal float LeftCover { get; set; }
    internal float RightCover { get; set; }
    /// <summary>Whether that wall looks onto open ground wide enough to be worth windows.</summary>
    internal bool LeftOpen { get; set; }
    internal bool RightOpen { get; set; }
    /// <summary>A tiled eave runs over the shops and their boards stay below it.</summary>
    internal bool Eaved { get; init; }
    /// <summary>The front garden behind a compound wall, for a villa that has one.</summary>
    internal float Garden { get; init; }
    /// <summary>The ends of the plot that wall encloses, measured from the middle of the house.</summary>
    internal (float Left, float Right) Fence { get; init; }
    internal Vector3 Origin => _front.Origin;
    internal Vector3 Centre => _front.At(0, 0, -_depth / 2);
    /// <summary>The ground this house and its garden take up.</summary>
    internal Lot Ground(int block)
    {
        var (left, right) = Garden > 0 ? Fence : (-_width / 2, _width / 2);
        var middle = _front.At((left + right) / 2, 0, (Garden - _depth) / 2);
        return new(middle.X, middle.Z, (right - left) / 2, (Garden + _depth) / 2, _front.Turn.GetEuler().Y, block);
    }
    /// <summary>A point just off the left (-1) or right (1) wall, at a share of the depth.</summary>
    internal Vector3 Beside(int side, float share, float off = .4f) => _front.At(side * (_width / 2 + off), 0, -_depth * share);
    /// <summary>The level up to which this house fills the air over a point, or minus infinity where it doesn't stand.</summary>
    internal float Over(Vector3 p)
    {
        var at = (p - _front.Origin) * _front.Turn;
        float top = _plan.Crown != Crown.Level && _storeys.Count > 1 ? _storeys[^2].Top : Height;
        return Abs(at.X) < _width / 2 && at.Z < 0 && at.Z > -_depth ? _front.Origin.Y + top : float.NegativeInfinity;
    }
    internal Vector3 At(float x, float y, float z) => _front.At(x, y, z);
    /// <summary>Where a service wire comes in: over the first-floor windows, a share of the way along the front.</summary>
    internal Vector3 Eave(float share)
    {
        var s = _storeys[Math.Min(1, _storeys.Count - 1)];
        return _front.At(s.Left + s.Wide * share, s.Y + .24f, s.Front + .03f);
    }
    /// <summary>The open shops on its ground floor.</summary>
    internal List<ShopFront> Fronts { get; } = [];
    /// <summary>What its people have left standing at the front wall.</summary>
    internal List<ParkedBike> Bikes { get; } = [];
    internal float Width => _width;
    internal float Depth => _depth;
    internal bool Street => _street;
    internal CityArchitecture Plan => _plan;
    internal Elevation StreetFront => _square == null ? _elevation : Elevation.Original;
    private readonly Elevation _elevation;

    /// <param name="street">Stands on a street, with everything that hangs on such a front.</param>
    internal HouseKit(HouseParts parts, StreetMesh mesh, CityArchitecture plan, Vector3 origin,
        float width, float depth, float yaw, bool street)
    {
        (_parts, _mesh, _width, _depth, _street) = (parts, mesh, width, depth, street);
        if (!street)
            plan = plan with { Jetty = Min(plan.Jetty, .3f), Step = 0 };
        _plan = plan;
        _elevation = plan.FrontAt(width);
        _front = new(origin, new Basis(Vector3.Up, yaw));
        _random = new Random(plan.Detail * 31 + (int)(width * 100));
        _seed = _random.NextSingle();
        (_wall, _trim, _frame) = (new(plan.Wall), new(plan.Trim), new(plan.Frame));
        _skin = plan.Style switch
        {
            Facade.Lattice or Facade.Brickwork => Skin.Facing,
            Facade.Frame => Skin.Brick,
            _ => plan.Glazed ? Skin.Ceramic : Skin.Plaster
        };
        (_party, _partySkin) = plan.Flank switch
        {
            Flank.Raw => (Raw, Skin.Brick),
            Flank.Cement => (Slab, Skin.Plaster),
            _ => (_wall, _skin == Skin.Ceramic ? Skin.Plaster : _skin)
        };
        Rise();
        Lip = plan.Style is Facade.Lattice or Facade.Shutters ? .45f : Max(.45f, _storeys[0].Front + Reach(0));
    }

    private float R(float min, float max) => float.Lerp(min, max, _random.NextSingle());
    private bool Chance(int oneIn) => _random.Next(oneIn) == 0;
    private T Pick<T>(params T[] from) => from[_random.Next(from.Length)];

    /// <summary>What stands forward of this storey's own wall: a room's bay or a balcony.</summary>
    private float Reach(int storey) => _plan.Layout switch
    {
        Layout.HalfBay or Layout.TwinBays or Layout.Round => .92f,
        Layout.Balconies => storey == 0 ? .95f - _storeys[0].Front : .95f,
        _ => 0
    };

    private void Rise()
    {
        float half = _width / 2;
        for (int i = 0; i < _plan.Storeys - 1; i++)
        {
            // Wires pass at five to seven metres, clear of the lower floors. Higher ones may lean further.
            float front = Min(i == 0 ? .92f : 1.3f, _plan.Jetty + _plan.Step * i);
            var s = new Storey(First + i * _plan.Course, _plan.Course, -half, half, front, -_depth);
            if (i == _plan.Storeys - 2 && i > 0)
            {
                float share = _width * (.56f + .04f * (_plan.Detail % 4));
                s = _plan.Crown switch
                {
                    Crown.Terrace => s with { Front = front - _plan.Recess, High = 2.7f },
                    Crown.Left => s with { Right = -half + share, Front = front - .4f, High = 2.7f },
                    Crown.Right => s with { Left = half - share, Front = front - .4f, High = 2.7f },
                    _ => s
                };
            }
            _storeys.Add(s);
        }
    }

    // Placing. The seed picks a window's curtains, its lights and a wall's age.
    private void Put(Part part, in Side s, float x, float y, float z, float w, float h, float d, Color first, Color second,
        int reach = HouseParts.Street, float shade = 1, Skin skin = Skin.Plaster, float? seed = null) =>
        _parts.Add(part, s.At(x, y, z), new(w, h, d), s.Turn, first, second, Seen(reach), seed ?? _seed, shade, skin);

    // Down a back lane nothing shows as far as it does along a street.
    private int Seen(int reach) => _street || reach != HouseParts.Street ? reach : HouseParts.Near;

    private void Block(in Side s, float x0, float x1, float y0, float y1, float z0, float z1, Color paint, Skin skin,
        int reach = HouseParts.Street, float shade = 1)
    {
        if (x1 - x0 < .01f || y1 - y0 < .01f) return;
        Put(Part.Block, s, (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, x1 - x0, y1 - y0, z1 - z0, paint, paint, reach, shade, skin);
    }

    // The sides, with z = 0 on the wall's face and x measured from the middle of the storey's own wall.
    private Side Front(float middle, float z) => _front.Shift(middle, 0, z);
    private Side Right(float x, float middle) => new(_front.At(x, 0, middle), _front.Turn * new Basis(Vector3.Up, PI / 2));
    private Side Left(float x, float middle) => new(_front.At(x, 0, middle), _front.Turn * new Basis(Vector3.Up, -PI / 2));
    private Side Back(float middle, float z) => new(_front.At(middle, 0, z), _front.Turn * new Basis(Vector3.Up, PI));

    /// <summary>A solid body, drawn at any distance. Its far-off windows are painted by the shader.</summary>
    private void Body(float left, float right, float low, float top, float front, float back, int bays, bool sides, bool rear, Color? paint = null, Skin? skin = null)
    {
        var centre = _front.At((left + right) / 2, (low + top) / 2, (front + back) / 2);
        var size = new Vector3(right - left, top - low, front - back);
        int faces = (bays > 0 ? 1 : 0) + (sides ? 2 : 0) + (rear ? 4 : 0);
        _parts.Add(Part.Shell, centre, size, _front.Turn, paint ?? _wall, _frame, HouseParts.Always, _plan.Course, _street ? 1 : .9f,
            skin ?? _skin, Math.Max(bays, faces > 0 ? 2 : 0) + 8 * faces);
        _mesh.Occlude(centre, size, _front.Turn.GetEuler().Y);
    }

    private void Solid(float left, float right, float low, float top, float front, float back) =>
        _mesh.Wall(_front.At((left + right) / 2, (low + top) / 2, (front + back) / 2), new(right - left, top - low, front - back), _front.Turn.GetEuler().Y);

    /// <summary>A wall with holes in it: full-height piers, and a panel below, between and above the openings of each column.</summary>
    private void Wall(in Side s, float x0, float x1, float y0, float y1, Color paint, Skin skin, ReadOnlySpan<(float X, float W, Hole[] Holes)> columns, float shade = 1)
    {
        float edge = x0;
        foreach (var (x, w, holes) in columns)
        {
            Block(s, edge, x - w / 2, y0, y1, -Skinned, 0, paint, skin, shade: shade);
            float foot = y0;
            foreach (var hole in holes)
            {
                Block(s, x - w / 2, x + w / 2, foot, hole.Sill, -Skinned, 0, paint, skin);
                foot = hole.Sill + hole.High;
                for (int i = 0; i < hole.Times; i++)
                    Put(hole.Part, s, x + ((i + .5f) / hole.Times - .5f) * w, hole.Sill + hole.High / 2, 0, w / hole.Times, hole.High, 1, paint, _frame, HouseParts.Street, 1, skin, _random.NextSingle());
            }
            Block(s, x - w / 2, x + w / 2, foot, y1, -Skinned, 0, paint, skin, shade: shade);
            edge = x + w / 2;
        }
        Block(s, edge, x1, y0, y1, -Skinned, 0, paint, skin, shade: shade);
    }

    /// <param name="store">A room to walk into, built by the shop itself, takes the ground floor.</param>
    /// <param name="shopped">The ground floor's front is already dressed by a trader's display.</param>
    internal void Build(bool store, bool shopped = false)
    {
        if (_square is not null) { Square(_square); return; }
        if (!store) GroundBody(shopped);
        for (int i = 0; i < _storeys.Count; i++)
        {
            // Storeys with the same outline share a body.
            int last = i;
            while (last + 1 < _storeys.Count && _storeys[last + 1] is var next && next.Left == _storeys[i].Left && next.Right == _storeys[i].Right &&
                next.Front == _storeys[i].Front) last++;
            var s = _storeys[i];
            float top = _storeys[last].Top;
            bool openLeft = LeftCover < top - 1.2f, openRight = RightCover < top - 1.2f;
            float inset = Skinned;
            // Keep the solid body behind the skin of each wall that has windows of its own.
            Body(s.Left + (openLeft ? inset : 0), s.Right - (openRight ? inset : 0), Foot(i), top, s.Front - inset, s.Back + inset,
                _plan.Bays, true, true);
            Solid(s.Left, s.Right, Foot(i), top, s.Front, s.Back);
            Flanks(i, last, openLeft, openRight);
            Rear(i, last);
            for (int j = i; j <= last; j++) Dress(j);
            i = last;
        }
        Cap();
        if (_street) Services(store || shopped);
    }

    // The walls to the neighbours. Where a lower house stands, only what rises above it is finished.
    private void Flanks(int first, int last, bool openLeft, bool openRight)
    {
        var s = _storeys[first];
        float top = _storeys[last].Top, deep = s.Front - s.Back;
        foreach (int end in new[] { -1, 1 })
        {
            if (!(end < 0 ? openLeft : openRight)) continue;
            float cover = end < 0 ? LeftCover : RightCover;
            var side = end < 0 ? Left(s.Left, (s.Front + s.Back) / 2) : Right(s.Right, (s.Front + s.Back) / 2);
            // A corner house shows a second front. A party wall gets a window or two where light can be stolen.
            bool corner = cover < First && (_plan.Flank != Flank.Raw || (end < 0 ? LeftOpen : RightOpen));
            int n = corner ? Math.Max(deep > 4.6f ? 2 : 1, (int)Round(deep / 3.2f)) : deep > 7 ? 2 : 1;
            var columns = new (float, float, Hole[])[n];
            for (int k = 0; k < n; k++)
            {
                bool vent = !corner && k == n - 1;
                float w = vent ? .62f : _plan.Style == Facade.Lattice ? .85f : corner ? 1.3f : 1.05f;
                float x = ((k + .5f) / n - .5f) * (deep - .8f) + (corner ? 0 : (k == 0 ? -.35f : .3f));
                var holes = new List<Hole>();
                for (int j = first; j <= last; j++)
                {
                    float y = _storeys[j].Y;
                    if (y + .8f < cover || !corner && !vent && (j + _plan.Detail) % 3 == 0) continue;
                    holes.Add(vent ? new(y + 1.75f, .55f, Part.Vent) : new(y + .95f, _plan.Style == Facade.Lattice ? .95f : 1.25f, Sash(false)));
                }
                columns[k] = (x, w, [.. holes]);
            }
            Wall(side, Skinned - deep / 2, deep / 2 - Skinned, Foot(first), top, _party, _partySkin, columns);
            if (_plan.Flank != Flank.Raw && _plan.Style != Facade.Frame) continue;
            // The frame that carries it all: posts and slab edges, a finger proud of the bricks between them.
            float edge = deep / 2 - Tuck;
            foreach (float x in new[] { .15f - edge, 0, edge - .15f })
                Block(side, x - .15f, x + .15f, Foot(first), top - .01f, -.02f, .04f, Cement, Skin.Concrete);
            for (int j = first; j <= last; j++)
                Block(side, -edge, edge, _storeys[j].Y - .16f, _storeys[j].Y + .16f, -.02f, .055f, Cement, Skin.Concrete);
        }
    }

    private void Rear(int first, int last)
    {
        var s = _storeys[first];
        float top = _storeys[last].Top, w = s.Wide;
        var side = Back(s.Middle, s.Back);
        int n = Math.Max(2, (int)Round(w / 3));
        var columns = new (float, float, Hole[])[n];
        // Kitchens and bathrooms at the back: a door to a service balcony, a window, small vents beside the pipes.
        int door = _random.Next(n);
        for (int k = 0; k < n; k++)
        {
            var holes = new Hole[last - first + 1];
            bool vent = k == (door + 1) % n && n > 2;
            for (int j = 0; j < holes.Length; j++)
            {
                float y = _storeys[first + j].Y;
                holes[j] = vent ? new(y + 1.7f, .6f, Part.Vent) : _plan.Style == Facade.Lattice ? new(y + .85f, 1, Part.Lattice) :
                    k == door && _plan.Style != Facade.Curtain ? new(y + .02f, 2.15f, Part.BalconyDoor) : new(y + .95f, 1.25f, Sash(false));
            }
            float x = ((k + .5f) / n - .5f) * w;
            float wide = vent ? .6f : k == door && _plan.Style is not (Facade.Lattice or Facade.Curtain) ? 1.7f : _plan.Style == Facade.Lattice ? .9f : 1.3f;
            columns[k] = (x, Min(wide, w / n - .3f), holes);
        }
        var paint = _plan.Flank == Flank.Raw ? Raw : _wall;
        Wall(side, -w / 2, w / 2, Foot(first), top, paint, _plan.Flank == Flank.Raw ? Skin.Brick : _skin, columns);
        for (int j = first; j <= last; j++)
        {
            float y = _storeys[j].Y;
            if (_plan.Style != Facade.Lattice)
                Block(side, Tuck - w / 2, w / 2 - Tuck, y - .14f, y + .06f, -.05f, .05f, Cement, Skin.Concrete);
            if (_plan.Style is Facade.Lattice or Facade.Curtain) continue;
            float x = columns[door].Item1;
            Block(side, x - 1.15f, x + 1.15f, y - .13f, y - .01f, 0, .95f, Slab, Skin.Concrete);
            Railing(side.Shift(0, y, 0), x - 1.15f, x + 1.15f, .9f, _plan.Rail == 2 ? Part.Jali : Part.Bars, _plan.Rail == 2 ? Slab : Iron);
            if ((j + _plan.Detail) % 3 == 0)
                Put(Part.Washing, side, x, y + 2.15f, .7f, 1, 1, 1, Garment(), Garment(), HouseParts.Near);
        }
        if (_plan.Style == Facade.Lattice) return;
        // The waste pipe runs down beside the bathrooms, or at the corner where the yard door is in its way.
        float pipe = columns[(door + 1) % n].Item1 + .62f, yard = (_plan.Detail % 2 - .5f) * w / 2;
        if (Abs(pipe - yard) < .95f || Abs(pipe + yard) < .75f) pipe = Math.Sign(pipe) * (w / 2 - .24f);
        float foot = first == 0 ? First - 3 : Foot(first);
        if (Abs(pipe) < w / 2 - .2f)
            Put(Part.Downpipe, side, pipe, (foot + top) / 2, 0, 1, top - foot, 1, Pick(Slab, Iron, new Color("c9c6bd")), Iron, HouseParts.Near);
    }

    private Color Garment() => Pick(new Color("a3232c"), new("d79a24"), new("1f5f7a"), new("7a2358"), new("3f7a4a"), new("d8d0c0"), new("c98aa0"), new("5a6f8c"));

    private void Railing(in Side s, float x0, float x1, float z, Part part, Color paint, bool returns = true, float high = .98f)
    {
        float w = x1 - x0;
        int n = Math.Max(1, (int)Round(w));
        for (int i = 0; i < n; i++)
            Put(part, s, x0 + (i + .5f) * w / n, 0, z - .06f, w / n, high, 1, paint, _frame, HouseParts.Street);
        if (!returns || z < .35f) return;
        foreach (int e in new[] { -1, 1 })
        {
            var turn = s.Turn * new Basis(Vector3.Up, e * PI / 2);
            _parts.Add(part, s.At(e < 0 ? x0 + .05f : x1 - .05f, 0, z / 2 - .03f), new(z - .06f, high, 1), turn, paint, _frame, Seen(HouseParts.Street), _seed);
        }
    }

    private Part Sash(bool main) => (main ? _plan.Opening : _plan.Opening is Opening.Arch or Opening.French or
        Opening.Leaves or Opening.Shuttered ? Opening.Casement : _plan.Opening) switch
    {
        Opening.Slider => Part.Slider,
        Opening.Leaves => Part.Leaves,
        Opening.Grille => Part.Grille,
        Opening.Arch => Part.Arch,
        Opening.French => Part.French,
        Opening.Shuttered => Part.Shuttered,
        Opening.Lattice => Part.Lattice,
        _ => Part.Casement
    };
}
