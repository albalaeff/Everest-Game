using System;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Everest.Interface;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // Run the isolated city with EVEREST_KTM_INTERFACE=1 and --fixed-fps 30.
    // Stand at each interaction, then go through the real input and saved receipt paths.
    private async Task CheckInterface(Action<Vector3, float> stand, Action<string, Image> save, Action<bool, string> verify)
    {
        if (!_checking || _checkFolder == null || Trip.Cleared) throw new InvalidOperationException("Expected a fresh debug visit");
        var viewport = GetViewport();
        void Press(Key key)
        {
            using var input = new InputEventKey { Keycode = key, Pressed = true };
            viewport.PushInput(input, true);
        }
        // Consecutive renders include the first frame after the input, even while paused.
        async Task Capture(string name, int frames = 4, bool sequence = false)
        {
            for (int i = 1; i <= frames; i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (i != frames && !sequence) continue;
                using var image = viewport.GetTexture().GetImage();
                save(sequence ? $"{name}-{i:00}" : name, image);
            }
        }

        await Capture("arrival");
        verify(Panel == Page.Play && HudVisibility.Shown, "arrivals HUD");
        Press(Key.F4);
        await Capture("hidden", 2);
        verify(!HudVisibility.Shown, "hide gameplay HUD");
        Press(Key.Escape);
        await Capture("pause", 4, true);
        verify(Panel == Page.Pause && GetTree().Paused && Input.MouseMode == Input.MouseModeEnum.Visible, "pause while hidden");
        Press(Key.F4);
        verify(!HudVisibility.Shown, "pause ignores HUD toggle");
        Press(Key.Down);
        await Capture("focus", 5, true);
        verify(Selection == 1, "keyboard focus");
        var size = viewport.GetVisibleRect().Size;
        var resume = new Vector2(200, 217) * Math.Min(size.Y / 720, size.X / 1100);
        using (var motion = new InputEventMouseMotion { Position = resume, Relative = resume - size / 2 })
            viewport.PushInput(motion, true);
        verify(Selection == 0 && Panel == Page.Pause, "pointer focuses Resume without activating");
        using (var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = resume, Pressed = true })
            viewport.PushInput(click, true);
        verify(Panel == Page.Play && !GetTree().Paused && Input.MouseMode == Input.MouseModeEnum.Captured, "click resumes the city");
        Press(Key.F4);
        stand(Streets.P(677.55f, 150.5f), 1.06f);
        await Capture("prompt", 6, true);
        verify(HudVisibility.Shown && Prompt.Length > 0, "desk prompt after restoring HUD");
        Press(Key.E);
        await Capture("passport");
        verify(Panel == Page.Passport && !Trip.Cleared, "desk confirmation");
        Press(Key.Escape);
        verify(Panel == Page.Play && !Trip.Cleared && !_hud.PresentingPassport, "cancel keeps the lane closed");
        Press(Key.I);
        await Capture("empty");
        verify(Panel == Page.Bag && Trip.Cash == Arrival.Budget, "empty supplies");
        Press(Key.I);

        // The full scene test covers the passport film, loading and both doors.
        // Here we resume after loading and exercise the interfaces they unlock.
        verify(PrepareStairWalk(), "stowed suitcase");
        Collected = true;
        stand(Streets.P(-469, -272), 0);
        ResetOnFootCamera();
        await Capture("street");
        Press(Key.Escape);
        await Capture("city-pause");
        verify(Panel == Page.Pause && CanVisitSquare, "old town available");
        Press(Key.Escape);
        Press(Key.M);
        Press(Key.Down);
        await Capture("map");
        verify(Panel == Page.Map && Selection != Target, "preview without rerouting");
        int destination = Selection;
        Press(Key.Enter);
        await Capture("route", 6, true);
        verify(Panel == Page.Play && Target == destination && Route.Length > 1, "selected route");
        Drawings = 1;
        Delivery = 1;
        Press(Key.J);
        await Capture("sketch");
        using (var wheel = new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Position = size / 2, Pressed = true })
            viewport.PushInput(wheel, true);
        await Capture("journal");
        verify(Panel == Page.Journal && Selection == 1 && !Recorded(Selection), "wheel browses from sketch to undiscovered note");
        Press(Key.J);
        Delivery = 0;

        var shop = Streets.Shops[0];
        Press(Key.C);
        stand(shop.Door + new Basis(Vector3.Up, shop.Yaw) * new Vector3(1, .01f, -4.88f), shop.Yaw);
        ResetOnFootCamera();
        await Capture("seller");
        Press(Key.E);
        await Capture("checkout");
        verify(Panel == Page.Checkout && Shop == shop, "seller opens checkout");
        int item = shop.Stock[Selection], balance = Trip.Cash - Arrival.Stock[item].Price;
        // A PNG already on disk cannot also be a writable save directory.
        var folder = _checkFolder;
        try
        {
            _checkFolder = System.IO.Path.Combine(_probe, "checkout.png");
            Press(Key.Enter);
            await Capture("save-failure");
            verify(Panel == Page.Checkout && !Trip.Has(item) && Trip.Cash == Arrival.Budget, "failed save preserves the balance");
        }
        finally { _checkFolder = folder; }
        Press(Key.Enter);
        await Capture("receipt", 8, true);
        var saved = Arrival.Load(SaveFolder);
        verify(Trip.Has(item) && Trip.Cash == balance && saved.Has(item) && saved.Cash == balance, "one purchase persisted");
        Press(Key.Enter);
        await Capture("duplicate");
        verify(Panel == Page.Checkout && Trip.Cash == balance && Arrival.Load(SaveFolder).Cash == balance, "duplicate cannot debit balance");
        Press(Key.Down);
        Press(Key.Enter);
        verify(Trip.Has(shop.Stock[1]), "second purchase");
        Press(Key.Escape);
        Press(Key.I);
        await Capture("packed", 7, true);
        verify(Panel == Page.Bag && Trip.Has(item), "supplies reflect purchase");
        Press(Key.Escape);

        var oxygen = Streets.Shops[1];
        stand(oxygen.Inside, oxygen.Yaw);
        ResetOnFootCamera();
        await Capture("oxygen");
        Press(Key.E);
        balance = Trip.Cash;
        Press(Key.Enter);
        await Capture("insufficient");
        verify(Panel == Page.Checkout && Shop == oxygen && !Trip.Has(oxygen.Stock[0]) &&
            Trip.Cash == balance && Arrival.Load(SaveFolder).Cash == balance, "insufficient funds leave the receipt unchanged");
        Press(Key.Escape);

        _driverView = true;
        Sit();
        ForgetDoor();
        await Capture("cockpit");
        Press(Key.C);
        await Capture("chase");
        verify(Driving && !DriverView && Panel == Page.Play, "driving views");
        GD.Print("KTM INTERFACE COMPLETE");
    }
}
