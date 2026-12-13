using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Camps;

/// <summary>
/// A solid thing made of simple pieces, each in its own colour, joined into one mesh (#454): today's
/// <c>Solid</c> as the camps use it, with <see cref="Solid"/>'s balls, boxes, tubes and rings
/// (#403), and what the tents add to them: a down limb turned on a lathe (a sleeping bag, a sock),
/// a piece of any shape made elsewhere (a tube along a curve, a bank of snow), and another solid's
/// pieces moved into place (an axe stuck in the ground).
/// </summary>
public sealed class CampSolid
{
    private readonly List<Geometry> _pieces = [];

    public CampSolid Ball(int colour, Placing placing, int detail = 12) => Take(new Solid().Ball(colour, placing, detail));

    public CampSolid Box(int colour, Placing placing) => Take(new Solid().Box(colour, placing));

    public CampSolid Tube(int colour, Placing placing, double taper = 1, int sides = 10) => Take(new Solid().Tube(colour, placing, taper, sides));

    public CampSolid Ring(int colour, Placing placing, double cord = 0.1, int round = 18) => Take(new Solid().Ring(colour, placing, cord, round));

    /// <summary>A limb of a down suit, hanging from the origin: <paramref name="length"/> long,
    /// <paramref name="top"/> thick at the joint and <paramref name="bottom"/> at its end, quilted
    /// into <paramref name="baffles"/> of down, pinched at each seam.</summary>
    public CampSolid Limb(int colour, double length, double top, double bottom, int baffles, Placing? placing = null)
    {
        var profile = new List<(double X, double Y)> { (0, 0) };
        var steps = baffles * 6;
        for (var step = 0; step <= steps; step++)
        {
            var share = (double)step / steps;
            var seam = 1 - 0.09 * Math.Pow(Math.Abs(Math.Cos(Math.PI * baffles * share)), 10);
            var swell = 1 + 0.06 * Math.Sin(Math.PI * share);
            profile.Add(((top + (bottom - top) * share) * seam * swell, -length * share));
        }
        profile.Add((0, -length));
        // Turned about the vertical with its outline given top down: its faces look outwards.
        profile.Reverse();
        // three.js keeps a Vector2's numbers in double precision until they're laid in the mesh.
        return Add(Shapes.Lathe(profile, 12), colour, placing ?? new Placing());
    }

    /// <summary>A piece of any shape, made elsewhere: a tube along a curve, a sheet of cloth.</summary>
    public CampSolid Piece(Geometry geometry, int colour, Placing? placing = null) => Add(geometry, colour, placing ?? new Placing());

    /// <summary>Another solid's pieces, in their own colours, moved by <paramref name="place"/>.</summary>
    public CampSolid Merged(CampSolid other, Affine place)
    {
        var geometry = other.Build();
        geometry.Apply(place);
        _pieces.Add(geometry);
        return this;
    }

    /// <summary>The pieces as one mesh's geometry, each point with its piece's colour.</summary>
    public Geometry Build() => Geometry.Merge(_pieces);

    private CampSolid Take(Solid solid)
    {
        _pieces.Add(solid.Build());
        return this;
    }

    private CampSolid Add(Geometry geometry, int colour, Placing placing)
    {
        var turn = placing.Turn ?? V3.Zero;
        var place = Affine.Compose(placing.At ?? V3.Zero, Quat.FromEuler(turn.X, turn.Y, turn.Z), placing.Size ?? V3.One);
        geometry.Remove(Geometry.Uv);
        geometry.Apply(place);
        var linear = Colours.Linear(colour);
        geometry.Set("aColor", Channel.Filled(geometry.Count, (float)linear.X, (float)linear.Y, (float)linear.Z));
        _pieces.Add(geometry);
        return this;
    }
}
