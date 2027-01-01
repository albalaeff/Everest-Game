using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Everest.Core.Kathmandu;

namespace Everest.Kathmandu;

public partial class City
{
    // Check the assembled scene. The same casting at three distances must have just one home.
    private static bool CheckDharma(Node shrine)
    {
        var parts = shrine.GetChildren().OfType<MeshInstance3D>().ToArray();
        var roof = shrine.GetNode<Node3D>("GuruLhakhang");
        var casts = parts.Where(p => p.Name.ToString().StartsWith("Dharma")).ToArray();
        var cap = shrine.GetNode<MeshInstance3D>("ParapetCap");
        var toRoof = roof.Transform.AffineInverse();
        var seat = (toRoof * cap.Transform) * cap.GetAabb();
        return casts.Length == 3 && casts.Select(p => p.VisibilityRangeBegin).Distinct().Count() == 3 && casts.All(cast =>
        {
            var local = toRoof * cast.Transform;
            var bounds = local * cast.GetAabb();
            return local.Basis.Z.Normalized().Z > .999f &&
                Math.Abs(local.Origin.X) < .005f && Math.Abs(local.Origin.Z + .12f) < .005f &&
                Math.Abs(bounds.Position.Y - 11.48f) < .005f && seat.End.Y - bounds.Position.Y is >= 0 and < .005f &&
                bounds.Position.X >= seat.Position.X && bounds.End.X <= seat.End.X &&
                bounds.Position.Z >= seat.Position.Z && bounds.End.Z <= seat.End.Z &&
                bounds.Size.X is > 3.3f and < 3.65f && bounds.Size.Y is > 1.85f and < 2.05f;
        });
    }

