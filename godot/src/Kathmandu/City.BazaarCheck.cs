using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Traffic;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // Set EVEREST_KTM_BAZAAR to an output folder and EVEREST_KTM_SHOTS to "name:x,y,z:yaw,pitch[:fov]"
    // entries, metres from Asan's centre (y above the ground, degrees). "name:@Climb:side,up,ahead:fov[:since]"
    // waits for a pigeon that has been climbing for so many seconds and looks at it from there.
    // "name:=Bus:side,up,ahead:fov[:nth[:aim]]" goes along with the nth nearest bus, "=Hero" is the player's own car
    // at the airport: the camera's place from its middle, the height it looks at. "=Drive" puts it on the nth street
    // with the player at the wheel, its lamps on when others have theirs, "=Seat" looks from the driver's eyes.
    // "name:=Kora:side,up,ahead:fov[:bearing[:seconds]]" walks the player round the stupa for a while with a hand on the
    // wheels, and looks at them from there, or through their own eyes from 0,0,0. "=Spin", "=Light" or any other clip looks
    // at the nth nearest to the south gate of those round the stupa who are at it: side is their left.
    // "name:=Palm:side,up,ahead:fov[:nth[:aim]]" waits until the nth policeman from Ratna Park stops a street, "=Wave"
    // until he calls one on, and looks at him from his left, up and towards that street.
    // "name:=Hear:..." records the sound along a walk (City.SoundCheck.cs), "=Walk" sees that one gets
    // through on foot (City.WalkCheck.cs).
    // Debug builds only.
    private async void ShootBazaar()
    {
        string folder = OS.GetEnvironment("EVEREST_KTM_BAZAAR");
        float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        string? hour = OS.GetEnvironment("EVEREST_KTM_HOUR");
        if (!string.IsNullOrEmpty(hour))
            _valley.Day.Advance((float)(((Number(hour) - _valley.Day.LocalHour + 24) % 24) * 300));
        if (OS.GetEnvironment("EVEREST_KTM_RAIN") == "1")
        {
            _valley.Day.Monsoon = true;
            for (int i = 0; i < 900; i++) _valley.Day.Advance(1 / 60f);
        }
        _hud.Visible = false;
        var view = new Camera3D { Far = _camera.Far, Near = .05f };
        AddChild(view);
        view.MakeCurrent();
        // EVEREST_KTM_OVERLAY=1 draws the traffic's own view over the pictures.
        if (OS.GetEnvironment("EVEREST_KTM_OVERLAY") == "1") (_overlay = new TrafficOverlay(this, _life.City, _valley.Grade)).Toggle();
        string? warm = OS.GetEnvironment("EVEREST_KTM_WARM");
        int settle = string.IsNullOrEmpty(warm) ? 90 : int.Parse(warm, CultureInfo.InvariantCulture);
        _feet.CollisionLayer = 0;
        // "looks:first" or "Clip:first" in EVEREST_KTM_PARADE lines a dozen people up north of the square.
        if (OS.GetEnvironment("EVEREST_KTM_PARADE") is { Length: > 0 } parade)
        {
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            foreach (var set in parade.Split(' '))
            {
                var p = set.Split(':');
                Asan.Clip? clip = Enum.TryParse<Asan.Clip>(p[0], out var c) ? c : null;
                _crowd.Parade(Streets.Ason + Streets.P(1, -3.4f), 0, clip, int.Parse(p[1], CultureInfo.InvariantCulture));
                view.Position = Streets.Ason + Streets.P(1, 1.8f) + Vector3.Up * (_valley.Grade.Height(Streets.Ason) + 1.5f);
                view.Rotation = new(-.14f, 0, 0);
                view.Fov = 52;
                view.Far = 16;
                _feet.Position = view.Position + Vector3.Up * 30;
                for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var picture = GetViewport().GetTexture().GetImage();
                picture.SaveJpg(System.IO.Path.Combine(folder, $"{p[0]}{p[1]}.jpg"), .93f);
            }
        }
        view.Far = _camera.Far;
        // EVEREST_KTM_WATCH: seconds of the crowd's life to run through and count its faults in.
        if (float.TryParse(OS.GetEnvironment("EVEREST_KTM_WATCH"), NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds))
        {
            GetViewport().Disable3D = true;
            view.Position = Streets.Ason + Vector3.Up * (_valley.Grade.Height(Streets.Ason) + 1.6f);
            for (float t = 0; t < seconds; t += 1 / 60f)
            {
                _feet.Position = Streets.Ason + Streets.P(1, 1.5f) + Vector3.Up * _valley.Grade.Height(Streets.Ason);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (t > 20) _crowd.Watch(1 / 60f);
                if ((int)(t / 10) != (int)((t - 1 / 60f) / 10)) GD.Print($"BAZAAR pigeons {t:F0} s: " + _valley.Asan.Loft.Birding());
            }
            GD.Print("BAZAAR watch: " + _crowd.Report());
            GD.Print("BAZAAR map" + _crowd.Map(24) + "\nEND");
            GetViewport().Disable3D = false;
        }
        foreach (var shot in OS.GetEnvironment("EVEREST_KTM_SHOTS").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = shot.Split(':');
            if (part[1][0] == '@')
            {
                await ShootPigeon(view, part[1][1..], [.. part[2].Split(',').Select(Number)], Number(part[3]), part.Length > 4 ? Number(part[4]) : .3f);
                using var bird = GetViewport().GetTexture().GetImage();
                bird.SaveJpg(System.IO.Path.Combine(folder, part[0] + ".jpg"), .93f);
                GD.Print($"BAZAAR {part[0]} t={Time.GetTicksMsec()}");
                continue;
            }
            if (part[1][0] == '%')
            {
                await ShootBird(view, part, System.IO.Path.Combine(folder, part[0]));
                continue;
            }
            if (part[1] == "=Kora")
            {
                await ShootKora(view, [.. part[2].Split(',').Select(Number)], Number(part[3]), part.Length > 4 ? Number(part[4]) : 0, part.Length > 5 ? Number(part[5]) : 3, settle);
                using var walk = GetViewport().GetTexture().GetImage();
                walk.SaveJpg(System.IO.Path.Combine(folder, part[0] + ".jpg"), .93f);
                GD.Print($"BAZAAR {part[0]} t={Time.GetTicksMsec()} off={_valley.Boudhanath.Beside(Player).Off:F2} hand={_onWheels:F2} grip={_traveller.GripError * 1000:F0} mm speed={_feet.Velocity.Length():F2} wheel={_palm.Side}/{_palm.Wheel} said={Notice}");
                continue;
            }
            if (part[1] == "=Hear")
            {
                await Hear(view, System.IO.Path.Combine(folder, part[0]), [.. part[2].Split(',').Select(Number)], [.. part[3].Split(',').Select(Number)], Number(part[4]), part.Length > 5, settle);
                continue;
            }
            if (part[1] == "=Walk")
            {
                await Walk(folder, part[0], part[2], part.Length > 3 ? Number(part[3]) : 0, settle);
                continue;
            }
            if (part[1][0] == '=')
            {
                await ShootVehicle(view, part[1][1..], [.. part[2].Split(',').Select(Number)], Number(part[3]),
                    part.Length > 4 ? (int)Number(part[4]) : 0, part.Length > 5 ? Number(part[5]) : 1, settle);
                using var ride = GetViewport().GetTexture().GetImage();
                ride.SaveJpg(System.IO.Path.Combine(folder, part[0] + ".jpg"), .93f);
                await Film(view, System.IO.Path.Combine(folder, part[0]));
                GD.Print($"BAZAAR {part[0]} t={Time.GetTicksMsec()} draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} seated={_occupants.Seen}");
                continue;
            }
            var at = part[1].Split(',').Select(Number).ToArray();
            var turn = part[2].Split(',').Select(Number).ToArray();
            var p = Streets.Ason + Streets.P(at[0], at[2]);
            p.Y = _valley.Grade.Height(p) + at[1];
            view.Position = p;
            view.Rotation = new(Mathf.DegToRad(turn[1]), Mathf.DegToRad(turn[0]), 0);
            view.Fov = part.Length > 3 ? Number(part[3]) : 60;
            // The player's own figure stands behind the camera.
            var stand = p + view.Basis.Z with { Y = 0 } * .9f;
            GetViewport().Disable3D = true;
            for (int i = 0; i < settle; i++)
            {
                _feet.Position = Streets.P(stand.X, stand.Z) + Vector3.Up * _valley.Grade.Height(stand);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            GetViewport().Disable3D = false;
            for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            image.SaveJpg(System.IO.Path.Combine(folder, part[0] + ".jpg"), .93f);
            await Drift(view, System.IO.Path.Combine(folder, part[0]));
            GD.Print($"BAZAAR {part[0]} t={Time.GetTicksMsec()} draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
            // EVEREST_KTM_COST=1 counts what a view draws once the camera stands still, =kinds also what each kind of thing adds.
            if (OS.GetEnvironment("EVEREST_KTM_COST") is { Length: > 0 } cost) await ViewCost.Report(this, part[0], cost == "kinds");
            if (_valley.BoudhaBirds.Loft is { } loft && p.DistanceTo(Streets.Stupa) < 100) GD.Print($"BAZAAR stupa's pigeons: {loft.Birding()}\nBAZAAR stupa's sound: {_bells.Playing()}");
        }
        if (OS.GetEnvironment("EVEREST_KTM_SHOTS") == "")
            for (int z = -56; z <= 56; z += 8)
                GD.Print("GRID " + z + " " + string.Join(" ", Enumerable.Range(-8, 17).Select(x =>
                    _valley.Grade.Height(Streets.Ason + Streets.P(x * 8, z)).ToString("F2", CultureInfo.InvariantCulture))));
        GD.Print("BAZAAR done");
        GetTree().Quit();
    }

    private async System.Threading.Tasks.Task ShootPigeon(Camera3D view, string doing, float[] from, float fov, float since)
    {
        GetViewport().Disable3D = true;
        view.Position = Streets.Ason + Vector3.Up * (_valley.Grade.Height(Streets.Ason) + 1.6f);
        (Vector3 At, float Yaw)? found = null;
        for (int i = 0; i < 60 * 90 && (i < 60 * 6 || found is null); i++)
        {
            _feet.Position = Streets.Ason + Streets.P(1, 4.4f) + Vector3.Up * _valley.Grade.Height(Streets.Ason);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            found = _valley.Asan.Loft.Find(doing, since);
        }
        GetViewport().Disable3D = false;
        if (found is not { } bird) return;
        view.Fov = fov;
        view.Position = bird.At + new Basis(Vector3.Up, bird.Yaw) * new Vector3(from[0], from[1], from[2]);
        view.LookAt(bird.At);
        for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private async Task ShootKora(Camera3D view, float[] from, float fov, float bearing, float seconds, int settle)
    {
        GetViewport().Disable3D = true;
        if (GetNodeOrNull<Node3D>("Suitcase") is { } bag) bag.Visible = false;
        Trip.Clear();
        Trip.Stow();
        Vehicle.Driving = false;
        void Press(Key key, bool down)
        {
            using var e = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down };
            Input.ParseInputEvent(e);
            Input.FlushBufferedEvents();
        }
        float a = Mathf.DegToRad(bearing);
        var spot = Streets.Stupa + Vector3.Back.Rotated(Vector3.Up, a) * (BoudhaPlan.Wall + .8f);
        _feet.Position = spot + Vector3.Up * (_valley.Grade.Height(spot) + .05f);
        _yaw = a + Mathf.Pi / 2 - .5f;
        _pitch = -.16f;
        _turning = false;
        for (int i = 0; i < settle; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        // One hears with the ears of the walker.
        _camera.MakeCurrent();
        TouchWheels();
        if (seconds > 0) Press(Key.W, true);
        for (int i = 0; i < Mathf.Abs(seconds) * 60; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (i % 120 == 119) GD.Print($"BAZAAR kora {(i + 1) / 60} s: off={_valley.Boudhanath.Beside(Player).Off:F2} hand={_onWheels:F2} pass={_pass} on={_turning} bend={_bend:F2} gaze={Gaze.Dot(_valley.Boudhanath.Beside(Player).Onward):F2} side={_valley.Boudhanath.Beside(Player).Side} speed={_feet.Velocity.Length():F2} hears {_bells.Playing()}");
        }
        GetViewport().Disable3D = false;
        view.Fov = fov;
        bool own = from.All(x => x == 0);
        _outsideView = !own;
        for (int i = 0; i < 2; i++)
        {
            var frame = new Transform3D(new Basis(Vector3.Up, _yaw), Player);
            view.Position = frame * new Vector3(from[0], from[1], -from[2]);
            if (own) _camera.MakeCurrent();
            else
            {
                view.MakeCurrent();
                view.LookAt(Player + Vector3.Up * 1.1f);
            }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        Press(Key.W, false);
    }

    private async System.Threading.Tasks.Task ShootVehicle(Camera3D view, string kind, float[] from, float fov, int nth, float aim, int settle)
    {
        if (kind is "Palm" or "Wave")
        {
            await ShootPolice(view, kind == "Palm" ? Gesture.Stop : Gesture.Come, from, fov, nth, aim, settle);
            return;
        }
        if (Enum.TryParse<Asan.Clip>(kind, out var clip))
        {
            await ShootVisitor(view, clip, from, fov, nth, aim, settle);
            return;
        }
        GetViewport().Disable3D = true;
        Node3D? car = kind == "Hero" ? Vehicle : null;
        view.MakeCurrent();
        if (kind is "Drive" or "Seat")
        {
            car = Vehicle;
            (_feet.CollisionMask, _feet.CollisionLayer) = (0, 0);
            _driverView = kind == "Seat";
            if (!Vehicle.Driving && StreetLife.Dipped(_valley.Day)) Vehicle.ToggleLights();
            Vehicle.Driving = true;
            Vehicle.ShowCabin(_driverView);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var road = Streets.Roads[nth];
            // In the left lane, a third of the way along.
            var spot = road.A.Lerp(road.B, .34f) + Vector3.Up.Cross(road.Dir) * (road.Width * .22f);
            Vehicle.GlobalTransform = _valley.Grade.AxlePose(spot, road.Dir).Translated(Vector3.Up * .7f);
            Vehicle.ResetPhysicsInterpolation();
        }
        else Vehicle.Driving = false;
        bool over = kind == "Crossing";
        if (over)
        {
            // Beside the nth of the big junctions until somebody sets out, and halfway over with them.
            view.Position = _life.Passing("Police", nth, Streets.Ratna)!.GlobalPosition + Vector3.Up * 14;
            (_feet.Position, nth, settle) = (view.Position, 0, 130);
        }
        for (int i = 0; i < settle || car is null && i < settle + (over ? 4000 : 600); i++)
        {
            // The player keeps up on the roofs, out of the driver's way.
            if (car is null && (car = _life.Passing(kind, nth, view.Position)) is not null && over) i = 0;
            if (car is not null)
            {
                view.Position = car.GlobalTransform.Orthonormalized() * new Vector3(from[0], from[1], -from[2]);
                _feet.Position = view.Position + view.Basis.Z * 6 + Vector3.Up * 14;
            }
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        GetViewport().Disable3D = false;
        if (car is null) return;
        // The bag that follows the player would stand in the road.
        if (GetNodeOrNull<Node3D>("Suitcase") is { } bag) bag.Visible = false;
        view.Fov = fov;
        for (int i = 0; i < 2; i++)
        {
            view.Position = car.GlobalTransform.Orthonormalized() * new Vector3(from[0], from[1], -from[2]);
            view.LookAt(car.GlobalPosition + Vector3.Up * aim);
            if (kind == "Seat") _camera.MakeCurrent();
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
    }

    // One of those round the stupa, from a place in their own frame. The player is up on the dome, in nobody's way.
    private async Task ShootVisitor(Camera3D view, Asan.Clip clip, float[] from, float fov, int nth, float aim, int settle)
    {
        GetViewport().Disable3D = true;
        Vehicle.Driving = false;
        if (GetNodeOrNull<Node3D>("Suitcase") is { } bag) bag.Visible = false;
        var gate = Streets.Stupa + Streets.P(0, BoudhaPlan.Kora);
        view.Position = gate + Vector3.Up * 2;
        view.MakeCurrent();
        Crowds.Figure? who = null;
        for (int i = 0; i < settle + 3600 && who is null; i++)
        {
            _feet.Position = Streets.Stupa + Vector3.Up * 60;
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (i >= settle) who = _visitors.Doing(clip, nth, gate);
        }
        GetViewport().Disable3D = false;
        if (who is null) return;
        view.Fov = fov;
        view.Position = who.Here + new Basis(Vector3.Up, who.Yaw) * new Vector3(from[0], from[1], from[2]);
        view.LookAt(who.Here + Vector3.Up * aim);
        for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    // The nth policeman from Ratna Park as he stops a street or waves it on. The camera's place is to his left, up and
    // towards that street.
    private async Task ShootPolice(Camera3D view, Gesture sign, float[] from, float fov, int nth, float aim, int settle)
    {
        GetViewport().Disable3D = true;
        Vehicle.Driving = false;
        view.MakeCurrent();
        if (GetNodeOrNull<Node3D>("Suitcase") is { } bag) bag.Visible = false;
        var man = _life.Passing("Police", nth, Streets.Ratna)!;
        float? street = null;
        for (int i = 0; i < settle + 7200 && street is null; i++)
        {
            _feet.Position = man.GlobalPosition + Vector3.Up * 16;
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (i > settle) street = _life.Signal(man, sign);
        }
        // A film has the whole of it, a picture the arm when it is up.
        for (int i = OS.GetEnvironment("EVEREST_KTM_FILM") == "" ? 0 : 95; i < 95; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        view.Fov = fov;
        view.Position = man.GlobalPosition + new Vector3(from[0], from[1], from[2]).Rotated(Vector3.Up, street ?? 0);
        view.LookAt(man.GlobalPosition + Vector3.Up * aim);
        GetViewport().Disable3D = false;
        for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    // EVEREST_KTM_FILM "frames,ticks": more pictures from the same place, so many ticks apart. Run it with --fixed-fps 60.
    private async Task Film(Camera3D view, string name)
    {
        var film = OS.GetEnvironment("EVEREST_KTM_FILM").Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (film.Length < 2) return;
        int frames = int.Parse(film[0], CultureInfo.InvariantCulture), ticks = int.Parse(film[1], CultureInfo.InvariantCulture);
        for (int i = 0; i < frames; i++)
        {
            GetViewport().Disable3D = true;
            for (int k = 1; k < ticks; k++)
            {
                _feet.Position = view.Position + Vector3.Up * (view.Position.DistanceTo(Streets.Stupa) < 70 ? 60 : 14);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            GetViewport().Disable3D = false;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            image.SaveJpg($"{name}-{i:000}.jpg", .93f);
        }
    }

    // EVEREST_KTM_DRIFT "frames,metres[,near]": then walk the camera on by so many metres a frame with the city held still.
    // Surfaces that fight for the same depth show as pixels that change back and forth.
    private async Task Drift(Camera3D view, string name)
    {
        var walk = OS.GetEnvironment("EVEREST_KTM_DRIFT").Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (walk.Length < 2) return;
        float Number(int i) => float.Parse(walk[i], CultureInfo.InvariantCulture);
        float near = view.Near;
        if (walk.Length > 2) view.Near = Number(2);
        GetTree().Paused = true;
        var ahead = (-view.Basis.Z with { Y = 0 }).Normalized();
        for (int i = 0; i < (int)Number(0); i++)
        {
            view.Position += ahead * Number(1);
            for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            image.SavePng($"{name}-{i}.png");
        }
        view.Near = near;
        GetTree().Paused = false;
    }
}
