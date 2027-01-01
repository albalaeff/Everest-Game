#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Crowds;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    // Identify the two people by their actual posts, independent of the behaviour under test.
    internal (Vector3 At, Figure Shape, float Chat, float Cooldown)[] Drivers609() =>
        _near.Where(p => p.A == p.B && p.A.X is > 661 and < 665 && Math.Abs(p.A.Z - 150) < 4)
            .OrderBy(p => p.A.Z).Select(p => (p.Here, p.Shape!, p.Chat, p.Cooldown)).ToArray();

    private readonly System.Collections.Generic.List<int> _phases609 = [];
    private ulong _actor609;
    private float _nearest609 = float.PositiveInfinity, _turn609;
    private double _path609, _wait609, _lastSpeed609;
    private int _stall609, _longest609, _dwell609, _look609;
    private Basis[]? _lastWheels609;
    private bool _rank609 = true, _safe609 = true;
    private int _facing609, _braking609, _arrivalPulses609, _departurePulses609;
    private bool _lastSignal609, _released609, _lamps609 = true;
    private bool _brakedOnApproach609, _brakesReleased609;
    private Vector3? _heldAt609;
    private float _creep609;
    internal bool Interaction609 => _facing609 >= 15 && _released609 && _braking609 == _dwell609 &&
        _brakedOnApproach609 && _brakesReleased609 && _lamps609 && _arrivalPulses609 >= 2 &&
        _departurePulses609 >= 2 && _creep609 < .01f && _wait609 < 5.62;

    // Detect a real loss of the active target before even the shortest scheduled look can end.
    private Vector3? _lastWatch609, _breakAt609;
    private bool _rearmed609;
    internal bool Watching609 => _taxiWindow.HasValue;
    internal bool Interrupted609 => _breakAt609.HasValue && !_rearmed609 && _safe609 && _rank609;
    internal bool WalkedOn609 => _breakAt609 is { } at && _curbWalker is { } p &&
        p.Body.Visible && p.Body.GlobalPosition.Z < at.Z - .70f && p.Going.Z < -.2f;

    internal int Samples609 { get; private set; }
    internal int Phase609 => _rankTaxi?.Get("_phase").AsInt32() ?? -1;
    internal ulong Id609 => _rankTaxi?.GetInstanceId() ?? 0;
    internal bool Cycle609 => _phases609.SequenceEqual(new[] { 0, 1, 2, 3, 4 }) && _rank609 && _safe609 &&
        _nearest609 > 0 && float.IsFinite(_nearest609) && _path609 > 10 && _turn609 > 1 &&
        _dwell609 >= 192 && _wait609 >= 3.199 &&
        _rankTaxi != null && _rankTaxi.GlobalPosition.DistanceTo(new Vector3(638.5f, 0, 140)) < .02f;

    internal string Result609() =>
        $"order={string.Join(",", _phases609)} rank={_rank609} safe={_safe609} gap={_nearest609:F3} " +
        $"path={_path609:F2} wheel={_turn609:F2} dwellTicks={_dwell609} wait={_wait609:F3} " +
        $"lookTicks={_look609} facingTicks={_facing609} released={_released609} brakes={_braking609} " +
        $"brakeOnApproach={_brakedOnApproach609} brakeReleased={_brakesReleased609} " +
        $"signals={_arrivalPulses609}/{_departurePulses609} lamps={_lamps609} creep={_creep609:F4} " +
        $"stall={_longest609} samples={Samples609} complete={Cycle609}";

    private bool Qa609CurrentRank(AnimatableBody3D taxi)
    {
        if (_rank.Count != 7 || _rank.Select(slot => slot.Car.GetInstanceId()).Distinct().Count() != 7 ||
            _rank.Count(slot => slot.Visual.Kind.Name == "Rank") != 5) return false;
        var active = _rank.Where(slot => slot.Car == taxi).ToArray();
        if (active.Length != 1) return false;
        var visual = active[0].Visual;
        if (visual.Body != taxi || visual.Serial != 8 || !visual.Parked || visual.Kind.Name != "Rank" ||
            visual.Shell.GetParent() != taxi || !visual.Kind.Parts.TryGetValue("Body", out var body) ||
            visual.Shell.Mesh != body.Mesh || visual.Wheels.Length != 4 || visual.Kind.Hubs.Length != 4) return false;
        var quadrants = new System.Collections.Generic.HashSet<(bool, bool)>();
        var children = taxi.GetChildren().OfType<MeshInstance3D>().ToArray();
        for (int i = 0; i < 4; i++)
        {
            var wheel = visual.Wheels[i];
            var pos = wheel.Position;
            if (wheel.GetParent() != taxi || wheel.Name.ToString() != "Wheel" + i || wheel.Mesh == null ||
                children.Count(child => child.Name == wheel.Name) != 1 || !pos.IsFinite() ||
                !visual.Kind.Hubs[i].IsFinite() || !pos.IsEqualApprox(visual.Kind.Hubs[i]) ||
                Mathf.IsZeroApprox(pos.X) || Mathf.IsZeroApprox(pos.Z) ||
                !quadrants.Add((pos.X < 0, pos.Z < 0))) return false;
        }
        return quadrants.Count == 4;
    }

    // Read once after the normal pedestrian, vehicle and lighting steps. No extra simulation tick.
    private void ObserveForecourt(Vector3 viewer)
    {
        Samples609++;
        if (_rankTaxi is not { } taxi || _curbWalker is not { } w)
        {
            _rank609 = false;
            return;
        }
        int phase = Phase609;
        bool changed = _phases609.Count == 0 || _phases609[^1] != phase;
        if (changed) _phases609.Add(phase);
        if (Samples609 == 1) _actor609 = Id609;
        _rank609 &= Id609 == _actor609 && Qa609CurrentRank(taxi);
        var visual = _rank.Single(slot => slot.Car == taxi).Visual;
        var kind = visual.Kind;
        var path = taxi.Get("_at").AsDouble();
        _stall609 = (phase is 1 or 3) && path - _path609 < .00005 ? _stall609 + 1 : 0;
        _longest609 = Math.Max(_stall609, _longest609);
        _path609 = path;
        _wait609 = taxi.Get("_wait").AsDouble();
        bool rendered = DisplayServer.GetName() != "headless";
        float lamp = rendered ? visual.Shell.GetInstanceShaderParameter("turn_signal").AsSingle() : 0;
        bool signal = lamp < -.5f;
        bool bend = phase == 1 || (phase == 3 && path < taxi.Get("_stop").AsDouble() + 4);
        _lamps609 &= bend ? lamp <= 0 : Mathf.IsZeroApprox(lamp);
        if (signal && !_lastSignal609)
        {
            if (phase == 1) _arrivalPulses609++;
            if (phase == 3) _departurePulses609++;
        }
        _lastSignal609 = signal;
        bool brake = rendered ? visual.Shell.GetInstanceShaderParameter("brake").AsSingle() > .5f : taxi.Get("braking").AsBool();
        double speed = taxi.Get("_speed").AsDouble();
        if (phase == 1 && speed < _lastSpeed609)
        {
            _brakedOnApproach609 |= brake;
            _lamps609 &= brake;
        }
        if (phase == 3 && speed > _lastSpeed609)
        {
            _brakesReleased609 |= !brake;
            _lamps609 &= !brake;
        }
        _lastSpeed609 = speed;
        if (phase == 2)
        {
            _dwell609++;
            _heldAt609 ??= taxi.GlobalPosition;
            _creep609 = Math.Max(_creep609, taxi.GlobalPosition.DistanceTo(_heldAt609.Value));
            if (brake) _braking609++;
            if (w.Body.Visible && w.Standing && w.Shape is { } shape && shape.Minds is { } gaze &&
                _taxiWindow is { } target && target.DistanceTo(gaze) < .02f && w.Here.Z < 145.4f)
            {
                float yaw = shape.Yaw + (w.Pass?.Swivel ?? 0);
                if (Vector3.Back.Rotated(Vector3.Up, yaw).Dot(w.Here.DirectionTo(target)) > .88f) _facing609++;
            }
        }
        if (phase == 3 && _facing609 > 0 && _taxiWindow == null && w.Going.Length() > .2f) _released609 = true;
        double look = taxi.Get("_look").AsDouble();
        if (phase == 2 && Watching609)
        {
            _look609++;
            if (_breakAt609.HasValue) _rearmed609 = true;
        }
        // advance() sees the walker before Act moves them. A cancellation after
        // the minimum dwell also starts departure on that same physics tick.
        else if (_lastWatch609 is { } priorWalker && !Watching609 && phase is 2 or 3 &&
            _look609 is > 0 and < 60 && look >= 1 && !_breakAt609.HasValue &&
            w.Body.Visible && w.Back && viewer.DistanceTo(priorWalker) < 2.5f)
        {
            _breakAt609 = priorWalker;
            GD.Print($"KTM609 INTERRUPT phase={phase} gap={viewer.DistanceTo(priorWalker):F3} lookTicks={_look609} walker={priorWalker}");
        }
        _lastWatch609 = phase == 2 && Watching609 ? w.Body.GlobalPosition : null;
        if (_lastWheels609 is { } prior && (phase is 1 or 3))
            _turn609 += visual.Wheels.Select((wheel, i) => wheel.Basis.Y.AngleTo(prior[i].Y)).Min();
        _lastWheels609 = visual.Wheels.Select(wheel => wheel.Basis).ToArray();

        float Gap(Vector3 at, float radius)
        {
            var local = taxi.ToLocal(at);
            var outside = new Vector2(Math.Max(Math.Abs(local.X) - Math.Max(.88f, kind.Wide / 2), 0),
                Math.Max(Math.Abs(local.Z - kind.Centre) - kind.Length / 2, 0));
            return outside.Length() - radius;
        }
        if (phase is 1 or 2 or 3)
        {
            float gap = Gap(viewer, Crowds.Passage.Radius);
            foreach (var p in _people)
            {
                if (!p.Body.Visible) continue;
                gap = Math.Min(gap, Math.Min(Gap(p.Here, .24f), Gap(p.Body.GlobalPosition, .24f)));
                for (int i = 0; i < p.Body.GetSlideCollisionCount(); i++)
                    if (p.Body.GetSlideCollision(i).GetCollider() == taxi) _safe609 = false;
            }
            _nearest609 = Math.Min(_nearest609, gap);
            _safe609 &= gap > 0;
        }
        if (changed || Samples609 % 120 == 0 || _stall609 == 30)
        {
            var direction = w.Body.GlobalPosition.DirectionTo(taxi.GlobalPosition);
            GD.Print($"KTM609 SAMPLE phase={phase} taxi={taxi.GlobalPosition} walker={w.Body.GlobalPosition} " +
                $"back={w.Back} facing={(-w.Body.GlobalBasis.Z).Dot(direction):F2} look={look:F2} {Result609()}");
            if (_stall609 >= 30 && taxi.Get("_query").AsGodotObject() is PhysicsShapeQueryParameters3D query)
                foreach (var hit in taxi.GetWorld3D().DirectSpaceState.IntersectShape(query, 4))
                    if (hit["collider"].AsGodotObject() is CollisionObject3D obstacle)
                        GD.Print($"KTM609 BLOCK layer={obstacle.CollisionLayer} at={obstacle.GlobalPosition} kind={obstacle.GetClass()}");
        }
    }
}

