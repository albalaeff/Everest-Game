using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>The debrief's looks and the place banner's (#488, docs/design/godot-interface.md → The
/// debrief): the verdict's word in the spaced capitals of a line's name, coloured by how it went; a
/// tile's number in Jost's light face, its words under it in Inter; the expert's review in Inter, a
/// size up from a coach's card; and a place's name across the top in Jost's lightest face.</summary>
public static partial class GameTheme
{
    public const string Verdict = "Verdict";
    public const string Review = "Review";
    public const string TileValue = "TileValue";
    public const string TileWords = "TileWords";
    public const string TileCaption = "TileCaption";
    public const string Took = "Took";
    public const string PlaceName = "PlaceName";

    /// <summary>A tile of what happened, on the debrief's plate; the plate itself; where things stand.</summary>
    public const string DebriefTile = "DebriefTile";
    public const string DebriefPlate = "DebriefPlate";
    public const string Debriefing = "Debriefing";

    private static void Debrief(Theme theme, double scale)
    {
        int Px(double size) => Math.Max(1, (int)Math.Round(size * scale));

        Words(theme, Verdict, Face(Jost, 500, Px(4)), Px(30), Palette.Snow);
        Words(theme, Review, Face(Inter, 400, 0, Px(21)), Px(21), Palette.Snow);
        Words(theme, TileValue, Face(Jost, 300, Px(1), 0, true), Px(32), Palette.Snow);
        Words(theme, TileWords, Face(Inter, 500, 0, Px(17)), Px(17), Palette.Snow);
        Words(theme, TileCaption, Face(Inter, 500, 0, Px(15)), Px(15), Palette.Faint);
        Words(theme, Took, Face(Jost, 300, Px(1.5), 0, true), Px(44), Palette.Snow);
        Words(theme, PlaceName, Face(Jost, 200, Px(7)), Px(56), Palette.Snow);

        theme.SetTypeVariation(DebriefTile, "PanelContainer");
        theme.SetStylebox("panel", DebriefTile, Glass(new Rgba(255, 255, 255, 0.045), Palette.Hairline, Px(12), Px(16), Px(13), Math.Max(1, Px(1))));
        theme.SetTypeVariation(DebriefPlate, "PanelContainer");
        theme.SetStylebox("panel", DebriefPlate, Glass(Palette.SheetGlass, Palette.Hairline, Px(18), Px(30), Px(26), Math.Max(1, Px(1))));

        // Where the debrief's parts stand, and how big its pictures are drawn.
        theme.SetConstant("plate_width", Debriefing, Px(820));
        theme.SetConstant("plate_right", Debriefing, Px(64));
        theme.SetConstant("top", Debriefing, Px(150));
        theme.SetConstant("gap", Debriefing, Px(22));
        theme.SetConstant("small_gap", Debriefing, Px(10));
        theme.SetConstant("tile_gap", Debriefing, Px(12));
        theme.SetConstant("tile_icon", Debriefing, Px(34));
        theme.SetConstant("gear_icon", Debriefing, Px(46));
        theme.SetConstant("section_icon", Debriefing, Px(24));
        theme.SetConstant("badge", Debriefing, Px(108));
        theme.SetConstant("eyebrow_icon", Debriefing, Px(22));
        theme.SetConstant("bar_width", Debriefing, Px(560));
        theme.SetConstant("bar_height", Debriefing, Px(54));
        theme.SetConstant("strip_width", Debriefing, Px(560));
        theme.SetConstant("title_width", Debriefing, Px(800));
        theme.SetConstant("strip_height", Debriefing, Px(26));
        theme.SetConstant("line", Debriefing, Math.Max(2, Px(2)));
        theme.SetConstant("banner_top", Debriefing, Px(40));
        theme.SetConstant("banner_strip", Debriefing, Px(460));
    }
}
