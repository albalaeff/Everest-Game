using System.Collections.Generic;

namespace Everest.Interface;

/// <summary>
/// The first screen (#406): the game's name over the mountain at dawn, the route under
/// it and the motto, then what to do: climb, with Pemba, through Base Camp's screens (#489), or go
/// on with the climb under way or begin a new one; the settings; or quit.
/// </summary>
public sealed partial class MainMenu : Screen
{
    /// <summary>True when a climb is under way (saved, or begun in this game), which the first line
    /// goes on with.</summary>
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
        bool ru = Words.Language.Code == "ru";
        Item(lines, "kathmandu", ru ? "Катманду" : "Kathmandu",
            ru ? "Прибытие и снаряжение" : "Arrival and expedition supplies", Host.Kathmandu);
        Item(lines, "swayambhu", ru ? "Сваямбху" : "Swayambhu",
            ru ? "Храм обезьян над городом" : "The Monkey Temple above the city", Host.Swayambhu);
        var with = Words.Menu.Say("alone-with", ("name", Words.Sherpa.Say("name")));
        if (Started)
        {
            Item(lines, "climb", (ru ? "Эверест  ·  " : "Everest  ·  ") + Words.Screens.Say("resume"), with, Host.Climb);
            // A new climb in place of the one under way, from Base Camp's screens (#489).
            Item(lines, "new-climb", Words.Screens.Say("new-climb"), null, Host.NewClimb);
        }
        else
        {
            Item(lines, "climb", ru ? "Эверест" : "Everest", with, Host.NewClimb);
        }
        Item(lines, "settings", Words.Screens.Say("settings"), null, () => Host.Push(new SettingsScreen()));
        Item(lines, "quit", Words.Screens.Say("quit"), null, Host.Quit);
    }
}
