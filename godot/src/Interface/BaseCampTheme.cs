using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The looks of Base Camp's screens before the climb (#489, docs/design/godot-interface.md → Before
/// the climb), added to the game's theme (<see cref="GameTheme"/>): the questions' names in Jost's
/// small spaced capitals, their numbers in its light face, each digit as wide as the next, the
/// guide's words and the checks in Inter; where the column stands, higher than a menu's since it
/// holds more, and the plate at the right that says what the chosen thing means.
/// </summary>
public static class BaseCampTheme
{
    /// <summary>Words: a question's name, its number and the number's unit, a choice, the words under
    /// a question, the arrows either side of an answer, the guide's words, a check.</summary>
    public const string RowName = "RowName";
    public const string RowValue = "RowValue";
    public const string RowUnit = "RowUnit";
    public const string RowChoice = "RowChoice";
    public const string RowNote = "RowNote";
    public const string Arrow = "Arrow";
    public const string GuideWords = "GuideWords";
    public const string CheckWords = "CheckWords";

    /// <summary>Not Godot's: where things stand and how big they are on these screens.</summary>
    public const string BaseCamp = "BaseCamp";

    public static void Add(Theme theme, double scale)
    {
        int Px(double size) => Math.Max(1, (int)Math.Round(size * scale));
        var jost = GameTheme.Jost;
        var inter = GameTheme.Inter;

        // A question's name, its answer and the arrows are drawn in the snow's white and dimmed by
        // the line while it isn't chosen, so a line lights up smoothly.
        GameTheme.Words(theme, RowName, GameTheme.Face(jost, 500, Px(3)), Px(22), Palette.Snow);
        GameTheme.Words(theme, RowValue, GameTheme.Face(jost, 300, Px(1), 0, true), Px(29), Palette.Snow);
        GameTheme.Words(theme, RowUnit, GameTheme.Face(jost, 400, Px(1)), Px(18), Palette.Mist);
        GameTheme.Words(theme, RowChoice, GameTheme.Face(jost, 500, Px(3)), Px(20), Palette.Snow);
        GameTheme.Words(theme, RowNote, GameTheme.Face(inter, 400, 0, Px(17)), Px(17), Palette.Faint);
        GameTheme.Words(theme, Arrow, GameTheme.Face(jost, 300, 0), Px(25), Palette.Snow);
        GameTheme.Words(theme, GuideWords, GameTheme.Face(inter, 400, 0, Px(18)), Px(18), Palette.Snow);
        GameTheme.Words(theme, CheckWords, GameTheme.Face(inter, 500, 0, Px(21)), Px(21), Palette.Snow);

        // The column stands higher than a menu's; the plate at the right, its width, how far from the
        // screen's right edge, and how far down.
        // Leave room between the questionnaire's last action and the clickable Back hint.
        theme.SetConstant("top", BaseCamp, Px(48));
        theme.SetConstant("plate_width", BaseCamp, Px(600));
        theme.SetConstant("plate_right", BaseCamp, Px(100));
        theme.SetConstant("plate_top", BaseCamp, Px(234));
        theme.SetConstant("plate_gap", BaseCamp, Px(18));
        // The steps' glyphs at the top, the hairline between them, and the gap under them.
        theme.SetConstant("step", BaseCamp, Px(30));
        theme.SetConstant("step_line", BaseCamp, Px(30));
        theme.SetConstant("step_gap", BaseCamp, Px(14));
        // A question's glyph, and the gap after it; the arrows' gap to the answer.
        theme.SetConstant("glyph", BaseCamp, Px(30));
        theme.SetConstant("glyph_gap", BaseCamp, Px(18));
        theme.SetConstant("arrow_gap", BaseCamp, Px(12));
        theme.SetConstant("value_width", BaseCamp, Px(150));
        // A level's marks: how wide, how far apart, how high the lowest and the highest.
        theme.SetConstant("level_width", BaseCamp, Px(16));
        theme.SetConstant("level_gap", BaseCamp, Px(6));
        theme.SetConstant("level_low", BaseCamp, Px(9));
        theme.SetConstant("level_high", BaseCamp, Px(30));
        // An answer of several: its square, its glyph, the gap between them, the tick's badge.
        theme.SetConstant("chip", BaseCamp, Px(46));
        theme.SetConstant("chip_glyph", BaseCamp, Px(28));
        theme.SetConstant("chip_gap", BaseCamp, Px(10));
        theme.SetConstant("chip_corner", BaseCamp, Px(10));
        theme.SetConstant("badge", BaseCamp, Px(18));
        // A thing of the pack: its pictures and the gap between them; the chosen one's big picture.
        theme.SetConstant("picture", BaseCamp, Px(50));
        theme.SetConstant("picture_gap", BaseCamp, Px(4));
        theme.SetConstant("big_picture", BaseCamp, Px(132));
        // A check: its picture, its box.
        theme.SetConstant("check_picture", BaseCamp, Px(56));
        theme.SetConstant("box", BaseCamp, Px(30));
        theme.SetConstant("line", BaseCamp, Math.Max(2, Px(2)));
        // The guide's glyph beside each line, and the gap under a line.
        theme.SetConstant("guide_glyph", BaseCamp, Px(26));
        theme.SetConstant("guide_gap", BaseCamp, Px(14));
    }
}
