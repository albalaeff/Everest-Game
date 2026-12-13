using System.Collections.Generic;

namespace Everest.Interface;

/// <summary>
/// The first screen (#406): the game's name over the mountain at dawn, the route under
/// it and the motto, then what to do: climb, with Pemba (or go on with the climb under way), the
/// settings, or quit.
/// </summary>
public sealed partial class MainMenu : Screen
{
    /// <summary>True when a climb is under way, which the first line goes on with.</summary>
    public bool Started { get; init; }

    public override IEnumerable<(Hint Hint, string Words)> Hints() => [(Hint.Select, Words.Screens.Say("select"))];

    /// <summary>The first screen has none before it.</summary>
    public override void Back()
    {
    }

    protected override void Build()
    {
        var heading = Group(GameTheme.Heading);
        Text(heading, GameTheme.Eyebrow, Words.Menu.Say("route"), capitals: true);
        Text(heading, GameTheme.Title, Words.Menu.Say("name"), capitals: true);
        Text(heading, GameTheme.Motto, Words.Menu.Say("motto"));
        Gap(GameTheme.GapLarge);
        var lines = Group(GameTheme.Lines);
        var with = Words.Menu.Say("alone-with", ("name", Words.Sherpa.Say("name")));
        Item(lines, "climb", Words.Screens.Say(Started ? "resume" : "climb"), with, Host.Climb);
        Item(lines, "settings", Words.Screens.Say("settings"), null, () => Host.Push(new SettingsScreen()));
        Item(lines, "quit", Words.Screens.Say("quit"), null, Host.Quit);
    }
}
