using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PassingMode = Everest.Core.Kathmandu.Crowds.Passing;

namespace Everest.Kathmandu;

public partial class City
{
    // Only the isolated debug scene calls this. Staging changes locations between trials.
    // Once the first key goes down, all movement, collision and posing are normal play.
    private async Task CheckTraversal(Func<int, Task> frames, Action<string, Image>? render, Action<bool, string> verify)
    {
        if (!_checking || _checkFolder is null || !Trip.Stowed || Driving)
            throw new InvalidOperationException("Traversal requires the isolated, unladen visit");
        var viewport = GetViewport();
        bool disabled = viewport.Disable3D;
        static void KeyDown(Key code, bool down = true)
        {
            using var key = new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = down };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
        void Tap(Key code)
        {
            using var key = new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = true };
            Handle(key);
        }
        void Release()
        {
            foreach (var key in new[] { Key.W, Key.S, Key.D, Key.Shift, Key.Ctrl }) KeyDown(key, false);
        }
        async Task Picture(string name)
        {
            if (render == null) return;
            viewport.Disable3D = false;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            render("traverse-" + name, image);
            viewport.Disable3D = true;
        }
        async Task Stage(Vector3 at, float yaw, bool outside = true)
        {
            Release();
            ResetFlight();
            ResetOnFootCamera();
            _passage.Press.Reset();
            _traveller.ResetStance();
            (_yaw, _pitch, _outsideView) = (yaw, -.11f, outside);
            _feet.Position = at + Vector3.Up * .065f;
            _feet.Velocity = Vector3.Zero;
            _feet.ResetPhysicsInterpolation();
            await frames(14);
        }
        Vector3 Ground(Vector3 at) => at with { Y = _valley.Grade.Height(at) };
        float Speed() => (_feet.Velocity with { Y = 0 }).Length();

        async Task Square()
        {
            await Stage(Ground(Streets.Stupa + Streets.P(-2, 55)), -Mathf.Pi / 2);
            var start = Player;
            KeyDown(Key.W);
            KeyDown(Key.Shift);
            await frames(4);
            float early = Speed();
            await frames(23);
            float fast = Speed();
            await Picture("run");
            KeyDown(Key.W, false);
            KeyDown(Key.S);
            await frames(2);
            float brake = _feet.Velocity.X;
            await frames(32);
            float reverse = _feet.Velocity.X;
            KeyDown(Key.S, false);
            KeyDown(Key.Shift, false);
            KeyDown(Key.D);
            await frames(22);
            var side = _feet.Velocity;
            KeyDown(Key.W);
            await frames(13);
            var diagonal = _feet.Velocity;
            await Picture("diagonal");
            Release();
            await frames(23);
            GD.Print($"KTM TRAVERSE square start={start} speed={early:F2}/{fast:F2} braking={brake:F2} reverse={reverse:F2} side={side} diagonal={diagonal} rest={Speed():F3}");
            verify(early < fast && fast > 3.5f && brake > 0 && reverse < -.5f, "square acceleration and braking before reversal");
            verify(side.Z > .45f && diagonal.X > .4f && diagonal.Z > .4f && Speed() < .08f, "side step, diagonal and stop");

            // The south lane narrows between the shops around Boudha. Inspect the shop
            // threshold from inside as well, where the raised boom meets the lintel.
            await Stage(Ground(Streets.Stupa + Streets.P(2.65f, 63)), 0);
            KeyDown(Key.W);
            KeyDown(Key.Ctrl);
            await frames(14);
            Tap(Key.C);
            int intermediate = 0, blocked = 0;
            float bob = 0, step = 0;
            var last = _camera.GlobalPosition;
            using var eye = new SphereShape3D { Radius = .073f };
            using var lens = new PhysicsShapeQueryParameters3D { Shape = eye, CollisionMask = 1 | 2 | 4 | 8 };
            for (int i = 0; i < 35; i++)
            {
                await frames(1);
                if (_viewTravel is > 0 and < 1) intermediate++;
                if (i >= 20) bob = Mathf.Max(bob, Mathf.Abs(_eyeBob));
                step = Mathf.Max(step, last.DistanceTo(_camera.GlobalPosition));
                last = _camera.GlobalPosition;
                lens.Transform = new(Basis.Identity, last);
                var overlap = GetWorld3D().DirectSpaceState.IntersectShape(lens, 1);
                if (overlap.Count != 0) blocked++;
                if (i == 7) await Picture("blend");
            }
            Release();
            GD.Print($"KTM TRAVERSE alley blend={intermediate} lens overlaps={blocked} max draw displacement={step:F3} bob={bob * 1000:F2}mm");
            verify(intermediate > 0 && !_showShoulder && _viewTravel == 0 && blocked == 0 && bob < .014f, "clear alley lens and blended walking eye");
            var room = GetNode<Node3D>("ShopRoom0");
            await Stage(room.ToGlobal(new(0, 0, -3.6f)), room.GlobalRotation.Y, false);
            _pitch = -.78f;
            await frames(8);
            await Picture("shop-eye");
            Tap(Key.C);
            await frames(28);
            await Picture("shop-return");
            lens.Transform = new(Basis.Identity, _camera.GlobalPosition);
            var wall = GetWorld3D().DirectSpaceState.IntersectShape(lens, 1);
            verify(wall.Count == 0 && _outsideView, "clear return through the shop entrance");
        }

