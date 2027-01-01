using System.Collections.Generic;

namespace Everest.Interface;

/// <summary>
/// The pause (#406), over the climb's last picture held still: go on climbing (Esc again does too),
/// the settings, the main menu, or quit.
/// </summary>
public sealed partial class PauseScreen : Screen
{
    public override IEnumerable<(Hint Hint, string Words)> Hints() =>
    [
        (Hint.Select, Words.Screens.Say("select")),
        (Hint.Back, Words.Screens.Say("resume")),
    ];

    public override void Back() => Host.Resume();

    protected override void Build()
    {
        var heading = Group(GameTheme.Heading);
        Text(heading, GameTheme.ScreenTitle, Words.Screens.Say("paused"), capitals: true);
        Gap(GameTheme.GapLarge);
        var lines = Group(GameTheme.Lines);
        Item(lines, "resume", Words.Screens.Say("resume"), null, Host.Resume);
        Item(lines, "settings", Words.Screens.Say("settings"), null, () => Host.Push(new SettingsScreen()));
        Item(lines, "main-menu", Words.Screens.Say("main-menu"), null, Host.ToMainMenu);
        Item(lines, "quit", Words.Screens.Say("quit"), null, Host.Quit);
        Gap(GameTheme.GapSmall);
        var notes = Group(GameTheme.Heading);
        Text(notes, GameTheme.LineNote, Words.Screens.Say("pause.controls")).AutowrapMode = Godot.TextServer.AutowrapMode.WordSmart;
        Text(notes, GameTheme.LineNote, Words.Screens.Say("pause.hud")).AutowrapMode = Godot.TextServer.AutowrapMode.WordSmart;
    }
}
