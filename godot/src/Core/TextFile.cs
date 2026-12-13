using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Everest.Core;

/// <summary>
/// A file of words in content/, in each language it has (#406): `{"en": {"join": "Join"}, "ru":
/// {"join": "Войти"}}`, as today's game and the Godot one both read it.
/// </summary>
public sealed class TextFile
{
    private readonly IReadOnlyDictionary<Language, Texts> _languages;

    private TextFile(IReadOnlyDictionary<Language, Texts> languages)
    {
        _languages = languages;
    }

    /// <summary>The languages it has words in, in the game's order.</summary>
    public IReadOnlyList<Language> Languages => Language.All.Where(_languages.ContainsKey).ToList();

    public static TextFile Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var languages = new Dictionary<Language, Texts>();
        foreach (var language in document.RootElement.EnumerateObject())
        {
            var spoken = Language.Of(language.Name);
            if (spoken is null)
            {
                continue;
            }
            if (language.Value.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException($"The {language.Name} words are not a set of texts by name");
            }
            languages[spoken] = new Texts(spoken, language.Value.EnumerateObject().Select(text => text.Value.ValueKind == JsonValueKind.String
                ? (text.Name, text.Value.GetString()!)
                : throw new FormatException($"The {language.Name} text {text.Name} is not words")));
        }
        return new TextFile(languages);
    }

    /// <summary>Its words in <paramref name="language"/>.</summary>
    public Texts In(Language language) =>
        _languages.TryGetValue(language, out var texts) ? texts : throw new ArgumentException($"The file has no words in {language}", nameof(language));
}
