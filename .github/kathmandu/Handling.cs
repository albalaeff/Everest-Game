using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

// Copied into a disposable Windows checkout only. Read what the actual tyre solver receives.
public partial class ExpeditionCar
{
    internal float LockAngle => _steer;
    internal readonly float[] Loss = new float[4], Load = new float[4], Travel = new float[4];
    internal readonly GroundKind[] Surface = new GroundKind[4];
    private void ObservePatch(int i, float grip, float traction, float load, float travel, GroundKind kind)
    {
        Surface[i] = kind;
        Loss[i] = 1 - traction / grip;
        Load[i] = load;
        Travel[i] = travel;
    }
}

public partial class City
{
    private static void RequireDrive(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static void HoldKey(Key code, bool down)
    {
        if (Input.IsPhysicalKeyPressed(code) == down) return;
        using var key = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = down };
        Input.ParseInputEvent(key);
        Input.FlushBufferedEvents();
    }

    private static void Controls(int pedal = 0, int turn = 0, bool space = false)
    {
        HoldKey(Key.W, pedal > 0);
        HoldKey(Key.S, pedal < 0);
        HoldKey(Key.A, turn > 0);
        HoldKey(Key.D, turn < 0);
        HoldKey(Key.Space, space);
    }

    private async Task DriveTicks(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async void CheckHandling()
    {
        try
        {
            RequireDrive(_checking && Trip.Stowed && Engine.PhysicsTicksPerSecond == 60 && Engine.TimeScale == 1,
                "Expected isolated returning player at 60 Hz, 1x");
            GD.Print($"DRIVE adapter={RenderingServer.GetVideoAdapterName()} hz={Engine.PhysicsTicksPerSecond} scale={Engine.TimeScale}");
            await DriveTicks(12);
            // Start with a stamped passport and stowed luggage. Walk to the car and use the normal door.
            HoldKey(Key.F8, true);
            HoldKey(Key.F8, false);
            Controls(1);
            for (int t = 0; t < 720 && _feet.Position.X > Car.X + .35f; t++) await DriveTicks(1);
            Controls();
            await DriveTicks(8);
            HoldKey(Key.E, true);
            HoldKey(Key.E, false);
            for (int t = 0; t < 1500 && (!Driving || AtDoor); t++) await DriveTicks(1);
            RequireDrive(Driving && !AtDoor && Vehicle.Position.DistanceTo(Car) < 1, $"Boarding failed at {_feet.Position}");
            HoldKey(Key.C, true);
            HoldKey(Key.C, false);
            await DriveTicks(3);
            RequireDrive(!DriverView, "Chase view missing");

            using var trace = new StreamWriter(Path.Combine(_probe, "drive.csv"));
            trace.WriteLine("case,tick,frame,usec,pedal,turn,space,x,y,z,speed,side,yaw,steer,pitch,roll,fl,fr,rl,rr,fl_m,fr_m,rl_m,rr_m,loss_l,loss_r,rain");
            await GateDrive(trace);
            await Manoeuvre(trace, "dry", false, false);
            await Manoeuvre(trace, "paved-pulse", false, true);
            await Manoeuvre(trace, "dirt", true, false);
            await Manoeuvre(trace, "pulse", true, true);
            await Uphill(trace);
            Controls();
            var original = Vehicle.Position with { Y = 0 };
            var road = Roads.MinBy(r => r.Distance(original));
            var target = road.Nearest(original);
            RequireDrive(original.DistanceTo(target) > 2, "No lateral recovery offset");
            HoldKey(Key.R, true);
            HoldKey(Key.R, false);
            await DriveTicks(1);
            RequireDrive((Vehicle.Position with { Y = 0 }).DistanceTo(target) < .05f &&
                Vehicle.LinearVelocity.Length() < .4f && Vehicle.AngularVelocity.Length() < .05f,
                "R did not return the car to the road centre");
            for (int i = 0; i < 100; i++)
            {
                await DriveTicks(1);
                DriveView("recover", i);
            }
            RequireDrive(Vehicle.Basis.Y.Y > .98f && Vehicle.GroundedShare == 1 && Math.Abs(Vehicle.Speed) < 1,
                "Recovery did not settle");
            GD.Print($"DRIVE recovery offset={original.DistanceTo(target):F3} up={Vehicle.Basis.Y.Y:F4} contacts={Vehicle.GroundedShare * 4}");
            GD.Print("DRIVE COMPLETE");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError($"Drive at {Vehicle.Position}: {e}");
            GetTree().Quit(1);
        }
        finally { Controls(); }
    }

    private async Task SampleDrive(StreamWriter log, string name, int tick, int pedal, int turn, bool space)
    {
        Controls(pedal, turn, space);
        await DriveTicks(1);
        var c = Vehicle;
        var p = c.Position;
        RequireDrive(Driving && !AtDoor && c.GroundedShare == 1 && c.Basis.Y.Y > .94f &&
            c.GetContactCount() == 0 && c.LinearVelocity.IsFinite() && c.AngularVelocity.IsFinite(),
            $"{name} tick {tick} support={c.GroundedShare} contacts={c.GetContactCount()} up={c.Basis.Y.Y}");
        log.WriteLine(FormattableString.Invariant($"{name},{tick},{Engine.GetFramesDrawn()},{Time.GetTicksUsec()},{pedal},{turn},{(space ? 1 : 0)},{p.X},{p.Y},{p.Z},{c.Speed},{c.LinearVelocity.Dot(c.Basis.X)},{c.AngularVelocity.Y},{c.LockAngle},{c.Rotation.X},{c.Rotation.Z},{c.Load[0]},{c.Load[1]},{c.Load[2]},{c.Load[3]},{c.Travel[0]},{c.Travel[1]},{c.Travel[2]},{c.Travel[3]},{c.Loss[2]},{c.Loss[3]},{_valley.Day.Rain}"));
        RequireDrive(space || (c.Loss[2] == 0 && c.Loss[3] == 0), "Loss after release");
    }

    private long _lastDriveFrame;
    private void DriveView(string name, int tick)
    {
        long frame = (long)Engine.GetFramesDrawn();
        if (frame == _lastDriveFrame) return;
        _lastDriveFrame = frame;
        using var image = GetViewport().GetTexture().GetImage();
        RequireDrive(image.SavePng(Path.Combine(_probe, $"{name}-frame{frame:D6}-read{tick:D4}.png")) == Error.Ok, "Drive capture");
    }

    private async Task GateDrive(StreamWriter log)
    {
        var c = Vehicle;
        var along = Gate.DirectionTo(Bridge);
        var right = along.Cross(Vector3.Up);
        // Intersect the centre lines of the two left lanes, then look through the corner.
        var corner = Gate - right * 3;
        corner += along * ((Car.Z - corner.Z) / along.Z);
        float Drop(Vector3 p) => (_valley.Grade.Height(p - along * 2) - _valley.Grade.Height(p + along * 2)) / 4;
        int target = Enumerable.Range(38, 40).MaxBy(s => Drop(corner + along * s));
        int moving = 0;
        bool committed = false, turned = false;
        for (int t = 0; t < 2400; t++)
        {
            var p = c.Position with { Y = 0 };
            float before = p.X - corner.X, after = (p - corner).Dot(along);
            if (!turned && (before < 2 || after > 3)) turned = true;
            if (turned && after >= target - 3) break;
            bool busy = false;
            foreach (var (other, body) in _life.Rolling)
            {
                if (!other.Active || body.Position.DistanceTo(Gate) > 32) continue;
                if (other.Speed > .5f && p.DistanceTo(Gate) < 25) moving++;
                var offset = body.Position - Gate;
                float approach = Math.Clamp(offset.Dot(body.Basis.Z), 0, Math.Max(0, other.Speed * 2.5f));
                if ((offset - body.Basis.Z * approach).Length() < 8) busy = true;
            }
            if (before < 13 && !busy) committed = true;
            float speed = before > 26 ? 10 : 5.3f;
            if (!committed && before < 15 && busy) speed = Math.Clamp(before - 10, 0, 5);
            float look = Math.Clamp(3 + c.Speed * .6f, 5, 9);
            var aim = turned ? corner + along * (after + look) :
                corner + (before > look ? Vector3.Right * (before - look) : along * (look - before));
            var local = c.Basis.Inverse() * (aim - p);
            float desired = MathF.Atan2(-2 * 2.78f * local.X, local.LengthSquared());
            int turn = Math.Abs(desired) < .012f ? 0 : Math.Sign(desired - c.LockAngle);
            int pedal = c.Speed > speed + .65f ? -1 : c.Speed < speed - .1f ? 1 : 0;
            await SampleDrive(log, "gate", t, pedal, turn, speed == 0 && c.Speed < .65f);
            if (t % 120 == 0) GD.Print($"DRIVE gate tick={t} position={p} speed={c.Speed:F2} movingSamples={moving}");
            if (before < 10 && after < 15 && c.Speed > 1) DriveView("gate", t);
        }
        RequireDrive(turned && moving > 0 && (c.Position - corner).Dot(along) >= target - 4 &&
            Math.Abs((c.Position - corner).Dot(right)) < 1.8f && -c.Basis.Z.Dot(along) > .93f,
            "Missed live Gate turn or grade");
        GD.Print($"DRIVE through Gate movingSamples={moving} position={c.Position}");
        await BrakeAndPark(log, "down", along, 1);
    }

    private async Task BrakeAndPark(StreamWriter log, string name, Vector3 along, int downhill)
    {
        var c = Vehicle;
        var begin = c.Position;
        float initial = c.Speed;
        for (int t = 0; t < 180 && c.Speed > .6f; t++)
        {
            await SampleDrive(log, name + "-stop", t, -1, 0, false);
            DriveView(name + "-stop", t);
        }
        RequireDrive(initial > 3 && c.Speed is >= 0 and <= .6f, "Service stop or unwanted reverse");
        for (int t = 0; t < 45; t++) await SampleDrive(log, name + "-settle", t, 0, 0, true);
        var p = c.Position;
        float slope = (_valley.Grade.Height(p - along * 2) - _valley.Grade.Height(p + along * 2)) * downhill / 4;
        float max = 0;
        for (int t = 0; t < 120; t++)
        {
            await SampleDrive(log, name + "-park", t, 0, 0, true);
            max = Math.Max(max, p.DistanceTo(c.Position));
            if (t % 30 == 0) DriveView(name + "-park", t);
        }
        GD.Print($"DRIVE {name} entry={initial:F3} stop={(p - begin).Dot(along):F3} slope={slope:P2} holdTicks=120 signedMm={(c.Position - p).Dot(along) * downhill * 1000:F2} maxMm={max * 1000:F2}");
        RequireDrive(slope > .005f && max < .02f, "Insufficient grade or parking drift");
    }

    // Only these separate, repeatable comparison manoeuvres use staged starts.
    private async Task StageDrive(Vector3 p, Vector3 along)
    {
        Controls(space: true);
        Vehicle.GlobalTransform = _valley.Grade.AxlePose(p, along).Translated(Vector3.Up * .71f);
        Vehicle.LinearVelocity = Vehicle.AngularVelocity = Vector3.Zero;
        Vehicle.ResetPhysicsInterpolation();
        await DriveTicks(90);
        RequireDrive(Vehicle.GroundedShare == 1 && Math.Abs(Vehicle.Speed) < .1f, "Invalid start");
    }

    private async Task Uphill(StreamWriter log)
    {
        var along = Bridge.DirectionTo(Gate);
        var lane = Bridge - along.Cross(Vector3.Up) * 4;
        int start = Enumerable.Range(25, 47).MaxBy(s => _valley.Grade.Height(lane + along * (s + 9)) -
            _valley.Grade.Height(lane + along * (s + 5)));
        await StageDrive(lane + along * start, along);
        for (int t = 0; t < 84; t++) await SampleDrive(log, "up", t, 1, 0, false);
        await BrakeAndPark(log, "up", along, -1);
    }

    private async Task Manoeuvre(StreamWriter log, string name, bool dirt, bool pulse)
    {
        var a = dirt ? P(-61, 371) : Car;
        var along = dirt ? a.DirectionTo(P(181, 366)) : Vector3.Left;
        await StageDrive(dirt ? a + along * 64 : a, along);
        var c = Vehicle;
        float speed = 0, loss = 0, jump = 0, yaw = 0, slip = 0, pitch = 0, opposite = 0;
        float prior = 0;
        var start = c.Position;
        var stop = start;
        float brakeSpeed = 0;
        for (int t = 0; t < 480; t++)
        {
            int pedal = t < 180 ? 1 : t >= 268 && c.Speed > .6f ? -1 : 0;
            int turn = t is >= 180 and < 192 ? 1 : t is >= 192 and < 213 ? -1 :
                t is >= 213 and < 224 ? 1 : 0;
            bool space = pulse && t is >= 187 and < 201;
            if (t >= 268 && pedal == 0) break;
            if (t == 268) (stop, brakeSpeed) = (c.Position, c.Speed);
            await SampleDrive(log, name, t, pedal, turn, space);
            if (t == 179) speed = c.Speed;
            if (t is >= 180 and < 240)
            {
                DriveView(name, t);
                RequireDrive(c.Surface.All(kind => kind == (dirt ? GroundKind.Dirt : GroundKind.Asphalt)),
                    "Wrong surface for slalom");
                float now = Math.Max(c.Loss[2], c.Loss[3]);
                yaw = Math.Max(yaw, c.AngularVelocity.Y);
                opposite = Math.Min(opposite, c.AngularVelocity.Y);
                slip = Math.Max(slip, Math.Abs(c.LinearVelocity.Dot(c.Basis.X)));
                loss = Math.Max(loss, now);
                jump = Math.Max(jump, now - prior);
                prior = now;
            }
            if (t >= 268)
            {
                if (t < 305) DriveView(name + "-brake", t);
                pitch = Math.Max(pitch, Math.Abs(c.Rotation.X));
            }
        }
        GD.Print($"DRIVE {name} speed3s={speed:F3} yaw={yaw:F4}/{opposite:F4} slip={slip:F4} loss={loss:F5} entryStep={jump:F5} brakeFrom={brakeSpeed:F3} distance={stop.DistanceTo(c.Position):F3} pitch={pitch:F4} endYaw={c.AngularVelocity.Y:F4} path={(c.Position - start).Dot(along):F2}");
        RequireDrive(speed > 9 && yaw > .01f && opposite < -.01f && (pulse && dirt ? loss > .01f : loss == 0) &&
            brakeSpeed > 4 && c.Speed is >= 0 and <= .6f && Math.Abs(c.AngularVelocity.Y) < .1f &&
            -c.Basis.Z.Dot(along) > .9f, "Control or braking failed");
    }
}