public partial class City
{
    private enum ForecourtStage
    {
        Enter, Runtime, Scratch, GroundAndActor, Spawn, Walk, Prompt, Panel, Presentation,
        Handback, Saved, Reload, TaxiWait, SignedCycle, Return, Trunk, Board, Drive, Block, Offer
    }

    private enum ForecourtFailure
    {
        Unexpected, Runtime, Profile, Output, FocusOrMode, Ground, SideContact, Actor, Spawn, Move,
        InputDispatch, Prompt, Panel, Save, PresentationStart, PresentationFinish, Gate,
        PresentationTimeout, Alignment, SignedCycle
    }

    private async void CheckForecourt609()
    {
        int exit = 1;
        string visit = OS.GetEnvironment("EVEREST_FORECOURT_OBSERVE");
        bool block = visit == "block";
        Key[] keys = [Key.W, Key.A, Key.S, Key.D, Key.E, Key.C, Key.Space, Key.M, Key.Escape];
        var tree = GetTree();
        ulong id = 0;
        var stage = ForecourtStage.Enter;
        var failure = ForecourtFailure.Unexpected;
        void Mark(ForecourtStage next)
        {
            stage = next;
            GD.Print($"KTM609 {visit} {stage}");
        }
        void Need(bool condition, string message, ForecourtFailure reason = ForecourtFailure.Unexpected)
        {
            if (condition) return;
            failure = reason;
            GD.Print($"KTM609 ASSERT stage={stage} check={message} tick={Engine.GetPhysicsFrames()}");
            throw new InvalidOperationException(message);
        }
        static void KeyEvent(Key k, bool press)
        {
            using var e = new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = press, Echo = false };
            Input.ParseInputEvent(e);
            Input.FlushBufferedEvents();
        }
        async Task Tick() => await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        bool Focus() => (block || GetWindow().HasFocus()) && Engine.TimeScale == 1;

