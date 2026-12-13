using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core;

/// <summary>
/// The words of one screen in one language, from a file in content/ (#406, as today's
/// `src/interface/texts.ts`): each text by its name, with whatever it has in braces, `{code}` or
/// `{metres}`, filled in when it's said, a number as the language writes it. The texts are written
/// by people (docs/conventions.md → Modules); the code only fills them in.
/// </summary>
public sealed class Texts
{
    private readonly Dictionary<string, string> _texts;

    public Texts(Language language, IEnumerable<(string Name, string Text)> texts)
    {
        Language = language;
        var list = texts.ToList();
        Names = list.Select(text => text.Name).ToList();
        _texts = list.ToDictionary(text => text.Name, text => text.Text);
    }

    public Language Language { get; }

    /// <summary>The names it has a text for, in the file's order.</summary>
    public IReadOnlyList<string> Names { get; }

    public bool Has(string name) => _texts.ContainsKey(name);

    /// <summary>The text called <paramref name="name"/>, each `{fill}` in it replaced by its value:
    /// a word as it is, a number as the language writes it.</summary>
    public string Say(string name, params (string Fill, object Value)[] fills)
    {
        if (!_texts.TryGetValue(name, out var text))
        {
            throw new ArgumentException($"No text is called {name}", nameof(name));
        }
        return fills.Aggregate(text, (said, fill) => said.Replace($"{{{fill.Fill}}}", Written(fill.Value), StringComparison.Ordinal));
    }

    private string Written(object value) => value switch
    {
        string word => word,
        int number => Language.Write(number),
        long number => Language.Write(number),
        double number => Language.Write(number),
        float number => Language.Write(number),
        _ => throw new ArgumentException($"A text is filled with words or numbers, not {value.GetType().Name}", nameof(value)),
    };
}
