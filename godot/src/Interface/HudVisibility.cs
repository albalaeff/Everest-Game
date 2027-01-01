using System;
using Godot;

namespace Everest.Interface;

/// <summary>One switch for gameplay overlays across scene changes. Menus and interactive sheets stay available.</summary>
internal static class HudVisibility
{
    internal static bool Shown { get; private set; } = true;
    private static event Action<bool>? Changed;

    // Each scene forwards input from its own HUD, including when started directly.
    internal static bool Handle(Node source, InputEvent input)
    {
        if (input is not InputEventKey { Keycode: Key.F4, Pressed: true, Echo: false,
            AltPressed: false, CtrlPressed: false, MetaPressed: false, ShiftPressed: false } || source.GetTree().Paused)
            return false;

        source.GetViewport().SetInputAsHandled();
        Shown = !Shown;
        Changed?.Invoke(Shown);
        return true;
    }

    internal static void Follow(Node owner, Action<bool> display)
    {
        display(Shown);
        Changed += display;
        owner.TreeExiting += () => Changed -= display;
    }
}
