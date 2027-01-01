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
            foreach (var key in new[] { Key.W, Key.S, Key.A, Key.D, Key.Shift, Key.Ctrl }) KeyDown(key, false);
        }
        async Task Picture(string name)
        {
            if (render == null) return;
            bool wasDisabled = viewport.Disable3D;
            viewport.Disable3D = false;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            render("traverse-" + name, image);
            viewport.Disable3D = wasDisabled;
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
            using var lens = new PhysicsShapeQueryParameters3D { CollisionMask = 1 | 2 | 4 | 8 };
            for (int i = 0; i < 35; i++)
            {
                if (render != null && i < 7) await Picture($"blend-in-{i:D2}");
                else await frames(1);
                if (_viewTravel is > 0 and < 1) intermediate++;
                if (i >= 20) bob = Mathf.Max(bob, Mathf.Abs(_eyeBob));
                step = Mathf.Max(step, last.DistanceTo(_camera.GlobalPosition));
                last = _camera.GlobalPosition;
                lens.Shape = _viewTravel == 0 ? _closeLens : _lens;
                lens.Transform = new(Basis.Identity, last);
                var overlap = GetWorld3D().DirectSpaceState.IntersectShape(lens, 1);
                if (overlap.Count != 0) blocked++;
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
            if (render != null)
                for (int i = 0; i < 7; i++) await Picture($"blend-out-{i:D2}");
            await frames(28);
            await Picture("shop-return");
            lens.Shape = _showShoulder ? _lens : _closeLens;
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

        // Normal W pace, no speed modifier. Change the movement keys as the gaze
        // turns so we keep descending the same flight, even while looking back.
        async Task LookBackDownstairs()
        {
            var hill = Streets.P(-703, -154);
            float high = Ground(hill).Y + 8.5f, low = Ground(hill + Streets.P(33, 0)).Y - .17f;
            const float forward = -Mathf.Pi / 2;
            await Stage(hill + new Vector3(21, Mathf.Lerp(high, low, 1 / 3f), 1.8f), forward, false);
            var start = Player;
            int loaded = 0, lost = 0, clipped = 0, rear = 0, returned = 0;
            float residual = 0, step = 0, turn = 0, aim = 0;
            var last = _camera.GlobalTransform;
            const int count = 44;
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.SmoothStep(5, 19, i) * (1 - Mathf.SmoothStep(24, 38, i));
                float yaw = forward + 2.96f * t, pitch = -.11f - 1.22f * t;
                int sector = Mathf.RoundToInt((yaw - forward) * 4 / Mathf.Pi);
                KeyDown(Key.W, sector <= 1);
                KeyDown(Key.D, sector is >= 1 and <= 3);
                KeyDown(Key.S, sector >= 3);
                if (render == null)
                {
                    // The headless clock has no captured pointer.
                    (_yaw, _pitch) = (yaw, pitch);
                    await frames(3);
                }
                else
                {
                    using var look = new InputEventMouseMotion { Relative = new((_yaw - yaw) / .0026f, (_pitch - pitch) / .0023f) };
                    Handle(look);
                    await Picture($"descent-{i:D2}");
                    if (_traveller.BodyInView(_camera, t == 0 ? float.PositiveInfinity : .12f)) clipped++;
                    aim = Mathf.Max(aim, (-_camera.GlobalBasis.Z).AngleTo(-Basis.FromEuler(new(pitch, yaw, 0)).Z));
                }
                var eye = _camera.GlobalTransform;
                if (!_feet.IsOnFloor() || FlightActive || _showShoulder || !_traveller.Visible) lost++;
                if (_traveller.PlantedFeet > 0)
                {
                    loaded++;
                    residual = Mathf.Max(residual, _traveller.SupportError);
                }
                if (i > 0)
                {
                    step = Mathf.Max(step, eye.Origin.DistanceTo(last.Origin));
                    turn = Mathf.Max(turn, eye.Basis.Z.AngleTo(last.Basis.Z));
                }
                if (eye.Basis.Z.X > .15f && eye.Basis.Z.Y > .9f) rear++;
                if (i >= 38 && eye.Basis.Z.X < -.97f) returned++;
                last = eye;
            }
            Release();
            GD.Print($"KTM TRAVERSE descent draws={count} dx={Player.X - start.X:F3} drop={start.Y - Player.Y:F3} loaded={loaded} lost={lost} ankle={residual * 1000:F2}mm rear={rear} returned={returned} maxStep={step:F3} maxTurn={turn:F3} clipped={clipped} aim={aim:F4}");
            verify(Player.X - start.X > 2 && start.Y - Player.Y > .9f && lost == 0 && loaded > count * .8f && residual < .018f,
                "ordinary descent stays supported through the glance");
            verify(rear >= 3 && returned >= 4, "look back and down, then forward on stairs");
            if (render != null)
                verify(clipped == 0 && aim < .01f && step < .20f && turn < .37f, "no body obstruction or camera snap during descent");
        }

        async Task<bool> Crossing(string name, Vector3 edge, Vector3 way, StaticBody3D? car, bool outside,
            Vector3? seatTop = null)
        {
            await Stage(Ground(edge - way * 1.85f), Mathf.Atan2(-way.X, -way.Z), outside);
            KeyDown(Key.W);
            KeyDown(Key.Shift);
            int splashes = 0;
            int draws = 0, plants = 0, firstLoad = -1, lastLoad = -1;
            bool recording = false, picture = false, seen = false;
            float error = 0, highestLens = float.NegativeInfinity;
            void ObservePalm(VaultPlan path)
            {
                if (_traveller.PalmError < 0) return;
                seen |= _camera.IsPositionInFrustum(path.Hand);
                plants++;
                error = Mathf.Max(error, _traveller.PalmError);
            }
            void PlantFrame()
            {
                if (render == null || viewport.Disable3D || _vault is not { } path ||
                    Mathf.Abs(_progress - path.Plant) > .20f) return;
                // The hand is solved once per draw. Waiting on another picture from
                // the physics loop can skip the only fully loaded draw at 20 Hz.
                ObservePalm(path);
                highestLens = Mathf.Max(highestLens, _camera.GlobalPosition.Y);
                if (_traveller.PalmError >= 0)
                {
                    if (firstLoad < 0) firstLoad = draws;
                    lastLoad = draws;
                    var point = _camera.UnprojectPosition(path.Hand) / viewport.GetVisibleRect().Size;
                    GD.Print($"KTM CONTACT {name} draw={draws} eye={_camera.GlobalPosition} hand in view={point}");
                }
                using var image = viewport.GetTexture().GetImage();
                render($"traverse-{name}-support-{draws++:D2}", image);
                if (!picture && _traveller.PalmError >= 0)
                {
                    render($"traverse-{name}-plant", image);
                    picture = true;
                }
            }
            void Splash(Vector3 at, float power)
            {
                if (_vault is { Hood: not null } path && at.DistanceTo(path.Hand) < .03f && power > .1f) splashes++;
            }
            if (car != null) _life.Contacts.PlayerSplash += Splash;
            try
            {
                // Trigger from a normal approach. If a passer or moving car has closed
                // this gap by the time the runner arrives, try another available bay.
                for (int i = 0; i < 38 && (edge - Player).Dot(way) > .76f; i++) await frames(1);
                if (!TryVault(way, Speed(), out var route) || route.Hood != car)
                {
                    GD.Print($"KTM TRAVERSE {name} unavailable edge={edge} player={Player} speed={Speed():F2} passing={_passage.Press.Passing}");
                    return false;
                }
                recording = route.Height >= .55f && render != null;
                if (recording) RenderingServer.FramePostDraw += PlantFrame;
                if (car == null) Tap(Key.Space);
                else
                {
                    KeyDown(Key.Space);
                    KeyDown(Key.Space, false);
                }
                bool active = false;
                float end = 9, last = 0, peak = 0, landingSpeed = 0;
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
                        // Observe the reach, contact and release on consecutive draws,
                        // without inserting any extra physics ticks into the crossing.
                        if (recording)
                            viewport.Disable3D = Mathf.Abs(_progress - path.Plant) > .20f;
                        else if (render != null && !picture && _progress >= path.Plant - .04f)
                        {
                            await Picture(name + "-plant");
                            picture = true;
                        }
                    }
                    if (!recording) ObservePalm(route);
                    if (active && _feet.IsOnFloor() && _vault == null)
                    {
                        end = Player.DistanceTo(route.End);
                        landingSpeed = Speed();
                        break;
                    }
                    if (!active && i > 14) return false;
                }
                await Picture(name + "-land");
                if (render != null && outside && car != null)
                {
                    await Picture(name + "-collect");
                    await Picture(name + "-resume");
                }
                GD.Print($"KTM TRAVERSE {name} body={car?.Name} way={way} size={route.Height:F2}x{route.Width:F2} plant={route.Hand} samples={plants} palm={error * 1000:F2}mm progress={last:F3} landing={end:F3}m speed={landingSpeed:F2} max delta={peak:F3} support draws={draws}");
                verify(active && last > .86f, name + " completed crossing");
                if (seatTop is { } seat)
                {
                    verify(route.Hand.DistanceTo(seat) < .12f, "linked seat barrier contact on the selected back");
                    if (render != null) verify(highestLens < 3.6f && seen, "bench view below the arrivals crossbeams");
                }
                if (route.Height >= .55f)
                {
                    verify(plants > 0 && error < .015f, name + " planted palm through crossing");
                    if (render != null) verify(picture && draws >= 4, name + " continuous hand support sequence");
                    if (!outside) verify(seen, name + " contact visible from own eyes");
                }
                else verify(plants == 0, name + " clears low obstruction without a hand");
                verify(_ignoredCar == null && _emergencyDeck == null, name + " restores car collision");
                if (car != null)
                {
                    GD.Print($"KTM TRAVERSE {name} wetness={_valley.Day.Wetness:F2} palm splashes={splashes} support draws={draws} load={firstLoad}..{lastLoad} grounded={_feet.IsOnFloor()}");
                    if (render != null)
                        verify(firstLoad > 0 && lastLoad < draws - 1, name + " rendered reach, load and release");
                    verify(_valley.Day.Wetness > .9f && splashes == 1, name + " one splash at the planted palm");
                }
                verify(end < .19f && landingSpeed > 1 && peak < .45f, name + " supported landing with momentum");
                return true;
            }
            finally
            {
                if (car != null) _life.Contacts.PlayerSplash -= Splash;
                if (recording)
                {
                    RenderingServer.FramePostDraw -= PlantFrame;
                    viewport.Disable3D = true;
                }
                Release();
            }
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
                if (run && render != null)
                {
                    await Picture("leap-land");
                    await Picture("leap-collect");
                    await Picture("leap-resume");
                }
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

        async Task Bench()
        {
            // On the aisle side of the piers, aim the right hand at the centre
            // of an ArrivalBay.Seats shell even when the approach reverses.
            // Try another seat if a passenger is waiting in front of this one.
            foreach (int side in new[] { -1, 1 })
            foreach (var (bank, shell) in new[] { (683.35f, -.5f), (683.35f, -1.5f), (679.55f, .5f), (679.55f, 1.5f) })
            {
                float x = bank + shell * .571f;
                var way = Vector3.Back * side;
                var edge = Streets.P(x, 150 + side * (7.56f - .358f)) - way.Cross(Vector3.Up) * .17f;
                if (edge.X > 683.1f) continue; // Keep the approach clear of the pier at 683.91.
                var top = new Vector3(x, 1.002f, 150 + side * (7.56f + .326f));
                if (await Crossing("bench", edge, way, null, true, top)) return;
            }
            throw new InvalidOperationException("No clear crossing over the linked seat barrier");
        }

        async Task ParkedHoods()
        {
            if (!_valley.Day.Monsoon) Tap(Key.F7);
            _valley.Day.Advance(12);
            var row = FindChild("Kerbside", true, false) ?? throw new InvalidOperationException("No roadside parked vehicles");
            var cars = row.GetChildren().OfType<StaticBody3D>().Where(b => b.Name.ToString().StartsWith("Parked"))
                .OrderBy(b => b.GlobalPosition.DistanceSquaredTo(Streets.Stupa)).ToArray();
            static Mesh Shell(StaticBody3D car) => car.GetNode<MeshInstance3D>("Body").Mesh;
            Task<bool> Approach(StaticBody3D car, string name, int side, float angle, float depth, bool outside)
            {
                var box = car.GetChildren().OfType<CollisionShape3D>().First();
                float width = ((BoxShape3D)box.Shape).Size.X;
                float front = Shell(car).GetAabb().Position.Z;
                var edge = car.ToGlobal(new(side * width * .5f, 0, front + depth));
                var across = (-side * car.GlobalBasis.X) with { Y = 0 };
                var way = across.Normalized().Rotated(Vector3.Up, angle);
                return Crossing(name, edge, way, car, outside);
            }

            var used = new System.Collections.Generic.HashSet<StaticBody3D>();
            int passed = 0;
            foreach (float angle in new[] { 0f, .09f })
            {
                bool found = false;
                foreach (var car in cars.Take(8))
                {
                    int side = passed == 0 ? -1 : 1;
                    if (!await Approach(car, "hood-" + passed, side, angle, .37f, passed == 0)) continue;
                    used.Add(car);
                    found = true;
                    passed++;
                    break;
                }
                verify(found, $"parked hood angle {angle:F2}");
            }

            // A second angle can still hit the first SUV. Require another body
            // with the fleet's actual hatchback mesh and aim nearer its short nose.
            var kite = _life.ReviewKiteBody;
            foreach (var car in cars.Where(c => !used.Contains(c) && Shell(c) == kite).Take(8))
            foreach (int side in new[] { 1, -1 })
            {
                if (!await Approach(car, "hood-kite", side, 0, .29f, false)) continue;
                GD.Print($"KTM TRAVERSE hatchback={car.Name} model=Kite at={car.GlobalPosition} side={side}");
                verify(!used.Contains(car) && Shell(car) == kite, "distinct parked Kite hatchback");
                return;
            }
            throw new InvalidOperationException("No clear crossing on a separate parked Kite hatchback");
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

        async Task SideLandings()
        {
            _stage = Lawn();
            foreach (bool diagonal in new[] { false, true })
            {
                await Stage(Spot(0, 0), 0);
                KeyDown(diagonal ? Key.A : Key.D);
                if (diagonal) KeyDown(Key.W);
                await frames(12);
                Tap(Key.Space);
                int air = 0, landed = 0;
                float span = float.MaxValue;
                for (int i = 0; i < 66 && landed < 6; i++)
                {
                    await frames(1);
                    if (_airborne) air++;
                    else if (air > 0 && _feet.IsOnFloor()) landed++;
                    if (air < 5) continue;
                    span = Mathf.Min(span, _traveller.Legs[5].X - _traveller.Legs[2].X);
                    if (landed == 1) await Picture(diagonal ? "diagonal-land" : "side-land");
                }
                Release();
                GD.Print($"KTM TRAVERSE lateral jump diagonal={diagonal} air={air} landed={landed} separation={span:F3}");
                verify(air > 10 && landed == 6 && span > .035f, "uncrossed legs through takeoff and landing");
            }
        }

        async Task MovingTraffic()
        {
            _stage = Lawn();
            try
            {
                await Stage(Spot(0, 1.32f), 0);
                Cart(-.24f, 0, 1, 0, 1.2f);
                var cart = (AnimatableBody3D)_props[^1];
                float begin = cart.Position.X;
                await frames(8);
                var from = Player + Vector3.Up * .39f;
                using var ray = PhysicsRayQueryParameters3D.Create(from, from + Vector3.Forward * .82f, Traffic);
                using var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
                verify(cart.Position.X > begin + .05f && hit.Count > 0 && hit["collider"].AsGodotObject() == cart &&
                    !TryVault(Vector3.Forward, 5.55f, out _), "reject a moving traffic body in reach");
            }
            finally { Clear(); }
        }

        try
        {
            if (render != null) viewport.Disable3D = true;
            var failures = new System.Collections.Generic.List<Exception>();
            foreach (var scenario in new Func<Task>[] { Square, Stairs, LookBackDownstairs, Jumps, Bench, ParkedHoods, Crowded, MovingTraffic, SideLandings })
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

internal sealed partial class StreetLife
{
    // The parked and moving fleet share the same imported mesh per model.
    internal Mesh ReviewKiteBody => _fleet.Kind("Kite").Parts["Body"].Mesh;
}
