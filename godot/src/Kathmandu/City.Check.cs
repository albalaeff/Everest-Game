using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Everest.Core.Kathmandu;

namespace Everest.Kathmandu;

public partial class City
{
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
            if (OS.GetEnvironment("EVEREST_KTM_FACES") == "1") await Portraits();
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
            Interact();
            Verify(Panel == Page.Passport, "passport interaction");
            Select();
            await Frames(4);
            Verify(Trip.Cleared && !IsInstanceValid(_valley.GateDoor), "lane opens");
            Stand(Streets.P(677.55f, 150.84f), Mathf.Pi / 2);
            Verify(!_feet.TestMove(_feet.Transform, Vector3.Left * 8), "passable lane after clearance");
            Stand(Streets.P(653, 150), 2.1f);
            await Capture("pickup");
            Stand(Streets.Car + Vector3.Right * 2.7f, Mathf.Pi / 2);
            Interact();
            Verify(Driving, "enter vehicle");
            await Frames(45);
            Vehicle.CheckKey = Key.W;
            await Frames(80);
            await Capture("cockpit");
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
            Verify(!Driving, "brake and exit");
            Handle(cameraKey);
            Verify(!_driverView, "walking cannot toggle vehicle camera");
            foreach (var shop in Streets.Shops)
            {
                var name = shop.Name.Split(' ')[0];
                var room = GetNode<Node3D>($"ShopRoom{Array.IndexOf(Streets.Shops, shop)}");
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

                Stand(shop.Door + basis * new Vector3(1, .01f, -4.88f), shop.Yaw);
                using var seller = await View();
                // Both full-size camera views travel in the existing per-shop review image.
                var size = seller.GetSize();
                using var sheet = Image.CreateEmpty(size.X, size.Y * 2, false, seller.GetFormat());
                sheet.BlitRect(aisle, new Rect2I(Vector2I.Zero, size), Vector2I.Zero);
                sheet.BlitRect(seller, new Rect2I(Vector2I.Zero, size), new Vector2I(0, size.Y));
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
                    && hit["collider"].AsGodotObject() is CharacterBody3D keeper && keeper.IsVisibleInTree()
                    && keeper.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Any(m => m.IsVisibleInTree()),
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
            await Capture("thamel");
            Open(Page.Map);
            await Capture("map");
            Open(Page.Play);
            Stand(Streets.Stupa + Streets.P(0, 40), 0);
            _pitch = .36f;
            await Capture("boudha");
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
                    error = Math.Max(error, Math.Abs(hit["position"].AsVector3().Y - level));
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
