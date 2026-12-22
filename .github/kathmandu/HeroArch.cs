#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class ExpeditionCar
{
    internal MeshInstance3D[] V4QaWheels => _wheels;
    internal float V4QaSteer => _steer;
}

public partial class City
{
    private async void CheckV4Arch()
    {
        int exit = 1;
        StreamWriter? log = null;
        static void Need(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException(detail);
        }
        static float[] V(Vector3 v) => [v.X, v.Y, v.Z];
        static float[][] T(Transform3D t) =>
            [V(t.Basis.X), V(t.Basis.Y), V(t.Basis.Z), V(t.Origin)];
        bool Down(Key k) => Input.IsPhysicalKeyPressed(k);
        void KeyEvent(Key k, bool pressed)
        {
            if (Down(k) == pressed) return;
            using var e = new InputEventKey
                { Keycode = k, PhysicalKeycode = k, Pressed = pressed, Echo = false };
            Input.ParseInputEvent(e);
            Input.FlushBufferedEvents();
        }
        async Task Tick() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async Task Tap(Key k)
        {
            KeyEvent(k, true);
            await Tick();
            KeyEvent(k, false);
            await Tick();
        }
        bool Focus() => GetWindow().HasFocus() && Panel == Page.Play &&
            Input.MouseMode == Input.MouseModeEnum.Captured && Engine.TimeScale == 1;
        void Record(object x) => log!.WriteLine(JsonSerializer.Serialize(x));

        bool Area(Shape3D shape, Transform3D pose)
        {
            using var q = new PhysicsShapeQueryParameters3D
            {
                Shape = shape, Transform = pose, CollisionMask = 1 | 8 | 16,
                Exclude = new Godot.Collections.Array<Rid> { Vehicle.GetRid(), _feet.GetRid() }
            };
            return GetWorld3D().DirectSpaceState.IntersectShape(q, 1).Count == 0;
        }
        using var chassis = new BoxShape3D { Size = new(3.55f, 2.45f, 5.15f) };
        using var feetShape = new CapsuleShape3D { Radius = .34f, Height = 1.8f };
        bool Sweep()
        {
            var p = Vehicle.GlobalPosition;
            float v = Mathf.Abs(Vehicle.Speed);
            float lead = 5f + v * v / 4f;
            chassis.Size = new(3.55f, 2.45f, 5.15f + lead);
            return p.X is >= 642f and <= 650f && p.Z is >= 157.6f and <= 164.6f &&
                Vehicle.GlobalBasis.Y.Y > .94f && v < 1.65f &&
                Area(chassis, new(Vehicle.GlobalBasis, Vehicle.ToGlobal(new(0, .62f, -lead * .5f))));
        }
        async Task<bool> Brake(Action<int>? sample = null)
        {
            KeyEvent(Key.W, false);
            KeyEvent(Key.A, false);
            KeyEvent(Key.D, false);
            KeyEvent(Key.Space, true);
            bool safe = true;
            try
            {
                for (int i = 0; i < 180; ++i)
                {
                    safe &= Focus() && Driving && Sweep() && Down(Key.Space);
                    if(safe) sample?.Invoke(i);
                    if (Vehicle.LinearVelocity.Length() < .10f &&
                        Vehicle.AngularVelocity.Length() < .10f) return safe;
                    await Tick();
                }
                return false;
            }
            finally { KeyEvent(Key.Space, false); }
        }
        static float[][] Faces(MeshInstance3D item, Transform3D pose)
        {
            var raw = item.Mesh.GetFaces();
            Need(raw.Length > 0 && raw.Length % 3 == 0, $"Missing triangles: {item.Name}");
            var result = raw.Select(v => V(pose * v)).ToArray();
            Need(result.All(a => a.All(float.IsFinite)), $"Nonfinite geometry: {item.Name}");
            return result;
        }

        try
        {
            var mode = System.Environment.GetEnvironmentVariable("EVEREST_KTM_V4_LOCK");
            Need(_checking && !string.IsNullOrEmpty(_probe) && OS.IsDebugBuild() &&
                 DisplayServer.GetName() != "headless" && Engine.PhysicsTicksPerSecond == 60 &&
                 mode is "left" or "right" && Focus() && !Driving,
                 "Expected isolated focused V4 Debug fixture");
            Need(Path.IsPathFullyQualified(_probe) && Directory.Exists(_probe) &&
                 !Directory.EnumerateFileSystemEntries(_probe).Any(), "Probe root not fresh");
            foreach (var k in new[] { "EVEREST_KTM_MENU", "EVEREST_KTM_CURSOR",
                                      "EVEREST_KTM_FACES", "EVEREST_KTM_THAMEL" })
                Need(string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable(k)), $"Conflicting probe: {k}");
            var steer = mode == "left" ? Key.A : Key.D;
            float sign = mode == "left" ? 1f : -1f;
            foreach (var k in new[] { Key.W, Key.A, Key.S, Key.D, Key.E, Key.Space })
                Need(!Down(k), $"Dirty starting input: {k}");

            // One disclosed isolated stage at the south airport apron, nose west.
            // Not a passport-arrival test; never save the staged clearance.
            Trip.Clear();
            if (IsInstanceValid(_valley.GateDoor)) _valley.GateDoor.QueueFree();
            var p = Streets.P(648f, 160.5f);
            var f = Streets.P(648f, 162.5f);
            p.Y = _valley.Grade.Height(p) + .71f;
            f.Y = _valley.Grade.Height(f) + .08f;
            var yaw = new Basis(Vector3.Up, Mathf.Pi / 2);
            Need(Area(chassis, new(yaw, p + Vector3.Up * .62f)) &&
                 Area(feetShape, new(Basis.Identity, f + Vector3.Up * .91f)), "Staged start occupied");
            Vehicle.GlobalTransform = new(yaw, p);
            Vehicle.LinearVelocity = Vehicle.AngularVelocity = Vector3.Zero;
            _feet.GlobalPosition = f;
            _feet.Velocity = Vector3.Zero;
            Vehicle.ResetPhysicsInterpolation();
            _feet.ResetPhysicsInterpolation();
            log = new StreamWriter(Path.Combine(_probe, "poses.jsonl"));
            Record(new { kind = "staged", mode, car = V(p), feet = V(f), arrival = false });

            var wheels = Vehicle.V4QaWheels;
            Need(wheels.Length == 4 && wheels.All(w => w?.Mesh != null), "Missing wheel meshes");
            var parts = new[] { "V4QaSkin", "V4QaTrim", "V4QaOutside" }
                .Select(n => Vehicle.GetNode<MeshInstance3D>(n)).ToArray();
            var shell = parts.Select(part => new {
                name = part.Name.ToString(),
                triangles = Faces(part, Vehicle.GlobalTransform.AffineInverse() * part.GlobalTransform)
            }).ToArray();
            var wheelFaces = wheels.Select(w => Faces(w, Transform3D.Identity)).ToArray();
            File.WriteAllText(Path.Combine(_probe, "geometry.json"),
                JsonSerializer.Serialize(new { shell, wheels = wheelFaces }));

            (float distance, float load)[] Support()
            {
                var space = GetWorld3D().DirectSpaceState;
                var result = new (float distance, float load)[4];
                for (int i = 0; i < 4; ++i)
                {
                    var mount = Vehicle.ToGlobal(new(i % 2 == 0 ? -.907f : .907f,
                                                     0, i < 2 ? -1.39f : 1.39f));
                    using var q = PhysicsRayQueryParameters3D.Create(mount, mount - Vehicle.GlobalBasis.Y * .88f, 2);
                    var hit = space.IntersectRay(q);
                    Need(!hit.IsEmpty(), $"Missing wheel support {i}");
                    var point = hit["position"].AsVector3();
                    var normal = hit["normal"].AsVector3();
                    var vel = Vehicle.LinearVelocity +
                        Vehicle.AngularVelocity.Cross(point - Vehicle.GlobalPosition);
                    var d = mount.DistanceTo(point);
                    float load = Mathf.Clamp((.79f - d) * 37400f - vel.Dot(normal) * 4520f, 0f, 18000f);
                    Need(normal.Y > .9f && load > 0, $"Invalid road support {i}");
                    result[i] = (d, load);
                }
                return result;
            }
            void Sample(string phase, int i)
            {
                var inv = Vehicle.GlobalTransform.AffineInverse();
                var support = Support();
                float a = Mathf.Atan2(-wheels[0].Basis.X.Z, wheels[0].Basis.X.X);
                float b = Mathf.Atan2(-wheels[1].Basis.X.Z, wheels[1].Basis.X.X);
                Record(new {
                    kind = "pose", phase, seq = i, tick = Engine.GetPhysicsFrames(),
                    car = T(Vehicle.GlobalTransform), speed = Vehicle.Speed,
                    steering = Vehicle.V4QaSteer, steer = new[] { a, b },
                    keys = new[] { Down(Key.W), Down(steer), Down(Key.Space) },
                    wheels = wheels.Select(w => T(inv * w.GlobalTransform)).ToArray(),
                    ray = support.Select(s => new[] { s.distance, s.load }).ToArray()
                });
            }
            bool FullLock()
            {
                float v = Vehicle.Speed;
                float target = sign * .586f / (1 + .0078f * v * v);
                if (Mathf.Abs(Vehicle.V4QaSteer-target)>.025f) return false;
                for(int i=0;i<2;i++){
                    var x=i==0?-.907f:.907f;
                    var expected=Mathf.Atan2(2.78f*Mathf.Tan(target),2.78f+x*Mathf.Tan(target));
                    var measured=Mathf.Atan2(-wheels[i].Basis.X.Z,wheels[i].Basis.X.X);
                    if(Mathf.Abs(expected-measured)>.035f)return false;
                }
                return true;
            }
            for (int i = 0; i < 30; ++i) await Tick();
            Need(Focus() && Sweep() && Vehicle.LinearVelocity.Length() < .1f &&
                 Prompt.Contains("Drive", StringComparison.Ordinal), "Invalid parked approach");
            Support();
            Sample("parked",0);
            await Tap(Key.E);
            Need(Driving && Focus() && _driverView, "Normal E did not enter cockpit");
            await Tap(Key.C);
            Need(Driving && Focus() && !_driverView, "Normal C did not switch chase");
            bool captured=false;
            try
            {
                KeyEvent(steer, true);
                int locked = 0;
                for (int i = 0; i < 180; ++i)
                {
                    await Tick();
                    Need(Focus() && Driving && Sweep() && Down(steer), $"Live guard at {Vehicle.GlobalPosition}");
                    Sample("steer", i);
                    float v = Vehicle.Speed;
                    bool lockOk=FullLock();
                    if (lockOk && v > .55f) ++locked; else locked=0;
                    if(locked>=8 && !captured)
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        Need(Focus() && Driving && !_driverView && Sweep() && FullLock() &&
                             Down(steer) && Vehicle.Speed>.55f, "Moving capture outside lock gate");
                        using var im=GetViewport().GetTexture().GetImage();
                        Need(im.GetWidth()==960&&im.GetHeight()==540&&
                            im.SavePng(Path.Combine(_probe,"moving.png"))==Error.Ok, "Moving capture failed");
                        Sample("capture",i);
                        captured=true;
                    }
                    if (locked >= 16) break;
                    KeyEvent(Key.W, lockOk && v < 1.15f);
                }
                Need(captured && locked >= 16 && p.DistanceTo(Vehicle.GlobalPosition) > .25f,
                     "No supported moving full-lock sample window");
                Need(await Brake(i=>Sample("brake",i)), "Brake or live corridor guard failed");
                Sample("settled",0);
                await Tap(Key.E);
                Need(!Driving && _feet.CollisionLayer == 32, "Stock exit failed");
                Record(new { kind = "complete", mode, movingFullLockSamples=locked });
                GD.Print($"V4 ARCH MOTION COMPLETE {mode}");
                exit = 0;
            }
            catch
            {
                if (Driving) await Brake();
                throw;
            }
        }
        catch (Exception e) { GD.PushError($"V4 ARCH MOTION FAILED: {e}"); }
        finally
        {
            foreach (var k in new[] { Key.W, Key.A, Key.S, Key.D, Key.E, Key.Space })
                KeyEvent(k, false);
            log?.Dispose();
            Input.MouseMode = Input.MouseModeEnum.Visible;
            GetTree().Quit(exit);
        }
    }
}
#endif