        async Task Tap(Key k)
        {
            async Task Edge(bool pressed)
            {
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                bool done = false;
                Callable.From(() => { KeyEvent(k, pressed); done = true; }).CallDeferred();
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                Need(done, "deferred edge not dispatched", ForecourtFailure.InputDispatch);
            }
            await Edge(true);
            await Edge(false);
        }

        void Ground()
        {
            Need(Focus() && !Driving && Panel == Page.Play && (block || Input.MouseMode == Input.MouseModeEnum.Captured),
                "normal foot play lost", ForecourtFailure.FocusOrMode);
            Need(_feet.IsOnFloor(), "lost floor", ForecourtFailure.Ground);
            for (int i = 0; i < _feet.GetSlideCollisionCount(); i++)
                Need(_feet.GetSlideCollision(i).GetNormal().Y > .8f, "unexpected side contact", ForecourtFailure.SideContact);
        }

        async Task Walk(Key k, Func<Vector3, bool> reached, int limit = 650)
        {
            Ground();
            KeyEvent(k, true);
            try
            {
                for (int i = 0; i < limit && !reached(_feet.Position); i++)
                {
                    await Tick();
                    Ground();
                    Need(Input.IsPhysicalKeyPressed(k), "movement not accepted", ForecourtFailure.InputDispatch);
                }
                Need(reached(_feet.Position), "waypoint not reached", ForecourtFailure.Move);
            }
            finally { KeyEvent(k, false); }
            for (int i = 0; i < 8; i++) { await Tick(); Ground(); }
        }

