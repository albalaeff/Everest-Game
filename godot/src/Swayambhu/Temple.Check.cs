using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Swayambhu;
using Godot;

namespace Everest.Swayambhu;

/// <summary>Plays the level from a script, for checks and pictures (debug builds only): EVEREST_TEMPLE is the folder for
/// pictures, EVEREST_TEMPLE_DO the steps, parted by spaces. Time goes on only in the steps, thirty times a second.</summary>
public partial class Temple
{
    private bool _checking = OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_TEMPLE") != "";

    private async void Check()
    {
        var folder = OS.GetEnvironment("EVEREST_TEMPLE");
        try
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
            Directory.CreateDirectory(folder);
            _hud.Hints = 0;
            Pass(.1f);
            foreach (var step in OS.GetEnvironment("EVEREST_TEMPLE_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries)) await Do(folder, step.Split(':'));
            GD.Print("TEMPLE PASS");
        }
        catch (Exception e)
        {
            GD.PrintErr("TEMPLE FAIL " + e);
            GetTree().Quit(1);
            return;
        }
        GetTree().Quit();
    }

    private static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    private void Pass(float seconds, Wish wish = default) { for (float t = 0; t < seconds; t += 1 / 30f) Tick(wish, 1 / 30f); }

    private async Task Do(string folder, string[] a)
    {
        float[] n = a.Length > 1 ? [.. a[^1].Split(',').Select(s => float.TryParse(s, CultureInfo.InvariantCulture, out float v) ? v : 0)] : [];
        switch (a[0])
        {
            case "troop":
                // Waits for the monkeys to be ready: troop:how many
                _tuning = _tuning with { Count = (int)n[0] };
                if (_dig is { } dig) await dig;
                Settle();
                if (_settle is { } settling) await settling;
                Settle();
                GD.Print($"TEMPLE troop {_troop!.Monkeys.Count}");
                break;
            case "hour": _day.Advance((float)((n[0] - _day.LocalHour + 24) % 24 * 300)); Pass(.1f); break;
            case "at": Stand(new(n[0], n[1], n[2]), Mathf.DegToRad(n[3])); if (n.Length > 4) _pitch = Mathf.DegToRad(n[4]); Pass(.1f); break;
            case "look": (_yaw, _pitch) = (Mathf.DegToRad(n[0]), Mathf.DegToRad(n[1])); break;
            // walk:ahead,side,run,seconds
            case "walk": Pass(n[3], new() { Ahead = n[0], Side = n[1], Run = n[2] > 0 }); Tell(); break;
            case "climb":
                // Up the stair along its middle lane to so many metres from the foot, looking where one goes.
                for (int i = 0; i < 30 * 400; i++)
                {
                    var (along, _) = HillPlan.Beside(new(_at.X, _at.Z));
                    if (along >= n[0]) break;
                    var next = HillPlan.OnStair(Mathf.Min(along + 1.2f, HillPlan.Length), n.Length > 1 ? n[1] : 1.4f);
                    _yaw = Mathf.Atan2(_at.X - next.X, _at.Z - next.Z);
                    Tick(new() { Ahead = 1, Run = n.Length > 2 }, 1 / 30f);
                }
                Tell();
                break;
            case "wait": Pass(n[0]); break;
            case "offer": Pass(n[0], new() { Offer = true }); break;
            case "crouch": Pass(n[0], new() { Crouch = true, Offer = n.Length > 1 }); break;
            case "touch": Pass(n[0], new() { Touch = true, Ahead = n.Length > 1 ? n[1] : 0 }); break;
            case "aim": _zoom = n[1]; Pass(n[0], new() { Aim = true }); break;
            case "use": GD.Print($"TEMPLE use '{Offer(false)}'"); Offer(true); Pass(.1f); GD.Print($"TEMPLE says '{Notice}'"); break;
            case "throw": Throw(); Pass(n[0]); break;
            case "clap": Clap(); Pass(n[0]); break;
            case "page": Panel = Enum.Parse<Page>(a[1]); _hud.QueueRedraw(); break;
            case "row": Selection = (int)n[0]; _hud.QueueRedraw(); break;
            case "snap": { var found = Judge(); await Drawn(); using var image = GetViewport().GetTexture().GetImage(); Develop(image, found); GD.Print($"TEMPLE snap {string.Join(' ', found)}: {Notice}"); break; }
            case "tell": Tell(); break;
            case "shot":
                await Drawn();
                using (var image = GetViewport().GetTexture().GetImage()) image.SaveJpg(Path.Combine(folder, a[1] + ".jpg"), .92f);
                GD.Print($"TEMPLE {a[1]} {Time.GetTicksMsec()} ms draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
                break;
        }
    }

    private void Tell() => GD.Print(FormattableString.Invariant($"TEMPLE at {_at} feet {_feet.Position.Y:F2} along {HillPlan.Beside(new(_at.X, _at.Z)).Along:F1} yaw {Mathf.RadToDeg(_yaw):F0} '{Prompt}' toast '{Notice}'"));

    private async Task Drawn()
    {
        Draw();
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
}