    // Set EVEREST_KTM_CHECK to an empty output folder for a repeatable, isolated smoke test
    // of the actual Godot scene. Nothing in this probe reads or writes the climb's saves.
    private async void CheckCity()
    {
        if (!_checking) return;
        async Task Frames(int n)
        {
            for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        async Task<Image> View()
        {
            await Frames(5);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return GetViewport().GetTexture().GetImage();
        }
        void SaveView(string name, Image image)
        {
            var error = image.SavePng(Path.Combine(_probe, name + ".png"));
            if (error != Error.Ok) throw new IOException($"Could not save {name}: {error}");
            GD.Print($"KTM {name} {error} pos={Player} speed={Vehicle.Speed:F2} fps={Engine.GetFramesPerSecond():F0}");
        }
        async Task Capture(string name)
        {
            using var image = await View();
            SaveView(name, image);
        }
        static void Verify(bool test, string label)
        {
            if (!test) throw new InvalidOperationException(label);
            GD.Print($"KTM PASS {label}");
        }
        void Stand(Vector3 p, float yaw)
        {
            _feet.Velocity = Vector3.Zero;
            _feet.Position = p + Vector3.Up * (_valley.Grade.Height(p) + .08f);
            _feet.ResetPhysicsInterpolation();
            _yaw = yaw;
            _pitch = -.045f;
        }
        try
        {
            if (OS.GetEnvironment("EVEREST_KTM_BAG") != "")
            {
                bool realtime = OS.GetEnvironment("EVEREST_KTM_BAG") == "realtime";
                await CheckLuggage(Frames, Verify, realtime ? null : SaveView, realtime);
                GetTree().Quit();
                return;
            }
            if (OS.GetEnvironment("EVEREST_KTM_BODY") == "1")
            {
                await CheckBody(Frames, SaveView, Stand, Verify);
                GetTree().Quit();
                return;
            }
            if (OS.GetEnvironment("EVEREST_KTM_DOOR") != "")
            {
                // A scripted room on its own would miss a blank, closed or incorrectly named exterior.
                var added = _valley.Stores.Skip(39).SkipLast(Streets.Shops.Length).ToArray();
                Verify(added.Length == 15 && added.All(room =>
                    _valley.Fronts.Exists(f => f.Open && f.Wall.DistanceSquaredTo(room.Position with { Y = 0 }) < .0001f
                        && f.Normal.Dot(room.Basis.Z) > .999f
                        && f.Sign.Equals(room.Call("store_name").AsString(), StringComparison.OrdinalIgnoreCase))),
                    "all fifteen new shops have signed entrances matching their rooms");
                // In the same run, since the city is up: what flies over it.
                CheckBirds();
                await CheckDoor(Frames, Stand, Verify);
                GetTree().Quit();
                return;
            }
            if (OS.GetEnvironment("EVEREST_KTM_SHUTTER") == "1")
            {
                // ShopRoom3 is the placed textile/0 showroom used by the Linux sample walk.
                // Stage only on the approach. Crossing always uses the normal player input.
                var room = GetNode<Node3D>("ShopRoom3");
                Verify(room.Call("store_name").AsString().Length != 0
                    && room.Get("_trade").AsString() == "textile" && room.Get("_layout").AsInt32() == 0,
                    "shop shutter fixture is the placed textile showroom");
                Verify(Engine.PhysicsTicksPerSecond == 60 && Engine.TimeScale == 1.0, "shop clock probe at 60 Hz and 1x");
                var shutter = (StaticBody3D)room.Get("_shutter").AsGodotObject();
                var panelContact = (CollisionShape3D)shutter.Get("_contact").AsGodotObject();
                var panelBox = (BoxShape3D)panelContact.Shape;
                var capsule = (CapsuleShape3D)((CollisionShape3D)_feet.GetChild(0)).Shape;
                var shopDay = _valley.Day;
                bool Closed() => room.Call("closed").AsBool();
                float Along() => room.ToLocal(_feet.GlobalPosition).Z;
                void AdvanceTo(int minute) => shopDay.Advance(Math.Max(0, minute - shopDay.TotalMinutes) * 5f);
                static void Press(Key code, bool down)
                {
                    using var key = new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = down };
                    Input.ParseInputEvent(key);
                    Input.FlushBufferedEvents();
                }
                async Task Walk(Key code, Func<bool> arrived, int limit, string label, bool expectArrival = true)
                {
                    Press(code, true);
                    try
                    {
                        for (int i = 0; i < limit && !arrived(); i++)
                        {
                            await Frames(1);
                            VerifyContact();
                        }
                    }
                    finally { Press(code, false); }
                    await Frames(10);
                    Verify(arrived() == expectArrival, label);
                }
                void VerifyContact()
                {
                    if (!_feet.IsOnFloor() || Math.Abs(room.ToLocal(_feet.GlobalPosition).X - .10f) > .16f)
                        throw new InvalidOperationException($"Showroom route lost floor or alignment at {room.ToLocal(_feet.GlobalPosition)}");
                }

                await Frames(12);
                Open(Page.Play);
                Trip.Clear();
                Trip.Stow();
                var outside = room.ToGlobal(new Vector3(.10f, 0, .39f)) with { Y = 0 };
                Stand(outside, room.GlobalRotation.Y);
                GD.Print($"KTM showroom {room.Call("store_name").AsString()} door={room.GlobalPosition} yaw={room.GlobalRotation.Y:F6}");
                await Frames(12);
                AdvanceTo(shopDay.Day * 1440 + 1198);
                await Frames(4);
                Verify(shopDay.Minute is >= 1198 and < 1200 && !Closed() && Along() > .25f,
                    "showroom open before closing");
                await Walk(Key.W, () => Along() < -1.1f, 75, "normal entry before closing");
                for (int i = 0; shopDay.Minute < 1200 && i < 650; i++) await Frames(1);
                Verify(shopDay.Minute >= 1200, "shop clock crossed closing");
                for (int i = 0; i < 210; i++)
                {
                    await Frames(1);
                    if (Closed() || shutter.CollisionLayer != 0 || shutter.Visible)
                        throw new InvalidOperationException("Shutter moved into the opening with a visitor inside");
                }
                Verify(!Closed(), "occupied showroom did not close or intrude");
                await Walk(Key.S, () => Along() > 1.48f, 90, "normal exit after closing");
                await Frames(210);
                Verify(Closed(), "empty showroom closed");
                var rail = room.ToLocal(panelContact.GlobalPosition);
                Verify(shutter.CollisionLayer == 1 && Math.Abs(rail.Z - .221f) < .005f
                    && Math.Abs(panelBox.Size.Z - .057f) < .005f && panelBox.Size.Y > 2.45f
                    && Math.Abs(capsule.Radius - StandingRadius) < .002f
                    && Math.Abs(capsule.Height - StandingHeight) < .002f, "closed panel and capsule match the fixture");
                var touchZ = rail.Z + panelBox.Size.Z * .5f + capsule.Radius;
                float startZ = Along(), minClearance = float.PositiveInfinity;
                bool hitPanel = false;
                Press(Key.W, true);
                try
                {
                    for (int i = 0; i < 55; i++)
                    {
                        await Frames(1);
                        VerifyContact();
                        minClearance = Math.Min(minClearance, Along() - touchZ);
                        for (int j = 0; j < _feet.GetSlideCollisionCount(); j++)
                            hitPanel |= _feet.GetSlideCollision(j).GetCollider() == shutter;
                    }
                    Verify(startZ - Along() > .60f && hitPanel && minClearance is >= -.005f and < .025f
                        && Math.Abs(Along() - touchZ) < .025f,
                        $"W reached and stopped at closed shutter, minimum clearance {minClearance:F4} m");
                }
                finally { Press(Key.W, false); }

                AdvanceTo((shopDay.Day + 1) * 1440 + 418);
                await Frames(4);
                Verify(shopDay.Minute is >= 418 and < 420 && Closed(), "closed before opening");
                for (int i = 0; shopDay.Minute < 420 && i < 650; i++) await Frames(1);
                Verify(shopDay.Minute >= 420, "shop clock crossed opening");
                await Frames(110);
                Verify(!Closed(), "showroom reopened from its schedule");
                await Walk(Key.W, () => Along() < -1.1f, 90, "normal entry after opening");
                await Walk(Key.S, () => Along() > .35f, 65, "normal exit after opening");
                GetTree().Quit();
                return;
            }
            Verify(Civic.ClearOfStreets(), "civic plot and approach setbacks");
            Verify(Valley.SacredClearOfStreets(), "sacred plot setbacks and kora clearance");
            Verify(_valley.CheckBuildings(), "district coverage and 100 built frontages");
            if (OS.GetEnvironment("EVEREST_KTM_SHECHEN") == "1")
            {
                await Frames(1);
                Verify(PrepareStairWalk(), "Shechen visitor");
                await CheckShechen();
                GD.Print("KTM ARCH SHECHEN COMPLETE");
                GetTree().Quit();
                return;
            }
            if (OS.GetEnvironment("EVEREST_KTM_GURU") == "1")
            {
                Verify(CheckDharma(GetNode<Node3D>("Boudhanath")), "original Dharma placement over the Guru entrance");
                await CheckGuru(Frames, DisplayServer.GetName() == "headless" ? null : SaveView, Verify);
                GetTree().Quit();
                return;
            }
            if (OS.GetEnvironment("EVEREST_KTM_ARCHITECTURE") == "1")
            {
                var viewport = GetViewport();
                Open(Page.Play);
                viewport.Disable3D = true;
                Verify(PrepareStairWalk(), "review visitor");
                Collected = true;
                Toast = 0;
                var pin911 = Streets.ShechenGate;
                void Tap(Key key)
                {
                    using var input = new InputEventKey { Pressed = true, Keycode = key, PhysicalKeycode = key };
                    viewport.PushInput(input, true);
                    input.Pressed = false;
                    viewport.PushInput(input, true);
                }
                void ClickRow(int row)
                {
                    var testScreen = viewport.GetVisibleRect().Size;
                    var scale = Math.Min(testScreen.X / 1100, testScreen.Y / 720);
                    using var click = new InputEventMouseButton { Position = new Vector2(170, 192 + (row - .5f) * 414 / 19) * scale,
                        ButtonIndex = MouseButton.Left, Pressed = true };
                    viewport.PushInput(click, true);
                    click.Pressed = false;
                    viewport.PushInput(click, true);
                }
                async Task Frame() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                async Task SizeAt(int width, int height)
                {
                    GetWindow().Size = new(width,height);
                    for (int i = 0; i < 6; i++) await Frame();
                    Verify(viewport.GetVisibleRect().Size == new Vector2(width,height), $"canvas {width}x{height} {viewport.GetVisibleRect()}");
                }
                Stand(Streets.Stupa + Streets.P(0,-BoudhaPlan.Kora),0);
                await Frames(32);
                await SizeAt(1280,720);
                Tap(Key.M);
                await Capture("before");
                Tap(Key.Up);
                Verify(Panel == Page.Map && Selection == 18, "up selects row 19");
                await Capture("selected");
                Verify(Selection == 18, $"row after redraw {Selection+1}");
                Engine.TimeScale = 1.0 / 6;
                Tap(Key.Enter);
                Verify(Panel == Page.Play && Target == 18 && Route[^1] == pin911, "enter applies Shechen from Boudha");
                for (int i=0;i<13;i++)
                {
                    await Frame();
                    using var draw = viewport.GetTexture().GetImage();
                    using var cut = draw.GetRegion(new Rect2I(20,420,230,260));
                    SaveView($"accent-{i:D2}",cut);
                    GD.Print($"KTM ARCH MAP sample={i} accent={RouteAccent:F4} target={Target} final={Route[^1]}");
                }
                Engine.TimeScale = 1;
                Verify(RouteAccent == 0, "settled on segment");
                Tap(Key.M);
                await Capture("reopen");
                void Hover(float y)
                {
                    using var mouse = new InputEventMouseMotion { Position = new Vector2(180,y), Relative = new Vector2(0,12) };
                    viewport.PushInput(mouse, true);
                }
                Hover(215);
                Hover(267);
                Verify(Selection == 3, $"moving mouse can select Durbar (row {Selection+1})");
                ClickRow(1);
                Verify(Panel == Page.Play && Target == 0, "click first toggles target");
                await SizeAt(960,720);
                Tap(Key.M);
                Tap(Key.Up);
                await Capture("narrow");
                Tap(Key.Down);
                Verify(Selection == 0, "keyboard moves to first destination before mouse click");
                ClickRow(19);
                Verify(Panel == Page.Play && Target == 18 && Route[^1] == pin911, "click last at 4:3");
                Stand(Shechen.Site.Point(0,-13),0);
                await Frames(25);
                Tap(Key.M);
                await SizeAt(1008,432);
                await Capture("wide-hall");
                Tap(Key.Escape);
                Stand(Streets.Car+Streets.P(3,0),0);
                await Frames(21);
                Tap(Key.M);
                await Capture("wide");
                Tap(Key.Down);
                Verify(Selection == 0, "wide keyboard moves to first before mouse click");
                ClickRow(19);
                Verify(Panel == Page.Play && Target == 18 && Route[^1] == pin911, "click last at 21:9");
                await SizeAt(1280,720);
                Vehicle.Driving = true;
                _driverView = true;
                await Frames(22);
                Tap(Key.M);
                await Capture("driver");
                ClickRow(19);
                Verify(Driving && Panel == Page.Play && Route[^1] == pin911, "driver HUD route");
                await Capture("dashboard");
                Vehicle.Driving = false;
                Stand(Shechen.Site.World(ShechenPlan.Approach[^4]),0);
                await Frames(24);
                await Capture("final-lane");
                GD.Print("KTM ARCH MAP COMPLETE");
                await SizeAt(960,540);
                viewport.Disable3D = false;
                Target = 0;
                Collected = false;
                ReturnToArrivals();
            }
            if (OS.GetEnvironment("EVEREST_KTM_ARCHITECTURE") == "1") { await CheckArchitecture(); return; }
            if (OS.GetEnvironment("EVEREST_KTM_FACES") == "1") await Portraits();
            var signs = GD.Load<Texture2D>("res://textures/kt_signs.svg");
            Verify(signs.GetWidth() == 4096 && signs.GetHeight() == 2048, "shop artwork imported");
            await Capture("arrival");
            // Deliver to this node only. Closing the root window would end the probe.
            if (OS.GetEnvironment("EVEREST_KTM_CURSOR") == "1")
            {
                Verify(Input.MouseMode == Input.MouseModeEnum.Captured, "city captures pointer");
                Notification((int)NotificationApplicationFocusOut);
                Verify(Input.MouseMode == Input.MouseModeEnum.Visible, "focus releases pointer");
                Open(Page.Play);
                Verify(Input.MouseMode == Input.MouseModeEnum.Captured, "resume captures pointer");
                Notification((int)NotificationWMCloseRequest);
                Verify(Input.MouseMode == Input.MouseModeEnum.Visible, "close releases pointer");
                Open(Page.Play);
            }
            Verify(!Trip.Cleared && !_valley.GateDoor.IsQueuedForDeletion(), "passport required");
            Stand(Streets.P(677.55f, 150.5f), 1.06f);
            await Capture("counter");
            Verify(_feet.TestMove(_feet.Transform, Vector3.Left * 3), "lane blocked before clearance");
            await CheckPassport(Frames, Capture, Verify);
            await Frames(4);
            Verify(Trip.Cleared && !IsInstanceValid(_valley.GateDoor), "lane opens");
            Stand(Streets.P(677.55f, 150.84f), Mathf.Pi / 2);
            Verify(!_feet.TestMove(_feet.Transform, Vector3.Left * 8), "passable lane after clearance");
            Stand(Streets.P(653, 150), 2.1f);
            await Capture("pickup");
            await CheckLuggage(Frames, Verify);
            Interact();
            await AwayFromDoor(Frames);
            Verify(Driving, "enter vehicle");
            await Frames(45);
            Vehicle.CheckKey = Key.W;
            await Frames(80);
            await Capture("cockpit");
            Verify(Vehicle.ToLocal(_case.World.Origin).DistanceTo(Stored) < .003f, "case rides with chassis");
            using var cameraKey = new InputEventKey { Pressed = true, Keycode = Key.C };
            Handle(cameraKey);
            Verify(!_driverView, "switch to chase camera");
            await Frames(81);
            await Capture("drive");
            Verify(Vehicle.Speed > 7 && Vehicle.Position.X < 639, "acceleration on suspension");
            Interact();
            Verify(Driving, "moving vehicle stays occupied");
            Vehicle.CheckKey = Key.D;
            var before = Vehicle.Rotation.Y;
            await Frames(13);
            Verify(Vehicle.Rotation.Y < before - .008f, "steer right");
            Vehicle.CheckKey = Key.S;
            for (int i = 0; i < 165 && Vehicle.Speed > .6f; i++) await Frames(1);
            Vehicle.CheckKey = Key.None;
            await Frames(35);
            GD.Print($"KTM braking {Vehicle.Speed} at {Vehicle.Position}");
            Interact();
            await AwayFromDoor(Frames);
            Verify(!Driving && _outsideView, "brake and exit");
            Handle(cameraKey);
            Verify(!_driverView, "walking cannot toggle vehicle camera");
            foreach (var shop in Streets.Shops)
            {
                var name = shop.Name.Split(' ')[0];
                var room = GetNode<Node3D>($"ShopRoom{Array.IndexOf(Streets.Shops, shop)}");
                Verify(room.Call("sign_slot").AsInt32() == 32 + Array.IndexOf(Streets.Shops, shop),
                    "matching shop identity " + shop.Name);
                var basis = new Basis(Vector3.Up, shop.Yaw);
                var door = shop.Door + Vector3.Up * _valley.Grade.Height(shop.Inside);
                Vector3 At(float x, float y, float z) => door + basis * new Vector3(x, y, z);
                Toast = 0;
                Stand(shop.Door + basis.Z * 7, shop.Yaw);
                await Capture(name);
                Verify(room.GlobalPosition.DistanceTo(door) < .01f && room.GlobalBasis.Z.Dot(basis.Z) > .999f,
                    "aligned shop " + shop.Name);

                // Sweep the actual walking capsule in both directions. Keep pedestrians on
                // the pavement out of this static geometry test. The Linux probe walks it.
                var outside = new Transform3D(Basis.Identity, At(0, .08f, .4f));
                var inside = new Transform3D(Basis.Identity, At(0, .08f, -4.8f));
                Verify(!_feet.TestMove(outside, inside.Origin - outside.Origin), "clear entrance " + shop.Name);
                Verify(!_feet.TestMove(inside, outside.Origin - inside.Origin), "clear exit " + shop.Name);
                Verify(_feet.TestMove(inside, -basis.Z * .6f), "solid counter " + shop.Name);

                Stand(shop.Door - basis.Z * .56f, shop.Yaw);
                _pitch = -.14f;
                using var aisle = await View();
                var fittings = room.GetNode<Node3D>("Fittings");
                int pieces = fittings.FindChildren("*", "MultiMeshInstance3D", true, false)
                    .OfType<MultiMeshInstance3D>().Where(m => m.IsVisibleInTree()).Sum(m => m.Multimesh.InstanceCount);
                Verify(pieces > 0, $"visible shop fittings {shop.Name} pieces={pieces}");
                Verify(room.FindChildren("*", "OmniLight3D", true, false).OfType<OmniLight3D>()
                    .Count(light => light.IsVisibleInTree() && light.LightEnergy > 0) == 1, "shop light " + shop.Name);

                // Look across the open side aisle from the player's eye height.
                // The boot bench is on the right, the return rack and grain steps on the left.
                int workSide = shop == Streets.Shops[0] ? 1 : -1;
                Stand(shop.Door + basis * new Vector3(workSide * .99f, 0, -3.37f),
                    shop.Yaw - workSide * Mathf.Pi * .5f);
                _pitch = -.18f;
                using var workBay = await View();

                Stand(shop.Door + basis * new Vector3(1, .01f, -4.88f), shop.Yaw);
                using var seller = await View();
                // Keep the first two views in place and append the work bay at full size.
                var size = seller.GetSize();
                using var sheet = Image.CreateEmpty(size.X, size.Y * 3, false, seller.GetFormat());
                sheet.BlitRect(aisle, new Rect2I(Vector2I.Zero, size), Vector2I.Zero);
                sheet.BlitRect(seller, new Rect2I(Vector2I.Zero, size), new Vector2I(0, size.Y));
                sheet.BlitRect(workBay, new Rect2I(Vector2I.Zero, size), new Vector2I(0, size.Y * 2));
                SaveView("seller" + name, sheet);
                await Frames(4);
                var space = GetWorld3D().DirectSpaceState;
                foreach (int side in new[] { -1, 1 })
                {
                    var pane = PhysicsRayQueryParameters3D.Create(At(side * 2.8f, 1.5f, .5f), At(side * 2.8f, 1.5f, -.5f), 1);
                    Verify(space.IntersectRay(pane).Count != 0, $"solid window {side} {shop.Name}");
                }
                var head = At(1.02f, 1.5f, -6.66f);
                var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(_camera.GlobalPosition, head, 1 | 16));
                Verify(_camera.IsPositionInFrustum(head) && hit.Count != 0
                    && hit["collider"].AsGodotObject() is CharacterBody3D keeper && keeper.IsVisibleInTree() && _life.Drawn(keeper),
                    "keeper in view " + shop.Name);
                Interact();
                Verify(Panel == Page.Checkout && Shop == shop, "browse " + shop.Name);
                Select();
                Open(Page.Play);
            }
            Verify(Arrival.Load(SaveFolder).Cash == 3400, "saved receipts");
            Stand(Streets.P(-469, -272), 0);
            Toast = 0;
            await Frames(24);
            ulong start = Time.GetTicksUsec();
            for (int i = 0; i < 120; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GD.Print($"KTM Thamel 120 frames {120000000d / (Time.GetTicksUsec() - start):F1} FPS, viewport {GetViewport().GetVisibleRect().Size}");
            // Keep the original street view, a reverse angle on the blades and a close
            // look at the three market boards together, like the shop views above.
            using (var street = await View())
            {
                var size = street.GetSize();
                using var review = Image.CreateEmpty(size.X, 3 * size.Y, false, street.GetFormat());
                review.BlitRect(street, new Rect2I(Vector2I.Zero, size), Vector2I.Zero);
                Stand(Streets.P(-468, -303), Mathf.Pi - .38f);
                _pitch = .23f;
                using var reverse = await View();
                review.BlitRect(reverse, new Rect2I(Vector2I.Zero, size), new Vector2I(0, size.Y));
                var market = _valley.Fronts.Single(f => f.Sign == "दाल र चामल");
                Stand(market.Wall + market.Normal * 5, Mathf.Atan2(market.Normal.X, market.Normal.Z));
                _pitch = .14f;
                using var bays = await View();
                review.BlitRect(bays, new Rect2I(Vector2I.Zero, size), new Vector2I(0, 2 * size.Y));
                SaveView("thamel", review);
            }
            Stand(Streets.P(-469, -272), 0);
            void MapKey(Key code)
            {
                using var key = new InputEventKey { Pressed = true, Keycode = code };
                _hud._Input(key);
            }
            var gateTurn = Shechen.Site.Point(0, ShechenPlan.StreetGate);
            MapKey(Key.M);
            MapKey(Key.Up);
            var screen = GetViewport().GetVisibleRect().Size;
            using (var restored = new InputEventMouseMotion { Position = new Vector2(160, 270) * Math.Min(screen.X / 1100, screen.Y / 720) })
                _hud._Input(restored);
            Verify(Panel == Page.Map && Streets.Places[Selection].Point == gateTurn, "select Shechen on the map");
            using (var map = await View())
            {
                MapKey(Key.Enter);
                await Frames(2);
                Verify(Panel == Page.Play && Collected && Route[^1] == gateTurn && RouteAccent is > 0 and < 1,
                    "accept Shechen route and accent the first segment");
                await Frames(10);
                Verify(RouteAccent == 0 && Route[^1] == gateTurn, "settle the route within 180 ms");
                MapKey(Key.M);
                Verify(Selection == Target && Streets.Places[Target].Point == gateTurn, "remember Shechen selection");
                MapKey(Key.Escape);
                var corner = Shechen.Site.World(ShechenPlan.Approach[^4]);
                var along = corner.DirectionTo(gateTurn);
                Stand(corner, Mathf.Atan2(-along.X, -along.Z));
                await Frames(24);
                Verify(Route[0].DistanceTo(corner) < 1 && Route[^1] == gateTurn, "guide down the final Shechen lane");
                using var approach = await View();
                var size = map.GetSize();
                using var sheet = Image.CreateEmpty(size.X, 2 * size.Y, false, map.GetFormat());
                sheet.BlitRect(map, new Rect2I(Vector2I.Zero, size), Vector2I.Zero);
                sheet.BlitRect(approach, new Rect2I(Vector2I.Zero, size), new Vector2I(0, size.Y));
                SaveView("map", sheet);
            }
            Stand(Streets.Stupa + Streets.P(0, 55), 0);
            _pitch = .36f;
            await Capture("boudha");
            var shrine = FindChild("Boudhanath", true, false);
            Verify(CheckDharma(shrine), "one Dharma wheel and deer above the northern monastery entrance at every distance");
            var gate = shrine.GetChildren().OfType<Label3D>().ToArray();
            foreach (var (language, side) in new[] { ("ne", 1), ("en", -1) })
            {
                var words = gate.Where(label => label.Language == language).ToArray();
                Verify(words.Length == 3 && words.All(label =>
                {
                    var box = label.Transform * label.GetAabb();
                    var centre = box.GetCenter();
                    return label.Basis.Z.Z < -.99f && Math.Abs(centre.Z + BoudhaPlan.Wall + .195f) < .005f &&
                        Math.Abs(centre.X - side * 2.428f) + box.Size.X / 2 < .37f && box.Size.X > 0 &&
                        box.Position.Y > .92f && box.End.Y < 1.92f;
                }), $"Boudhanath {language} lettering fits the outward face of its gatepost");
            }
            Stand(Streets.Durbar + Streets.P(0, 14), .32f);
            _pitch = .24f;
            await Capture("durbar");
            foreach (var destination in Streets.Places)
                Verify(Streets.Guide(Streets.Car, destination.Point).Length > 2, destination.Name);
            Verify(CheckStreetSupport(), "street relief and suspension support");
            async Task Slope(string name, Vector3 from, Vector3 to, float station)
            {
                var direction = from.DirectionTo(to);
                Stand(from + direction * station, Mathf.Atan2(-direction.X, -direction.Z));
                _pitch = -.08f;
                await Frames(15);
                Verify(_feet.IsOnFloor(), $"standing on {name}");
                await Capture(name);
            }
            await Slope("descent", Streets.Airport, Streets.Gate, 52);
            await Slope("terrace", Streets.Bridge, Streets.Gaushala, 38);
            await Slope("oldtown", Streets.Ratna, Streets.Ason, 18);
            // The camera is normally driven from the feet, including on the bank.
            // Check the visible surface against actual layer-2 support beyond town.
            var terrain = _valley.Terrain;
            foreach (var p in new[] { Streets.P(758, 150), Streets.P(959, 139), Streets.P(961, 139),
                Streets.P(126, -735), Streets.P(126, -737), Streets.P(1050, 130), Streets.P(-1260, -160),
                Streets.P(280, -1980), Streets.P(-1600, 2050), Streets.P(2000, 2180) })
            {
                var ray = PhysicsRayQueryParameters3D.Create(p + Vector3.Up * 700, p + Vector3.Down * 30, 2);
                var hit = RoadGrade.Contact(GetWorld3D().DirectSpaceState, ray);
                Verify(hit.Count > 0 && Math.Abs(hit["position"].AsVector3().Y -
                    terrain.Sample(p.X, p.Z).Height) < .06f, $"valley support {p}");
            }
            Verify(!terrain.Clear(676, 150, 1) && !terrain.Clear(-611, 58, 1)
                && !terrain.Clear(619, -400, 1) && !terrain.Clear(-469, -260, 1), "landmark planting exclusions");
            Verify(terrain.Sample(477, -90).Bank < 0 && terrain.Sample(490, -90).Bank > 0, "Bagmati banks");
            // The former hard cutoff at the tributary head created a 25 m rise in
            // one grid cell. Also check the chase lens at both reported pitches.
            float west = terrain.Sample(-1904, 752).Height, east = terrain.Sample(-1888, 752).Height;
            Verify(Math.Abs(west - east) < 12, "continuous headwater slope");
            var focus = new Vector3(-1891, terrain.Sample(-1891, 755).Height + 1.8f, 755);
            foreach (float pitch in new[] { 0f, .2f })
            {
                var lens = ChasePosition(focus, new(6.41f, 1.71f - pitch * 6, 0));
                Verify(lens.Y > terrain.Sample(lens.X, lens.Z).Height, "chase lens above bank");
            }

            // Reproduce a 59 degree bank on the first side, with a clear fallback.
            // A fixed test slope keeps the case even when the real stream moves.
            var origin = Streets.P(704, 150);
            origin.Y = _valley.Grade.Height(origin) + .67f;
            var slope = new StaticBody3D { CollisionLayer = 2, Position = origin + Vector3.Right * 1.65f };
            slope.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(5, .15f, 5) },
                Rotation = Vector3.Back * Mathf.DegToRad(59) });
            AddChild(slope);
            await Frames(3);
            var exit = FindFooting(origin, Vector3.Right);
            Verify(exit.HasValue && Math.Abs(exit.Value.X - (origin.X - 1.65f)) < .01f, "exit across from steep ground");
            var chase = ChasePosition(origin + Vector3.Up * 1.13f, new(6.41f, .51f, 0));
            Verify(chase.X > origin.X && chase.X < slope.Position.X + 1, "chase lens stops before steep ground");
            slope.QueueFree();
            Stand(Streets.P(477, 29.35f), 0);
            _pitch = .12f;
            await Capture("bagmati");
            Stand(Streets.P(758, 150), -.19f);
            _pitch = .13f;
            await Capture("rim");
            Verify(_feet.IsOnFloor() && Math.Abs(Player.Y - _valley.Grade.Height(Player)) < .12f &&
                CityRelief.Embankment(Player.X, Player.Z) > 2.6f, "east embankment walkable");
            var sky = _valley.Sky;
            var day = _valley.Day;
            using var weatherKey = new InputEventKey { Pressed = true, Keycode = Key.F7 };
            using var timeKey = new InputEventKey { Pressed = true, Keycode = Key.F8 };
            Handle(weatherKey);
            day.Advance(3.5f);
            sky.Step(.2f);
            Verify(day.Monsoon && day.MonsoonCloud is > .4f and < .6f, "monsoon builds gradually");
            day.Advance(3.5f);
            sky.Step(.2f);
            Verify(sky.Cloud == 1 && day.Rain == 1, "monsoon on");
            await Capture("monsoon");
            var drops = GetNode<MultiMeshInstance3D>("StreetRain").Multimesh;
            Verify(drops.VisibleInstanceCount > 0 && !GetNode<Node3D>("Himalaya").Visible, "rain and cloud agree");
            Handle(weatherKey);
            day.Advance(7);
            float previousHour = sky.Hour;
            Handle(timeKey);
            sky.Step(.2f);
            Verify(Math.Abs(sky.Hour - previousHour - 3) < .001f && !day.Rush, "street and sky clock");
            Verify(!day.Monsoon && sky.Cloud == 0, "monsoon off");
            int date = day.Day;
            day.Advance((float)((24 - day.LocalHour) * 300 + .25));
            sky.Step(.2f);
            Verify(sky.Hour < 1 && day.Day == date + 1, "midnight rollover");
            await Capture("night");
            day.SkipHours(8);
            sky.Step(.2f);
            var view = new Camera3D { Far = _camera.Far, Fov = 52 };
            AddChild(view);
            view.MakeCurrent();
            _hud.Visible = false;
            view.Position = new(1160, 115, 370);
            view.LookAt(new(330, 55, -1240));
            await Capture("valley");
            view.Position = new(-1280, 71, 360);
            view.LookAt(new(-1140, 8, 24));
            await Capture("terraces");
            _camera.MakeCurrent();
            view.QueueFree();
            _hud.Visible = true;
            // Exercise the same articulated birds at their normal simulation rate.
            // A minute and a half covers all three feeding approaches and kite turns.
            CheckBirds();
            GD.Print("KTM CHECK COMPLETE");
            if (OS.GetEnvironment("EVEREST_KTM_MENU") == "1")
            {
                Open(Page.Pause);
                Selection = 1;
                Select();
                return;
            }
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }

    // Also called by the isolated real-time physics check.
    public bool CheckStreetSupport()
    {
        // Compare both wheel paths and the walks with the physical surface on every link.
        var space = GetWorld3D().DirectSpaceState;
        float error = 0, low = 0, high = 0, steepest = 0;
        int samples = 0;
        foreach (var road in Streets.Roads)
        {
            var side = road.Dir.Cross(Vector3.Up);
            foreach (float offset in new[] { -road.Width / 2 - .92f, -2f, 0, 2f, road.Width / 2 + .92f })
            {
                float last = 0;
                for (int i = 0; i <= road.Length; i++)
                {
                    var point = road.A + road.Dir * i + side * offset;
                    float level = _valley.Grade.Height(point);
                    var hit = RoadGrade.Contact(space, PhysicsRayQueryParameters3D.Create(
                        point + Vector3.Up * 30, point - Vector3.Up * 30, 2));
                    if (hit.Count == 0) throw new InvalidOperationException($"Street gap at {point}");
                    float separation = Math.Abs(hit["position"].AsVector3().Y - level);
                    if (separation >= .002f && separation > error)
                        GD.Print($"KTM support mismatch at {point} offset={offset} height={level:F5} hit={hit["position"].AsVector3()}");
                    error = Math.Max(error, separation);
                    if (i > 0 && Math.Abs(offset) <= 2) steepest = Math.Max(steepest, Math.Abs(level - last));
                    last = level;
                    low = Math.Min(low, level);
                    high = Math.Max(high, level);
                    samples++;
                }
            }
        }
        GD.Print($"KTM streets samples={samples} levels={low:F2}..{high:F2} m max grade={100 * steepest:F2}% support error={error:F5} m");
        return high - low > 8 && steepest < .121f && error < .002f;
    }

    // Route the actual desk confirmations through CityHud, including while
    // paused. All saves belong to this debug run's isolated output folder.
    private async Task CheckPassport(Func<int, Task> frames, Func<string, Task> capture, Action<bool, string> verify)
    {
        if (!_checking || _checkFolder is null) throw new InvalidOperationException("Missing isolated save folder");
        string folder = _checkFolder;
        void Press(Key key)
        {
            using var input = new InputEventKey { Pressed = true, Keycode = key };
            GetViewport().PushInput(input, true);
        }
        int Visit() => _hud.GetNode<Control>("Passport").GetMeta("passport_visit", -1).AsInt32();
        bool Closed() => !Trip.Cleared && IsInstanceValid(_valley.GateDoor) && !_valley.GateDoor.IsQueuedForDeletion();
        async Task Run(Key key, string name)
        {
            Press(Key.E);
            verify(Panel == Page.Passport && !_hud.PresentingPassport, "passport interaction");
            Press(key);
            var position = Player;
            Press(Key.Enter);
            verify(_hud.PresentingPassport && GetTree().Paused && Closed(), "one passport check");
            verify(Visit() == (key == Key.Enter ? 2 : 1), "one take per confirmation");
            if (key == Key.Enter)
            {
                // Capture waits five physics ticks and the end of the render.
                // Keep each still inside its shot at 12, 20 and 60 draws per second.
                await frames(70);
                await capture("passport-draw");
                await frames(104);
                await capture("passport-offer");
                await frames(109);
                await capture("passport-open");
                await frames(38);
                await capture("passport-look");
                await frames(88);
                await capture("passport-reader");
                await frames(58);
            }
            else await frames(468);
            verify(_hud.PresentingPassport && Player == position && Closed(), "lane closed during scan");
            await capture(name);
            var view = _hud.FindChildren("*", "SubViewport", true, false).OfType<SubViewport>().First(v => v.OwnWorld3D);
            using var picture = view.GetTexture().GetImage();
            var colors = new System.Collections.Generic.HashSet<Color>();
            for (int y = 0; y < picture.GetHeight(); y += 19)
                for (int x = 0; x < picture.GetWidth(); x += 19)
                    colors.Add(picture.GetPixel(x, y));
            verify(colors.Count >= 8, "passport scan viewport rendered");
            await frames(key == Key.Enter ? 128 : 158);
            verify(_hud.PresentingPassport && Closed(), "lane closed through handback");
            if (key == Key.Enter)
            {
                await capture("passport-return");
                await frames(130);
                await capture("passport-stow");
                verify(Closed(), "lane closed through stow");
                await frames(80);
            }
            else await frames(212);
            verify(!_hud.PresentingPassport && Panel == Page.Play && !GetTree().Paused, "passport returns to play");
        }

        Press(Key.E);
        Press(Key.KpEnter);
        verify(_hud.PresentingPassport && Visit() == 0, "keypad starts passport");
        await frames(8);
        // Keep this inside the physics tick to exercise idle-only resume.
        Press(Key.Escape);
        verify(GetTree().Paused && Closed(), "passport cancel cannot resume during physics");
        await frames(7);
        verify(Panel == Page.Play && !GetTree().Paused && !_hud.PresentingPassport && Closed(), "passport canceled");

        // A freshly created regular file cannot also be a save directory.
        // Restore the probe path even if a presentation assertion fails.
        string occupied = Path.Combine(_probe, Path.GetRandomFileName());
        File.Open(occupied, FileMode.CreateNew, System.IO.FileAccess.Write).Dispose();
        try
        {
            _checkFolder = occupied;
            await Run(Key.E, "passport-retry");
            verify(Closed() && Notice == "Could not save your clearance. Try again.", "save failure keeps gate shut");
        }
        finally
        {
            _checkFolder = folder;
            File.Delete(occupied);
        }
        await Run(Key.Enter, "passport-scan");
        verify(Trip.Cleared && Arrival.Load(SaveFolder).Cleared && Notice.StartsWith("Passport returned.", StringComparison.Ordinal),
            "returned passport and persisted clearance");
    }

    // Render each actual skinned mesh in the same light. This catches import, rigging,
    // transparency and texture regressions even for people missed on a walk through town.
    private async Task Portraits()
    {
        const int size = 196;
        var viewport = new SubViewport
        {
            Size = new(size, size),
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Msaa3D = Viewport.Msaa.Msaa2X
        };
        AddChild(viewport);
        var camera = new Camera3D
        {
            Current = true,
            Fov = 27,
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new("22303b"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new("e8ecff"),
                AmbientLightEnergy = .47f
            }
        };
        viewport.AddChild(camera);
        viewport.AddChild(new DirectionalLight3D { RotationDegrees = new(-31, -39, 0), LightEnergy = 1.45f, LightColor = new("ffe5cd") });
        viewport.AddChild(new DirectionalLight3D { RotationDegrees = new(-23, 136, 0), LightEnergy = 2.1f });
        using var sheet = Image.CreateEmpty(size * 8, size * ((_life.Cast.Count + 7) / 8), false, Image.Format.Rgba8);
        int i = 0;
        foreach (var scene in _life.Cast)
        {
            var actor = scene.Instantiate<Node3D>();
            viewport.AddChild(actor);
            actor.Rotation = Vector3.Up * .18f;
            var motion = (AnimationPlayer)actor.FindChild("AnimationPlayer", true, false);
            motion.Play(motion.GetAnimationList().First(n => n != "RESET"));
            motion.Pause();
            motion.Seek(motion.CurrentAnimationLength, true);
            var rig = (Skeleton3D)actor.FindChildren("*", "Skeleton3D", true, false)[0];
            _ = new Face(actor, Streets.P(i, 4));
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var eye = rig.ToGlobal(rig.GetBoneGlobalPose(rig.FindBone("Bip01 LEye")).Origin);
            camera.Position = new(0, eye.Y - .029f, eye.Z + .945f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = viewport.GetTexture().GetImage();
            frame.Convert(Image.Format.Rgba8);
            sheet.BlitRect(frame, new Rect2I(0, 0, size, size), new(i % 8 * size, i / 8 * size));
            actor.Free();
            i++;
        }
        GD.Print($"KTM portraits {i} {sheet.SavePng(Path.Combine(_probe, "cast.png"))}");
        viewport.QueueFree();
    }
}
