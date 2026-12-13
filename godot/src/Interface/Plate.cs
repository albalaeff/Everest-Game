using Godot;

namespace Everest.Interface;

/// <summary>
/// The dark glass behind each part of the climb's screen (#406, docs/design/godot-interface.md →
/// The climb's screen): a rounded panel of the night's blue, nearly opaque (`Palette.Plate`), so
/// light words and pictures on it read as well over sunlit snow as over a night sky; a red one for a
/// warning, the sun on the ice. Plain panels, not blurred glass: they're on the screen the whole
/// climb, and a blur would copy the screen every frame for little a player could see behind them.
/// </summary>
public sealed partial class Plate : PanelContainer
{
    private readonly string _look;

    /// <summary>A plate in <paramref name="look"/> (<see cref="GameTheme.Plate"/> or
    /// <see cref="GameTheme.PlateSmall"/>), red if it's a <paramref name="warning"/>.</summary>
    public Plate(string look = GameTheme.Plate, bool warning = false)
    {
        _look = look;
        MouseFilter = MouseFilterEnum.Ignore;
        Warning = warning;
    }

    /// <summary>Whether the plate is the warning's red.</summary>
    public bool Warning
    {
        get => ThemeTypeVariation == GameTheme.PlateWarning;
        set => ThemeTypeVariation = value ? GameTheme.PlateWarning : _look;
    }
}
