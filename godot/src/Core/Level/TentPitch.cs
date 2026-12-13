using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Level;

/// <summary>A tent standing in the world: where it stands on its pad, a tent by the stake at its
/// vestibule's point and a dome by its middle, and the way in from its door, about the vertical, as a
/// camera's yaw is: 0 looks up the valley.</summary>
public record Stood(Spot At, double Heading);

/// <summary>One of a camp's own tents, as the route pitches it: which, where along the ground its door
/// is, so a climber there goes in, where on the trail they stand at it, and whether it stands on Base
/// Camp's rubble or on snow.</summary>
public sealed record PitchedTent(string Camp, int Index, double Door, Spot Trail, Spot At, double Heading, bool Rubble)
    : Stood(At, Heading);

/// <summary>Another expedition's tent: its colour (sRGB, as <c>0xe6ad3f</c>), whether it's lit from
/// inside at night, and whether it's a big dome, a team's mess tent, rather than a climbers' tent.</summary>
public sealed record FarTent(Spot At, double Heading, int Colour, bool Lit, bool Big) : Stood(At, Heading);

/// <summary>What the pitch asks of the ground: how high it is at a point of the world, whether a
/// crevasse runs under it, and how much of it is the moraine's rubble.</summary>
public interface IPitchGround
{
    double HeightAt(double x, double z);

    bool Crevassed(double x, double z, double margin);

    double Rubble(double upValley, double x);
}

/// <summary>What the pitch asks of a tent's form (`TentForm`): how long its floor is from the stake at
/// its vestibule's point to its tail, and how wide it is, in metres.</summary>
public interface ITentFloor
{
    double Span { get; }

    double Width { get; }
}

/// <summary>A tent's floor from the knowledge base's sizes, as today's <c>TentForm</c> reckons it.</summary>
public sealed record TentFloor(double Span, double Width) : ITentFloor
{
    public static TentFloor Of(TentSizes sizes) => new(sizes.Vestibule + sizes.Length + sizes.Tail, sizes.Width);
}

/// <summary>
/// Where the camps' tents stand in 3D (#314; `TentPitch` in src/rendering3d/tent-pitch.ts). The physics
/// knows a tent by where its door is along the ground, and a climber within reach of it goes in; the 2D
/// picture draws the tent lying along the ground from there. In 3D a tent stands beside the trail, on
/// its left, off the side the ropes run on, its vestibule's point a step past the trodden trail's edge
/// and its door facing it, so a climber at the door turns to it, kneels and crawls in. Base Camp has
/// its big dome beside its own tents, down the valley from them, and both camps have other
/// expeditions' tents round them, in clusters of a team's colour, some with a mess dome, clear of the
/// trail, the crevasses and each other: seeded by the level, so the same camp stands on every machine.
/// Each tent's ground is levelled for it (<see cref="Pad"/>). Pure.
/// </summary>
public sealed class TentPitch
{
    /// <summary>Half the trodden trail's width, and how far past its edge a tent's vestibule's stake
    /// stands, in metres.</summary>
    public const double TrailHalf = 1.2;
    public const double Off = 0.45;

    /// <summary>How much wider and longer than the fly a tent's pad is, in metres, each side.</summary>
    private const double PadMargin = 0.12;

    /// <summary>Base Camp's big dome: how far apart it stands from the first tent, past their guy lines.</summary>
    private const double DomeApart = 1.1;

    /// <summary>The other expeditions: at Base Camp and higher, how many teams, how far up and down the
    /// valley from the camp they stand, and how far to either side; how near the trail and each other a
    /// tent may stand; and the share lit at night, the 2D picture's.</summary>
    private static readonly (int Teams, double From, double To, double SideFrom, double SideTo) FarBase = (8, -62, 14, 7, 46);
    private static readonly (int Teams, double From, double To, double SideFrom, double SideTo) FarHigher = (3, -20, 26, 7, 26);
    private const double FarTrail = 6.5;
    private const double FarApart = 3.2;
    private const double FarLit = 0.55;
    private const double FarWidth = 140;

