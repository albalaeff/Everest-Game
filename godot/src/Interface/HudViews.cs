using System.Collections.Generic;
using Godot;

namespace Everest.Interface;

/// <summary>What the climb's instruments read (#406): the mountain's clock, the altitude, the
/// oxygen if the mask is on, and the sun on the Icefall's ice, if it's due or there.</summary>
public sealed record HudReadings(double Hour, double Altitude, OxygenReading? Oxygen = null, SunOnIce? Sun = null);

/// <summary>The oxygen's flow, in litres a minute, and how much of the bottle is left, 0 to 1.</summary>
public sealed record OxygenReading(double Flow, double Bottle);

/// <summary>The sun and the ice: in how many hours it reaches the ice, or, if <paramref name="On"/>,
/// how many hours it has been on it.</summary>
public sealed record SunOnIce(double Hours, bool On);

/// <summary>A key and what it does, the one to press now if <paramref name="Now"/>; in a row of keys,
/// drawn with the glyph of its job (icons/ui/) in place of its words, if it has one.</summary>
public sealed record KeyPrompt(string Key, string Words, bool Now = false, string? Glyph = null);

/// <summary>A coach's card: what it's about, what to do, and the steps, each done or still to do.
/// Its words name keys as content/'s coach does, "{R}". The glyph (icons/ui/) before what it's about:
/// the rope's, or the ice's for the ice tools (#456). A warning's card stands on the warning's red.</summary>
public sealed record CoachView(string Topic, string Words, IReadOnlyList<CoachStep> Steps, string Glyph = "rope",
    bool Warning = false, bool InterruptsIce = false);

public sealed record CoachStep(string Words, bool Done);

/// <summary>A thing marked in the world: where it is on the screen, and its name; the key to press
/// there, on its cap before the name, if any. A thing off the screen is marked at its edge, by an arrow
/// pointing <paramref name="Toward"/> it (a unit vector on the screen) in place of the ring.</summary>
public sealed record MarkView(Vector2 At, string Name, string? Key = null, Vector2? Toward = null);

/// <summary>The pack as its sheet shows it: where the climber is (on the route, or at a camp and its
/// store), each item's row, what's worn and carried besides, and the weights in kilograms.</summary>
public sealed record PackView(string Where, IReadOnlyList<PackRow> Rows, IReadOnlyList<string> Worn, double Weight, double Total);

/// <summary>An item of the pack: its name in content/pack.json, how many (litres for water), whether
/// it can be used now, what the camp's store holds of it, if the climber is at one, and whether one
/// can be left there or taken from it.</summary>
public sealed record PackRow(string Item, double Count, bool Usable, string? Store = null, bool Less = false, bool More = false);

/// <summary>The body as its climber feels it (today's `BodyView`): how tired, the symptoms in
/// content/tent.json's names, the pulse oximeter's reading in whole %, and the pace.</summary>
public sealed record BodyView(string Tiredness, IReadOnlyList<string> Symptoms, int Oximeter, string Pace);