        void Look(float yaw)
        {
            float turn = Mathf.AngleDifference(_yaw, yaw);
            using var motion = new InputEventMouseMotion
            {
                Relative = new Vector2(-turn / .0026f, (_pitch + .04f) / .0023f)
            };
            Input.ParseInputEvent(motion);
            Input.FlushBufferedEvents();
        }

        async Task Until(Func<bool> done, int limit, string action)
        {
            for (int i = 0; i < limit && !done(); i++)
            {
                await Tick();
                Need(Focus() && Panel == Page.Play, "lost play during " + action, ForecourtFailure.FocusOrMode);
            }
            Need(done(), action, ForecourtFailure.Move);
            GD.Print($"KTM609 PASS {action} player={Player} car={Vehicle.Position}");
        }

        async Task DriveLeg(Key pedal, Func<bool> reached, string leg)
        {
            void CheckDrive(Key held)
            {
                Need(Focus() && Driving && Panel == Page.Play && Input.IsPhysicalKeyPressed(held),
                    "driving input lost", ForecourtFailure.InputDispatch);
                Need(!Vehicle.GetCollidingBodies().OfType<CollisionObject3D>().Any(b => (b.CollisionLayer & (1 | 8)) != 0)
                    && Math.Abs(Vehicle.Position.Z - 153) < 1.25f, "driveway contact", ForecourtFailure.SideContact);
            }
            KeyEvent(pedal, true);
            try
            {
                for (int i = 0; i < 480; i++)
                {
                    await Tick();
                    CheckDrive(pedal);
                    if (reached()) break;
                }
                Need(reached(), "driveway waypoint missed", ForecourtFailure.Move);
            }
            finally { KeyEvent(pedal, false); }
            KeyEvent(Key.Space, true);
            try
            {
                await Until(() =>
                {
                    CheckDrive(Key.Space);
                    return Vehicle.LinearVelocity.Length() < .35f;
                }, 300, leg);
            }
            finally { KeyEvent(Key.Space, false); }
        }

