using System;
using System.Linq;
using Everest.Core;
using Everest.Core.Kathmandu;
using Everest.Interface;
using Everest.World;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class City : Node3D
{
    internal const float StandingEye = 1.71f, EyeForward = .175f, DownwardLead = .253f, StandingHeight = 1.87f;
    private const float CentreHeight = StandingHeight * .5f;
    private static float StandingRadius => Crowds.Passage.Radius;
    internal enum Page { Play, Map, Checkout, Passport, Pause, Bag, Journal }
    internal Page Panel;
    internal int Selection;
    internal int Target;
    internal Shop? Shop;
    internal Arrival Trip = null!;
    internal ExpeditionCar Vehicle = null!;
    internal Vector3 Player => Vehicle.Driving ? Vehicle.Position : _feet.Position;
    internal Vector3[] Route = [];
    internal float RouteAccent { get; private set; }
    internal string Notice = "";
    internal float Toast;
    internal string Prompt = "";
    internal bool Collected;
    internal float Heading => _yaw;
    internal bool InTerminal => Player.X > 665 && Player.X < 689 && Math.Abs(Player.Z - 150) < 12;
    private bool InPrayerRoom
    {
        get
        {
            var p = _valley.Boudhanath.InGuru(Player);
            return Shrine.Precinct.InHouse(p) && p.Z < -2.1f &&
                (p.Y < GuruPlan.RoofY - .1f || p.X > GuruPlan.Divider || p.Z < -4.7f);
        }
    }
    internal bool Driving => Vehicle.Driving;
    internal bool DriverView => Driving && _driverView;
    private readonly CharacterBody3D _feet = new()
    {
        Name = "OnFoot",
        CollisionLayer = 32,
        CollisionMask = 1 | 2 | 4 | 8 | 16,
        FloorSnapLength = .25f,
        // No ground moves here. Without this the engine takes a cart that is walked into for one that does, and the player goes along with it.
        PlatformFloorLayers = 0
    };
    private readonly Camera3D _camera = new() { Current = true, Near = .045f, Far = 18000, Fov = 71 };
    private readonly CityHud _hud = new();
    private Graphics _graphics = null!;
    private Traveller _traveller = null!;
    private Valley _valley = null!;
    private Crowds.Passage _passage = null!;
    private Crowds.Troupe _troupe = null!;
    private StreetLife _life = null!;
    private TrafficOverlay? _overlay;
    private Asan.Crowd _crowd = null!;
    private Crowds.Visitors _visitors = null!;
    private Crowds.Keepers _keepers = null!;
    private Crowds.Mouths _voices = null!;
    private Crowds.Greeting _greeting = null!;
    private Occupants _occupants = null!;
    private float _yaw = Mathf.Pi / 2, _pitch = -.035f, _step, _orbit, _nav;
    private bool _changing;
    private bool _driverView = true;
    private readonly string _probe = OS.GetEnvironment("EVEREST_KTM_CHECK");
    private bool _checking;
    private CitySound _sound = null!;
    private StupaSound _bells = null!;
    private bool _inShop;
    private string? _checkFolder;
    private string SaveFolder => _checkFolder ?? Main.Saves;

    public override void _Ready()
    {
        Screens.Sweep();
        LastOut.Wait(GetTree());
        _checking = OS.IsDebugBuild() && !string.IsNullOrEmpty(_probe);
        if (_checking) _checkFolder = System.IO.Path.Combine(_probe, "saves");
        var vp = GetViewport();
        _previousCulling = vp.UseOcclusionCulling;
        RenderingServer.ViewportSetUseOcclusionCulling(vp.GetViewportRid(), true);
        DrawCity(Options.Parse(OS.GetCmdlineUserArgs(), Settings.Load().Graphics).Graphics);
        Trip = Arrival.Load(SaveFolder);
        _valley = new(this, _graphics);
        ReadNotes();
        if (Trip.Cleared) _valley.GateDoor.QueueFree();
        AddChild(_feet);
        // The capsule follows the ramp while vertical support rays see each stone.
        _feet.AddCollisionExceptionWith(_valley.ShechenSteps);
        var capsule = new CapsuleShape3D { Radius = StandingRadius, Height = StandingHeight };
        _feet.AddChild(new CollisionShape3D { Position = Vector3.Up * (CentreHeight + .005f), Shape = capsule });
        _feet.AddCollisionExceptionWith(_valley.Boudhanath.Treads);
        _passage = new(_feet, capsule)
        {
            Height = p => Shrine.Precinct.InHouse(_valley.Boudhanath.InGuru(p)) ? p.Y : _valley.Grade.WalkHeight(p)
        };
        ReturnToArrivals();
        if (AtTemple) FromTemple();
        var fleet = new CityFleet(this, _valley.Grade, _valley.Bikes);
        Vehicle = new ExpeditionCar { Name = "Expedition4x4" };
        AddChild(Vehicle);
        fleet.Equip(Vehicle, _valley.Grade);
        _life = new StreetLife(this, _valley, fleet);
        var looks = Asan.Looks.Make(_life.Cast, this, (Texture2D)_valley.Asan.Surface.GetShaderParameter("grain"));
        _troupe = new(this, looks);
        _crowd = new Asan.Crowd(this, _valley.Grade, _valley.Day, _valley.Asan, _troupe, fleet) { Among = _passage };
        _passage.Throngs.Add(_crowd);
        _life.Bazaar = _crowd;
        _life.Dress(_troupe, _passage, _feet);
        _life.Visitors = _visitors = new(this, _valley, _troupe, _passage, _life.Contacts);
        _occupants = new Occupants(this, looks, _life.Vehicles);
        _traveller = new Traveller(this)
        {
            Weather = _valley.Day, Among = _passage.Press, Beside = _passage.Beside, PlantedPalm = _life.Contacts.Palm
        };
        BuildLuggage();
        _rudi = new(this);
        AddChild(_camera);
        var layer = new CanvasLayer { ProcessMode = ProcessModeEnum.Always };
        AddChild(layer);
        layer.AddChild(_hud);
        _hud.Game = this;
        _sound = new CitySound(this, _valley.Boudhanath);
        _bells = new StupaSound(this, _valley, _visitors);
        _voices = new(this);
        _greeting = new(_feet, _passage, _voices, line => { Say(line); return Toast; });
        _keepers = new(_valley, _troupe, _passage, _voices, (at, within) => _visitors.Browser(at, within) ?? _life.Browser(at, within));
        _greeting.Crowds.AddRange([_life, _visitors, _keepers, _crowd]);
        Vehicle.Impact = _sound.Impact;
        _life.Hero = Vehicle;
        _crowd.Horn = _sound.TrafficHorn;
        Vehicle.Contacts = _life.Contacts;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _camera.Position = _feet.Position + Vector3.Up * StandingEye;
        _camera.Rotation = new(_pitch, _yaw, 0);
        // What was only needed to build all this goes now: over a hundred megabytes, and a halt if it went in the middle of a walk.
        Screens.Sweep();
        if (_checking) CallDeferred(nameof(CheckCity));
        else if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_TRAFFIC") != "") CallDeferred(nameof(WatchTraffic));
        else if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_CROWD") != "") CallDeferred(nameof(WatchCrowd));
        else if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_STROLL") != "") CallDeferred(nameof(Stroll));
        else if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_BAZAAR") != "") CallDeferred(nameof(ShootBazaar));
        else if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_HILL") != "") CallDeferred(nameof(CheckHill));
        else if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_HERD") != "") CallDeferred(nameof(MeetTheHerd));
    }

    private void DrawCity(Graphics graphics)
    {
        _graphics = graphics;
        Picture.DrawViewport(GetViewport(), graphics);
        RenderingServer.DirectionalShadowAtlasSetSize(graphics.ShadowSize, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)graphics.ShadowFilter);
        _valley?.Sky.SetShadows(graphics);
    }

    private void ReturnToArrivals()
    {
        if (Vehicle != null && AtDoor) ForgetDoor();
        ResetFlight();
        ResetRudiGreeting();
        _rudiTracks.Clear();
        // The clerk stays behind the counter. Start in the lane on a first visit,
        // beyond the barrier (still indoors) with an existing stamp.
        _feet.Position = (Trip.Cleared ? P(671.5f, 150) : P(683, 151.22f)) + Vector3.Up * .035f;
        _feet.Velocity = Vector3.Zero;
        _feet.ResetPhysicsInterpolation();
        _yaw = Mathf.Pi / 2;
        _pitch = -.035f;
        if (_case is not null)
        {
            _traveller.ResetStance();
            ResetLuggage();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        else if (what == NotificationApplicationFocusOut && Panel == Page.Play && !_changing && _sound != null)
        {
            // Release before cleanup or a long frame. Like the climb, wait for an explicit resume.
            // An unattended probe must still finish when the desktop loses focus.
            if (_checking) Input.MouseMode = Input.MouseModeEnum.Visible;
            else Open(Page.Pause);
        }
    }

    private bool _previousCulling;

    public override void _ExitTree()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
        RenderingServer.ViewportSetUseOcclusionCulling(GetViewport().GetViewportRid(), _previousCulling);
        _life?.Dispose();
    }

    private void Say(string text)
    {
        Notice = text;
        // For as long as it takes to read.
        Toast = Mathf.Max(3.5f, 1.5f + text.Length / 15f);
    }

    internal void Open(Page next)
    {
        if (next == Page.Bag || Panel == Page.Bag) _sound.Bag(next == Page.Bag);
        Panel = next;
        Selection = next == Page.Map ? Target : 0;
        GetTree().Paused = next != Page.Play;
        _overlay?.Refresh();
        Input.MouseMode = next == Page.Play ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        _hud.QueueRedraw();
        _sound.Pause(next != Page.Play);
        _crowd.Pause(next != Page.Play);
        _bells.Pause(next != Page.Play);
        _voices.Pause(next != Page.Play);
    }

    internal void Select()
    {
        switch (Panel)
        {
            case Page.Pause:
                if (Selection == _hud.SettingsRow)
                {
                    // Keep the city paused on the same row. Only the shared menu owns input
                    // until Back, and the key or click that opened it must not change a setting.
                    GetViewport().SetInputAsHandled();
                    _hud.SetProcessInput(false);
                    _hud.Hide();
                    Screens.OpenSettings(this, _graphics, DrawCity, () =>
                    {
                        _hud.Show();
                        _hud.SetProcessInput(true);
                        _hud.QueueRedraw();
                    });
                    return;
                }
                if (Selection == 1)
                {
                    _changing = true;
                    Screens.FromCity = true;
                    var tree = GetTree();
                    tree.Paused = false;
                    Input.MouseMode = Input.MouseModeEnum.Visible;
                    if (tree.ChangeSceneToFile("res://scenes/main.tscn") != Error.Ok)
                    {
                        _changing = false;
                        Screens.FromCity = false;
                        Open(Page.Play);
                        Say("Could not load Everest.");
                    }
                    return;
                }
                if (Selection == 3 && CanVisitSquare) VisitSquare();
                if (Selection == 2)
                {
                    if (Driving)
                    {
                        ForgetDoor();
                        Vehicle.Recover();
                    }
                    else ReturnToArrivals();
                    _nav = 0;
                }
                break;
            case Page.Map:
                _walkingTour = false;
                Target = Selection;
                UpdateRoute();
                RouteAccent = 1;
                break;
            case Page.Passport:
                Trip.Clear();
                if (Trip.Save(SaveFolder))
                {
                    _valley.GateDoor.QueueFree();
                    Say("Passport stamped. Walk through lane 03 to your gold 4×4.");
                }
                else { Trip = new Arrival(); Say("Could not save your clearance. Try again."); }
                break;
            case Page.Checkout:
                int item = Shop!.Stock[Selection];
                if (Trip.Has(item)) Say("Already packed");
                else switch (Trip.BuyAndSave(item, SaveFolder))
                {
                    case Arrival.PurchaseResult.Unavailable:
                        Say("Insufficient funds");
                        break;
                    case Arrival.PurchaseResult.SaveFailed:
                        Say("Purchase could not be saved.");
                        break;
                    case Arrival.PurchaseResult.Saved:
                        GetNode<Node3D>($"ShopRoom{Array.IndexOf(Shops, Shop!)}").Call("paid", Arrival.Stock[item].Price);
                        Say($"{Arrival.Stock[item].Name} packed for your next climb");
                        break;
                }
                _hud.QueueRedraw();
                return;
        }
        Open(Page.Play);
    }

    // Raycast the actual surface. A centre height alone can't tell whether the
    // capsule fits against the uphill side or stands on a walkable triangle.
    private Vector3? FindFooting(Vector3 origin, Vector3 right)
    {
        var space = GetWorld3D().DirectSpaceState;
        using var shape = new CapsuleShape3D { Radius = StandingRadius + .014f, Height = StandingHeight };
        using var query = new PhysicsShapeQueryParameters3D { Shape = shape, CollisionMask = 1 | 2 | 4 | 8 | 16 };
        foreach (float side in new[] { 1.65f, -1.65f, 2.2f, -2.2f })
        {
            var start = origin + right * side;
            using var down = PhysicsRayQueryParameters3D.Create(start + Vector3.Up * 1.3f, start + Vector3.Down * 2, 2);
            var ground = RoadGrade.Contact(space, down);
            if (ground.Count == 0 || ground["normal"].AsVector3().Y < Mathf.Cos(_feet.FloorMaxAngle)) continue;
            var point = ground["position"].AsVector3() + Vector3.Up * .08f;
            query.Transform = new(Basis.Identity, point + Vector3.Up * (CentreHeight + .01f));
            if (space.IntersectShape(query, 1).Count != 0) continue;
            using var across = PhysicsRayQueryParameters3D.Create(origin, point + Vector3.Up, 1 | 2 | 8);
            if (space.IntersectRay(across).Count == 0) return point;
        }
        return null;
    }

    private Vector3 ChasePosition(Vector3 focus, Vector3 offset, uint mask = 1 | 2)
    {
        using var path = PhysicsRayQueryParameters3D.Create(focus, focus + offset, mask);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(path);
        return hit.Count == 0 ? focus + offset : hit["position"].AsVector3() - offset.Normalized() * .21f;
    }

    internal void Interact()
    {
        if (FlightActive || EndRudiGreeting() || AtDoor) return;
        if (Loading) { UseTrunk(); return; }
        if (Driving)
        {
            if (Vehicle.LinearVelocity.Length() > 1.1f) { Say("Stop before stepping out"); return; }
            GetOut();
        }
        else if (!Trip.Cleared && Player.DistanceTo(Desk) < 3.15f) Open(Page.Passport);
        else if (Trip.Cleared && !Trip.Stowed && (AtTrunk || Player.DistanceTo(Vehicle.Position) < 3.45f))
            UseTrunk();
        else if (Shop != null) Open(Page.Checkout);
        else if (_valley.DisplayTray(Player) is { } display) display.Call("inspect_sample", display.ToLocal(Player));
        else if (Trip.Cleared && Player.DistanceTo(Vehicle.Position) < 3.45f) GetIn();
        else if (HillAction(false) != "") HillAction(true);
        // In the order the prompts come in, so that E does what is written.
        else if (OldTownAction(false) != "")
        {
            LeaveBe();
            OldTownAction(true);
        }
        else if (Pet() || TouchWheels()) return;
        else _greeting.Hello(_yaw);
    }

    internal void Handle(InputEvent input)
    {
        if (_changing) return;
        if (!GreetingRudi && !Loading && !AtDoor && input is InputEventMouseMotion motion && Panel == Page.Play && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            if (Driving) _orbit = Mathf.Clamp(_orbit - motion.Relative.X * .003f, _driverView ? -1.42f : -Mathf.Pi, _driverView ? 1.42f : Mathf.Pi);
            else _yaw -= motion.Relative.X * .0026f;
            float down = !Driving ? -1.47f : _driverView ? -1.32f : -.36f;
            _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * .0023f, down, Driving ? .2f : 1.35f);
        }
        if (input is not InputEventKey { Pressed: true, Echo: false } k) return;
        var key = k.Keycode;
        if (key == Key.Escape) { Open(Panel == Page.Play ? Page.Pause : Page.Play); return; }
        if (key == Key.M && Trip.Cleared && Panel is Page.Play or Page.Map)
        {
            Open(Panel == Page.Map ? Page.Play : Page.Map);
            return;
        }
        if (key == Key.J && !Driving && !Loading && !AtDoor && Panel is Page.Play or Page.Journal)
        {
            Open(Panel == Page.Journal ? Page.Play : Page.Journal);
            return;
        }
        if (key == Key.I && Panel is Page.Play or Page.Bag) { Open(Panel == Page.Bag ? Page.Play : Page.Bag); return; }
        if (Panel != Page.Play)
        {
            int count = _hud.Count;
            if (key is Key.Up or Key.W) Selection = (Selection + count - 1) % count;
            if (key is Key.Down or Key.S) Selection = (Selection + 1) % count;
            if (key is Key.Enter or Key.KpEnter or Key.E) Select();
            _hud.QueueRedraw();
            return;
        }
        if (key == Key.C) _shotLeft = 0;
        if (key == Key.C && _boarding != null) _driverView = !_driverView;
        else if (key == Key.C && !Driving)
        {
            _outsideView = !_outsideView;
            if (_walksUp) _driverView = !_outsideView;
        }
        if (Loading && key == Key.Backspace) CancelLoading();
        if (key == Key.F7) _valley.Day.Monsoon = !_valley.Day.Monsoon;
        if (key == Key.F8) _valley.Day.SkipHours(3);
        if (key == Key.F9) (_overlay ??= new TrafficOverlay(this, _life.City, _valley.Grade)).Toggle();
        if (key == Key.Space && CanJump) _jumpBuffer = .13f;
        if (key == Key.G && !FlightActive) InviteRudi();
        if (key == Key.E) Interact();
        if (key == Key.C && Driving && !AtDoor)
        {
            _orbit = _pitch = 0;
            _driverView = !_driverView;
            Vehicle.ShowCabin(_driverView);
        }
        if (key == Key.R && Driving && !AtDoor) Vehicle.Recover();
        if (key == Key.H && Driving) _sound.Horn();
        if (key == Key.L && Driving && !k.CtrlPressed && !k.AltPressed && !k.MetaPressed)
            Vehicle.ToggleLights();
    }

    public override void _PhysicsProcess(double delta)
    {
        var start = _feet.Position;
        float dt = (float)delta;
        if (Loading) AtPickup(dt);
        else if (AtDoor) NearDoor(dt);
        else if (!Driving)
        {
            static float Axis(Key plus, Key minus) => (Input.IsPhysicalKeyPressed(plus) ? 1 : 0) - (Input.IsPhysicalKeyPressed(minus) ? 1 : 0);
            if (!GreetingRudi) _yaw += Axis(Key.Left, Key.Right) * dt * 1.9f;
            var move = P(Axis(Key.D, Key.A), Axis(Key.S, Key.W)).Normalized().Rotated(Vector3.Up, _yaw);
            if (_checking && _guruControl) move = _guruWalk;
            bool sprint = Input.IsPhysicalKeyPressed(Key.Shift);
            float forward = move.Dot(Vector3.Forward.Rotated(Vector3.Up, _yaw));
            float speed = sprint ? GroundStride.RunSpeed(forward) : Input.IsPhysicalKeyPressed(Key.Ctrl) ? 1.44f : 2.55f;
            float stairs = Mathf.SmoothStep(.08f, .68f, Mathf.Abs(_traveller.StairGrade));
            speed = Mathf.Lerp(speed, sprint ? 2.75f : 1.44f, stairs);
            move = AlongTheWall(move, ref speed);
            move = WaitForRudi(ByTheAnimal(move, ref speed));
            var last = _feet.Position;
            Travel(dt, move * speed);
            if (!Trip.Stowed) Tow(last, dt);
            var travel = (_feet.Position - last) with { Y = 0 };
            _step += _traveller.Step(_feet, travel, Trip.Stowed ? _yaw : _towYaw, dt, _showShoulder);
            // A whole district can lie below the airport datum.
            if (_feet.Position.Y < _valley.Grade.Height(_feet.Position) - 1)
                ReturnToArrivals();
        }
        if (Loading || AtDoor || Driving)
        {
            ResetFlight();
            _passage.Rest(dt, Driving ? null : _yaw);
        }
        SampleOnFoot(start, dt);
        if (Trip.Stowed) RideAlong();
        Kora(dt);
        Petting(dt);
        RudiStep(dt);
        _passage.Press.Dog = _rudi.Root.Visible && !_rudiAboard
            ? (RudiPlan(_rudiAt), RudiPlan(Vector3.Forward.Rotated(Vector3.Up, _rudiYaw)) * _rudiSpeed) : null;
        _life.DoorInUse = AtDoor;
        (_life.Animals.Yaw, _life.Animals.Low) = (_yaw, _cue.Squat + .22f * _cue.Bend);
        _life.Step(dt, Player, Vehicle.Position, DriverView);
        _greeting.Step(dt);
        _voices.Step(dt, _passage);
        _valley.TradeHours(_valley.Day, Player, dt);
        _sound.TrackLanding(dt, _feet.Position.Y - start.Y, !FlightActive && _feet.IsOnFloor(), Driving || Loading || AtDoor);
        var plan = Player with { Y = 0 };
        Shop = Driving ? null : Shops.FirstOrDefault(s => plan.DistanceTo(s.Inside) < 2.78f && (plan - s.Door).Dot(s.Inside - s.Door) > 2.1f);
        Prompt = Driving ? (Vehicle.LinearVelocity.Length() < 1.1f ? "E   Step out" : "") : !Trip.Cleared && Player.DistanceTo(Desk) < 3.15f ? "E   Present passport" :
            Shop != null ? "E   Browse supplies" : Trip.Cleared && Player.DistanceTo(Vehicle.Position) < 3.45f ? "E   Drive your 4×4" : "";
        if (!Driving && Shop == null && _valley.DisplayTray(Player) is { } display)
            Prompt = display.Call("sample_prompt").AsString();
        if (AtDoor || FlightActive) Prompt = "";
        else if (Loading) Prompt = LoadingPrompt;
        else if (Trip.Cleared && !Trip.Stowed && AtTrunk) Prompt = "E   Open trunk";
        else if (Trip.Cleared && !Trip.Stowed && Player.DistanceTo(Vehicle.Position) < 3.45f)
            Prompt = "Walk to the rear of the 4×4";
        if (!Driving && !AtDoor && Prompt == "") Prompt = HillAction(false) is { Length: > 0 } climb ? climb : OldTownAction(false);
        if (Prompt == "") Prompt = PetPrompt;
        // With a hand on an animal or on the wheels, E takes it away.
        bool held = _pets != null || _turning;
        if (Prompt == "" && !held) Prompt = WheelPrompt;
        if (GreetingRudi) Prompt = "G   Let Rudi down";
        if (!Driving && !AtDoor && Prompt == "" && !held && _greeting.Ready(_yaw)) Prompt = "E   Say hello";
        if (FlightActive) Prompt = "";
        RouteAccent = Mathf.MoveToward(RouteAccent, 0, dt / .15f);
        _nav -= dt;
        if (_nav <= 0) UpdateRoute();
    }

    private void UpdateRoute()
    {
        _nav = .32f;
        Route = Guide(Player, Streets.Places[Target].Point);
    }

    private float Glance => Trip.Stowed || Loading ? 0 : Mathf.SmoothStep(.7f, 1.42f, -_pitch);

    /// <summary>How far the eyes are ahead of the walker's spine.</summary>
    private float EyeLead => Mathf.Lerp(EyeForward * (1 - Mathf.SmoothStep(0, 1, _cue.Bend)), DownwardLead, Mathf.SmoothStep(.25f, 1.4f, -_pitch));

    /// <summary>The walker's own eyes.</summary>
    private Transform3D OwnEye()
    {
        // Keep the eye ahead of the moving collar, even on a shallow glance.
        // Follow the trailing wrist with pitch, never by pulling the lens
        // back into the shirt. The lift already moves the eye with the torso.
        float glance = Glance;
        float lean = EyeLead;
        float bend = .22f * _cue.Bend;
        // Bent over an animal the shoulders come forward too.
        lean += .11f * _low;
        float height = StandingEye + _eyeBob - _cue.Squat - bend - _traveller.EyeDip;
        var eyeOffset = new Vector3(.04f * glance, height, -lean - bend);
        var eye = _feet.Position + eyeOffset.Rotated(Vector3.Up, _yaw);
        float pitch = _pitch - .06f * glance * _trail;
        if (_traveller.Air is { Moving: true, Crossing: { Height: >= .55f } path } flight)
        {
            eye = eye.Lerp(_traveller.VaultEye, _traveller.Fold);
            // Look towards the contact over the approach and recover towards
            // the landing without overwriting the player's mouse input.
            float look = Mathf.SmoothStep(0, .33f, flight.Progress) *
                (1 - Mathf.SmoothStep(path.Plant + .055f, 1, flight.Progress));
            pitch -= 1.18f * look;
        }
        return new(Basis.FromEuler(new(Mathf.Max(-1.47f, pitch), _yaw, 0)), eye);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Toast -= dt;
        if (Driving || _boarding != null) ResetOnFootCamera();
        Slip(dt);
        if (_boarding != null) PlayDoor(dt);
        else if (Driving)
        {
            _yaw = Mathf.LerpAngle(_yaw, Vehicle.Rotation.Y, 1 - MathF.Exp(-6 * dt));
            if (!Input.IsMouseButtonPressed(MouseButton.Right)) _orbit = Mathf.MoveToward(_orbit, 0, dt * 1.7f);
            // At the wheel in either view, without a face before the driver's own eyes.
            _traveller.External(!_driverView);
            _traveller.Drive(Vehicle);
            if (_driverView)
            {
                _camera.Fov = 85;
                _camera.GlobalTransform = Vehicle.GlobalTransform * Traveller.Seated(_pitch, _orbit);
            }
            else
            {
                _camera.Fov = 71;
                var focus = Vehicle.Position + Vector3.Up * 1.13f;
                var offset = new Vector3(0, 1.71f - 6 * _pitch, 6.41f + Math.Min(1.45f, Math.Abs(Vehicle.Speed) * .065f)).Rotated(Vector3.Up, _yaw + _orbit);
                _camera.Position = ChasePosition(focus, offset);
                _camera.LookAt(focus - Vector3.Back.Rotated(Vector3.Up, _yaw + _orbit) * 2);
            }
        }
        else
        {
            _traveller.Walk(_feet, Trip.Stowed ? _yaw : _towYaw, dt, _cue, RenderFeet(dt));
            if (!FlightActive && _feet.IsOnFloor() && !Loading)
                _sound.Walk(_traveller, _footSpeed.Length(), InTerminal || _inShop || InPrayerRoom, _valley.Day.Rain, _life.Contacts);
            if (Trip.Stowed) _towYaw = _yaw;
            OnFootCamera(dt);
        }
        _traveller.Blink(dt);
        EaseShot(dt);
        _valley.Step(dt, GetViewport().GetCamera3D()?.GlobalPosition ?? _camera.Position, Player);
        if (GetViewport().GetCamera3D() is { } eye)
        {
            _troupe.Clear = (Driving ? _driverView : !_showShoulder) ? 0 : .5f;
            _troupe.Begin(dt, eye, Player, _passage.You, Driving ? null : _traveller.Shod, Driving ? null : _traveller.Legs);
            _crowd.Step(dt, eye, Player, Vehicle.Position, Vehicle.LinearVelocity.Length(), Driving);
            _life.Draw();
            _keepers.Step(dt, Player);
            _visitors.Strays(_life.Strays(Streets.Stupa, 95));
            _visitors.Step(dt, eye, Player);
            // Seen from outside, the player stands on the same soft dark as everybody else.
            if (_showShoulder && !FlightActive && !Driving && !AtDoor && !Loading) _troupe.Pool(Player, _yaw, .62f, .7f);
            _troupe.End();
            _occupants.Step(dt, eye);
            _life.Animals.Show(eye);
            _rudi.Show(eye);
            _overlay?.Step(eye.GlobalPosition, _life.Cost);
        }
        _inShop = _valley.VisitStores(_camera.Position, dt);
        bool enclosed = InTerminal || _inShop || InPrayerRoom;
        _crowd.Hear(enclosed, ShutIn);
        _bells.Hear(enclosed, ShutIn);
        _valley.Birds.Hear(enclosed, ShutIn);
        _voices.Hear(enclosed, ShutIn);
        _bells.Step(dt, (GetViewport().GetCamera3D() ?? _camera).GlobalPosition, _valley.Day);
        _sound.Update(dt, Vehicle, ShutIn, enclosed, Player,
            _valley.Day, _life);
        _hud.QueueRedraw();
    }
}