    /// <summary>The other expeditions' colours, and a tent's own, as the 2D picture paints them
    /// (`Palette.FAR_TENTS`, `Palette.TENT`).</summary>
    private static readonly int[] FarColours = [0xe6ad3f, 0xdf6b32, 0xc9443a, 0x3f9488, 0x4a78c9];
    private const int TentColour = 0xf0b23a;

    private readonly Trail _trail;
    private readonly ITentFloor _form;
    private readonly IPitchGround _ground;
    private readonly double _domeWidth;

    /// <param name="domeWidth">How wide Base Camp's big dome is across.</param>
    public TentPitch(
        Terrain terrain,
        Trail trail,
        IReadOnlyList<Camp> camps,
        ITentFloor form,
        IPitchGround ground,
        double seed,
        double domeWidth)
    {
        _trail = trail;
        _form = form;
        _ground = ground;
        _domeWidth = domeWidth;
        Tents = [.. camps.SelectMany(camp =>
            (camp.Tents ?? []).Select((pitched, index) => Own(terrain, camp, pitched.Door, index)))];
        var base_ = camps.FirstOrDefault(camp => camp.Id == "base-camp");
        Dome = base_ is null ? null : BigDome(terrain, base_);
        var taken = new List<Spot>(Tents.Select(tent => Middle(tent, form.Span)));
        if (Dome is not null)
        {
            taken.Add(Dome.At);
        }
        Far = [.. camps.SelectMany(camp => Others(terrain, camp, seed, taken))];
        var pads = new List<Pad>(Tents.Select(tent => PadOf(tent, form.Span / 2, form.Width / 2, tent.At.Y)));
        if (Dome is not null)
        {
            pads.Add(Round(Dome, _domeWidth / 2));
        }
        pads.AddRange(Far.Select(tent => tent.Big ? Round(tent, _domeWidth / 2) : FarPad(tent)));
        Pads = pads;
    }

    public IReadOnlyList<PitchedTent> Tents { get; }

    public Stood? Dome { get; }

    public IReadOnlyList<FarTent> Far { get; }

    public IReadOnlyList<Pad> Pads { get; }

    /// <summary>A camp's tent, by which it is of its camp's.</summary>
    public PitchedTent? Tent(string camp, int index) =>
        Tents.FirstOrDefault(tent => tent.Camp == camp && tent.Index == index);

    /// <summary>The way into a tent, as a unit step on the ground: where a heading looks.</summary>
    public static (double X, double Z) Inward(double heading) => (-Math.Sin(heading), -Math.Cos(heading));

    private PitchedTent Own(Terrain terrain, Camp camp, double door, int index)
    {
        var point = terrain.Point(door);
        var onTrail = _trail.Place(point);
        var up = _trail.Heading(point.X);
        // To the left of the way up the route, a quarter turn from it.
        var heading = up + Math.PI / 2;
        var left = Inward(heading);
        const double outward = TrailHalf + Off;
        var at = new Spot(onTrail.X + left.X * outward, point.Y, onTrail.Z + left.Z * outward);
        return new PitchedTent(camp.Id, index, door, onTrail, at, heading, _ground.Rubble(-at.Z, at.X) > 0.5);
    }

    /// <summary>Base Camp's big dome: on its own tents' side, down the valley from the first of them, its
    /// door to the trail as theirs are.</summary>
    private Stood? BigDome(Terrain terrain, Camp camp)
    {
        var first = Tents.FirstOrDefault(tent => tent.Camp == camp.Id);
        if (first is null)
        {
            return null;
        }
        var radius = _domeWidth / 2;
        var along = first.Door - (_form.Width / 2 + DomeApart + radius);
        var point = terrain.Point(Math.Max(along, 0));
        var x = along < 0 ? along : point.X;
        var onTrail = _trail.Place(new Point(x, point.Y));
        var heading = _trail.Heading(x) + Math.PI / 2;
        var left = Inward(heading);
        var outward = TrailHalf + Off + radius;
        return new Stood(new Spot(onTrail.X + left.X * outward, point.Y, onTrail.Z + left.Z * outward), heading);
    }