        async Task InterruptGlance()
        {
            // Walk through the cleared lane. Stay outside the passenger's path until they look.
            Mark(ForecourtStage.TaxiWait);
            await Walk(Key.W, p => p.X <= 660.55f);
            Look(0);
            await Tick();
            await Walk(Key.W, p => p.Z <= 148.50f);
            await Until(() => _life.Watching609, 1300, "curb glance started");
            await View("before-approach");
            await Walk(Key.W, p => p.Z <= 146.50f, 120);
            Need(_life.Interrupted609, "no early release in player range", ForecourtFailure.Alignment);
            await View("near-passenger");
            await Walk(Key.S, p => p.Z >= 148.45f, 120);
            await Until(() => _life.Phase609 == 3 && _life.WalkedOn609, 210, "passenger walked on");
            Ground();
            Need(_life.Id609 == id && _life.Interrupted609 && !_life.Watching609,
                "passenger reacquired the cab or contact occurred", ForecourtFailure.Alignment);
            await View("after-approach");
        }

        async Task ReturnAndDrive()
        {
            Mark(ForecourtStage.Return);
            Look(Mathf.Pi / 2);
            await Tick();
            Ground();
            Need(Math.Abs(Mathf.AngleDifference(_yaw, Mathf.Pi / 2)) < .025f, "west view missing");
            await Walk(Key.D, p => p.Z <= 150);
            await Walk(Key.W, p => p.X <= 654.45f);
            await Walk(Key.S, p => p.X >= 662);
            await Walk(Key.W, p => p.X <= 651.38f);
            await Walk(Key.A, p => p.Z >= 152.95f);
            Mark(ForecourtStage.Trunk);
            Need(AtTrunk && !Trip.Stowed, "rear approach blocked", ForecourtFailure.Move);
            await Tap(Key.E);
            await Until(() => Loading && _take == OpenAt, 420, "trunk opened");
            await Tap(Key.E);
            await Until(() => Loading && _take == LoadedAt, 360, "case loaded");
            await Tap(Key.E);
            await Until(() => !Loading && Trip.Stowed, 240, "trunk latched");
            Need(Everest.Core.Kathmandu.Arrival.Load(SaveFolder).Stowed, "case save absent", ForecourtFailure.Save);
            Mark(ForecourtStage.Board);
            await Tap(Key.E);
            Need(AtDoor || Driving, "boarding did not start", ForecourtFailure.InputDispatch);
            // The approach and Rudi use physics ticks. PlayDoor advances at most
            // 67 ms per rendered frame and waits for Rudi to clear the doorway.
            await Until(() => Driving && !AtDoor && !Vehicle.Held, 25 * Engine.PhysicsTicksPerSecond, "seated");
            Mark(ForecourtStage.Drive);
            await DriveLeg(Key.W, () => Vehicle.Position.X < 640, "westbound");
            await DriveLeg(Key.S, () => Vehicle.Position.X > 645, "reversed east");
            Need(_life.Id609 == id && _life.Phase609 == 4, "taxi service replayed");
        }

