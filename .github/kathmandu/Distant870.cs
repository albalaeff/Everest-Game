using Godot;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

// Replaces City.Check.cs in the disposable Windows build only. Move the
// observer once per view. City advances the actors, clock and physics as usual.
public partial class City
{
    private async void CheckCity()
    {
        if (!_checking) return;
        _outsideView = false;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ClearApproach();
            GD.Print("SIGHT COMPLETE");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task ClearApproach()
    {
        static void KeyDown(Key code, bool down)
        {
            using var key = new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = down };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
        async Task Draw() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        void Stage(Vector3 at, Vector3 toward)
        {
            ResetFlight();
            ResetOnFootCamera();
            _passage.Press.Reset();
            _traveller.ResetStance();
            _feet.Position = at with { Y = _valley.Grade.Height(at) + .065f };
            _feet.ResetPhysicsInterpolation();
            _feet.Velocity = Vector3.Zero;
            _yaw = Mathf.Atan2(at.X - toward.X, at.Z - toward.Z);
            _pitch = -.055f;
            Toast = 0;
        }
        Trip.Clear();
        Trip.Stow();
        _valley.GateDoor.QueueFree();
        // No moving traffic in front of the two test subjects. Only for this
        // isolated visit, before the first draw. Keep the city and its depth intact.
        var along = Chabahil.DirectionTo(Naxal);
        var across = along.Cross(Vector3.Up);
        var start = Naxal - along * 26;
        var farStart = start - along * 206 + across * 2.2f;
        var rigStart = start - along * 123 - across * 2.2f;
        Stage(start, Chabahil);
        int cleared = 0;
        foreach (var vehicle in _life.City.Vehicles)
        {
            if (!vehicle.Active || System.Numerics.Vector2.DistanceSquared(vehicle.Front, Streets.Plan(start - along * 103)) > 300 * 300) continue;
            _life.City.Retire(vehicle);
            cleared++;
        }
        await Draw();
        await Draw();
        var walker = _life.Extra(farStart, farStart + along * 35, _yaw + Mathf.Pi);
        var farBody = _life.ReviewBody(walker);
        var native = _life.ReviewBuyer(rigStart, rigStart + along * 35, _yaw + Mathf.Pi);
        int distant = 0, rig = 0;
        int farAfter = 0, rigAfter = 0;
        float firstFar = 0, firstRig = 0;
        GD.Print($"SIGHT ROUTE Naxal to Chabahil start={start} far={farStart} native={rigStart} trafficCleared={cleared} scale={GetViewport().Scaling3DScale}");
        using var silhouettes = Image.CreateEmpty(8 * 80, 10 * 48, false, Image.Format.Rgb8);
        KeyDown(Key.Shift, true);
        KeyDown(Key.W, true);
        try
        {
            for (int i = 0; i < 80; i++)
            {
                await Draw();
                if (_showShoulder || Engine.PhysicsTicksPerSecond != 60 || Engine.TimeScale != 1)
                    throw new InvalidOperationException("Wrong camera or clock");
                using var image = GetViewport().GetTexture().GetImage();
                image.Convert(Image.Format.Rgb8);
                var eye = _camera.GlobalPosition;
                (float Range, bool Clear) Trace(CharacterBody3D body, string role, int offset)
                {
                    var target = _life.Torso870(body);
                    if (!_camera.IsPositionInFrustum(target)) throw new InvalidOperationException("Target outside view");
                    var pixel = (Vector2I)_camera.UnprojectPosition(target);
                    using var ray = PhysicsRayQueryParameters3D.Create(eye, target, Walls | 4 | Traffic | People);
                    ray.Exclude = new Godot.Collections.Array<Rid> { body.GetRid(), _feet.GetRid() };
                    using var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
                    float clearance = float.PositiveInfinity;
                    for (int step = 0; step <= 512; step++)
                    {
                        var point = eye.Lerp(target, step / 512f);
                        clearance = Math.Min(clearance, point.Y - _valley.Grade.Height(point));
                    }
                    float range = eye.DistanceTo(target);
                    bool clear = hit.Count == 0 && clearance > .05f;
                    string blocker = hit.Count == 0 ? "none" : hit["position"].AsVector3().ToString();
                    GD.Print($"SIGHT RAY {i} {role} eye={eye} torso={target} xy={pixel} distance={range:F2} groundGap={clearance:F3} hit={blocker} clear={clear}");
                    silhouettes.BlitRect(image, new Rect2I(pixel.X - 20, pixel.Y - 24, 40, 48),
                        new Vector2I(i % 8 * 80 + offset, i / 8 * 48));
                    return (range, clear);
                }
                var (far, farClear) = Trace(farBody, "walker", 0);
                var (close, rigClear) = Trace(native, "buyer", 40);
                if (i == 0) (firstFar, firstRig) = (far, close);
                bool shown = _life.Sights().Any(f => f.Pass == walker && _troupe.Drew(f.Shape));
                bool drawn = _life.Drawn(native);
                GD.Print($"SIGHT DIST {i} far={far:F2} submitted={shown} native={close:F2} rig={drawn} frame={image.GetSize()}");
                if (far is > 172 and < 194 && shown && farClear) distant++;
                if (close is > 86 and < 108 && drawn && rigClear) rig++;
                if (far <= 172 && shown && farClear) farAfter++;
                if (close <= 86 && drawn && rigClear) rigAfter++;
                if (i % 8 == 0 || i == 79)
                {
                    if (image.SavePng(Path.Combine(_probe, $"moving-{i:D2}.png")) != Error.Ok) throw new IOException(_probe);
                    if (i is 0 or 32 or 64 or 79)
                    {
                        image.Resize(960, 540, Image.Interpolation.Bilinear);
                        if (image.SaveJpg(Path.Combine(_probe, $"overview-{i:D2}.jpg"), .86f) != Error.Ok) throw new IOException(_probe);
                    }
                }
            }
        }
        finally
        {
            KeyDown(Key.W, false);
            KeyDown(Key.Shift, false);
        }
        if (silhouettes.SavePng(Path.Combine(_probe, "moving-strip.png")) != Error.Ok) throw new IOException(_probe);
        silhouettes.Resize(2560, 1920, Image.Interpolation.Nearest);
        if (silhouettes.SavePng(Path.Combine(_probe, "moving-4x.png")) != Error.Ok) throw new IOException(_probe);
        float travel = (farBody.Position - farStart).Dot(along), nativeTravel = (native.Position - rigStart).Dot(along);
        GD.Print($"SIGHT MOTION farDraws={distant} rigDraws={rig} after={farAfter}/{rigAfter} travel={travel:F2} nativeTravel={nativeTravel:F2} playerTravel={(start - Player).Dot(along):F2}");
        if (firstFar <= 194 || firstRig <= 108 || (start - Player).Dot(along) < 38)
            throw new InvalidOperationException("Incomplete approach");
#if !STOCK
        if (distant < 12 || rig < 12 || travel < 1 || nativeTravel < 1 || farAfter < 8 || rigAfter < 8)
            throw new InvalidOperationException("Moving actors missed clear fade or follow-through");
#endif
    }
}

internal sealed partial class StreetLife
{
    internal Vector3 Torso870(CharacterBody3D body) => _people.Single(p => p.Body == body).Here + Vector3.Up * 1.2f;

    internal CharacterBody3D ReviewBody(object pass) => _people.Single(p => ReferenceEquals(p.Pass, pass)).Body;
    internal CharacterBody3D ReviewBuyer(Vector3 from, Vector3 to, float yaw)
    {
        var p = Person(from, to, yaw, 1, Trade.Buyer);
        p.Cooldown = 1e6f;
        return p.Body;
    }

}
