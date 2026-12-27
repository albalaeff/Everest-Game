using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu.Animals;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    private Herd.Animal _seen = null!;
    // Where a camera that stands is, and what it looks at.
    private (Vector3, Vector3)? _stand;

    /// <summary>Meets the dogs and cows by a list of steps, EVEREST_KTM_HERD_DO, and leaves pictures of it in the folder
    /// EVEREST_KTM_HERD. The steps are told in docs/kathmandu-animals.md.</summary>
    private async void MeetTheHerd()
    {
        string folder = OS.GetEnvironment("EVEREST_KTM_HERD");
        try
        {
            GetViewport().Disable3D = true;
            _hud.Visible = false;
            Trip.Clear();
            Trip.Stow();
            if (_case is not null) ((Node3D)_caseBody).Visible = false;
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (GetNodeOrNull<Node3D>("Suitcase") is { } bag) bag.Visible = false;
            var view = new Camera3D { Far = _camera.Far, Near = .03f };
            AddChild(view);
            SetPhysicsProcess(true);
            // Until every animal, however far, has been put where it is.
            await Live(2.1f);
            foreach (string step in OS.GetEnvironment("EVEREST_KTM_HERD_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                await Meet(step.Split(':'), view, folder);
                GD.Print($"HERD {step} at {Time.GetTicksMsec() / 1000f:F1} s");
            }
            GD.Print("HERD done");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PrintErr("HERD failed " + e);
            GetTree().Quit(1);
        }
    }

    private static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static void Press(Key key, bool down)
    {
        using var press = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down };
        Input.ParseInputEvent(press);
    }

    private static Vector3 Vec(string s) => s.Split(',').Select(Num).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;

    private async Task Live(float seconds)
    {
        for (int i = 0, n = (int)(seconds * 60); i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    // From beside the animal, side, up and ahead of it, to a point on it; or by the player's own eyes.
    private void Aim(Camera3D view, string from, string to, string fov)
    {
        _outsideView = from != "own";
        if (from is "own" or "out")
        {
            _camera.MakeCurrent();
            return;
        }
        view.MakeCurrent();
        var frame = _seen.Solid.GlobalTransform.Orthonormalized();
        view.Fov = Num(fov);
        var at = frame * (Vec(to) * new Vector3(1, 1, -1));
        if (_stand is var (where, was))
        {
            // Unhurried, as one who films turns after what runs about.
            var way = (at - where).Normalized();
            _stand = (where, where + ((was - where).Normalized().Lerp(way, .08f)).Normalized());
            view.LookAtFromPosition(where, _stand.Value.Item2);
        }
        else view.LookAtFromPosition(frame * (Vec(from) * new Vector3(1, 1, -1)), at);
    }

    private async Task Meet(string[] a, Camera3D view, string folder)
    {
        switch (a[0])
        {
            case "hour": _valley.Day.Advance((float)((Num(a[1]) - _valley.Day.LocalHour + 24) % 24 * 300)); await Live(.5f); return;
            case "near": // near:Dog:0:2.5:30  stands so far from the nth of them, so many degrees round from its nose
                {
                    string kind = a[1].Replace('/', ':');
                    var there = _life.Animals.Seen(kind).OrderBy(b => b.GlobalPosition.DistanceSquaredTo(Streets.Gaushala)).ElementAt(int.Parse(a[2], CultureInfo.InvariantCulture));
                    _seen = _life.Animals.All.First(o => o.Solid == there);
                    var off = (-there.GlobalBasis.Z).Rotated(Vector3.Up, Mathf.DegToRad(Num(a[4]))) * Num(a[3]);
                    var at = there.GlobalPosition + off;
                    _feet.Position = at with { Y = _valley.Grade.Height(at) + .05f };
                    (_yaw, _pitch) = (MathF.Atan2(off.X, off.Z), -.45f);
                    _traveller.ResetStance();
                    await Live(.1f);
                    return;
                }
            case "see": _seen = _life.Animals.All.First(o => o.Solid.Name == a[1]); return; // see:Dog13  has to do with that one from here on
            case "wait": await Live(Num(a[1])); return;
            case "until": // until:follows:40  it is about that
                for (int i = 0; i < Num(a[2]) * 60 && _seen.Mind.Doing != a[1].Replace('_', ' '); i++) await Live(1 / 60f);
                return;
            case "walk": // walk:20:3  on foot, that many degrees to the left of ahead, for so many seconds; walk:20:3:run
                {
                    _yaw += Mathf.DegToRad(Num(a[1]));
                    Press(Key.W, true);
                    if (a.Length > 3) Press(Key.Shift, true);
                    await Live(Num(a[2]));
                    Press(Key.W, false);
                    Press(Key.Shift, false);
                    return;
                }
            case "go": _yaw += Mathf.DegToRad(Num(a[1])); Press(Key.W, true); return; // go:20  the same, and on until "stop"
            case "stop": Press(Key.W, false); return;
            case "face": // turns to the animal
                {
                    var to = _seen.Solid.GlobalPosition - Player;
                    _yaw = MathF.Atan2(-to.X, -to.Z);
                    return;
                }
            case "use": Interact(); await Live(.1f); return;
            case "who":
                foreach (var o in _life.Animals.All.OrderBy(o => o.Solid.Position.DistanceTo(Player)).Take(int.Parse(a[1], CultureInfo.InvariantCulture)))
                    GD.Print($"HERD {o.Solid.Name} {o.Solid.Position.DistanceTo(Player):F1} m off: {o.Mind.Doing}, {o.Body.Doing}, {o.Body.Stance}, trust {o.Mind.Trust:F2}, {(o == _seen ? "this one" : "")}");
                GD.Print($"HERD says '{Prompt}', hand {_onFur:F2}, off by {_traveller.GripError * 1000:F0} mm");
                return;
            case "shot": // shot:name:own  or  shot:name:side,up,ahead:side,up,ahead:fov
                await Take(view, folder, a[1] + ".jpg", a);
                GD.Print($"HERD {a[1]}: {_seen.Mind.Doing}, {_seen.Body.Doing}, {_seen.Body.Stance}; {_life.Animals.Drawn}");
                return;
            case "film": // film:name:seconds:pictures a second:as a shot, and then :stay for a camera that stands and turns after it
                {
                    int each = (int)(60 / Num(a[3])), n = (int)(Num(a[2]) * 60 / each);
                    bool stays = a[^1] == "stay";
                    ulong began = Engine.GetPhysicsFrames();
                    for (int i = 0; i < n; i++)
                    {
                        // One frame drawn out of each so many, so that the film keeps the city's own time.
                        for (int k = 0; k < each; k++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        if (stays && i > 0) _stand ??= (view.Position, view.Position - view.Basis.Z);
                        await Take(view, folder, $"{a[1]}{i:0000}.jpg", [.. a[..2], .. a[4..]], 1);
                    }
                    _stand = null;
                    GD.Print($"HERD {a[1]}: {n} pictures of {(Engine.GetPhysicsFrames() - began) / 60f:F2} s");
                    return;
                }
            default: throw new ArgumentException(a[0]);
        }
    }

    private async Task Take(Camera3D view, string folder, string name, string[] a, int drawn = 2)
    {
        GetViewport().Disable3D = false;
        for (int i = 0; i < drawn; i++)
        {
            Aim(view, a[2], a.Length > 3 ? a[3] : "", a.Length > 4 ? a[4] : "");
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        using var seen = GetViewport().GetTexture().GetImage();
        seen.SaveJpg(Path.Combine(folder, name), .92f);
        GetViewport().Disable3D = true;
    }
}
