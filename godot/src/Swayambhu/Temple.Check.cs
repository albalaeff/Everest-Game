using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Swayambhu;
using Everest.Interface;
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
        // Whoever has left by the road is on the way to another scene.
        if (!_leaving) Screens.Leave(GetTree());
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
                if (HillPlan.Beside(new(_at.X, _at.Z)).Along < n[0] - .5f) throw new InvalidOperationException("the climb ended at " + _at);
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
            case "check-photo-write": await CheckPhotoWrite(); break;
            case "tell": Tell(); break;
            // Looks at the nth who is doing something, a pilgrim's clip or a monkey's aim or way of going, from beside: spy:Clip:side,up,ahead,fov[,nth]. spy:off ends it.
            case "spy": Spy(a[1], n); break;
            // From one place to another, so many degrees wide: cam:x,y,z,x,y,z,fov. spy:off ends it.
            case "cam":
                _body.Away = true;
                _spy = () => { _camera.Fov = n[6]; return new Transform3D(Basis.Identity, new(n[0], n[1], n[2])).LookingAt(new(n[3], n[4], n[5])); };
                break;
            case "crowd": Crowd(n[0]); break;
            // film:name:ahead,side,run,seconds[,offer] writes thirty pictures a second.
            case "film":
                Directory.CreateDirectory(Path.Combine(folder, a[1]));
                for (int i = 0; i < n[3] * 30; i++)
                {
                    Tick(new() { Ahead = n[0], Side = n[1], Run = n[2] > 0, Offer = n.Length > 4 }, 1 / 30f);
                    Draw();
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var frame = GetViewport().GetTexture().GetImage();
                    frame.SaveJpg(Path.Combine(folder, a[1], $"{i:D4}.jpg"), .93f);
                }
                GD.Print($"TEMPLE film {a[1]} {Time.GetTicksMsec()} ms");
                break;
            // Who is within so many metres of the camera, and what they are at.
            case "who":
                foreach (var m in _troop!.Monkeys.OrderBy(m => Distance(m)).TakeWhile(m => Distance(m) < n[0]))
                    GD.Print(FormattableString.Invariant($"TEMPLE who {_troop.Monkeys.IndexOf(m)} {m.Role} {m.Aim} {m.Body.Act} {m.Way.Going} at {m.At:F2} root {m.Body.Root.Y:F2} ahead {m.Body.Ahead:F1} up {m.Body.Up:F1} pelvis {m.Body.Rig.At[0].Y - m.Body.Root.Y:F2} back {System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, m.Body.Rig.Turn[0]).Y:F2} with {(m.Bond?.Other(m) is { } o ? _troop.Monkeys.IndexOf(o) : -1)} mother {(m.Mother is { } mum ? _troop.Monkeys.IndexOf(mum) : -1)}"));
                float Distance(Core.Swayambhu.Monkeys.Monkey m) => _camera.GlobalPosition.DistanceTo(new(m.At.X, m.At.Y, m.At.Z));
                break;
            case "hud": _hud.Visible = n[0] > 0; break;
            case "shot":
                await Drawn();
                using (var image = GetViewport().GetTexture().GetImage()) image.SaveJpg(Path.Combine(folder, a[1] + ".jpg"), .92f);
                GD.Print($"TEMPLE {a[1]} {Time.GetTicksMsec()} ms draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
                break;
        }
    }

    private Func<Transform3D>? _spy;

    private void Spy(string what, float[] n)
    {
        (_spy, _body.Away) = (null, n.Length >= 4);
        if (n.Length < 4) return;
        int nth = n.Length > 4 ? (int)n[4] : 0;
        float turned = 0;
        Func<(Vector3, float)> whom;
        float high;
        if (Enum.TryParse<Everest.Kathmandu.Asan.Clip>(what, out var clip))
        {
            Pilgrims.Soul? Who() => _people.Souls.Where(s => !s.Away && s.Clip == clip && s.Blend >= 1).ElementAtOrDefault(nth);
            for (int i = 0; i < 180 && Who() is null; i++) Pass(.5f);
            var soul = Who() ?? throw new InvalidOperationException("nobody does " + what);
            (whom, high) = (() => (soul.At, soul.Yaw), clip == Everest.Kathmandu.Asan.Clip.Rest ? .75f : .95f);
        }
        else
        {
            // An aim, or else a way of going: Sliding, Hanging, Flying.
            bool aims = Enum.TryParse<Core.Swayambhu.Monkeys.Aim>(what, out var aim);
            var going = aims ? default : Enum.Parse<Core.Swayambhu.Monkeys.Going>(what);
            // One that can be seen: the picture is taken from the first side with nothing between.
            Core.Swayambhu.Monkeys.Monkey? Who() => _troop!.Monkeys.Where(m => (aims ? m.Aim == aim : m.Way.Going == going) && Clear(m)).ElementAtOrDefault(nth);
            bool Clear(Core.Swayambhu.Monkeys.Monkey m)
            {
                Vector3 at = new(m.At.X, m.At.Y + .28f, m.At.Z), ahead = new(m.Body.Ahead.X, 0, m.Body.Ahead.Z);
                float yaw = Mathf.Atan2(ahead.X, ahead.Z);
                for (int i = 0; i < 8; i++)
                {
                    turned = i * Mathf.Pi / 4;
                    var eye = at + new Vector3(-n[0], n[1] - .28f, n[2]).Rotated(Vector3.Up, yaw + turned);
                    if (Seen(eye, at) && Seen(eye, at + ahead * .8f) && Seen(eye, at - ahead * .8f)) return true;
                }
                return false;
            }
            bool Seen(Vector3 from, Vector3 to) => GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, 1)).Count == 0
                && GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(to, from, 1)).Count == 0;
            for (int i = 0; i < 900 && Who() is null; i++) Pass(.1f);
            var monkey = Who() ?? throw new InvalidOperationException("no monkey does " + what);
            (whom, high) = (() => (new(monkey.At.X, monkey.At.Y, monkey.At.Z), Mathf.Atan2(monkey.Body.Ahead.X, monkey.Body.Ahead.Z)), .28f);
        }
        // From the side it was on when it began, following softly: a camera that turned with them would make one giddy.
        var (seen, facing) = whom();
        facing += turned;
        _spy = () =>
        {
            var at = whom().Item1;
            seen = seen.Lerp(at, .2f);
            var eye = seen + new Vector3(-n[0], n[1], n[2]).Rotated(Vector3.Up, facing);
            _camera.Fov = n[3];
            return new Transform3D(Basis.Identity, eye).LookingAt(seen.Lerp(at, .7f) + Vector3.Up * high);
        };
        _camera.GlobalTransform = _spy();
        GD.Print($"TEMPLE spies {what} at {whom().Item1}");
    }

    // Lets the pilgrims live for a while and says how smoothly they went.
    private void Crowd(float seconds)
    {
        var souls = _people.Souls;
        var was = souls.ToDictionary(s => s, s => (s.At, s.Yaw, s.Away));
        float jump = 0, turn = 0, close = 9, still = 0;
        string who = "", pair = "", spin = "", stop = "";
        var seen = new Dictionary<string, int>();
        double cost = 0;
        int tight = 0;
        _people.Hurried = true;
        for (float t = 0; t < seconds; t += 1 / 60f)
        {
            ulong before = Time.GetTicksUsec();
            _people.Step(1 / 60f, _feet.Position, _troop, (float)_day.LocalHour);
            cost += Time.GetTicksUsec() - before;
            foreach (var s in souls)
            {
                if (s.Away) { was[s] = (s.At, s.Yaw, true); continue; }
                var (at, yaw, away) = was[s];
                if (!away && at.DistanceTo(s.At) is var d && d > jump) (jump, who) = (d, $"{s.Clip} after {s.Was} at {s.At} along {s.Along:F1} at {t:F1} s");
                if (!away && Mathf.Abs(Mathf.AngleDifference(yaw, s.Yaw)) is var r && r > turn) (turn, spin) = (r, $"{s.Clip} at {s.At}");
                was[s] = (s.At, s.Yaw, false);
                if (s.Stuck > still) (still, stop) = (s.Stuck, $"{s.Clip} at {s.At} at {t:F1} s");
                seen[s.Clip.ToString()] = seen.GetValueOrDefault(s.Clip.ToString()) + 1;
                foreach (var o in souls)
                {
                    if (o == s || o.Away) continue;
                    float near = o.At.DistanceTo(s.At);
                    if (near < .3f) tight++;
                    if (near < close) (close, pair) = (near, $"{s.Clip} and {o.Clip} at {s.At} at {t:F1} s");
                }
            }
        }
        _people.Hurried = false;
        foreach (var s in souls.Where(s => !s.Away && s.Stuck > 5)) GD.Print($"TEMPLE held up {s.Stuck:F0} s: {s.Clip} at {s.At} going {s.Going} on the stair {s.OnStair} along {s.Along:F2} off {s.Off:F2} yaw {Mathf.RadToDeg(s.Yaw):F0}");
        GD.Print($"TEMPLE crowd: {souls.Count(s => !s.Away)} of {souls.Count} about, {cost / (seconds * 60) / 1000:F3} ms a step; longest step {jump * 1000:F0} mm by {who}; fastest turn {Mathf.RadToDeg(turn) * 60:F0} degrees a second by {spin}; nearest two {close:F2} m, {pair}, {tight / 120f:F1} s closer than 0.3 m; longest halt {still:F1} s by {stop}");
        if (jump > .035f || Mathf.RadToDeg(turn) * 60 > 200 || tight > 120 || still > 20) throw new InvalidOperationException("the pilgrims jump, spin, walk through each other or stand in each other's way");
        GD.Print("TEMPLE crowd: " + string.Join(", ", seen.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value / (seconds * 60):F1}")));
    }

    // Exercise the real print path with a fresh runner profile and a rendered frame.
    private async Task CheckPhotoWrite()
    {
        if (Directory.Exists(Folder)) throw new InvalidOperationException("The photo check needs a new save folder.");
        await Drawn();
        using var image = GetViewport().GetTexture().GetImage();
        if (image.IsEmpty()) throw new InvalidOperationException("The photo check needs a rendered image.");

        Develop(image, [("eyes", 1)]);
        var existing = Path.Combine(Folder, "eyes.jpg");
        if (!File.Exists(existing) || Album.Load(Book).Prints["eyes"].Stars != 1)
            throw new InvalidOperationException("The reference photo did not reach the notebook.");
        var notebook = File.ReadAllText(Book);
        var blocked = Path.Combine(Folder, "vajra.jpg");
        Directory.CreateDirectory(blocked);

        Develop(image, [("vajra", 2)]);
        bool phantomPrint = _album.Prints.ContainsKey("vajra");
        bool changedNotebook = File.ReadAllText(Book) != notebook;
        GD.Print($"PHOTO BLOCKED phantom={phantomPrint} notebookChanged={changedNotebook} notice={Notice}");
        if (phantomPrint || changedNotebook || !_album.Better("vajra", 2) ||
            Notice != "The picture could not be saved.")
            throw new InvalidOperationException("A failed photo write must leave the subject retryable and the notebook unchanged.");

        Develop(image, [("vajra", 2), ("eyes", 2)]);
        var mixed = Album.Load(Book);
        if (mixed.Prints.ContainsKey("vajra") || mixed.Prints["eyes"].Stars != 2 ||
            !Notice.Contains("Some pictures could not be saved.", StringComparison.Ordinal))
            throw new InvalidOperationException("A mixed shot must retain its successful print and report the failed write.");
        GD.Print("PHOTO PARTIAL successful print retained, blocked subject omitted");

        var previous = File.ReadAllBytes(existing);
        using (File.Open(existing, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read))
            Develop(image, [("eyes", 3)]);
        if (!File.ReadAllBytes(existing).SequenceEqual(previous) || Album.Load(Book).Prints["eyes"].Stars != 2 ||
            !_album.Better("eyes", 3) || Notice != "The picture could not be saved.")
            throw new InvalidOperationException("A failed upgrade must preserve the previous JPEG and score.");
        GD.Print("PHOTO LOCKED previous bytes and score preserved");

        Directory.Delete(blocked);
        Develop(image, [("vajra", 2)]);
        using var saved = new Image();
        if (!File.Exists(blocked) || saved.LoadJpgFromBuffer(File.ReadAllBytes(blocked)) != Error.Ok ||
            saved.GetWidth() != 1280 || Album.Load(Book).Prints["vajra"].Stars != 2 || _album.Better("vajra", 2))
            throw new InvalidOperationException("The same score did not produce a readable JPEG and durable print on retry.");
        if (Directory.EnumerateFiles(Folder, "*.tmp").Any())
            throw new InvalidOperationException("The photo write left temporary files.");
        GD.Print("PHOTO RETRY same score saved and decoded at 1280px");

        // A legacy notebook may already have credited a missing image.
        var missing = Path.Combine(Folder, "harati.jpg");
        _album.Prints["harati"] = new(3, "harati.jpg", _day.Day, _day.Minute);
        _album.Save(Book);
        Remember();
        if (!CanDevelop("harati", 3)) throw new InvalidOperationException("The legacy photo is not offered for repair.");
        Develop(image, [("harati", 2)]);
        if (File.Exists(missing) || Album.Load(Book).Prints["harati"].Stars != 3)
            throw new InvalidOperationException("Repair must not lower a legacy print's score.");
        Develop(image, [("harati", 3)]);
        if (!File.Exists(missing) || saved.LoadJpgFromBuffer(File.ReadAllBytes(missing)) != Error.Ok ||
            Album.Load(Book).Prints["harati"].Stars != 3)
            throw new InvalidOperationException("An equal shot did not repair the legacy missing JPEG.");
        Develop(image, [("harati", 3)]);
        if (CanDevelop("harati", 3) || Notice != "You have a better one of that already.")
            throw new InvalidOperationException("An existing equal-score JPEG must keep the original rejection.");
        GD.Print("PHOTO LEGACY missing JPEG repaired at the same score; downgrade rejected");
    }

    private void Tell() => GD.Print(FormattableString.Invariant($"TEMPLE at {_at} feet {_feet.Position.Y:F2} along {HillPlan.Beside(new(_at.X, _at.Z)).Along:F1} yaw {Mathf.RadToDeg(_yaw):F0} '{Prompt}' toast '{Notice}'"));

    private async Task Drawn()
    {
        Draw();
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
}
