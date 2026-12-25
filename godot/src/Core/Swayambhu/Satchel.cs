using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Swayambhu.Monkeys;

namespace Everest.Core.Swayambhu;

/// <summary>The five things one gives at a shrine: flowers, scent, light, grain and sweets.</summary>
public enum Gift { Flowers, Incense, Light, Rice, Sweets }

/// <summary>What the visitor carries up the hill: food for the monkeys, gifts for the shrines, and the things that can be
/// lost to a quick hand.</summary>
public sealed class Satchel
{
    /// <summary>What there is to feed them with, in the order of the keys.</summary>
    public static readonly IReadOnlyList<ThingKind> Foods = [ThingKind.Banana, ThingKind.Peanuts, ThingKind.Corn, ThingKind.Biscuit, ThingKind.Apple];
    public const int Most = 6;
    private readonly int[] _food = [3, 4, 0, 2, 0];
    private readonly List<Gift> _gifts = [];

    /// <summary>Which food the hand goes for, or -1.</summary>
    public int Chosen { get; private set; }
    public IReadOnlyList<Gift> Gifts => _gifts;
    /// <summary>What belongs to the visitor and can be stolen, on the body or in a monkey's hands.</summary>
    public readonly IReadOnlyList<Thing> Own = [.. new[] { ThingKind.Glasses, ThingKind.Cap, ThingKind.Phone, ThingKind.Bottle }.Select(k => new Thing(k, default) { Worn = true })];

    public int Of(ThingKind food) => _food[Index(food)];
    public int Food => _food.Sum();
    private static int Index(ThingKind food) => Foods.ToList().IndexOf(food) is >= 0 and var i ? i : throw new ArgumentOutOfRangeException(nameof(food));

    public bool Choose(int food)
    {
        if (food < 0 || food >= Foods.Count || _food[food] == 0) return false;
        Chosen = food;
        return true;
    }

    /// <summary>To the next kind there is any of, one way or the other.</summary>
    public bool Turn(int way)
    {
        for (int i = 1; i <= Foods.Count; i++)
            if (Choose(((Chosen + way * i) % Foods.Count + Foods.Count) % Foods.Count)) return true;
        return false;
    }

    /// <summary>One piece of the chosen food for the hand. When that runs out, the next kind is taken.</summary>
    public Thing? Draw(Vector3 at)
    {
        if (_food[Chosen] == 0 && !Turn(1)) return null;
        _food[Chosen]--;
        return new Thing(Foods[Chosen], at) { Worn = true };
    }

    /// <summary>What was not given goes back into the bag, unless it was bitten.</summary>
    public void PutBack(Thing food)
    {
        if (food.Left >= 1 && !food.Gone) _food[Index(food.Kind)] = Math.Min(Most, _food[Index(food.Kind)] + 1);
    }

    /// <summary>A stall fills the bag with so many of each of its goods. False when there is no room for any.</summary>
    public bool Fill(params ReadOnlySpan<ThingKind> goods)
    {
        bool any = false;
        foreach (var kind in goods)
            if (_food[Index(kind)] < Most) (_food[Index(kind)], any) = (Math.Min(Most, _food[Index(kind)] + 3), true);
        return any;
    }

    public bool Collect(Gift gift)
    {
        if (_gifts.Contains(gift)) return false;
        _gifts.Add(gift);
        return true;
    }

    /// <summary>The gift picked up first is laid down first.</summary>
    public Gift? Lay()
    {
        if (_gifts.Count == 0) return null;
        var gift = _gifts[0];
        _gifts.RemoveAt(0);
        return gift;
    }

    /// <summary>What the monkeys make of a gift once it lies there: flowers are chewed, sweets and rice eaten.</summary>
    public static IReadOnlyList<ThingKind> Tempting(Gift gift) => gift switch
    {
        Gift.Flowers => [ThingKind.Garland],
        Gift.Sweets => [ThingKind.Sweet, ThingKind.Sweet, ThingKind.Sweet],
        _ => []
    };
}

/// <summary>Counts the rounds a walker makes about the stupa, clockwise as everyone goes there.</summary>
public sealed class Kora(Vector2 centre, float inner, float outer)
{
    private float _bearing, _turned, _wrong;
    private bool _in, _told;

    /// <summary>How much of the round is done, 0 to 1.</summary>
    public float Done => Math.Max(0, _turned) / MathF.Tau;

    /// <summary>One when a round is finished, minus one when somebody has gone some way against the stream, else nought.</summary>
    public int Step(Vector2 at)
    {
        var from = at - centre;
        float far = from.Length();
        // East is +x and south is +y, so this grows clockwise seen from above.
        float bearing = MathF.Atan2(from.Y, from.X);
        if (far < inner || far > outer) { (_in, _turned, _wrong, _told) = (false, 0, 0, false); return 0; }
        float turn = _in ? MathF.IEEERemainder(bearing - _bearing, MathF.Tau) : 0;
        (_bearing, _in) = (bearing, true);
        _turned = Math.Max(0, _turned + turn);
        _wrong = Math.Max(0, _wrong - (turn < 0 ? turn : 3 * turn));
        if (_turned >= MathF.Tau) { _turned -= MathF.Tau; return 1; }
        if (_wrong < 1.2f || _told) return 0;
        _told = true;
        return -1;
    }
}
