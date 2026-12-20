using System;
using Everest.Content;
using Everest.Core;

namespace Everest.Interface;

/// <summary>
/// What the screens say, in one language (#406): their own words (`content/screens.json`,
/// `content/hud.json`) and the rest from the files today's game reads (the main menu's, Pemba's, the
/// pack's, the tent's, the coach's, the god mode's), so the two games say the same while both live.
/// </summary>
public sealed partial class Words
{
    private static readonly Lazy<(TextFile Screens, TextFile Menu, TextFile Sherpa, TextFile Hud, TextFile Pack, TextFile Tent, TextFile Coach, TextFile God)> Files = new(() => (
        TextFile.Parse(ContentFiles.Text("screens.json")),
        TextFile.Parse(ContentFiles.Text("menu.json")),
        TextFile.Parse(ContentFiles.Text("sherpa.json")),
        TextFile.Parse(ContentFiles.Text("hud.json")),
        TextFile.Parse(ContentFiles.Text("pack.json")),
        TextFile.Parse(ContentFiles.Text("tent.json")),
        TextFile.Parse(ContentFiles.Text("coach.json")),
        TextFile.Parse(ContentFiles.Text("god.json"))));

    /// <summary>Base Camp's screens before the climb (#489): the climber and departure.</summary>
    private static readonly Lazy<(TextFile Climber, TextFile Gear)> BaseCampFiles = new(() => (
        TextFile.Parse(ContentFiles.Text("climber.json")),
        TextFile.Parse(ContentFiles.Text("gear.json"))));

    private Words(Language language)
    {
        Language = language;
        Screens = Files.Value.Screens.In(language);
        Menu = Files.Value.Menu.In(language);
        Sherpa = Files.Value.Sherpa.In(language);
        Hud = Files.Value.Hud.In(language);
        Pack = Files.Value.Pack.In(language);
        Tent = Files.Value.Tent.In(language);
        Coach = Files.Value.Coach.In(language);
        God = Files.Value.God.In(language);
        Climber = BaseCampFiles.Value.Climber.In(language);
        Gear = BaseCampFiles.Value.Gear.In(language);
    }

    public Language Language { get; }

    public Texts Screens { get; }

    public Texts Menu { get; }

    public Texts Sherpa { get; }

    /// <summary>The climb's own screen and its sheets (`content/hud.json`), the pack's items
    /// (`content/pack.json`), the body's words (`content/tent.json`) and the coach's
    /// (`content/coach.json`).</summary>
    public Texts Hud { get; }

    public Texts Pack { get; }

    public Texts Tent { get; }

    public Texts Coach { get; }

    /// <summary>The god mode's (`content/god.json`, today's panel's words), for its sheet; the
    /// places' names are the climb's (`content/hud.json`).</summary>
    public Texts God { get; }

    /// <summary>Your climber's questions and the guide's words (`content/climber.json`).</summary>
    public Texts Climber { get; }

    /// <summary>Set off and the game model notice (`content/gear.json`).</summary>
    public Texts Gear { get; }

    public static Words In(Language language) => new(language);

    /// <summary>A language's name for itself, English or Русский, whatever the screens speak.</summary>
    public static string NameOf(Language language) => Files.Value.Screens.In(language).Say("language");
}
