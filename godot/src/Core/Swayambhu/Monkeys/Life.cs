using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>A monkey's place in its troop.</summary>
public enum Role { Alpha, Male, Female, Juvenile, Infant, Loner }

/// <summary>What anybody may turn: how many there are and what they are like.</summary>
public sealed record Tuning
{
    public int Count { get; init; } = 44;
    /// <summary>0 to 1 each; a half is how they are at the temple.</summary>
    public float Aggression { get; init; } = .5f;
    public float Boldness { get; init; } = .5f;
    public float Greed { get; init; } = .5f;
    public float Playfulness { get; init; } = .5f;
    /// <summary>Whether they take things from the visitor, and whether they give them back for food.</summary>
    public bool Thefts { get; init; } = true;
    public bool Barter { get; init; } = true;
    public int Seed { get; init; } = 1400;

    public const int Fewest = 10, Most = 60;

    /// <summary>The same with each number inside what it may be.</summary>
    public Tuning Sane() => this with
    {
        Count = Math.Clamp(Count, Fewest, Most), Aggression = Turns.Clamp(Aggression), Boldness = Turns.Clamp(Boldness), Greed = Turns.Clamp(Greed), Playfulness = Turns.Clamp(Playfulness)
    };

    public void Save(string file) => File.WriteAllText(file, JsonSerializer.Serialize(this));

    public static Tuning Load(string file)
    {
        try { return File.Exists(file) ? (JsonSerializer.Deserialize<Tuning>(File.ReadAllText(file)) ?? new()).Sane() : new(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return new(); }
    }
}

/// <summary>What one monkey is like for life, 0 to 1 each.</summary>
public sealed record Nature(float Bold, float Playful, float Greedy, float Sociable, float Fierce)
{
    public static Nature Of(Random dice, Role role, Tuning t)
    {
        float Roll(float middle, float set) => Turns.Clamp(middle + (set - .5f) * .9f + (dice.NextSingle() + dice.NextSingle() - 1) * .38f, .02f, .98f);
        return role switch
        {
            Role.Alpha => new(Roll(.85f, t.Boldness), Roll(.12f, t.Playfulness), Roll(.55f, t.Greed), Roll(.5f, .5f), Roll(.75f, t.Aggression)),
            Role.Male => new(Roll(.60f, t.Boldness), Roll(.30f, t.Playfulness), Roll(.62f, t.Greed), Roll(.45f, .5f), Roll(.55f, t.Aggression)),
            Role.Female => new(Roll(.38f, t.Boldness), Roll(.22f, t.Playfulness), Roll(.50f, t.Greed), Roll(.75f, .5f), Roll(.30f, t.Aggression)),
            Role.Juvenile => new(Roll(.55f, t.Boldness), Roll(.85f, t.Playfulness), Roll(.55f, t.Greed), Roll(.65f, .5f), Roll(.20f, t.Aggression)),
            Role.Infant => new(Roll(.25f, t.Boldness), Roll(.90f, t.Playfulness), Roll(.20f, t.Greed), Roll(.8f, .5f), 0),
            _ => new(Roll(.35f, t.Boldness), Roll(.25f, t.Playfulness), Roll(.60f, t.Greed), Roll(.12f, .5f), Roll(.45f, t.Aggression))
        };
    }

    /// <summary>The one word for it, for the notebook.</summary>
    public string Word => Bold > .72f && Fierce > .5f ? "bold" : Playful > .68f ? "playful" : Greedy > .70f ? "greedy" : Bold < .33f ? "shy" : Sociable > .7f ? "gentle" : "watchful";
}

public enum ThingKind { Banana, Apple, Corn, Biscuit, Peanuts, Sweet, Glasses, Cap, Phone, Bottle, Garland, Coin }

/// <summary>Something a monkey may want: food, or a thing that shines.</summary>
public sealed class Thing(ThingKind kind, Vector3 at)
{
    public readonly ThingKind Kind = kind;
    public Vector3 At = at, Speed;
    public Quaternion Turn = Quaternion.Identity;
    public Monkey? Holder;
    /// <summary>Who is on the way to it.</summary>
    public Monkey? Claimed;
    /// <summary>In the visitor's hand or on the visitor.</summary>
    public bool Worn;
    /// <summary>It belongs to the visitor and was taken.</summary>
    public bool Stolen;
    public bool Gone;
    public bool Resting;
    /// <summary>How much of it is left.</summary>
    public float Left = 1;
    public float Age;
    public bool Edible => Kind <= ThingKind.Sweet || Kind == ThingKind.Garland;
    public float Worth => Kind switch { ThingKind.Banana => 1, ThingKind.Apple => .8f, ThingKind.Corn => .75f, ThingKind.Biscuit => .8f, ThingKind.Peanuts => .6f, ThingKind.Sweet => .9f, ThingKind.Glasses => .75f, ThingKind.Phone => .6f, ThingKind.Cap => .5f, ThingKind.Bottle => .55f, ThingKind.Garland => .35f, _ => .4f };
}

/// <summary>The visitor as the monkeys see one. The game writes it every step.</summary>
public sealed class Visitor
{
    public bool Here;
    public Vector3 At, Eyes, Look = -Vector3.UnitZ, Velocity;
    public bool Crouched;
    /// <summary>Holds out what is in the hand.</summary>
    public bool Offering;
    public Thing? Hand;
    public Vector3 HandAt;
    /// <summary>Things that can be snatched off, and where each is.</summary>
    public readonly List<Thing> Worn = [];

    internal float Startle, Stare;
    internal Monkey? Stared;
    internal Vector3 Was;
}

public enum Call { Coo, Grunt, Bark, Scream, Chatter, Smack, Girn }

/// <summary>A place to sit: where, which way the view is, how high above what lies below it.</summary>
public readonly record struct Seat(Vector3 At, float Yaw, float High, int Patch);

/// <summary>A part of the temple where the troop spends a while together.</summary>
public readonly record struct Haunt(string Name, Vector3 At, float Reach);
