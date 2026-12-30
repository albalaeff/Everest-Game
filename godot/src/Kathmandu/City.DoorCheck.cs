using System;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // EVEREST_KTM_DOOR=1 with EVEREST_KTM_CHECK: into the 4×4 and out of it from every side, in both views and with
    // the door blocked, watching each drawn frame for a jump of the eyes or a hand off what it holds. "own" and
    // "outside" play once in that view, for --write-movie: the frames between which it plays are printed.
    private async Task CheckDoor(Func<int, Task> frames, Action<Vector3, float> stand, Action<bool, string> verify)
    {
        string film = OS.GetEnvironment("EVEREST_KTM_DOOR");
        // The airport companion must exist before the player has a stamp or a car.
        if (film == "1")
        {
            await frames(30);
            var companion = GetNodeOrNull<Node3D>("Rudi");
            verify(companion != null && companion.IsVisibleInTree() &&
                companion.Position.DistanceTo(Player) is > .42f and < 2, "Rudi at arrivals");
            await CheckRudi(frames, verify);
        }
        Trip.Clear();
        Trip.Stow();
        GetViewport().Disable3D = true;
        await frames(60);
        GetViewport().Disable3D = false;
        Vector3 By(float x, float z) => Vehicle.ToGlobal(new(x, 0, z));

        // Plays until nobody is at the door, and returns the worst of what it saw.
        async Task Watch(string name, bool cut = false)
        {
            float grip = 0, late = 0, fastest = 0, spin = 0, open = 0, whirl = 0, since = 0;
            float clearance = float.PositiveInfinity, headingError = 0;
            var previous = _rudiAt;
            var eye = _camera.GlobalTransform;
            float previousDelta = 0;
            bool acted = false, hopped = false, ranOut = false;
            GD.Print($"KTM DOOR {name} from frame {Engine.GetFramesDrawn()}");
            ulong looked = Engine.GetPhysicsFrames(), drawn = looked;
            for (int i = 0; i < 3000 && (AtDoor || Fade > 0 || _shotLeft > 0); i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                hopped |= _rudiJump > .65f;
                if (!_rudiCut && _rudiCrossing > 0 && _boarding is { } active && _rudiAboard != active.Act.Entering)
                    clearance = Mathf.Min(clearance, _rudi.LegClearance(Vehicle.GlobalTransform.AffineInverse()));
                // After landing, his paws take steps while he clears the
                // door. A seated pose translated across the road fails here.
                if (hopped && _rudiAboard && _rudiSpeed > 1 && _rudiJump == 0)
                {
                    for (int foot = 0; foot < 4; foot++)
                        ranOut |= _rudi.Foot(foot).Y - SurfaceY(_rudi.Foot(foot)) > .049f;
                    var step = (_rudiAt - previous) with { Y = 0 };
                    // Measure consecutive road samples, excluding the airborne
                    // approach and draws with no intervening physics step.
                    if (step.Length() > .007f && Mathf.Abs(previous.Y - _rudiAt.Y) < .01f)
                        headingError = Mathf.Max(headingError, step.AngleTo(-_rudi.Root.GlobalBasis.Z));
                }
                previous = _rudiAt;
                // ProcessFrame is emitted before node processing. The camera pose
                // still reflects the preceding process step and its delta.
                since += previousDelta;
                previousDelta = (float)GetProcessDeltaTime();
                if (_boarding is { } play)
                {
                    acted = true;
                    if (Mathf.Abs(_traveller.CoatInCabin - play.Act.Sit.At(play.Time)) > .001f || _traveller.HemTravel > .0001f)
                        throw new InvalidOperationException($"Coat lost the seat or door clearance at {play.Time:F3}");
                    if (_traveller.GripError > grip) (grip, late) = (_traveller.GripError, play.Time);
                    open = Mathf.Max(open, Vehicle.Door.Angle);
                }
                // Frames come unevenly: over a thirtieth of a second, a cut still shows as a leap.
                if (since >= 1 / 30f)
                {
                    // A slow machine catches up with several ticks in one frame, and the eyes have moved for all of them.
                    float passed = Mathf.Max(since, (drawn - looked) / (float)Engine.PhysicsTicksPerSecond);
                    float turn = _camera.GlobalBasis.GetRotationQuaternion().AngleTo(eye.Basis.GetRotationQuaternion()) / passed;
                    // The camera that follows a walker darts ahead of walls. Not a matter of the door.
                    if (_driverView || _boarding != null) fastest = Mathf.Max(fastest, _camera.GlobalPosition.DistanceTo(eye.Origin) / passed);
                    if (turn > spin) (spin, whirl) = (turn, _boarding?.Time ?? -1);
                    eye = _camera.GlobalTransform;
                    since = 0;
                    looked = drawn;
                }
                drawn = Engine.GetPhysicsFrames();
            }
            GD.Print($"KTM DOOR {name} to frame {Engine.GetFramesDrawn()}: grip {grip * 1000:F0} mm at {late:F2} s, eyes {fastest:F1} m/s {spin:F1} rad/s at {whirl:F2} s, door {open:F2}");
            GD.Print($"KTM DOG {name} hop={hopped} cut={_rudiCut} delay={_rudiDoorWait:F2} at={Vehicle.ToLocal(_rudiAt)}");
            if (name is "in-near" or "out-own") verify(hopped, name + " Rudi springs through the open door");
            if (hopped)
            {
                GD.Print($"KTM RUDI {name} running board clearance {clearance * 1000:F1} mm");
                verify(float.IsFinite(clearance) && clearance > .006f, name + " Rudi clears the running board");
            }
            if (name == "out-own")
            {
                GD.Print($"KTM RUDI landing heading error {Mathf.RadToDeg(headingError):F1} degrees");
                verify(ranOut && headingError < .26f, "Rudi steps forward after landing");
            }
            verify(!AtDoor && Vehicle.Door.Angle == 0, name + " ends with the door shut");
            verify(acted != cut, name + (cut ? " by the other door" : " through the driver's door"));
            verify(grip < .03f, name + " with its hands on the door");
            if (!cut) verify(fastest < (_driverView ? 5 : 16) && spin < 9, name + " without a jump");
        }
        async Task In(string name, Vector3 from, bool outside = false, bool cut = false)
        {
            stand(from, Vehicle.Rotation.Y);
            _outsideView = outside;
            await frames(20);
            Interact();
            verify(!Driving && AtDoor, name + " begins on foot");
            await Watch(name, cut);
            verify(Driving && _feet.CollisionLayer == 0 && _driverView == !outside, name + " ends at the wheel, in the same view");
            await frames(25);
            verify(_rudiAboard && Vehicle.ToLocal(_rudi.Root.Position).DistanceTo(RudiSeat) < .02f,
                name + " Rudi on the passenger cushion");
            verify(Vehicle.LinearVelocity.Length() < .05f, name + " leaves the car standing");
        }
        async Task Out(string name, bool cut = false)
        {
            bool own = _driverView;
            Interact();
            await Watch(name, cut);
            await frames(12);
            var dog = _rudi.Root.Position;
            verify(!_rudiAboard && dog.DistanceTo(Vehicle.Position) > 1 && dog.DistanceTo(Player) < 4 &&
                Mathf.Abs(dog.Y - SurfaceY(dog)) < .12f, name + " Rudi back on the road");
            verify(!Driving && _feet.IsOnFloor() && _feet.CollisionLayer == 32 && _outsideView == !own, name + " ends on foot, in the same view");
            verify(Player.DistanceTo(Vehicle.Position) < 3, name + " beside the car");
        }

        if (film != "1")
        {
            await In("in", By(1.7f, 1.3f), film == "outside");
            await Out("out");
            return;
        }
        await In("in-near", By(1.9f, .9f));
        await Out("out-own");
        await In("in-front", By(-.2f, -2.95f));
        await Out("out-again");
        await In("in-far", By(-1.7f, .4f), outside: true);
        await Out("out-outside");

        // A change of mind on the way round.
        stand(By(-1.7f, .4f), 0);
        await frames(20);
        Interact();
        await frames(10);
        using (var key = new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = true }) Input.ParseInputEvent(key);
        await frames(3);
        verify(!AtDoor && !Driving, "walking on calls it off");
        using (var key = new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W }) Input.ParseInputEvent(key);
        await frames(5);

        // Paused half way, and sent back to arrivals from there.
        stand(By(1.9f, .9f), 0);
        await frames(20);
        Interact();
        for (int i = 0; i < 900 && Vehicle.Door.Angle < .5f; i++) await frames(1);
        verify(Vehicle.Door.Angle >= .5f, "door on its way");
        ReturnToArrivals();
        await frames(5);
        verify(!AtDoor && Vehicle.Door.Angle == 0 && _feet.IsOnFloor() && !Driving, "back at arrivals with the car shut");

        // A wall along the driver's side: in and out by the far door.
        var wall = new StaticBody3D { CollisionLayer = 1, Position = By(1.55f, 0), Rotation = Vehicle.Rotation };
        wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(.2f, 3, 6) } });
        AddChild(wall);
        await frames(3);
        await In("in-walled", By(-1.7f, .4f), cut: true);
        await Out("out-walled", cut: true);
        verify(Vehicle.ToLocal(Player).X < -1.2f, "out on the free side");
        // Walls on both: the driver stays, and is told.
        await In("in-lane", By(-1.7f, .4f), cut: true);
        var other = (StaticBody3D)wall.Duplicate();
        other.Position = By(-1.55f, 0);
        AddChild(other);
        await frames(3);
        Interact();
        for (int i = 0; i < 400 && AtDoor; i++) await frames(1);
        verify(Driving && !AtDoor && Notice == "Both doors are blocked" && !Vehicle.Held, "blocked in on both sides");
        other.QueueFree();
        // A crate leaves room for a narrower swing.
        wall.Position = By(2.03f, 0);
        await frames(3);
        float room = DoorRoom(Walls);
        verify(room is >= DriverDoor.Narrow and < DriverDoor.Wide - .05f, $"door stops short of the wall at {room:F2}");
        await Out("out-narrow");
        await In("in-narrow", Player);
        wall.QueueFree();
        await CheckRudiNap(frames, verify);
        GD.Print("KTM DOOR COMPLETE");
    }
}
