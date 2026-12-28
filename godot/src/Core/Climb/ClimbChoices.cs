using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Everest.Content;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>
/// What the player chose at Base Camp before the climb (#489): their answers on the Your climber
/// screen, what they packed and their kit. Kept beside the climb's save, so a climb started over
/// after the game was closed and opened again keeps the climber they made.
/// </summary>
public sealed record ClimbChoices(ClimberAnswers Answers, IReadOnlyDictionary<PackItem, double> Pack, Everest.Physics.Kit Kit)
{
    /// <summary>The file the choices are kept in, in the saves' folder.</summary>
    public const string FileName = "choices.json";

    /// <summary>The climb these choices make, from <paramref name="seed"/>: alone with Pemba and
    /// with the training events (#209). A saved questionnaire with retired answers uses the stand-in.
    /// Saved pack counts are bounded by the current pack settings.</summary>
    public Scenario Make(Mountain mountain, double seed) =>
        mountain.Questionnaire.Check(Answers) is { } answers
            ? mountain.Scenario(seed, answers, Kit, training: true, PackWithin(mountain.Route.PackNumbers), alone: true)
            : StandIn(mountain, seed);

    private IReadOnlyDictionary<PackItem, double>? PackWithin(PackNumbers numbers)
    {
        if (Pack is not { } pack || Packs.PackItems.All(item =>
            pack.TryGetValue(item, out var count) && count >= 0 && count <= numbers.Most[item]))
        {
            return Pack;
        }

        return Packs.PackItems.ToDictionary(item => item, item =>
        {
            var count = pack.GetValueOrDefault(item);
            return double.IsFinite(count) ? Math.Clamp(count, 0, numbers.Most[item]) : 0;
        });
    }

    /// <summary>The stand-in's climb, from <paramref name="seed"/>, before anyone has chosen.</summary>
    public static Scenario StandIn(Mountain mountain, double seed) =>
        mountain.Scenario(seed, training: true, alone: true);

    /// <summary>The choices kept in <paramref name="folder"/>: none with no folder, no file, or one
    /// that can't be read.</summary>
    public static ClimbChoices? Load(string? folder)
    {
        if (folder is null)
        {
            return null;
        }
        var path = Path.Combine(folder, FileName);
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            var choices = JsonState.To<ClimbChoices>(JsonState.Parse(File.ReadAllText(path)));
            if (choices.Pack is not { } pack || Packs.PackItems.All(pack.ContainsKey))
            {
                return choices;
            }
            // As in Packs.Load, a pack saved before an item existed contains none of it.
            return choices with { Pack = Packs.PackItems.ToDictionary(item => item, item => pack.GetValueOrDefault(item)) };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException or InvalidOperationException or NullReferenceException)
        {
            return null;
        }
    }

    /// <summary>Keeps the choices in <paramref name="folder"/>; nothing with no folder.</summary>
    public void Store(string? folder)
    {
        if (folder is null)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, FileName), JsonState.Text(this));
    }
}
