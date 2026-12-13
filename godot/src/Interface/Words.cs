using System;
using Everest.Content;
using Everest.Core;

namespace Everest.Interface;

/// <summary>
/// What the screens say, in one language (#406): their own words (`content/screens.json`) and the
/// main menu's and Pemba's name from the files today's game reads (`content/menu.json`,
/// `content/sherpa.json`), so the two games say the same while both live.
/// </summary>
public sealed class Words
{
    private static readonly Lazy<(TextFile Screens, TextFile Menu, TextFile Sherpa)> Files = new(() => (
        TextFile.Parse(ContentFiles.Text("screens.json")),
        TextFile.Parse(ContentFiles.Text("menu.json")),
        TextFile.Parse(ContentFiles.Text("sherpa.json"))));

    private Words(Language language)
    {
        Language = language;
        Screens = Files.Value.Screens.In(language);
        Menu = Files.Value.Menu.In(language);
        Sherpa = Files.Value.Sherpa.In(language);
    }

    public Language Language { get; }

    public Texts Screens { get; }

    public Texts Menu { get; }

    public Texts Sherpa { get; }

    public static Words In(Language language) => new(language);

    /// <summary>A language's name for itself, English or Русский, whatever the screens speak.</summary>
    public static string NameOf(Language language) => Files.Value.Screens.In(language).Say("language");
}
