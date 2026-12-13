using System;
using System.IO;
using System.Text.Json;
using Everest.Content;

namespace Everest.Core.BaseCamp;

/// <summary>
/// The answers on Your climber kept for the next climb (#489, as today's `KeptClimber`), in a file
/// of the game's own folder: the next climb opens on them. Answers the questionnaire no longer
/// accepts, a file that isn't answers, or none, open on the typical client's instead.
/// </summary>
public sealed class KeptClimber
{
    private static readonly JsonSerializerOptions Written = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    private readonly string _path;
    private readonly Questionnaire _questionnaire;

    public KeptClimber(string path, Questionnaire questionnaire)
    {
        _path = path;
        _questionnaire = questionnaire;
    }

    /// <summary>The answers kept, if the questionnaire accepts them, or null.</summary>
    public ClimberAnswers? Answers
    {
        get
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(_path));
                return _questionnaire.Check(document.RootElement);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }
    }

    /// <summary>Keeps <paramref name="answers"/> for the next climb.</summary>
    public void Keep(ClimberAnswers answers)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        File.WriteAllText(_path, JsonSerializer.Serialize(answers, Written));
    }
}
