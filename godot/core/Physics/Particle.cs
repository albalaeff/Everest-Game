using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Physics;

/// <summary>A particle as saves keep it: where it is, and where it was a sub-step before;
/// <c>[x, y, oldX, oldY]</c> in JSON.</summary>
[JsonConverter(typeof(ParticleSaveJson))]
public readonly record struct ParticleSave(double X, double Y, double OldX, double OldY);

/// <summary>
/// A point mass: a falling climber's body, or a point of a rope. Verlet integration keeps where it
/// is and where it was a sub-step ago, and the difference is its speed, so whatever moves it, the
/// ground or a rope, changes its speed too. It passes as a <see cref="Physics.Point"/> where a point
/// is asked for, as TypeScript's does.
/// </summary>
public sealed class Particle
{
    /// <summary>Nearer the surface than this, in metres, a point is on it, not in the ground: the
    /// engine's number, far below what a body moves in a sub-step and above what rounding leaves
    /// (#241).</summary>
    private const double OnTheSurface = 1e-9;

    private double _x;
    private double _y;
    private double _oldX;
    private double _oldY;

    /// <summary>A particle at a point, where it was a sub-step before too unless told otherwise:
    /// still.</summary>
    public Particle(double x, double y, double? oldX = null, double? oldY = null)
    {
        _x = x;
        _y = y;
        _oldX = oldX ?? x;
        _oldY = oldY ?? y;
    }

    public static Particle Load(ParticleSave save) => new(save.X, save.Y, save.OldX, save.OldY);

    public double X => _x;

    public double Y => _y;

    /// <summary>Where it was a sub-step ago.</summary>
    public double OldX => _oldX;

    public double OldY => _oldY;

    /// <summary>Where it is now and where it was a sub-step ago, as the ground or a wall leaves it.</summary>
    public void Set(double x, double y, double oldX, double oldY)
    {
        _x = x;
        _y = y;
        _oldX = oldX;
        _oldY = oldY;
    }

    /// <summary>Where it is, as a point.</summary>
    public static implicit operator Point(Particle particle) => new(particle._x, particle._y);

    public ParticleSave Save() => new(_x, _y, _oldX, _oldY);

    /// <summary>Its speed over the last sub-step, of <paramref name="seconds"/>, in metres a second.</summary>
    public double Speed(double seconds) => Moved() / seconds;

    /// <summary>How far it went in the last sub-step, in metres.</summary>
    public double Moved()
    {
        var x = _x - _oldX;
        var y = _y - _oldY;
        return Math.Sqrt(x * x + y * y);
    }

    /// <summary>Goes on at its speed, pulled down by <paramref name="gravity"/>, for a sub-step of
    /// <paramref name="seconds"/>.</summary>
    public void Integrate(double gravity, double seconds)
    {
        var (x, y) = (_x, _y);
        _x += x - _oldX;
        _y += y - _oldY - gravity * seconds * seconds;
        _oldX = x;
        _oldY = y;
    }

    public void Shift(double x, double y)
    {
        _x += x;
        _y += y;
    }

    /// <summary>How fast it's going into the ground it has gone into, over the last sub-step of
    /// <paramref name="seconds"/>, in m/s: its speed toward the surface's inside, nought along it, as
    /// down a wall's face, and nought out of the ground.</summary>
    public double Into(Terrain terrain, double seconds) => Landing(terrain, seconds).Speed;

    /// <summary>How it lands on the ground it has gone into (#241): its speed into it, as
    /// <see cref="Into"/> has it, and whether the ground pushes it back up more than across, which is
    /// ground it came down on, and not a wall's face it was thrown against. On the surface, or out
    /// of the ground, neither.</summary>
    public (double Speed, bool FromBelow) Landing(Terrain terrain, double seconds)
    {
        if (!terrain.Holds(this))
        {
            return (0, false);
        }
        var surface = terrain.Nearest(this);
        var outX = surface.X - _x;
        var outY = surface.Y - _y;
        var depth = Math.Sqrt(outX * outX + outY * outY);
        if (depth <= OnTheSurface)
        {
            return (0, false);
        }
        var along = ((_x - _oldX) * outX + (_y - _oldY) * outY) / depth;
        return (Math.Max(0, -along / seconds), outY >= Math.Abs(outX));
    }

    /// <summary>Puts it at a point, still: where a climber holding on has pulled themselves to.</summary>
    public void Place(double x, double y)
    {
        _x = x;
        _y = y;
        _oldX = x;
        _oldY = y;
    }

    /// <summary>
    /// Puts it back on the surface if it's gone into the ground, and lets friction take from its
    /// slide over the surface what Coulomb's law gives: up to <paramref name="friction"/> times the
    /// depth it was pushed out. On a slope that comes to gravity's pull down it less
    /// <paramref name="friction"/> times the push into it, and a slope gentle enough holds it still.
    /// Says whether it touched the ground.
    /// </summary>
    public bool Land(Terrain terrain, double friction)
    {
        if (!terrain.Holds(this))
        {
            return false;
        }
        var surface = terrain.Nearest(this);
        var outX = surface.X - _x;
        var outY = surface.Y - _y;
        var depth = Math.Sqrt(outX * outX + outY * outY);
        _x = surface.X;
        _y = surface.Y;
        if (depth == 0)
        {
            return true;
        }
        var acrossX = -outY / depth;
        var acrossY = outX / depth;
        var slide = (_x - _oldX) * acrossX + (_y - _oldY) * acrossY;
        var grip = friction * depth;
        var kept = Math.Abs(slide) <= grip ? 0 : slide > 0 ? slide - grip : slide + grip;
        _x += (kept - slide) * acrossX;
        _y += (kept - slide) * acrossY;
        return true;
    }
}

/// <summary>A <see cref="ParticleSave"/> as today's game writes it: <c>[x, y, oldX, oldY]</c>.</summary>
public sealed class ParticleSaveJson : JsonConverter<ParticleSave>
{
    public override ParticleSave Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var numbers = JsonSerializer.Deserialize<double[]>(ref reader, options);
        return numbers is [var x, var y, var oldX, var oldY]
            ? new ParticleSave(x, y, oldX, oldY)
            : throw new JsonException("A particle is [x, y, oldX, oldY]");
    }

    public override void Write(Utf8JsonWriter writer, ParticleSave value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.OldX);
        writer.WriteNumberValue(value.OldY);
        writer.WriteEndArray();
    }
}
