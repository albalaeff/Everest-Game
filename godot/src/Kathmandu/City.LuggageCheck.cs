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
        Func<int, Task> settle = render == null ? frames : ticks => SettleOffscreen(frames, ticks);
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

        // Walk one stride at the default pitch and one watching the path.
        // Stop, turn with the body still catching up, then look down at the shoes.
        async Task LookAhead(string name)
        {
            _outsideView = false;
            ReturnToArrivals();
            await settle(15);
            var start = Player;
            float pitch = _pitch;
            const int forward = 40, glance = 8;
            int blocked = 0;
            Press(Key.W, true);
            try
            {
                for (int i = 0; i < forward + glance; i++)
                {
                    if (i == 16) _pitch = -.4f;
                    if (i == 31) Press(Key.W, false);
                    if (i == 33) { _pitch = pitch; _yaw += 1.5f; }
                    if (i >= forward) _pitch = Mathf.Lerp(pitch, -1.47f, (i - forward + 1f) / glance);
                    if (render == null) { await frames(3); continue; }
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var image = GetViewport().GetTexture().GetImage();
                    render($"{name}-{i:D2}", image);
                    if (i < forward && _traveller.BodyInView(_camera)) blocked++;
                }
            }
            finally { Press(Key.W, false); }
            verify(start.X - Player.X > 3.1f && _feet.IsOnFloor(), $"{name} two strides");
            if (render == null) return;
            verify(blocked == 0, $"{name} shirt in forward view on {blocked} of {forward} frames");
            verify(_traveller.Visible && _traveller.BodyInView(_camera), $"{name} body visible looking down");
        }

        if (!Trip.Cleared)
        {
            await LookAhead("towing");
            ReturnToArrivals();
            await settle(15);
            verify(InTerminal && Player.X > Streets.Desk.X && !Trip.Stowed, "fresh arrivals behind passport control");
            _outsideView = true;
            float initialTravel = _case.WheelTravel;
            Press(Key.W, true);
            try
            {
                for (int i = 0; i < 180 && Player.X > 678.4f; i++) await Sample();
            }
            finally { Press(Key.W, false); }
            await settle(20);
            verify(Player.X < 678.7f && Player.X > 677 && _case.WheelTravel - initialTravel > 4, "walk case to desk");
            Interact();
            verify(Panel == Page.Passport, "luggage at lane 03");
            await settle(30);
            verify(_grasp == 0 && _trail == 0, "parked for passport");
            Select();
            await settle(24);
            verify(Trip.Cleared && _grasp == 1, "grasp after passport");
            Press(Key.W, true);
            try
            {
                for (int i = 0; i < 160 && Player.X > 673; i++) await Sample();
            }
            finally { Press(Key.W, false); }
            await settle(20);
            verify(Player.X < 673.4f && _case.World.Origin.X < 673.8f, "case cleared the lane");
            Trip = Arrival.Load(SaveFolder);
            ReturnToArrivals();
            await settle(12);
            verify(InTerminal && Player.X < Streets.Desk.X && Trip.Cleared && !Trip.Stowed, "return inside beyond control");
        }
        if (exerciseCancel)
        {
            // A narrow post catches the case while the walking capsule fits.
            // Back out under input, remove only the fixture, and resume the route.
            var post = new StaticBody3D { Position = Player + new Vector3(-1.25f, .55f, -.48f) };
            post.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(.08f, 1, .08f) } });
            AddChild(post);
            await frames(3);
            Press(Key.W, true);
            await frames(60);
            Press(Key.W, false);
            verify(_case.World.Origin.X > post.Position.X + .14f && Player.X < 670.9f, "post stops case before penetration");
            Press(Key.S, true);
            await frames(23);
            Press(Key.S, false);
            post.QueueFree();
            await frames(20);
            verify(Player.X > 670.6f, "back away from obstruction");
            var standing = Player;
            Press(Key.Left, true);
            await frames(42);
            Press(Key.Left, false);
            Press(Key.Right, true);
            await frames(42);
            Press(Key.Right, false);
            await frames(20);
            verify(Player.DistanceTo(standing) < .02f && Mathf.Abs(_yaw - Mathf.Pi / 2) < .01f,
                "pivot with luggage");
            Press(Key.W, true);
            try
            {
                for (int i = 0; i < 850 && Player.X > 651.58f; i++) await Sample();
            }
            finally { Press(Key.W, false); }
            await frames(20);
            GD.Print($"KTM BAG exit {Player} case={_case.World.Origin}");
            verify(Player.X < 651.7f && Player.X > 651, "walk out across the pickup crossing");
            verify(_rudi.Root.Visible && _rudiAt.DistanceTo(Player) < 2.5f, "Rudi follows through lane 03 to pickup");
            Press(Key.A, true);
            try
            {
                for (int i = 0; i < 100 && Player.Z < 152.53f; i++) await Sample();
            }
            finally { Press(Key.A, false); }
        }
        else
        {
            // The desktop visit starts its close-ups on the same rear approach.
            _feet.Position = Streets.Car + new Vector3(3.43f, .05f, -.36f);
            _feet.Velocity = Vector3.Zero;
        }
        _yaw = Mathf.Pi / 2;
        _pitch = -.25f;
        _feet.ResetPhysicsInterpolation();
        await settle(20);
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
            using var camera = new InputEventKey { Keycode = Key.C, Pressed = true };
            Handle(camera);
            await frames(100);
            verify(_outsideView && _cameraSwing == 1, "follow camera sees lift");
            Handle(camera);
            await frames(40);
            verify(!_outsideView && _cameraSwing == 0, "no stale camera focus");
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
        if (render != null || exerciseCancel)
        {
            await LookAhead("unladen");
            await FollowOnFoot();
            // Run the same traversal after the case is stowed on both clocks.
            // The desktop visit keeps its consecutive draws in the bag artifact folder.
            await CheckTraversal(frames, render, verify);
            // Keep the additional walking time out of the live traffic and vault visits.
            await WalkCycle(true);
            await WalkCycle(false);
        }
        GD.Print("KTM BAG COMPLETE");

        // Use the normal shoulder camera, with both walking speeds on the same level floor.
        // Measure the posed shoe after contact correction and the two-bone solve.
        async Task WalkCycle(bool slow)
        {
            ResetOnFootCamera();
            _outsideView = true;
            ReturnToArrivals();
            // Use the same level approach to lane 03 as the fresh arrival.
            // Beyond the desk people can cross the test line during a cycle.
            _feet.Position = Streets.P(683, 151.22f) + Vector3.Up * .035f;
            _feet.ResetPhysicsInterpolation();
            _passage.Press.Reset();
            await settle(18);
            string name = slow ? "calm" : "brisk";
            float[] roll = new float[2], strike = new float[2], pass = new float[2];
            float error = 0, spread = 0, slip = 0;
            var previous = new (bool Loaded, Vector3 Heel, Vector3 Toe)[2];
            var start = Player;
            var initial = _traveller.WalkSample(0);
            float firstDrift = 0;
            Press(Key.Ctrl, slow);
            Press(Key.W, true);
            try
            {
                for (int i = 0; i < 36; i++)
                {
                    if (render == null) await frames(3);
                    else
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        using var image = GetViewport().GetTexture().GetImage();
                        render($"stride-{name}-{i:D2}", image);
                    }
                    GD.Print($"KTM SHOE {name} {i} at={Player} v={_feet.Velocity} " +
                        $"supports={_traveller.PlantedFeet} strikes={_traveller.Footfalls} " +
                        $"residual={_traveller.SupportError:F5} crowd={_passage.Press.Passing}");
                    if (Player.DistanceTo(start) < .22f)
                    {
                        var support = _traveller.WalkSample(0);
                        firstDrift = Mathf.Max(firstDrift, Mathf.Min(initial.Heel.DistanceTo(support.Heel), initial.Toe.DistanceTo(support.Toe)));
                    }
                    if (i < 10) continue;
                    error = Mathf.Max(error, _traveller.SupportError);
                    var line = Vector3.Right.Rotated(Vector3.Up, _yaw);
                    spread = Mathf.Max(spread, Mathf.Abs(line.Dot(_traveller.Legs[5] - _traveller.Legs[2])));
                    for (int leg = 0; leg < 2; leg++)
                    {
                        var (loaded, heel, toe, bend) = _traveller.WalkSample(leg);
                        var last = previous[leg];
                        previous[leg] = (loaded, heel, toe);
                        if (loaded && last.Loaded)
                        {
                            // Across two supported draws either the heel or toe can move, never both.
                            float drift = Mathf.Min(heel.DistanceTo(last.Heel), toe.DistanceTo(last.Toe));
                            slip = Mathf.Max(slip, drift);
                        }
                        float pitch = toe.Y - heel.Y;
                        if (!loaded) pass[leg] = Mathf.Max(pass[leg], bend);
                        else
                        {
                            roll[leg] = Mathf.Max(roll[leg], -pitch);
                            strike[leg] = Mathf.Max(strike[leg], pitch);
                        }
                    }
                }
            }
            finally { Press(Key.W, false); Press(Key.Ctrl, false); }
            float distance = start.X - Player.X;
            GD.Print($"KTM FIRST {name} supporting shoe drift={firstDrift * 1000:F2}mm");
            verify(firstDrift < .012f, name + " holds the first support through push-off");
            GD.Print($"KTM STRIDE {name} travel={distance:F2} slip={slip * 1000:F2}mm toe-up={strike[0]:F3}/{strike[1]:F3} heel-up={roll[0]:F3}/{roll[1]:F3} " +
                $"knee={pass[0]:F1}/{pass[1]:F1} width={spread:F3} loaded-error={error:F4}");
            for (int leg = 0; leg < 2; leg++)
            {
                verify(strike[leg] > .018f && roll[leg] > .022f, $"{name} shoe {leg} rolls heel to toe under load");
                verify(pass[leg] is > 25 and < 85, $"{name} knee {leg} folds during recovery");
            }
            verify(_outsideView && (slow ? distance is > 2 and < 3 : distance is > 3.5f and < 5),
                $"{name} walk at the requested speed in shoulder view");
            verify(slip < .01f, $"{name} contact holds through the roll");
            verify(error < .01f && spread < .32f, $"{name} supported walk without a wide split");
        }

        // The same trip at normal speed and at 20 rendered samples per second.
        // Keep the path clear above the traveller, even as the lens leaves the passport wall.
        async Task FollowOnFoot()
        {
            ReturnToArrivals();
            using var camera = new InputEventKey { Keycode = Key.C, Pressed = true };
            Handle(camera);
            await settle(18);
            if (render != null)
            {
                await InspectTraveller(render, Press);
                ReturnToArrivals();
                await settle(18);
            }
            float left = 1, right = 0, path = 1, walk = 0, run = 0, motion = 0;
            float walkingArm = 0, runningArm = 0, walkingHeight = 0;
            float widest = 0, narrowest = float.MaxValue;
            _traveller.CheckOutfit();
            float highest = 1, lowest = 0, crown = 1, ground = 0, height = float.MaxValue;
            for (int i = 0; i < 66; i++)
            {
                switch (i)
                {
                    case 1: Press(Key.W, true); break;
                    case 16: Press(Key.Shift, true); break;
                    case 28: Press(Key.Shift, false); Press(Key.W, false); break;
                    case 38: Press(Key.S, true); break;
                    case 46: Press(Key.S, false); Press(Key.D, true); break;
                    case 54: Press(Key.D, false); Press(Key.Left, true); break;
                    case 60: Press(Key.Left, false); break;
                }
                if (render == null) await frames(3);
                else
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var image = GetViewport().GetTexture().GetImage();
                    render($"follow-{i:D2}", image);
                }
                var size = GetViewport().GetVisibleRect().Size;
                var body = _traveller.BodyCentre;
                var centre = _camera.UnprojectPosition(body) / size;
                left = Mathf.Min(left, centre.X);
                right = Mathf.Max(right, centre.X);
                highest = Mathf.Min(highest, centre.Y);
                lowest = Mathf.Max(lowest, centre.Y);
                // Project a standing envelope independent of the animated stride.
                var floor = body - Vector3.Up * .97f;
                // The ground on the walking line must appear beside the torso.
                // During the turn the physics heading can lead the displayed pose.
                if (i < 54)
                {
                    var ahead = floor + Vector3.Forward.Rotated(Vector3.Up, _yaw) * 3.5f;
                    var point = _camera.UnprojectPosition(ahead) / size;
                    if (!_camera.IsPositionInFrustum(ahead)) throw new InvalidOperationException($"Lost path at {i}");
                    path = Mathf.Min(path, (point.X - centre.X) * size.X / size.Y);
                }
                float top = _camera.UnprojectPosition(floor + Vector3.Up * 1.882f).Y / size.Y;
                float bottom = _camera.UnprojectPosition(floor).Y / size.Y;
                crown = Mathf.Min(crown, top);
                ground = Mathf.Max(ground, bottom);
                if (i == 12) (walkingArm, walkingHeight) = (_followDistance, bottom - top);
                if (i is >= 21 and < 28) runningArm = Mathf.Max(runningArm, _followDistance);
                height = Mathf.Min(height, _camera.GlobalPosition.Y - floor.Y);
                motion = Mathf.Max(motion, _traveller.HemTravel);
                if (i is >= 6 and < 16) walk = Mathf.Max(walk, _traveller.ShoeLift());
                if (i is >= 21 and < 28) run = Mathf.Max(run, _traveller.ShoeLift());
                if (i is >= 46 and < 55)
                {
                    var ankles = _traveller.Legs[5] - _traveller.Legs[2];
                    float span = ankles.Dot(Vector3.Right.Rotated(Vector3.Up, _yaw));
                    widest = Mathf.Max(widest, Mathf.Abs(span));
                    narrowest = Mathf.Min(narrowest, span);
                }
                if (!_outsideView || !_traveller.Visible || !_camera.Current || !_feet.IsOnFloor())
                    throw new InvalidOperationException($"Lost traveller in follow shot {i}");
            }
            GD.Print($"KTM FOLLOW x {left:F3}..{right:F3} path {path:F3} body y {highest:F3}..{lowest:F3} crown {crown:F3} " +
                $"ground {ground:F3} lens {height:F2} walk lift {walk:F3} run lift {run:F3}");
            // Use screen heights for both lateral checks. The headless viewport
            // and the rendered 16:9 window share vertical FOV, not aspect ratio.
            var viewport = GetViewport().GetVisibleRect().Size;
            float aspect = viewport.X / viewport.Y;
            GD.Print($"KTM FOLLOW viewport {viewport} aspect {aspect:F3} walking height={walkingHeight:F3} " +
                $"arm walk/run/rest={walkingArm:F3}/{runningArm:F3}/{_followDistance:F3}");
            GD.Print($"KTM FOLLOW reverse to sidestep lateral ankle span {narrowest:F3}..{widest:F3}m");
            verify(narrowest > .04f, "feet stay on their own sides through the cut");
            verify(widest is > .2f and < .93f, "side step gathers without splitting the stance");
            verify((.5f - right) * aspect > .13f && (.5f - left) * aspect < .175f &&
                (right - left) * aspect < .025f, "steady right shoulder through steps and turns");
            verify(path > .06f, "walking line clear of the torso");
            verify(highest > .58f && lowest < .68f && height > 2.2f, "see the route over the shoulder");
            verify(walkingArm is > 2.8f and < 2.95f && runningArm > walkingArm + .18f &&
                Mathf.Abs(_followDistance - walkingArm) < .05f, "pull back at speed and recover the walking view");
            // Leave space for the trailing shoe above the controls at the bottom.
            verify(walkingHeight is > .43f and < .51f && crown > .32f && ground < .88f,
                "close walking silhouette with room below shoes");
            verify(walk > .03f && run > .145f && run > walk + .04f, "shoes clear the floor with higher recovery at a run");
            GD.Print($"KTM CLOTH peak={motion * 1000:F2}mm");
            verify(motion is > .0002f and <= .0111f, "bounded jacket movement during starts, running and turns");
            verify(_traveller.Still, "back at rest after turning");
            await CheckFollowClearance(settle, verify, render);
            Handle(camera);
            verify(!_outsideView, "return to first person");
        }
    }

    // The regular follow camera only sees the back. Inspect the same posed
    // passenger at arrivals and on a short separate walk with a closer lens.
    private async Task InspectTraveller(Action<string, Image> render, Action<Key, bool> press)
    {
        var view = new Camera3D { Far = _camera.Far };
        bool hud = _hud.Visible;
        AddChild(view);
        try
        {
            _hud.Visible = false;
            view.MakeCurrent();
            var floor = _traveller.BodyCentre - Vector3.Up * .97f;
            async Task Shot(string name, Vector3 offset, float height, float fov)
            {
                view.Fov = fov;
                view.GlobalPosition = floor + offset.Rotated(Vector3.Up, _yaw);
                view.LookAt(floor + Vector3.Up * height);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                render(name, image);
            }
            await Shot("traveller-portrait", new(.38f, 1.69f, -.95f), 1.61f, 34);
            await Shot("traveller-profile", new(-.79f, 1.71f, -.33f), 1.69f, 31);
            await Shot("traveller-jacket", new(-.5f, 1.40f, -1.45f), 1.38f, 40);
            await Shot("traveller-outfit", new(.74f, 1.18f, -2.22f), .96f, 49);
            await Shot("traveller-face", new(0, 1.73f, -.88f), 1.725f, 26);
            await Shot("traveller-chest", new(.17f, 1.38f, -1.32f), 1.31f, 32);
            await Shot("traveller-sleeve", new(1.20f, 1.36f, .31f), 1.29f, 36);
            await Shot("traveller-back", new(-.12f, 1.45f, 1.43f), 1.33f, 34);
            await Shot("traveller-trousers", new(-.85f, .71f, 1.58f), .56f, 37);
            _traveller.StartBlinkCheck();
            for (int i = 0; i < 9; i++)
                await Shot($"traveller-lids-{i}", new(.015f, 1.76f, -.56f), 1.75f, 19);

            // Follow the rear pleats, hem and swinging sleeves through a start
            // and a stop. Restore the approach mark before the regular walk.
            try
            {
                for (int i = 0; i < 24; i++)
                {
                    if (i == 2) press(Key.W, true);
                    if (i == 14) press(Key.W, false);
                    floor = _traveller.BodyCentre - Vector3.Up * .97f;
                    await Shot($"traveller-drape-{i:D2}", new(.42f, 1.32f, 1.38f), 1.15f, 39);
                }
            }
            finally { press(Key.W, false); }
        }
        finally
        {
            _camera.MakeCurrent();
            _hud.Visible = hud;
            view.QueueFree();
        }
    }

    private async Task CheckFollowClearance(Func<int, Task> frames, Action<bool, string> verify,
        Action<string, Image>? render)
    {
        ReturnToArrivals();
        async Task Settle(Vector3 at, string view)
        {
            _feet.Position = at + Vector3.Up * .035f;
            _feet.Velocity = Vector3.Zero;
            _feet.ResetPhysicsInterpolation();
            await frames(18);
            GD.Print($"KTM FOLLOW {view} player {Player} eye {_camera.Position}");
            if (render == null) return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            render("clearance-" + view, image);
        }

        // The near face of the passport wall is at x=674.5.
        await Settle(Streets.P(673, 148), "wall");
        verify(_camera.Position.X > 674 && _camera.Position.X + _lens.Radius < 674.5f,
            "short follow arm clears the passport wall");
        var portrait = _traveller.VisiblePortrait();
        verify(portrait != null, "face visible with the short follow arm");
        await Settle(Streets.P(674, 148), "eyes");
        verify(_outsideView && _followDistance == 0 && _camera.Position.DistanceTo(OwnEye().Origin) < .01f,
            "use own eyes when the lens cannot fit");
        verify(_traveller.VisiblePortrait() == null, "face and beard hidden in the eye view");
        await Settle(Streets.P(670, 148), "recovery");
        verify(_outsideView && _followDistance is > 2.8f and < 2.95f && _camera.Position.Y > 2.2f,
            "recover the close follow shot on leaving the wall");
        verify(ReferenceEquals(portrait, _traveller.VisiblePortrait()), "restore the same face after the cutaway");

        // Walker's right shoulder now runs parallel to the same wall, with
        // room for the body and a full-length arm if the lens moves inward.
        _yaw = 0;
        await Settle(Streets.P(674, 145), "beside-wall");
        verify(_showShoulder && _camera.Position.X + _lens.Radius < 674.5f && _camera.Position.Z > 147.4f,
            "keep the follow view beside a wall without crossing it");
        _yaw = Mathf.Pi / 2;
        // Put the new, shorter arm at the same three pieces of trim.
        await Settle(Streets.P(673.46f, 151.22f), "lane");
        verify(_camera.Position.X > 675.5f && Mathf.Abs(_camera.Position.Z - 151) < .18f,
            "pass through lane 03 between the divider panels");
        await Settle(Streets.P(663.35f, 150), "exit");
        verify(Mathf.Abs(_camera.Position.X - 666) < .4f && _camera.Position.Y + _lens.Radius < 2.9f,
            "lens clears the exit sign");
        await Settle(Streets.P(658.5f, 150), "street");
        var arm = _camera.Position - Player;
        GD.Print($"KTM FOLLOW street arm {arm}");
        verify(arm.Y is > 2.28f and < 2.45f && arm.X is > 2.55f and < 2.75f &&
            arm.Z is < -.5f and > -.64f && Mathf.Abs(_camera.Fov - 64) < .1f, "close right shoulder over the crossing");
        verify(Mathf.Abs(_camera.GlobalBasis.Z.Z) < .005f, "street view parallel to movement");

        var room = GetNode<Node3D>("ShopRoom0");
        _yaw = room.Rotation.Y;
        await Settle(room.ToGlobal(new(0, 0, -2.65f)), "shop");
        var eye = room.ToLocal(_camera.Position);
        verify(Mathf.Abs(eye.Z) < .35f && eye.Y + _lens.Radius < 2.18f && eye.Y > 1.8f,
            "follow lens passes below the shop bell");
    }
}

