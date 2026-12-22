using System;
using System.Threading.Tasks;
using Godot;
using Everest.Core.Kathmandu;

namespace Everest.Kathmandu;

public partial class City
{
    // One run on the real physics clock and one sequence of rendered frames.
    // Always use the debug visit's private save directory.
    private async Task CheckLuggage(Func<int, Task> frames, Action<bool, string> verify,
        Action<string, Image>? render = null, bool exerciseCancel = false)
    {
        if (!_checking || _checkFolder is null) throw new InvalidOperationException("Missing isolated save folder");
        var original = _case;
        int shot = 0;
        float maxError = 0, worstTime = 0, maxStep = 0;
        async Task Sample()
        {
            if (render == null) await frames(1);
            else
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                render($"luggage-{shot++:D3}", image);
            }
            if (!float.IsFinite(_traveller.GripError)) throw new InvalidOperationException("Invalid grip");
            if (_traveller.GripError > .003f)
                GD.Print($"KTM REACH t={_take:F3} miss={_traveller.GripError * 1000:F1}mm bag={Vehicle.ToLocal(_case.World.Origin)}");
            if (_traveller.GripError > maxError) { maxError = _traveller.GripError; worstTime = _take; }
            if (!ReferenceEquals(_case, original) || !_case.World.IsFinite() || !_feet.Position.IsFinite())
                throw new InvalidOperationException("Lost case or non-finite motion");
        }

        static void Press(Key code, bool down)
        {
            using var key = new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = down };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }

        if (!Trip.Cleared)
        {
            await frames(15);
            verify(InTerminal && Player.X > Streets.Desk.X && !Trip.Stowed, "fresh arrivals behind passport control");
            _outsideView = true;
            Press(Key.W, true);
            try
            {
                for (int i = 0; i < 180 && Player.X > 678.4f; i++) await Sample();
            }
            finally { Press(Key.W, false); }
            await frames(20);
            verify(Player.X < 678.7f && Player.X > 677 && _case.WheelTravel > 4, "walk case to desk");
            Interact();
            verify(Panel == Page.Passport, "luggage at lane 03");
            await frames(30);
            verify(_grasp == 0 && _trail == 0, "parked for passport");
            Select();
            await frames(24);
            verify(Trip.Cleared && _grasp == 1, "grasp after passport");
            Press(Key.W, true);
            try
            {
                for (int i = 0; i < 160 && Player.X > 673; i++) await Sample();
            }
            finally { Press(Key.W, false); }
            await frames(20);
            verify(Player.X < 673.4f && _case.World.Origin.X < 673.8f, "case cleared the lane");
            Trip = Arrival.Load(SaveFolder);
            ReturnToArrivals();
            await frames(12);
            verify(InTerminal && Player.X < Streets.Desk.X && Trip.Cleared && !Trip.Stowed, "return inside beyond control");
        }
        // Approach from the terminal side of the actual rear bumper.
        _feet.Position = Streets.Car + new Vector3(3.43f, .05f, -.36f);
        _feet.Velocity = Vector3.Zero;
        _yaw = Mathf.Pi / 2;
        _pitch = -.25f;
        _feet.ResetPhysicsInterpolation();
        await frames(20);
        verify(AtTrunk && !Driving && !Trip.Stowed, "parked at rear");
        _outsideView = render != null;
        async Task PlayTo(float time)
        {
            for (int i = 0; i < 460 && Loading && _take != time; i++)
            {
                var old = _case.World.Origin;
                await Sample();
                maxStep = Mathf.Max(maxStep, old.DistanceTo(_case.World.Origin));
                var p = Vehicle.ToLocal(_case.World.Origin);
                if (p.Z < 2.30f && p.Y < Tailgate.Floor - .003f)
                    throw new InvalidOperationException($"Case crossed sill at {p}, time {_take}");
            }
            if (_take != time || _approach || _back)
                throw new InvalidOperationException($"Expected {time}, stopped at {_take}, {Player}, {Prompt}");
        }
        if (exerciseCancel)
        {
            Interact();
            await PlayTo(OpenAt);
            Interact();
            await frames(140);
            verify(_take > 4.5f && _take < 5.2f, "cancel mid-lift");
            using var cancel = new InputEventKey { Keycode = Key.Backspace, Pressed = true };
            Handle(cancel);
            await PlayTo(0);
            verify(!Trip.Stowed && !Loading && _case.Extension == 1, "cancel keeps bag on ground");
        }
        Interact();
        await PlayTo(OpenAt);
        verify(!Trip.Stowed && !Driving && _case.Extension == 1, "open on struts");
        Interact();
        await PlayTo(LoadedAt);
        verify(Vehicle.ToLocal(_case.World.Origin).DistanceTo(Stored) < .002f && _case.Extension == 0,
            "case on cargo floor");
        Interact();
        await PlayTo(0);
        verify(!Driving && !Loading && Trip.Stowed && Arrival.Load(SaveFolder).Stowed, "secured case persists");
        GD.Print($"KTM BAG grip={maxError * 1000:F2}mm time={worstTime:F3} maxStep={maxStep:F4} frames={shot}");
        verify(maxStep < .14f, "continuous suitcase travel");
        verify(maxError < .008f, "hands on luggage and hatch");
        GD.Print("KTM BAG COMPLETE");
    }
}
