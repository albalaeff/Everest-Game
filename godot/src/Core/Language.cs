using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Everest.Core;

/// <summary>
/// A language the game speaks (#89, #406): English or Russian, by its code in content/'s files
/// ("en", "ru"), and how it writes a number: 8,412 in English and 8 412 in Russian, as the browser
/// writes them for today's game. The game speaks the computer's language until the player picks one
/// (docs/guidelines/usability.md → the device's own preference is the default).
/// </summary>
public sealed class Language
{
    public static readonly Language English = new("en", ",", ".");

    /// <summary>Russian keeps a number's thousands apart with a space that never breaks the line.</summary>
    public static readonly Language Russian = new("ru", " ", ",");

    public static readonly IReadOnlyList<Language> All = [English, Russian];

    private readonly NumberFormatInfo _numbers;

    private Language(string code, string thousands, string point)
    {
        Code = code;
        _numbers = new NumberFormatInfo { NumberGroupSeparator = thousands, NumberDecimalSeparator = point, NegativeSign = "-" };
    }

    /// <summary>Its code in content/'s files: "en" or "ru".</summary>
    public string Code { get; }

    /// <summary>The language whose code is <paramref name="code"/>, or null for one the game doesn't speak.</summary>
    public static Language? Of(string code) => All.FirstOrDefault(language => language.Code == code);

    /// <summary>The language to speak to a computer set to <paramref name="locale"/> ("ru",
    /// "ru_RU", as Windows names it): Russian for Russian, English for any other.</summary>
    public static Language OfLocale(string locale)
    {
        var code = locale.Split('_', '-')[0].ToLowerInvariant();
        return code == Russian.Code ? Russian : English;
    }

    /// <summary>A number as the language writes it, its thousands marked, to three decimals at most.</summary>
    public string Write(double number) => number.ToString("#,0.###", _numbers);

    public override string ToString() => Code;
}
