using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The look of every screen (#406, docs/design/godot-interface.md), drawn for the screen's size: as
/// designed for a screen 1,080 pixels high, in proportion on any other (<see cref="InterfaceScale"/>),
/// so the words are always drawn at the size they're seen, crisp. Jost, a light geometric face, in
/// capitals and spaced wide, for what's named: the title, a screen's name, a menu's lines; Inter, a
/// face made for screens, for what's read: a line under another, the hints. Words in the snow's white
/// (<see cref="Palette"/>), the rope's orange for the one mark of what's chosen. A screen takes its
/// fonts, colours and spaces from here by the names below, and Godot's own controls (a button, a
/// panel) look the same, for the screens still to come.
/// </summary>
public static class GameTheme
{
    /// <summary>Words: the small capitals over a title, the game's title, the line under it, a
    /// screen's name, a line's name, the words under a line's name, a setting's choice, a hint, a
    /// key's name on its cap.</summary>
    public const string Eyebrow = "Eyebrow";
    public const string Title = "Title";
    public const string Motto = "Motto";
    public const string ScreenTitle = "ScreenTitle";
    public const string LineName = "LineName";
    public const string LineNote = "LineNote";
    public const string Choice = "Choice";
    public const string Hint = "Hint";
    public const string KeyName = "KeyName";

    /// <summary>Groups: a screen's column of words, its heading, its list of lines, a setting's
    /// choices, a hint and the hints along the bottom; the gaps between them.</summary>
    public const string Column = "Column";
    public const string Heading = "Heading";
    public const string Lines = "Lines";
    public const string LineWords = "LineWords";
    public const string Choices = "Choices";
    public const string HintBar = "HintBar";
    public const string HintPair = "HintPair";
    public const string GapLarge = "GapLarge";
    public const string GapSmall = "GapSmall";
    public const string Indent = "Indent";

    /// <summary>A key's cap: square-cornered for a key, round for a gamepad's button.</summary>
    public const string KeyCap = "KeyCap";
    public const string ButtonCap = "ButtonCap";

    /// <summary>Not Godot's: a line that can be chosen (its margins, the mark and the glass when it's
    /// chosen, how far its words move right), and a screen (where its column stands, how wide, how
    /// far it slides in, where the hints stand and how far the shade reaches).</summary>
    public const string Line = "Line";
    public const string Screen = "Screen";

    private static readonly FontFile Jost = GD.Load<FontFile>("res://fonts/Jost.ttf");
    private static readonly FontFile Inter = GD.Load<FontFile>("res://fonts/Inter.ttf");

    public static Theme Build(double scale)
    {
        int Px(double size) => Math.Max(1, (int)Math.Round(size * scale));

        var theme = new Theme { DefaultFont = Face(Inter, 400, 0, Px(22)), DefaultFontSize = Px(22) };
        theme.SetColor("font_color", "Label", Palette.Snow.Paint());

        Words(theme, Eyebrow, Face(Jost, 500, Px(5.5)), Px(20), Palette.Ice);
        Words(theme, Title, Face(Jost, 200, Px(17)), Px(132), Palette.Snow);
        Words(theme, Motto, Face(Inter, 400, 0, Px(24)), Px(24), Palette.Mist);
        Words(theme, ScreenTitle, Face(Jost, 300, Px(8)), Px(64), Palette.Snow);
        // A line's name and a setting's choices are drawn in the snow's white and dimmed by the line
        // while it isn't chosen (Line.Dim), so a line lights up smoothly.
        Words(theme, LineName, Face(Jost, 500, Px(4)), Px(30), Palette.Snow);
        Words(theme, LineNote, Face(Inter, 400, 0, Px(18)), Px(18), Palette.Faint);
        Words(theme, Choice, Face(Jost, 500, Px(3.5)), Px(22), Palette.Snow);
        Words(theme, Hint, Face(Inter, 500, 0, Px(17)), Px(17), Palette.Faint);
        Words(theme, KeyName, Face(Inter, 600, Px(0.5), Px(14)), Px(14), Palette.Snow);

        Stack(theme, Column, "VBoxContainer", 0);
        Stack(theme, Heading, "VBoxContainer", Px(4));
        Stack(theme, Lines, "VBoxContainer", Px(2));
        Stack(theme, LineWords, "VBoxContainer", Px(2));
        Stack(theme, Choices, "HBoxContainer", Px(34));
        Stack(theme, HintBar, "HBoxContainer", Px(36));
        Stack(theme, HintPair, "HBoxContainer", Px(10));
        Gap(theme, GapLarge, Px(64));
        Gap(theme, GapSmall, Px(28));
        // Words that aren't lines start where the lines' words do, right of the lines' marks.
        var lineLeft = Px(26);
        theme.SetTypeVariation(Indent, "MarginContainer");
        theme.SetConstant("margin_left", Indent, lineLeft);

        theme.SetTypeVariation(KeyCap, "PanelContainer");
        theme.SetStylebox("panel", KeyCap, Cap(Px(5), Px(9), Px(3), Math.Max(1, Px(1))));
        theme.SetTypeVariation(ButtonCap, "PanelContainer");
        theme.SetStylebox("panel", ButtonCap, Cap(Px(14), Px(8), Px(3), Math.Max(1, Px(1))));

        theme.SetConstant("left", Line, lineLeft);
        theme.SetConstant("right", Line, Px(32));
        theme.SetConstant("top", Line, Px(10));
        theme.SetConstant("bottom", Line, Px(12));
        theme.SetConstant("mark", Line, Math.Max(2, Px(3)));
        theme.SetConstant("shift", Line, Px(10));
        theme.SetConstant("underline", Line, Math.Max(2, Px(2)));
        theme.SetConstant("underline_gap", Line, Px(5));
        theme.SetColor("mark", Line, Palette.Rope.Paint());
        theme.SetColor("glass", Line, Palette.Chosen.Paint());

        // The column of words stands a little left of a third of the way down, its lines' marks in
        // the margin left of the words, so the words of the heading and of the lines start together.
        theme.SetConstant("left", Screen, Px(140));
        theme.SetConstant("top", Screen, Px(236));
        theme.SetConstant("width", Screen, Px(760));
        theme.SetConstant("slide", Screen, Px(28));
        theme.SetConstant("hints_bottom", Screen, Px(60));
        theme.SetConstant("shade_words", Screen, Px(820));
        theme.SetConstant("shade_end", Screen, Px(1320));
        theme.SetConstant("shade_bottom", Screen, Px(220));

        Controls(theme, scale);
        return theme;
    }

    /// <summary>The colour for Godot.</summary>
    public static Color Paint(this Rgba colour) => new(colour.R / 255f, colour.G / 255f, colour.B / 255f, (float)colour.A);

    private static void Words(Theme theme, string name, Font font, int size, Rgba colour)
    {
        theme.SetTypeVariation(name, "Label");
        theme.SetFont("font", name, font);
        theme.SetFontSize("font_size", name, size);
        theme.SetColor("font_color", name, colour.Paint());
    }

    private static void Stack(Theme theme, string name, string type, int separation)
    {
        theme.SetTypeVariation(name, type);
        theme.SetConstant("separation", name, separation);
    }

    /// <summary>A gap down a column: an empty container its margin high.</summary>
    private static void Gap(Theme theme, string name, int height)
    {
        theme.SetTypeVariation(name, "MarginContainer");
        theme.SetConstant("margin_top", name, height);
    }

    private static StyleBoxFlat Cap(int corner, int across, int down, int border)
    {
        var cap = new StyleBoxFlat
        {
            BgColor = new Color(1, 1, 1, 0.1f),
            BorderColor = new Color(1, 1, 1, 0.42f),
            AntiAliasing = true,
            ContentMarginLeft = across,
            ContentMarginRight = across,
            ContentMarginTop = down,
            ContentMarginBottom = down,
        };
        cap.SetBorderWidthAll(border);
        cap.SetCornerRadiusAll(corner);
        return cap;
    }

    /// <summary>Godot's own buttons and panels in the same look, for screens still to come: dark glass
    /// with a hairline edge, the rope's orange edge on the chosen one.</summary>
    private static void Controls(Theme theme, double scale)
    {
        int Px(double size) => Math.Max(1, (int)Math.Round(size * scale));
        StyleBoxFlat Box(Rgba fill, Rgba edge, int width)
        {
            var box = new StyleBoxFlat
            {
                BgColor = fill.Paint(),
                BorderColor = edge.Paint(),
                AntiAliasing = true,
                ContentMarginLeft = Px(22),
                ContentMarginRight = Px(22),
                ContentMarginTop = Px(10),
                ContentMarginBottom = Px(12),
            };
            box.SetBorderWidthAll(width);
            box.SetCornerRadiusAll(Px(4));
            return box;
        }

        theme.SetFont("font", "Button", Face(Jost, 500, Px(3)));
        theme.SetFontSize("font_size", "Button", Px(22));
        theme.SetColor("font_color", "Button", Palette.Mist.Paint());
        theme.SetColor("font_hover_color", "Button", Palette.Snow.Paint());
        theme.SetColor("font_focus_color", "Button", Palette.Snow.Paint());
        theme.SetColor("font_pressed_color", "Button", Palette.Snow.Paint());
        theme.SetColor("font_disabled_color", "Button", Palette.Snow.WithAlpha(0.35).Paint());
        theme.SetStylebox("normal", "Button", Box(Palette.Glass, Palette.Hairline, Math.Max(1, Px(1))));
        theme.SetStylebox("hover", "Button", Box(Palette.Glass, Palette.Snow.WithAlpha(0.4), Math.Max(1, Px(1))));
        theme.SetStylebox("pressed", "Button", Box(Palette.Glass, Palette.Rope, Math.Max(1, Px(1))));
        theme.SetStylebox("disabled", "Button", Box(Palette.Glass.WithAlpha(0.4), Palette.Hairline, Math.Max(1, Px(1))));
        theme.SetStylebox("focus", "Button", Box(new Rgba(0, 0, 0, 0), Palette.Rope, Math.Max(2, Px(2))));
        theme.SetStylebox("panel", "PanelContainer", Box(Palette.Glass, Palette.Hairline, Math.Max(1, Px(1))));
        theme.SetStylebox("panel", "Panel", Box(Palette.Glass, Palette.Hairline, Math.Max(1, Px(1))));
        theme.SetColor("color", "HSeparator", Palette.Hairline.Paint());
    }

    /// <summary>A face of a variable font: how heavy, how far apart its letters, and for Inter the
    /// size it's drawn at, which it shapes its letters for.</summary>
    private static FontVariation Face(FontFile font, int weight, int spacing, double opticalSize = 0)
    {
        var axes = new Godot.Collections.Dictionary { [Tag("wght")] = weight };
        if (opticalSize > 0)
        {
            axes[Tag("opsz")] = Math.Clamp(opticalSize, 14, 32);
        }
        return new FontVariation { BaseFont = font, VariationOpentype = axes, SpacingGlyph = spacing };
    }

    private static long Tag(string name) => TextServerManager.GetPrimaryInterface().NameToTag(name);
}
