using System;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // The software renderer need not draw the city between recorded sequences.
    // Still advance every physics tick, including inputs, contacts and camera settling.
    private async Task SettleOffscreen(Func<int, Task> frames, int ticks)
    {
        var viewport = GetViewport();
        bool disabled = viewport.Disable3D;
        viewport.Disable3D = true;
        try { await frames(ticks); }
        finally { viewport.Disable3D = disabled; }
    }

    // Isolated debug visit. Capture consecutive rendered frames with the regular camera,
    // input, collision and suspension updates. The hosted review sets 20 draws/simulation second.
    private async Task CheckBody(Func<int, Task> frames, Action<string, Image> saveView,
        Action<Vector3, float> stand, Action<bool, string> verify)
    {
        float maxError = 0;
        async Task Shot(string name)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            saveView(name, image);
            if (!_traveller.Visible || !_camera.Current)
                throw new InvalidOperationException($"Unexpected traveller or camera visibility in {name}");
            if (Driving && _driverView)
            {
                float error = _traveller.GripError;
                if (error is not (>= 0 and < .002f))
                    throw new InvalidOperationException($"Grip drift of {error} m in {name}");
                maxError = Math.Max(maxError, error);
            }
        }

        using var down = new InputEventMouseMotion { Relative = new(0, 900) };
        await frames(12);
        Open(Page.Play);
        // Hold the first-person greeting for a full second at 20 draws/s.
        await CheckRudi(frames, verify, saveView, firstPersonFrames: 20);
        Handle(down);
        await Shot("standing");
        verify(_pitch < -1.3f && _feet.IsOnFloor(), "on foot looking down");
        var start = _feet.Position;
        static void Press(Key code, bool down)
        {
            using var key = new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = down };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
        async Task Move(string name, Key key, int held, int total, bool run = false)
        {
            Press(key, true);
            if (run) Press(Key.Shift, true);
            try
            {
                for (int i = 0; i < held; i++) await Shot($"{name}-{i:D2}");
            }
            finally
            {
                Press(key, false);
                if (run) Press(Key.Shift, false);
            }
            for (int i = held; i < total; i++) await Shot($"{name}-{i:D2}");
        }
        await Move("walk", Key.W, 17, 24);
        verify(start.X - _feet.Position.X > 1 && _feet.IsOnFloor() && Math.Abs(_feet.Velocity.X) < .02f,
            "walk and settle in arrivals");
        start = _feet.Position;
        await Move("sidestep", Key.D, 9, 15);
        verify(start.Z - _feet.Position.Z > .4f && _feet.IsOnFloor(), "sidestep and settle");
        start = _feet.Position;
        await Move("reverse", Key.S, 9, 15);
        verify(_feet.Position.X - start.X > .4f && _feet.IsOnFloor(), "walk backwards and settle");
        start = _feet.Position;
        await Move("run", Key.W, 13, 22, run: true);
        verify(start.X - _feet.Position.X > 2 && _feet.IsOnFloor(), "run and stop");

        // The full city check covers both passport exchanges. This visit never saves.
        Trip.Clear();
        Trip.Stow();
        stand(Streets.Car + Vector3.Right * 2.7f, Mathf.Pi / 2);
        Interact();
        int hop = 0;
        // Keep every frame of the jump. Skip drawing the whole city during
        // the unrecorded wait for the door on the software renderer.
        var viewport = GetViewport();
        try
        {
            for (int i = 0; i < 1800 && AtDoor; i++)
            {
                bool crossing = _rudiCrossing > 0 && !_rudiAboard;
                viewport.Disable3D = !crossing;
                if (crossing) await Shot($"rudi-hop-{hop++:D2}");
                else await frames(1);
            }
            verify(hop > 0 && Driving && _driverView, "Rudi and driver board the right-hand drive 4x4");
            Vehicle.CheckKey = Key.W;
            viewport.Disable3D = true;
            await frames(33);
        }
        finally { viewport.Disable3D = false; }
        await Shot("cockpit");
        verify(Vehicle.Speed > 1, "moving in driver view");
        Handle(down);
        await Shot("lap");
        verify(_pitch < -1.2f, "look down in the driver seat");
        _pitch = -.31f;
        _orbit = -1.42f;
        await Shot("driver-right");
        _orbit = 1.42f;
        await Shot("driver-left");
        _orbit = 0;

        // At parking speed allow time to reach each steering stop, then let go.
        _pitch = -.46f;
        float left = 0, right = 0;
        for (int i = 0; i < 35; i++)
        {
            Vehicle.CheckKey = i < 10 ? Key.A : i < 28 ? Key.D : Key.None;
            await Shot($"steer-{i:D2}");
            if (i < 10) left = Math.Max(left, Vehicle.AngularVelocity.Y);
            else if (i < 28) right = Math.Min(right, Vehicle.AngularVelocity.Y);
        }
        verify(left > .01f && right < -.01f, "steer in both directions");
        using var cameraKey = new InputEventKey { Pressed = true, Keycode = Key.C };
        Handle(cameraKey);
        await Shot("chase");
        verify(!_driverView, "chase view");
        Handle(cameraKey);
        await Shot("return");
        verify(_driverView, "return to driver view");
        viewport.Disable3D = true;
        try
        {
            Vehicle.CheckKey = Key.S;
            for (int i = 0; i < 90 && Vehicle.Speed > .6f; i++) await frames(1);
            Vehicle.CheckKey = Key.None;
            await frames(12);
            Interact();
            await AwayFromDoor(frames);
            verify(!Driving && !_rudiAboard, "step out with Rudi");
            await frames(12);
        }
        finally { viewport.Disable3D = false; }
        Handle(down);
        await Shot("exit");
        verify(_pitch < -1.3f && _feet.IsOnFloor(), "on foot again");
        GD.Print($"KTM BODY worst grip error {maxError * 1000:F3} mm");

        // Accurate fingertips can hide a collapsed elbow or wrist. Look down far
        // enough to see both through the whole stroke, including partial poses.
        stand(Streets.Stupa + Vector3.Back * (Core.Kathmandu.BoudhaPlan.Wall + Beside), 0);
        _pitch = -1.15f;
        _outsideView = false;
        _traveller.ResetStance();
        await SettleOffscreen(frames, 36);
        verify(TouchWheels(), "reach the middle row of prayer wheels");
        float twist = 0, bend = 0, elbow = 0;
        bool touched = false;
        for (int i = 0; i < 30; i++)
        {
            await Shot($"kora-{i:D2}");
            var (roll, angle, armRoll) = _traveller.BrushAngles();
            elbow = Math.Max(elbow, armRoll);
            twist = Math.Max(twist, roll);
            bend = Math.Max(bend, angle);
            touched |= _onWheels == 1 && Math.Abs(_palm.Along) < .035f && _traveller.GripError < .005f;
        }
        GD.Print($"KTM KORA peak twist={twist:F1} bend={bend:F1} elbow={elbow:F1} degrees");
        verify(touched && _onWheels == 0, "brush and release the wheel");
        verify(twist < 35 && bend < 80, "natural wrist rotation throughout the brush");
        verify(elbow < 45, "upper arm follows forearm roll throughout the brush");
        GD.Print("KTM BODY COMPLETE");
    }

    // Until whoever is getting in or out has done so, in the time it takes the slowest machine that checks. Here, not in
    // City.Check.cs, which the street life probe (life645.yml) puts its own file in place of.
    private async Task AwayFromDoor(Func<int, Task> frames)
    {
        for (int i = 0; i < 1800 && AtDoor; i++) await frames(1);
    }
}

internal sealed partial class Traveller
{
    // Swing the bind axis onto the posed bone. The rotation left about that
    // axis is the twist carried by the skin across the joint.
    internal (float Twist, float Bend, float ElbowTwist) BrushAngles()
    {
        (float Twist, float Bend) Angles(int bone)
        {
            var rest = _rig.GetBoneRest(bone).Basis.Orthonormalized();
            var pose = _rig.GetBonePose(bone).Basis.Orthonormalized();
            var aligned = new Basis(new Quaternion(rest.X, pose.X)) * rest;
            return (Mathf.RadToDeg(aligned.Y.AngleTo(pose.Y)), Mathf.RadToDeg(rest.X.AngleTo(pose.X)));
        }
        var right = _sides[1];
        var wrist = Angles(right.Wrist);
        return (wrist.Twist, wrist.Bend, Angles(right.Elbow).Twist);
    }
}