        async Task Offer(int index)
        {
            Mark(ForecourtStage.Offer);
            var driver = _life.Drivers609()[index];
            var toward = driver.At - Player;
            Need(toward.Length() is > 1 and < 2.4f && driver.Chat == 0 && driver.Cooldown == 0,
                $"unsolicited offer or out of reach {toward}", ForecourtFailure.Alignment);
            int cash = Trip.Cash;
            string before = Trip.Write();
            bool shoulder = _outsideView;
            if (shoulder) await Tap(Key.C);
            Look(Mathf.Atan2(-toward.X, -toward.Z));
            await Until(() => Prompt.Contains("Say hello", StringComparison.Ordinal), 90, "optional greeting");
            await View("driver-ready");
            await Tap(Key.E);
            var takes = new System.Collections.Generic.HashSet<Clip>();
            for (int i = 0; i < 38; i++)
            {
                await View($"driver-{i:D2}");
                Ground();
                takes.Add(driver.Shape.Clip);
            }
            GD.Print($"KTM609 OFFER post={index} gap={toward.Length():F2} clips={string.Join(",", takes)} line={Notice}");
            Need(Toast > 0 && Notice.Contains("taxi", StringComparison.OrdinalIgnoreCase) &&
                driver.Shape.Line is { } line && Notice.Contains(line, StringComparison.Ordinal) &&
                takes.Contains(index == 0 ? Clip.SweepRight : Clip.DrawLeft),
                "missing driver line or gesture", ForecourtFailure.Alignment);
            Look(Mathf.Pi / 2);
            if (index == 0) await Walk(Key.A, p => p.Z >= 151.35f, 180);
            else await Walk(Key.D, p => p.Z <= 149.95f, 180);
            await Until(() => _life.Drivers609()[index].Chat <= 0, 60, "driver released");
            Need(_life.Drivers609()[index].Cooldown > 0 && driver.Shape.Line == null &&
                !ConversationBeat.Expressive(driver.Shape.Clip) && Trip.Cash == cash && Trip.Write() == before &&
                Everest.Core.Kathmandu.Arrival.Load(SaveFolder).Write() == before, "offer persisted or changed trip");
            if (shoulder) await Tap(Key.C);
        }

