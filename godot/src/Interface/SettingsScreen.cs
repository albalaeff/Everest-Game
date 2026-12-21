using System.Collections.Generic;
using System.Linq;
using Everest.Core;

namespace Everest.Interface;

/// <summary>
/// The settings (#406), from the main menu and from the pause alike: the language, each named in
/// itself, whether the game fills the screen or runs in a window, and the graphics, on a screen of
/// their own (<see cref="GraphicsScreen"/>). A choice takes hold at once, and is kept for the next game.
/// </summary>
public sealed partial class SettingsScreen : Screen
{
    public override IEnumerable<(Hint Hint, string Words)> Hints() =>
    [
        GetViewport().GuiGetFocusOwner() is MenuItem { Key: "graphics" }
            ? (Hint.Select, Words.Screens.Say("select"))
            : (Hint.Change, Words.Screens.Say("change")),
        (Hint.Back, Words.Screens.Say("back")),
    ];

    protected override void Build()
    {
        var heading = Group(GameTheme.Heading);
        Text(heading, GameTheme.ScreenTitle, Words.Screens.Say("settings"), capitals: true);
        Gap(GameTheme.GapLarge);
        var lines = Group(GameTheme.Lines);
        var languages = Language.All;
        lines.AddChild(new ChoiceRow { Key = "language" }.Say(
            Words.Screens.Say("languages"),
            languages.Select(Words.NameOf).ToList(),
            languages.ToList().IndexOf(Words.Language),
            choice => Host.SetLanguage(languages[choice])));
        lines.AddChild(new ChoiceRow { Key = "screen" }.Say(
            Words.Screens.Say("screen"),
            [Words.Screens.Say("full-screen"), Words.Screens.Say("window")],
            Host.Fullscreen ? 0 : 1,
            choice => Host.SetFullscreen(choice == 0)));
        var graphics = Item(lines, "graphics", Words.Screens.Say("graphics"), null, () => Host.Push(new GraphicsScreen()));
        graphics.FocusEntered += Host.Hint;
        graphics.FocusExited += Host.Hint;
        Gap(GameTheme.GapSmall);
        var back = Group(GameTheme.Lines);
        Item(back, "back", Words.Screens.Say("back"), null, Host.Pop);
    }
}