        async Task Stairs()
        {
            var hill = Streets.P(-703, -154);
            float high = Ground(hill).Y + 8.5f, low = Ground(hill + Streets.P(33, 0)).Y - .17f;
            foreach (bool jog in new[] { false, true })
            foreach (int sign in new[] { 1, -1 })
            {
                float x = sign > 0 ? 28 : 21;
                var at = hill + new Vector3(x, Mathf.Lerp(high, low, (x - 15) / 18), jog ? -1.8f : 1.8f);
                await Stage(at, sign * Mathf.Pi / 2);
                var start = Player;
                KeyDown(Key.W);
                KeyDown(jog ? Key.Shift : Key.Ctrl);
                float grade = 0, error = 0;
                int support = 0;
                string name = (jog ? "jog" : "walk") + (sign > 0 ? "-up" : "-down");
                for (int i = 0; i < 75; i++)
                {
                    await frames(1);
                    grade = Mathf.Max(grade, sign * _traveller.StairGrade);
                    if (_traveller.PlantedFeet > 0)
                    {
                        support++;
                        error = Mathf.Max(error, _traveller.SupportError);
                    }
                    if (i == 37) await Picture(name);
                }
                Release();
                float climb = sign * (Player.Y - start.Y);
                GD.Print($"KTM TRAVERSE {name} rise={climb:F3} travel={Player.DistanceTo(start):F3} grade={grade:F2} loaded ticks={support} ankle residual={error * 1000:F2}mm");
                verify(climb > .25f && grade > .35f && support > 3 && error < .018f, name + " loaded tread contacts");
            }
        }

        async Task<bool> Crossing(string name, Vector3 edge, Vector3 way, StaticBody3D? car, bool outside)
        {
            await Stage(Ground(edge - way * 1.85f), Mathf.Atan2(-way.X, -way.Z), outside);
            KeyDown(Key.W);
            KeyDown(Key.Shift);
            try
            {
                // Trigger from a normal approach. If a passer or moving car has closed
                // this gap by the time the runner arrives, try another available bay.
                for (int i = 0; i < 38 && (edge - Player).Dot(way) > .76f; i++) await frames(1);
                if (!TryVault(way, Speed(), out var route) || route.Hood != car) return false;
                Tap(Key.Space);
                bool active = false, picture = false, seen = false;
                float error = 0, end = 9, last = 0, peak = 0, landingSpeed = 0;
                int plants = 0;
                var previous = Player;
                for (int i = 0; i < 99; i++)
                {
                    await frames(1);
                    peak = Mathf.Max(peak, Player.DistanceTo(previous));
                    previous = Player;
                    if (_vault is { } path)
                    {
                        if (path.Hood != car || _progress < last) throw new InvalidOperationException(name + " changed crossing");
                        last = _progress;
                        active = true;
                        route = path;
                        if (!picture && _progress >= path.Plant - .04f)
                        {
                            await Picture(name + "-plant");
                            picture = true;
                        }
                    }
                    if (_traveller.PalmError >= 0)
                    {
                        seen |= _camera.IsPositionInFrustum(route.Hand);
                        plants++;
                        error = Mathf.Max(error, _traveller.PalmError);
                    }
                    if (active && _feet.IsOnFloor() && _vault == null)
                    {
                        end = Player.DistanceTo(route.End);
                        landingSpeed = Speed();
                        break;
                    }
                    if (!active && i > 14) return false;
                }
                await Picture(name + "-land");
                GD.Print($"KTM TRAVERSE {name} body={car?.Name} way={way} size={route.Height:F2}x{route.Width:F2} plant={route.Hand} samples={plants} palm={error * 1000:F2}mm progress={last:F3} landing={end:F3}m speed={landingSpeed:F2} max delta={peak:F3}");
                verify(active && last > .86f, name + " completed crossing");
                if (route.Height >= .55f)
                {
                    verify(plants > 0 && error < .015f, name + " planted palm through crossing");
                    if (!outside) verify(seen, name + " contact visible from own eyes");
                }
                else verify(plants == 0, name + " clears low obstruction without a hand");
                verify(_ignoredCar == null && _emergencyDeck == null, name + " restores car collision");
                verify(end < .19f && landingSpeed > 1 && peak < .45f, name + " supported landing with momentum");
                return true;
            }
            finally { Release(); }
        }

