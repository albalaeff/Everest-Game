using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The picture's settings, from the settings: the quality, High, Medium or Low, which sets every
/// row below it at once, then each row on its own: the resolution the 3D is drawn at (a share of
/// the screen's own pixels, the size under the heading), the sun's shadows, the edges' smoothing,
/// the ground's sharpness at a slant and the detail far off (<see cref="GraphicsChoices"/>). The
/// game starts at High, the screen's own pixels and nothing simplified; a slower computer lowers
/// them here. A choice takes hold at once, over the mountain behind, and is kept for the next game;
/// once a row is set its own way, no quality is underlined.
/// </summary>
public sealed partial class GraphicsScreen : Screen
{
    private readonly List<(GraphicsChoices.Row Row, ChoiceRow View)> _rows = [];
    private ChoiceRow? _quality;
    private Label? _drawn;

    public override IEnumerable<(Hint Hint, string Words)> Hints() =>
    [
        (Hint.Change, Words.Screens.Say("change")),
        (Hint.Back, Words.Screens.Say("back")),
    ];

    public override void _EnterTree() => GetViewport().SizeChanged += ShowResolution;

    public override void _ExitTree() => GetViewport().SizeChanged -= ShowResolution;

    protected override void Build()
    {
        var heading = Group(GameTheme.Heading);
        Text(heading, GameTheme.ScreenTitle, Words.Screens.Say("graphics"), capitals: true);
        _drawn = Text(heading, GameTheme.LineNote, "");
        Gap(GameTheme.GapLarge);
        var lines = Group(GameTheme.Lines);
        var qualities = GraphicsChoices.Qualities;
        _quality = new ChoiceRow { Key = "quality" }.Say(
            Words.Screens.Say("graphics.quality"),
            qualities.Select(quality => Words.Screens.Say($"graphics.quality.{quality}")).ToList(),
            GraphicsChoices.QualityOf(Host.Graphics),
            choice => Set(GraphicsChoices.Quality(qualities[choice], Host.Graphics)));
        lines.AddChild(_quality);
        _rows.Clear();
        foreach (var row in GraphicsChoices.Rows)
        {
            var view = new ChoiceRow { Key = row.Key }.Say(
                Words.Screens.Say($"graphics.{row.Key}"),
                row.Keys.Select(choice => ChoiceWords(row, choice)).ToList(),
                row.Of(Host.Graphics),
                choice => Set(row.Set(Host.Graphics, choice)));
            _rows.Add((row, view));
            lines.AddChild(view);
        }
        Gap(GameTheme.GapSmall);
        var back = Group(GameTheme.Lines);
        Item(back, "back", Words.Screens.Say("back"), null, Host.Pop);
        ShowGraphics();
    }

    /// <summary>The picture drawn as <paramref name="graphics"/> says, and every row showing it.</summary>
    private void Set(Graphics graphics)
    {
        Host.SetGraphics(graphics);
        ShowGraphics();
    }

    private void ShowGraphics()
    {
        var graphics = Host.Graphics;
        _quality?.ShowChosen(GraphicsChoices.QualityOf(graphics));
        foreach (var (row, view) in _rows)
        {
            view.ShowChosen(row.Of(graphics));
        }
        ShowResolution();
    }

    private void ShowResolution()
    {
        if (_drawn is not null)
        {
            var graphics = Host.Graphics;
            var size = GetViewport().GetVisibleRect().Size;
            _drawn.Text = Words.Screens.Say("graphics.drawn",
                ("width", Pixels(size.X * graphics.Scale)),
                ("height", Pixels(size.Y * graphics.Scale)));
        }
    }

    /// <summary>A count of pixels as a screen's size is written: 1920, not 1,920.</summary>
    private static string Pixels(double count) => Math.Max(1, (int)Math.Round(count)).ToString(CultureInfo.InvariantCulture);

    /// <summary>A choice's words: the resolution's as a share of the screen, the rest from the words.</summary>
    private string ChoiceWords(GraphicsChoices.Row row, string choice) =>
        row == GraphicsChoices.Resolution ? $"{choice} %" : Words.Screens.Say($"graphics.{row.Key}.{choice}");
}
