using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // Set EVEREST_KTM_STROLL to "name:x,z:yaw,pitch:view:keys[:ticks]" entries, and EVEREST_KTM_BAZAAR to an output folder.
    // The player stands at x,z (metres from Asan's centre) and the keys are pressed for them, "W2.5,WD.6,^W1,-.5" being
    // two and a half seconds forward, a bit to the right as well, a second's run and half a second's rest; < and > turn.
    // The view is "own" (first person), "out" (the game's own camera behind) or "side,up,ahead[,aim]" from the player's
    // place and first heading. A picture is taken every so many ticks. Run it with --fixed-fps 60. Debug builds only.
    private async void Stroll()
    {
        string folder = OS.GetEnvironment("EVEREST_KTM_BAZAAR");
        static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        if (OS.GetEnvironment("EVEREST_KTM_HOUR") is { Length: > 0 } hour) _valley.Day.Advance((float)((Number(hour) - _valley.Day.LocalHour + 24) % 24 * 300));
        int settle = OS.GetEnvironment("EVEREST_KTM_WARM") is { Length: > 0 } warm ? int.Parse(warm, CultureInfo.InvariantCulture) : 240;
        _hud.Visible = false;
        if (GetNodeOrNull<Node3D>("Suitcase") is { } bag) bag.Visible = false;
        Trip.Clear();
        Trip.Stow();
        Vehicle.Driving = false;
        var view = new Camera3D { Far = _camera.Far, Near = .05f };
        AddChild(view);
        foreach (string entry in OS.GetEnvironment("EVEREST_KTM_STROLL").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = entry.Split(':');
            var at = part[1].Split(',').Select(Number).ToArray();
            var turn = part[2].Split(',').Select(Number).ToArray();
            var spot = Streets.Ason + Streets.P(at[0], at[1]);
            int ticks = part.Length > 5 ? (int)Number(part[5]) : 2, tick = 0, picture = 0;
            _outsideView = part[3] != "own";
            GetViewport().Disable3D = true;
            for (int i = 0; i < settle; i++)
            {
                _feet.Position = spot with { Y = _valley.Grade.Height(spot) + .03f };
                (_yaw, _pitch) = (Mathf.DegToRad(turn[0]), Mathf.DegToRad(turn[1]));
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            var frame = new Basis(Vector3.Up, _yaw);
            foreach (string keys in part[4].Split(','))
            {
                int n = keys.TakeWhile(c => !char.IsDigit(c) && c != '.').Count();
                Hold(keys[..n], true);
                for (int i = 0; i < Number(keys[n..]) * 60; i++, tick++)
                {
                    bool shoot = tick % ticks == 0 && folder.Length > 0;
                    GetViewport().Disable3D = !shoot;
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    if (part[3] is "own" or "out") _camera.MakeCurrent();
                    else
                    {
                        var from = part[3].Split(',').Select(Number).ToArray();
                        view.MakeCurrent();
                        view.Fov = 55;
                        view.Position = Player + frame * new Vector3(from[0], from[1], -from[2]);
                        view.LookAt(Player + Vector3.Up * (from.Length > 3 ? from[3] : 1));
                    }
                    if (!shoot) continue;
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var image = GetViewport().GetTexture().GetImage();
                    image.SaveJpg(System.IO.Path.Combine(folder, $"{part[0]}-{picture++:000}.jpg"), .92f);
                }
                Hold(keys[..n], false);
            }
            GD.Print($"STROLL {part[0]} {picture} pictures, at {Player - Streets.Ason}");
        }
        GD.Print("STROLL done");
        GetTree().Quit();
    }

    // The keys "W", "^WD" and so on, held down or let go of as at the keyboard.
    private static void Hold(string keys, bool down)
    {
        foreach (char c in keys)
        {
            var key = c switch { 'W' => Key.W, 'A' => Key.A, 'S' => Key.S, 'D' => Key.D, 'E' => Key.E, '^' => Key.Shift, '<' => Key.Left, '>' => Key.Right, _ => Key.None };
            if (key == Key.None) continue;
            using var e = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down };
            Input.ParseInputEvent(e);
        }
        Input.FlushBufferedEvents();
    }
}