        async Task Jumps()
        {
            _stage = Lawn();
            float still = 0;
            foreach (bool run in new[] { false, true })
            {
                await Stage(Spot(0, 2.9f), 0, run);
                if (run)
                {
                    KeyDown(Key.W);
                    KeyDown(Key.Shift);
                    await frames(18);
                }
                var takeoff = Player;
                Tap(Key.Space);
                bool air = false;
                float height = 0;
                for (int i = 0; i < 75; i++)
                {
                    await frames(1);
                    air |= FlightActive && !_feet.IsOnFloor();
                    height = Mathf.Max(height, Player.Y - takeoff.Y);
                    if (i == 17) await Picture(run ? "leap" : "jump-eye");
                    if (air && !FlightActive) break;
                }
                Release();
                float reach = takeoff.Z - Player.Z;
                GD.Print($"KTM TRAVERSE running={run} jump rise={height:F3} travel={reach:F3}");
                verify(air && !FlightActive && _feet.IsOnFloor() && height > .25f, "jump returns to support");
                if (run) verify(height > still + .09f && reach > 1.5f, "running jump carries farther and higher");
                else
                {
                    still = height;
                    verify(Mathf.Abs(reach) < .05f, "standing jump has no assisted horizontal travel");
                }
            }

            // Isolate landing clearance from approach detection on identical geometry.
            try
            {
                var material = new StandardMaterial3D { AlbedoColor = Colors.Gray };
                Block(new StaticBody3D { Position = Spot(0, 0) + Vector3.Up * .21f }, new(1.8f, .42f, .27f), material);
                verify(await Crossing("hop", Spot(0, .135f), Vector3.Forward, null, true), "hop over a clear low barrier");
                await Stage(Spot(0, .74f), 0);
                verify(TryVault(Vector3.Forward, 4, out var plan) && plan.Height < .55f, "low obstacle has a clear hop");
                Block(new StaticBody3D { Position = plan.End + Vector3.Up * .57f }, new(.9f, 1.14f, .42f), material);
                await frames(3);
                verify(!TryVault(Vector3.Forward, 4, out _), "deny the same hop with occupied landing");
                _props[^1].QueueFree();
                _props.RemoveAt(_props.Count - 1);
                foreach (bool both in new[] { false, true })
                {
                    await Stage(Spot(0, 2), 0);
                    KeyDown(Key.W);
                    KeyDown(Key.Shift);
                    for (int tick = 0; tick < 42 && Player.Z - _stage.Z > .87f; tick++) await frames(1);
                    Tap(Key.Space);
                    for (int tick = 0; tick < 36 && _progress < .48f; tick++) await frames(1);
                    if (_vault is not { } late) throw new InvalidOperationException("No launch for late obstruction");
                    Release();
                    int before = _props.Count;
                    Block(new StaticBody3D { Position = late.End + Vector3.Up * .78f }, new(.85f, 1.56f, .32f), material);
                    if (both) Block(new StaticBody3D { Position = late.Start + Vector3.Up * .78f }, new(.85f, 1.56f, .32f), material);
                    await frames(108);
                    verify(!FlightActive && _feet.IsOnFloor() && _ignoredCar == null && (both || Player.Z > _stage.Z),
                        both ? "both ends blocked releases control" : "late obstruction returns to take-off side");
                    while (_props.Count > before)
                    {
                        _props[^1].QueueFree();
                        _props.RemoveAt(_props.Count - 1);
                    }
                }
            }
            finally { Clear(); }
        }

