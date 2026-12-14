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
public static partial class GameTheme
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

    /// <summary>The climb's own screen (docs/design/godot-interface.md → The climb's screen): its
    /// instruments' numbers and their units, the sun's time on its plate, Pemba's name and words as
    /// the film's subtitles, a coach's card's topic and words and steps, a key's cap for what to do
    /// now, and the words beside it; where each stands (<see cref="Hud"/>).</summary>
    public const string Readout = "Readout";
    public const string ReadoutUnit = "ReadoutUnit";
    public const string Status = "Status";
    public const string Who = "Who";
    public const string Said = "Said";
    public const string CardTopic = "CardTopic";
    public const string CardWords = "CardWords";
    public const string StepWords = "StepWords";
    public const string KeyCapNow = "KeyCapNow";
    public const string KeyNameNow = "KeyNameNow";
    public const string Prompt = "Prompt";
    public const string Flow = "Flow";
    public const string Mark = "Mark";
    public const string Hud = "Hud";

    /// <summary>The climb's screen's dark glass (<see cref="Interface.Plate"/>), roomy, small, and
    /// small in the warning's red; keys' caps side by side.</summary>
    public const string Plate = "Plate";
    public const string PlateSmall = "PlateSmall";
    public const string PlateWarning = "PlateWarning";
    public const string CapRow = "CapRow";

    /// <summary>A sheet over the climb (the pack, the self-check): its name, a section's name, an
    /// item's name, how many, the words under it, a small thing named beside its picture, a big
    /// reading; where it stands (<see cref="Sheet"/>).</summary>
    public const string SheetTitle = "SheetTitle";
    public const string Section = "Section";
    public const string ItemName = "ItemName";
    public const string ItemCount = "ItemCount";
    public const string ItemNote = "ItemNote";
    public const string Chip = "Chip";
    public const string BigReading = "BigReading";
    public const string Sheet = "Sheet";

    /// <summary>A grid's square's count (<see cref="Tile"/>), a word under a dial, a dial's number and
    /// its unit, a symptom's name under its glyph.</summary>
    public const string TileCount = "TileCount";
    public const string Caption = "Caption";
    public const string DialNumber = "DialNumber";
    public const string DialUnit = "DialUnit";
    public const string SymptomName = "SymptomName";

    internal static readonly FontFile Jost = GD.Load<FontFile>("res://fonts/Jost.ttf");
    internal static readonly FontFile Inter = GD.Load<FontFile>("res://fonts/Inter.ttf");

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
        Climb(theme, scale);
        Debrief(theme, scale);
        BaseCampTheme.Add(theme, scale);
        return theme;
    }

    /// <summary>The climb's screen and its sheets: numbers in Jost's light face, as an instrument's
    /// dial writes them, each digit as wide as the next so a changing clock doesn't shuffle; names
    /// in its small spaced capitals in the ice's blue; sentences in Inter; all of it on dark plates,
    /// which keep it readable over sunlit snow.</summary>
    private static void Climb(Theme theme, double scale)
    {
        int Px(double size) => Math.Max(1, (int)Math.Round(size * scale));

        Words(theme, Readout, Face(Jost, 300, Px(1), 0, true), Px(40), Palette.Snow);
        Words(theme, ReadoutUnit, Face(Jost, 400, Px(1)), Px(20), Palette.Mist);
        Words(theme, Status, Face(Jost, 400, Px(1), 0, true), Px(22), Palette.Snow);
        Words(theme, Who, Face(Jost, 500, Px(4)), Px(15), Palette.Rope);
        Words(theme, Said, Face(Inter, 500, 0, Px(26)), Px(26), Palette.Snow);
        Words(theme, CardTopic, Face(Jost, 500, Px(4)), Px(14), Palette.Ice);
        Words(theme, CardWords, Face(Inter, 400, 0, Px(19)), Px(19), Palette.Snow);
        Words(theme, StepWords, Face(Inter, 500, 0, Px(17)), Px(17), Palette.Snow);
        Words(theme, KeyNameNow, Face(Inter, 700, Px(0.5), Px(14)), Px(14), Palette.RopeInk);
        Words(theme, Prompt, Face(Inter, 500, 0, Px(18)), Px(18), Palette.Snow);
        Words(theme, Mark, Face(Jost, 500, Px(3)), Px(14), Palette.Snow);

        theme.SetTypeVariation(KeyCapNow, "PanelContainer");
        var now = Cap(Px(5), Px(9), Px(3), 0);
        now.BgColor = Palette.Rope.Paint();
        theme.SetStylebox("panel", KeyCapNow, now);
        Stack(theme, CapRow, "HBoxContainer", Px(4));
        theme.SetTypeVariation(Plate, "PanelContainer");
        theme.SetStylebox("panel", Plate, Glass(Palette.Plate, Palette.Hairline, Px(14), Px(20), Px(12), Math.Max(1, Px(1))));
        theme.SetTypeVariation(PlateSmall, "PanelContainer");
        theme.SetStylebox("panel", PlateSmall, Glass(Palette.Plate, Palette.Hairline, Px(12), Px(16), Px(10), Math.Max(1, Px(1))));
        theme.SetTypeVariation(PlateWarning, "PanelContainer");
        theme.SetStylebox("panel", PlateWarning, Glass(Palette.PlateDanger, Palette.Danger.WithAlpha(0.45), Px(12), Px(16), Px(10), Math.Max(1, Px(1))));
        theme.SetTypeVariation(Flow, "HFlowContainer");
        theme.SetConstant("h_separation", Flow, Px(4.5));
        theme.SetConstant("v_separation", Flow, Px(5));


        // Where the climb's screen puts things: its margins at the screen's edges, how far up the
        // keys and the subtitles stand, how wide the subtitles and the coach's card run.
        theme.SetConstant("left", Hud, Px(56));
        theme.SetConstant("top", Hud, Px(44));
        theme.SetConstant("right", Hud, Px(56));
        theme.SetConstant("keys_bottom", Hud, Px(52));
        theme.SetConstant("said_bottom", Hud, Px(150));
        theme.SetConstant("said_width", Hud, Px(1120));
        theme.SetConstant("card_width", Hud, Px(470));
        theme.SetConstant("ring", Hud, Px(26));
        theme.SetConstant("line", Hud, Math.Max(2, Px(2)));
        theme.SetConstant("gap", Hud, Px(22));
        theme.SetConstant("small_gap", Hud, Px(8));
        theme.SetConstant("icon", Hud, Px(30));
        theme.SetConstant("key_icon", Hud, Px(24));
        theme.SetConstant("plate_gap", Hud, Px(10));

        Words(theme, SheetTitle, Face(Jost, 300, Px(7)), Px(50), Palette.Snow);
        Words(theme, Section, Face(Jost, 500, Px(4)), Px(14), Palette.Ice);
        Words(theme, ItemName, Face(Jost, 500, Px(3)), Px(20), Palette.Snow);
        Words(theme, ItemCount, Face(Jost, 300, Px(1), 0, true), Px(30), Palette.Snow);
        Words(theme, ItemNote, Face(Inter, 400, 0, Px(16)), Px(16), Palette.Faint);
        Words(theme, Chip, Face(Inter, 500, 0, Px(16)), Px(16), Palette.Mist);
        Words(theme, BigReading, Face(Jost, 300, Px(1.5), 0, true), Px(40), Palette.Snow);
        Words(theme, TileCount, Face(Jost, 500, Px(0.5), 0, true), Px(19), Palette.Snow);
        Words(theme, Caption, Face(Inter, 500, 0, Px(18)), Px(18), Palette.Snow);
        Words(theme, DialNumber, Face(Jost, 300, Px(0.5), 0, true), Px(44), Palette.Snow);
        Words(theme, DialUnit, Face(Jost, 400, Px(0.5)), Px(18), Palette.Mist);
        Words(theme, SymptomName, Face(Inter, 500, 0, Px(15)), Px(15), Palette.Snow);
        theme.SetConstant("width", Sheet, Px(700));
        theme.SetConstant("left", Sheet, Px(84));
        theme.SetConstant("right", Sheet, Px(64));
        theme.SetConstant("top", Sheet, Px(92));
        theme.SetConstant("bottom", Sheet, Px(60));
        theme.SetConstant("icon", Sheet, Px(36));
        theme.SetConstant("small_icon", Sheet, Px(26));
        theme.SetConstant("slide", Sheet, Px(36));
        theme.SetConstant("meter", Sheet, Math.Max(2, Px(4)));
        theme.SetConstant("glyph", Sheet, Px(40));
        theme.SetConstant("shadow", Sheet, Px(48));
        theme.SetConstant("tile", Sheet, Px(122));
        theme.SetConstant("tile_icon", Sheet, Px(84));
        theme.SetConstant("small_tile", Sheet, Px(90));
        theme.SetConstant("small_tile_icon", Sheet, Px(62));
        theme.SetConstant("tile_gap", Sheet, Px(14));
        theme.SetConstant("tile_corner", Sheet, Px(12));
        theme.SetConstant("tile_inset", Sheet, Px(10));
        theme.SetConstant("dial", Sheet, Px(140));
        theme.SetConstant("dial_line", Sheet, Px(9));
        theme.SetConstant("symptom", Sheet, Px(42));
        // The god mode's sheet (#485): its glyphs' squares, six across, the one by its name, and the
        // route's profile.
        theme.SetConstant("glyph_tile", Sheet, Px(82));
        theme.SetConstant("glyph_tile_icon", Sheet, Px(44));
        theme.SetConstant("aside_tile", Sheet, Px(58));
        theme.SetConstant("aside_tile_icon", Sheet, Px(32));
        theme.SetConstant("profile", Sheet, Px(140));
        // The tent's sheet (#487): five squares across, the stores' pictures and the chores' glyphs on
        // them, and the glyphs beside a chore's numbers and a feeling's word.
        theme.SetConstant("tent_tile", Sheet, Px(94));
        theme.SetConstant("tent_picture", Sheet, Px(64));
        theme.SetConstant("tent_glyph", Sheet, Px(44));
        theme.SetConstant("tent_gap", Sheet, Px(12));
        theme.SetConstant("mark", Sheet, Px(22));
    }

    /// <summary>The colour for Godot.</summary>
    public static Color Paint(this Rgba colour) => new(colour.R / 255f, colour.G / 255f, colour.B / 255f, (float)colour.A);

    internal static void Words(Theme theme, string name, Font font, int size, Rgba colour)
    {
        theme.SetTypeVariation(name, "Label");
        theme.SetFont("font", name, font);
        theme.SetFontSize("font_size", name, size);
        theme.SetColor("font_color", name, colour.Paint());
    }

    internal static void Stack(Theme theme, string name, string type, int separation)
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

    /// <summary>A plate: <paramref name="fill"/> inside a hairline <paramref name="edge"/>, round cornered.</summary>
    internal static StyleBoxFlat Glass(Rgba fill, Rgba edge, int corner, int across, int down, int border)
    {
        var glass = new StyleBoxFlat
        {
            BgColor = fill.Paint(),
            BorderColor = edge.Paint(),
            AntiAliasing = true,
            ContentMarginLeft = across,
            ContentMarginRight = across,
            ContentMarginTop = down,
            ContentMarginBottom = down,
        };
        glass.SetBorderWidthAll(border);
        glass.SetCornerRadiusAll(corner);
        return glass;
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
    internal static FontVariation Face(FontFile font, int weight, int spacing, double opticalSize = 0, bool tabular = false)
    {
        var axes = new Godot.Collections.Dictionary { [Tag("wght")] = weight };
        if (opticalSize > 0)
        {
            axes[Tag("opsz")] = Math.Clamp(opticalSize, 14, 32);
        }
        var face = new FontVariation { BaseFont = font, VariationOpentype = axes, SpacingGlyph = spacing };
        if (tabular)
        {
            face.OpentypeFeatures = new Godot.Collections.Dictionary { [Tag("tnum")] = 1 };
        }
        return face;
    }

    private static long Tag(string name) => TextServerManager.GetPrimaryInterface().NameToTag(name);
}
