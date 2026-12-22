using System;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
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
            if (_traveller.Visible != (!Driving || _driverView) || !_camera.Current)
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
        Handle(down);
        await Shot("standing");
        verify(_pitch < -1.3f && _feet.IsOnFloor(), "on foot looking down");
        var start = _feet.Position;
        for (int i = 0; i < 24; i++)
        {
            _checkMove = i < 17 ? Vector3.Forward : Vector3.Zero;
            await Shot($"walk-{i:D2}");
        }
        verify(start.X - _feet.Position.X > 1 && _feet.IsOnFloor() && Math.Abs(_feet.Velocity.X) < .02f,
            "walk and settle in arrivals");

        // The full city check covers both passport exchanges. This visit never saves.
        Trip.Clear();
        stand(Streets.Car + Vector3.Right * 2.7f, Mathf.Pi / 2);
        Interact();
        verify(Driving && _driverView, "board the right-hand drive 4x4");
        Vehicle.CheckKey = Key.W;
        await frames(33);
        await Shot("cockpit");
        verify(Vehicle.Speed > 1, "moving in driver view");
        Handle(down);
        await Shot("lap");
        verify(_pitch < -1.2f, "look down in the driver seat");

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
        Vehicle.CheckKey = Key.S;
        for (int i = 0; i < 90 && Vehicle.Speed > .6f; i++) await frames(1);
        Vehicle.CheckKey = Key.None;
        await frames(12);
        Interact();
        verify(!Driving, "step out");
        await frames(12);
        Handle(down);
        await Shot("exit");
        verify(_pitch < -1.3f && _feet.IsOnFloor(), "on foot again");
        GD.Print($"KTM BODY worst grip error {maxError * 1000:F3} mm");
        GD.Print("KTM BODY COMPLETE");
    }
}