        async Task View(string tag)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var png = GetViewport().GetTexture().GetImage();
            string name = Path.Combine(OS.GetEnvironment("EVEREST_FORECOURT_OUTPUT"), "taxi-" + tag + ".png");
            Need(png.GetWidth() == 960 && png.GetHeight() == 540 && png.SavePng(name) == Error.Ok,
                "viewport capture failed", ForecourtFailure.Output);
        }

        try
        {
            Mark(ForecourtStage.Enter);
            Need((visit is "fresh" or "block" or "reload") && !_checking && OS.IsDebugBuild() && Engine.PhysicsTicksPerSecond == 60
                && (DisplayServer.GetName() == "headless") == block, "not normal City test", ForecourtFailure.Runtime);
            Mark(ForecourtStage.Runtime);
            string expected=OS.GetEnvironment("EVEREST_FORECOURT_PROFILE_NAME");
            string actual = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ProjectSettings.GlobalizePath("user://")));
            string appData = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
            string envData = OS.GetEnvironment("APPDATA");
            Need(System.Text.RegularExpressions.Regex.IsMatch(expected, "^ktm-609-[0-9a-f]{32}$") &&
                Path.IsPathFullyQualified(appData) && Path.IsPathFullyQualified(envData) &&
                string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(appData)),
                    Path.TrimEndingDirectorySeparator(Path.GetFullPath(envData)), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(actual, Path.GetFullPath(Path.Combine(appData, expected)), StringComparison.OrdinalIgnoreCase),
                "not disposable profile in normalized application data", ForecourtFailure.Profile);
            string outDir = OS.GetEnvironment("EVEREST_FORECOURT_OUTPUT");
            Need(Path.IsPathFullyQualified(outDir)&&Directory.Exists(outDir)&&!Directory.EnumerateFileSystemEntries(outDir).Any(),"not fresh QA output", ForecourtFailure.Output);
            Mark(ForecourtStage.Scratch);
            for (int i = 0; i < 36; i++) await Tick();
            Ground();
            id = _life.Id609;
            Need(id != 0, "actual taxi binding absent", ForecourtFailure.Actor);
            var drivers = _life.Drivers609();
            Need(drivers.Length == 2 && drivers[0].Shape.Look.Rig != drivers[1].Shape.Look.Rig &&
                drivers.All(d => Math.Abs(d.At.Z - 150) >= 2.7f && d.Chat == 0),
                "expected two distinct waiting drivers outside the through path", ForecourtFailure.Actor);
            Mark(ForecourtStage.GroundAndActor);
            if (visit == "fresh")
            {
                Need(!Trip.Cleared && IsInstanceValid(_valley.GateDoor) &&
                    new Vector2(_feet.Position.X-683,_feet.Position.Z-151.22f).Length() < .15f, "not ordinary fresh arrival", ForecourtFailure.Spawn);
                Mark(ForecourtStage.Spawn);
                await Walk(Key.W, p => p.X <= 678.30f);
                Mark(ForecourtStage.Walk);
                Need(Prompt.Contains("Passport", StringComparison.OrdinalIgnoreCase), "passport prompt absent", ForecourtFailure.Prompt);
                Mark(ForecourtStage.Prompt);
                await Tap(Key.E);
                Need(Panel == Page.Passport && IsInstanceValid(_valley.GateDoor),"normal passport panel absent", ForecourtFailure.Panel);
                Mark(ForecourtStage.Panel);
                await Tap(Key.E);
                Need(Focus(), "passport focus lost at confirmation", ForecourtFailure.FocusOrMode);
                Need(_hud.PresentingPassport && Panel == Page.Passport && tree.Paused,
                    "passport presentation did not start", ForecourtFailure.PresentationStart);
                Mark(ForecourtStage.Presentation);
                // The actual cutaway advances in idle while City is paused. A fixed number of
                // physics signals is not a presentation deadline on a slow Windows adapter.
                ulong deadline = Time.GetTicksMsec() + 600_000;
                while (_hud.PresentingPassport)
                {
                    Need(Focus(), "passport focus lost during presentation", ForecourtFailure.FocusOrMode);
                    Need(Panel == Page.Passport && tree.Paused,
                        "passport presentation lost paused owner", ForecourtFailure.PresentationFinish);
                    Need(!Trip.Cleared && IsInstanceValid(_valley.GateDoor) && !_valley.GateDoor.IsQueuedForDeletion(),
                        "clearance or gate changed before presentation finished", ForecourtFailure.Gate);
                    Need(Time.GetTicksMsec() < deadline,
                        "presentation still active and the lane closed at monitor deadline", ForecourtFailure.PresentationTimeout);
                    await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                }
                Need(Focus(), "passport focus lost at completion", ForecourtFailure.FocusOrMode);
                if (!Trip.Cleared)
                    Need(false, "passport did not grant clearance", Notice == "Could not save your clearance. Try again."
                        ? ForecourtFailure.Save : ForecourtFailure.PresentationFinish);
                Need(Panel == Page.Play && !tree.Paused,
                    "passport presentation did not restore play", ForecourtFailure.PresentationFinish);
                Mark(ForecourtStage.Handback);
                // Select queues the real barrier for removal on a successful disk save.
                // Allow the queued free to settle; never force-open it or alter the save.
                for (int i = 0; i < 3 && IsInstanceValid(_valley.GateDoor); i++)
                    await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                Need(!IsInstanceValid(_valley.GateDoor), "saved clearance did not remove the gate", ForecourtFailure.Gate);
                Need(Everest.Core.Kathmandu.Arrival.Load(SaveFolder).Cleared,
                    "clearance missing after rereading the disposable save", ForecourtFailure.Save);
                Mark(ForecourtStage.Saved);
                await InterruptGlance();
                Look(-Mathf.Pi / 2);
                await Walk(Key.W, p => p.X >= 663.35f);
                await Offer(0);
                GD.Print("KTM609 COMPLETE fresh");
                exit = 0;
                return;
            }
            else
            {
                Need(Trip.Cleared && !IsInstanceValid(_valley.GateDoor) &&
                    new Vector2(_feet.Position.X-671.5f,_feet.Position.Z-150).Length() < .15f, "not genuine saved cleared reload", ForecourtFailure.Spawn);
                Need(Everest.Core.Kathmandu.Arrival.Load(SaveFolder).Cleared,
                    "reload save missing", ForecourtFailure.Save);
                Mark(ForecourtStage.Reload);
            }
            if (block)
            {
                Mark(ForecourtStage.Block);
                await BlockForecourt609(Walk, Tick, Ground);
                GD.Print("KTM609 COMPLETE block");
                exit = 0;
                return;
            }
            // From the exit centre the pillar obscures the cab. Step south to see the bend.
            await Walk(Key.W, p => p.X <= 661.25f);
            Need(Mathf.Abs(_feet.Position.Z - 150) < .18f, "left the lane", ForecourtFailure.Move);
            await Walk(Key.A, p => p.Z >= 152.80f);
            Mark(ForecourtStage.TaxiWait);
            Look(.62f);
            var standing = _feet.Position;
            int previous = -1;
            bool resumed = false;
            for (int i = 0; i < 3600 && _life.Samples609 < 3600; i++)
            {
                await Tick();
                Ground();
                Need(_life.Id609 == id && _feet.Position.DistanceTo(standing) < .20f, "actor or observer moved unexpectedly");
                int phase = _life.Phase609;
                // Save each rendered frame through the service for motion and lamp review.
                if (phase != previous || phase is 1 or 2 or 3)
                {
                    previous = phase;
                    await View($"{_life.Samples609:D4}-{phase}");
                }
                if (phase == 2 && !resumed)
                {
                    await Tap(Key.M);
                    Need(Panel == Page.Map && tree.Paused, "map did not pause");
                    int stopped = _life.Samples609;
                    for (int frame = 0; frame < 5; frame++) await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    Need(_life.Samples609 == stopped, "map advanced the taxi");
                    await Tap(Key.M);
                    Ground();
                    resumed = true;
                }
                if (phase == 4) break;
            }
            Need(_life.Cycle609 && _life.Id609 == id, "service incomplete", ForecourtFailure.SignedCycle);
            Mark(ForecourtStage.SignedCycle);
            Need(resumed && _life.Interaction609, "glance, release or lamp failure", ForecourtFailure.Alignment);
            await Offer(1);
            await ReturnAndDrive();
            GD.Print("KTM609 COMPLETE reload");
            exit = 0;
        }
        catch (Exception e)
        {
            GD.Print($"KTM609 FAILED visit={visit} stage={stage} reason={failure} type={e.GetType().Name}");
            if (stage == ForecourtStage.Board)
                GD.Print($"KTM609 BOARD approach={_walksUp} door={_boarding?.Time} rudi={_rudiAboard} crossing={_rudiCrossing}");
        }
        finally
        {
            if (_life is not null) GD.Print($"KTM609 {visit} FINAL {_life.Result609()}");
            foreach (var k in keys) KeyEvent(k, false);
            Input.MouseMode = Input.MouseModeEnum.Visible;
            tree.Quit(exit);
        }
    }
}
#endif