internal sealed partial class Traveller
{
    // Physics can be a tick ahead of both the visible model and its camera.
    internal Vector3 BodyCentre => _root.GlobalPosition + Vector3.Up * .97f;

    internal void StartBlinkCheck() => _lidTime = -.05f;

    internal float CoatInCabin => _canvas.GetShaderParameter("in_cabin").AsSingle();

    internal float HemTravel
    {
        get
        {
            float Edge(string uniform)
            {
                var strip = _canvas.GetShaderParameter(uniform).AsVector4();
                return new Vector2(strip.Z, strip.W).Length();
            }
            return Mathf.Max(Edge("hem_l"), Edge("hem_r"));
        }
    }

    // The second set of texture coordinates aliases the first two floats of
    // each bind position. Check Godot's actual import, including split seams.
    internal void CheckOutfit()
    {
        using var data = _skin.Mesh.SurfaceGetArrays(0);
        var position = data[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        CheckProportions(data, position);
        var rest = data[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        if (position.Length == 0 || position.Length != rest.Length || _skin.GetActiveMaterial(0) != _canvas)
            throw new InvalidOperationException("Missing traveller cloth or rest coordinates");
        for (int i = 0; i < rest.Length; i++)
            if (rest[i].DistanceTo(new(position[i].X, position[i].Y)) > .002f)
                throw new InvalidOperationException($"Traveller bind mismatch at {i}");
    }

    // A missing override can mean the original imported face is visible.
    // Check the effective finish through the actual camera transition.
    internal Material? VisiblePortrait()
    {
        var face = _skin.GetActiveMaterial(FaceSurface);
        return ReferenceEquals(face, _hiddenFace) ? null : face;
    }

    internal (bool Loaded, Vector3 Heel, Vector3 Toe, float Bend) WalkSample(int i)
    {
        var limb = _sides[i];
        var foot = Pose(limb.Foot);
        var knee = Pose(limb.Knee).Origin;
        var world = _root.GlobalTransform * foot;
        var bend = (knee - Pose(limb.Hip).Origin).AngleTo(foot.Origin - knee);
        return (limb.Loaded, world * Heel, world * ToeTip(limb), Mathf.RadToDeg(bend));
    }

    // Clearance of the higher shoe above the level arrivals floor, after IK.
    internal float ShoeLift()
    {
        float high = 0;
        foreach (var limb in _sides)
        {
            var foot = Pose(limb.Foot);
            high = Mathf.Max(high, foot.Origin.Y - Sole(foot.Basis));
        }
        return high;
    }

    // Test the clothes and bare hands in the actual
    // camera frustum, excluding the hidden face and the shadow-only copy.
    internal bool BodyInView(Camera3D camera, float depth = float.PositiveInfinity)
    {
        using var pose = _skin.BakeMeshFromCurrentSkeletonPose();
        var world = _skin.GlobalTransform;
        var local = camera.GlobalTransform.AffineInverse() * world;
        for (int surface = 0; surface < pose.GetSurfaceCount(); surface++)
        {
            if (surface == FaceSurface) continue;
            using var arrays = pose.SurfaceGetArrays(surface);
            var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            foreach (var point in points)
                if (-(local * point).Z <= depth && camera.IsPositionInFrustum(world * point)) return true;
        }
        return false;
    }
}