        async Task Obstacles()
        {
            // Actual linked arrival seats. Cross between the pier and the end of
            // the bench, away from the belts and the passport desks.
            bool bench = false;
            foreach (int side in new[] { 1, -1 })
            {
                var edge = Streets.P(682.95f, 150 + side * (7.56f - .358f));
                if (!await Crossing("bench", edge, Vector3.Back * side, null, true)) continue;
                bench = true;
                break;
            }
            verify(bench, "linked seat barrier");
            var row = FindChild("Kerbside", true, false) ?? throw new InvalidOperationException("No roadside parked vehicles");
            var cars = row.GetChildren().OfType<StaticBody3D>().Where(b => b.Name.ToString().StartsWith("Parked"))
                .OrderBy(b => b.GlobalPosition.DistanceSquaredTo(Streets.Stupa)).Take(8).ToArray();
            int passed = 0;
            foreach (float angle in new[] { 0f, .09f })
            {
                bool found = false;
                foreach (var car in cars)
                {
                    var box = car.GetChildren().OfType<CollisionShape3D>().First();
                    float width = ((BoxShape3D)box.Shape).Size.X;
                    float front = car.GetNode<MeshInstance3D>("Body").Mesh.GetAabb().Position.Z;
                    int side = passed == 0 ? -1 : 1;
                    var edge = car.ToGlobal(new(side * width * .5f, 0, front + .37f));
                    var across = (-side * car.GlobalBasis.X) with { Y = 0 };
                    var way = across.Normalized().Rotated(Vector3.Up, angle);
                    if (!await Crossing("hood-" + passed, edge, way, car, passed == 0)) continue;
                    found = true;
                    passed++;
                    break;
                }
                verify(found, $"parked hood angle {angle:F2}");
            }
        }

        async Task Crowded()
        {
            _stage = Lawn();
            try
            {
                // The same pair and spacing used by the crowd suite, this time
                // arriving at a sprint and releasing Shift on the approach.
                Somebody(-.43f, 0, 15);
                Somebody(.43f, 0, 190);
                await Stage(Spot(-.07f, 3.7f), 0);
                KeyDown(Key.W);
                KeyDown(Key.Shift);
                int narrow = 0;
                float max = 0, gap = 9, camera = 0;
                var last = _camera.GlobalPosition;
                for (int i = 0; i < 187 && Player.Z > _stage.Z - 1.7f; i++)
                {
                    if (i == 22) KeyDown(Key.Shift, false);
                    await frames(1);
                    max = Mathf.Max(max, Speed());
                    camera = Mathf.Max(camera, last.DistanceTo(_camera.GlobalPosition));
                    last = _camera.GlobalPosition;
                    foreach (var q in _passage.People) gap = Mathf.Min(gap, _passage.You.From(q.Body).Gap);
                    if (_passage.Press.Passing is not (PassingMode.Squeeze or PassingMode.Push)) continue;
                    if (FlightActive || TryVault(Vector3.Forward, 5.55f, out _))
                        throw new InvalidOperationException("A person was a vault candidate");
                    if (++narrow == 6) await Picture("crowd");
                }
                GD.Print($"KTM TRAVERSE crowd peak={max:F2} squeeze/push ticks={narrow} gap={gap:F3} max draw displacement={camera:F3} past={_stage.Z - Player.Z:F2}");
                verify(max > 3.4f && narrow > 0 && gap > -.035f && Player.Z < _stage.Z - .7f, "run to squeeze to free passage");
            }
            finally { Release(); Clear(); }
        }

        try
        {
            if (render != null) viewport.Disable3D = true;
            var failures = new System.Collections.Generic.List<Exception>();
            foreach (var scenario in new Func<Task>[] { Square, Stairs, Jumps, Obstacles, Crowded })
            {
                try { await scenario(); }
                catch (InvalidOperationException failure)
                {
                    failures.Add(failure);
                    GD.Print($"KTM TRAVERSE FAILED {failure.Message}");
                    Release();
                    ResetFlight();
                }
            }
            if (failures.Count > 0) throw new AggregateException(failures);
            GD.Print("KTM TRAVERSE COMPLETE");
        }
        finally
        {
            Release();
            viewport.Disable3D = disabled;
        }
    }
}