    /// <summary>The other expeditions' tents round a camp: teams of a colour each, a row of tents facing
    /// the same way, and with some a mess dome.</summary>
    private List<FarTent> Others(Terrain terrain, Camp camp, double seed, List<Spot> taken)
    {
        var isBase = camp.Id == "base-camp";
        var spread = isBase ? FarBase : FarHigher;
        var chance = SeededRandom.FromSeed(seed * 31 + camp.Id.Length * 7919 + JsMath.Round(camp.From));
        double Random(double low, double high) => low + chance.Fraction() * (high - low);
        var middle = terrain.Point((camp.From + camp.To) / 2).X;
        var tents = new List<FarTent>();
        for (var team = 0; team < spread.Teams; team++)
        {
            var upValley = middle + Random(spread.From, spread.To);
            var side = (chance.Fraction() < 0.5 ? -1 : 1) * Random(spread.SideFrom, spread.SideTo);
            var centre = _trail.Aside(upValley) + side;
            var pick = (int)Math.Floor(chance.Fraction() * FarColours.Length);
            var colour = pick < FarColours.Length ? FarColours[pick] : TentColour;
            // A team's tents in a row along the valley, their doors to the trail's side.
            var facing = side < 0 ? -Math.PI / 2 : Math.PI / 2;
            var count = isBase
                ? 3 + (int)Math.Floor(chance.Fraction() * 3)
                : 2 + (int)Math.Floor(chance.Fraction() * 2);
            var mess = isBase && chance.Fraction() < 0.6;
            for (var place = 0; place < count + (mess ? 1 : 0); place++)
            {
                var big = mess && place == count;
                var along = upValley + (place - count / 2.0) * (_form.Width + 1.4) + (big ? 2 : 0);
                var x = centre + Random(-0.6, 0.6) + (big ? JsMath.Sign(side) * 3 : 0);
                var z = -along;
                var heading = facing + _trail.Heading(along) + Random(-0.35, 0.35);
                var fits = Math.Abs(x - _trail.Aside(along)) > FarTrail
                    && Math.Abs(x) < FarWidth
                    && !_ground.Crevassed(x, z, 3)
                    && taken.All(other => V8.Hypot(other.X - x, other.Z - z) > FarApart + (big ? 2 : 0));
                if (!fits)
                {
                    continue;
                }
                // The stake at its vestibule's point, half its length back from its middle.
                var into = Inward(heading);
                var half = big ? 0 : _form.Span / 2;
                var at = new Spot(x - into.X * half, _ground.HeightAt(x, z), z - into.Z * half);
                taken.Add(new Spot(x, at.Y, z));
                tents.Add(new FarTent(at, heading, colour, chance.Fraction() < FarLit, big));
            }
        }
        return tents;
    }

    /// <summary>The middle of a tent's floor in the world, <paramref name="span"/> long from its stake.</summary>
    private static Spot Middle(Stood tent, double span)
    {
        var into = Inward(tent.Heading);
        return new Spot(tent.At.X + into.X * span / 2, tent.At.Y, tent.At.Z + into.Z * span / 2);
    }

    /// <summary>The level ground a tent stands on: its fly's ground and a little more round it.</summary>
    private static Pad PadOf(Stood tent, double @long, double wide, double y)
    {
        var middle = Middle(tent, 2 * @long);
        return new Pad(middle.X, middle.Z, tent.Heading, @long + PadMargin, wide + PadMargin, y);
    }

    private Pad FarPad(FarTent tent) => PadOf(tent, _form.Span / 2, _form.Width / 2, tent.At.Y);

    /// <summary>A round dome's ground, its middle where it stands.</summary>
    private static Pad Round(Stood tent, double radius) =>
        new(tent.At.X, tent.At.Z, tent.Heading, radius + PadMargin, radius + PadMargin, tent.At.Y);
}
