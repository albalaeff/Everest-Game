using System;
using Godot;

namespace Everest.Interface;

/// <summary>One switch for gameplay overlays across scene changes. Menus and interactive sheets stay available.</summary>
internal static class HudVisibility
{
    internal static bool Shown { get; private set; } = !Settings.Load().HideHud;
    private static event Action<bool>? Changed;

    internal static void SetShown(bool shown)
    {
        if (Shown == shown) return;
        Shown = shown;
        Settings.Load().HideHud = !shown;
        Changed?.Invoke(shown);
    }

    // Each scene forwards input from its own HUD, including when started directly.
    internal static bool Handle(Node source, InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false, AltPressed: false,
                CtrlPressed: false, MetaPressed: false, ShiftPressed: false } key ||
            (key.Keycode != Key.F4 && key.PhysicalKeycode != Key.F4) || source.GetTree().Paused)
            return false;

        source.GetViewport().SetInputAsHandled();
        SetShown(!Shown);
        return true;
    }

    internal static void Follow(Node owner, Action<bool> display)
    {
        display(Shown);
        Changed += display;
        owner.TreeExiting += () => Changed -= display;
    }
}
