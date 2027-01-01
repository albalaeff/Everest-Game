using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;
using Info = Godot.RenderingServer.RenderingInfo;

namespace Everest.Kathmandu;

public partial class City
{
    // Query the actual built collision, independently of camera placement.
    // Use the player's capsule and exclude moving people and traffic.
    private void CheckPublicRoutes()
    {
        var space = GetWorld3D().DirectSpaceState;
        var player = _feet.GetChild<CollisionShape3D>(0);
        using var shape = new PhysicsShapeQueryParameters3D { Shape = player.Shape, CollisionMask = 1 };
        var summit = P(-703,-154);
        Vector3 Point(Vector3 p, string route, bool hill = false)
        {
            p.Y = _valley.Grade.Height(p);
            if (hill)
            {
                using var ray = PhysicsRayQueryParameters3D.Create(p + Vector3.Up*11, p - Vector3.Up, 3);
                var contact = RoadGrade.Contact(space,ray);
                if (contact.Count == 0 || contact["normal"].AsVector3().Y < Mathf.Cos(_feet.FloorMaxAngle))
                    throw new InvalidOperationException($"Missing or steep support on {route} at {p}");
                p = contact["position"].AsVector3();
                if ((p with { Y=0 }).DistanceTo(summit) < 14 &&
                    Math.Abs(p.Y - _valley.Grade.Height(summit) - 8.5f) > .02f)
                    throw new InvalidOperationException($"Missing hill surface on {route} at {p}");
            }
            var centre = p + player.Position + Vector3.Up*.08f;
            shape.Transform = new(Basis.Identity,centre);
            shape.Motion = Vector3.Zero;
            if (space.IntersectShape(shape,1).Count != 0)
                throw new InvalidOperationException($"Blocked {route} at {p}");
            return centre;
        }
        void Path(string route, int segments, Func<int,Vector3> position, bool hill)
        {
            var a = Point(position(0),route,hill);
            for (int i = 1; i <= segments; i++)
            {
                var b = Point(position(i),route,hill);
                shape.Transform = new(Basis.Identity,a);
                shape.Motion = b-a;
                if (space.CastMotion(shape)[0] < .999f)
                    throw new InvalidOperationException($"Obstructed {route} between {a} and {b}");
                a = b;
            }
        }
        foreach (var (name,point) in Places)
        {
            var path = Guide(Car,point);
            if (path.Length < 4 || path[1].DistanceTo(Ways.MinBy(r => r.Distance(Car)).Nearest(Car)) > .01f ||
                path[^2].DistanceTo(Ways.MinBy(r => r.Distance(point)).Nearest(point)) > .01f)
                throw new InvalidOperationException($"Disconnected destination {name}");
            for (int i = 2; i < path.Length-1; i++)
                if (!Ways.Any(r => r.Distance(path[i-1]) < .01f && r.Distance(path[i]) < .01f))
                    throw new InvalidOperationException($"Off-road graph link for {name}");
            // The original supply shops and airport have their own interaction checks.
            if (point == Airport || Shops.Any(s => s.Door == point)) continue;
            int steps = Mathf.CeilToInt(path[^2].DistanceTo(point)*2);
            if (steps == 0) Point(point,name);
            else Path(name,steps,i => path[^2].Lerp(point,(float)i/steps),false);
        }
        Path("east stair", 104, i => summit + P(36-i*.25f,0), true);
        Path("hill gallery", 144, i => summit + Vector3.Right.Rotated(Vector3.Up,-i*Mathf.Tau/144)*9.15f,true);
        Path("Boudha ring", 240, i => Stupa + Vector3.Right.Rotated(Vector3.Up,-i*Mathf.Tau/240)*BoudhaPlan.Kora,false);
        // Annapurna faces north. Its lamp table is 4.2 metres out from the
        // sanctuary. Check the actual emission site, including the ground pad.
        var temple = Ason + Asan.Plan.Annapurna;
        var lamps = temple + P(0,-4.2f) + Vector3.Up * (_valley.Grade.Height(temple) + 1);
        float error = _valley.Asan.Smoke.Min(at => at.DistanceTo(lamps));
        var votive = GetNodeOrNull<OmniLight3D>("CourtVotive");
        GD.Print($"KTM ARCH lamp smoke error={error:F3} m courtyard light={votive?.Position}");
        if (error > .1f || votive is null || votive.LightEnergy <= 0 || !votive.Visible)
            throw new InvalidOperationException("Missing court light or misplaced Annapurna smoke");
        GD.Print($"KTM ARCH routes={Places.Length} east_stair=clear hill_gallery=clear boudha_ring=clear");
    }

    // The standalone headless stair script and the rendered survey both
    // start beyond arrivals. Stage the same visit without writing a save.
    public bool PrepareStairWalk()
    {
        if (!OS.IsDebugBuild() || (!_checking && DisplayServer.GetName() != "headless")) return false;
        Trip.Clear();
        Trip.Stow();
        ResetLuggage();
        return Trip.Stowed;
    }

    // Triggered only from CheckCity's isolated debug path. Keep fixed game-metre
    // viewpoints independent of the building generator so the same route can
    // be used on either side of an architecture change.
    private async Task CheckArchitecture()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        if (!PrepareStairWalk()) throw new InvalidOperationException("Stair visit");
        CheckPublicRoutes();
        var day = _valley.Day;
        if (OS.GetEnvironment("EVEREST_KTM_COURT_SOUND") == "1")
        {
            day.SkipHours(4);
            await CheckOldTown(recordCourt: true);
            // Movie Writer mixes once per draw. Let the last playing streams
            // drain after the scene releases them, before closing the recording.
            var tree = GetTree();
            QueueFree();
            for (int i = 0; i < 12; ++i) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            tree.Quit();
            return;
        }
        _hud.Visible = false;
        var lens = new Camera3D { Near = _camera.Near, Far = _camera.Far, Fov = _camera.Fov };
        AddChild(lens);
        lens.MakeCurrent();
        GD.Print($"KTM ARCH adapter={RenderingServer.GetVideoAdapterName()} scale={GetViewport().Scaling3DScale}");

        async Task Draw() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

        async Task Shot(string name, Vector3 p, float yaw, float pitch, float height = 1.65f)
        {
            // The fixed survey lens sits inside the standing traveller, without
            // the walking camera's forward offset. Keep the nearby simulation
            // and restore the model before any player-eye checks.
            bool away = _traveller.Away;
            _traveller.Away = true;
            try { await FixedView(name, p, yaw, pitch, height); }
            finally { _traveller.Away = away; }
        }

        async Task FixedView(string name, Vector3 p, float yaw, float pitch, float height)
        {
            // A fixed lens avoids foot bob and preserves the exact night/outage match.
            _feet.Velocity = Vector3.Zero;
            var ground = p + Vector3.Up * _valley.Grade.Height(p);
            _feet.Position = ground + Vector3.Up * .08f;
            _feet.ResetPhysicsInterpolation();
            lens.Position = ground + Vector3.Up * height;
            lens.Rotation = new(pitch, yaw, 0);
            lens.ResetPhysicsInterpolation();
            await Draw();
            await Draw();
            // Report real elapsed draw intervals separately from the fixed simulation
            // step. Exclude image readback, PNG encoding and the first cut frames.
            ulong start = Time.GetTicksUsec();
            await Draw();
            ulong middle = Time.GetTicksUsec();
            await Draw();
            ulong end = Time.GetTicksUsec();
            if (!lens.Current || _traveller.Visible) throw new InvalidOperationException($"Obstructed survey lens at {name}");
            long calls = (long)RenderingServer.GetRenderingInfo(Info.TotalDrawCallsInFrame);
            long primitives = (long)RenderingServer.GetRenderingInfo(Info.TotalPrimitivesInFrame);
            using var image = GetViewport().GetTexture().GetImage();
            var error = image.SavePng(Path.Combine(_probe, name + ".png"));
            if (error != Error.Ok) throw new IOException($"Could not save {name}: {error}");
            GD.Print($"KTM ARCH view={name} eye={lens.Position} minute={day.Minute} outage={day.Outage} " +
                $"draws={calls} primitives={primitives} wall_ms={(middle - start) / 1000d:F2},{(end - middle) / 1000d:F2}");
        }

        static float Towards(Vector3 from, Vector3 to) => Mathf.Atan2(from.X - to.X, from.Z - to.Z);
        Task StreetView(string name, Vector3 from, Vector3 to, float metres, float turn) =>
            Shot(name, from + from.DirectionTo(to) * metres, Towards(from, to) + turn, .24f);
        Task ThamelView(string name) => StreetView(name, Thamel, North, 26, .12f);

        await Shot("morning", Valley.Market(48,0), Towards(Valley.Market(48,0),Valley.Market(43,-5)), .14f);
        day.SkipHours(4); // 11:30, clear after the first morning shower.
        await ClaySquare(Shot);
        await Shot("square", Durbar + P(-4,53), -.065f, -.64f, 37);
        await Shot("palace", Durbar + P(-7,-12), -1.32f, .22f);
        await Shot("taleju", Durbar + P(-5,-28), -1.55f, .24f);
        await Shot("gate", Durbar + P(4,-17), -Mathf.Pi/2, .22f);
        await Shot("nasal", Durbar + P(14,-17), -Mathf.Pi/2, .37f);
        await Shot("pavilion", Durbar + P(-7,1), 2.48f, .32f);
        await Shot("timber", Durbar + P(-21,7), Mathf.Pi, .26f);
        await Shot("kumari", Durbar + P(19,-1), -2.91f, .26f);
        await Shot("inside-kumari", Durbar + P(22,17), Mathf.Pi, .41f);
        await Shot("makhan", Makhan + P(10,-4), Towards(Makhan, Indra), .15f);
        await Shot("bend", Indra.Lerp(Makhan,.15f), Towards(Makhan, Indra), .12f);
        await Shot("shawls", Valley.Market(48,0), Towards(Valley.Market(48,0),Valley.Market(43,-5)), .14f);
        await Shot("tailor", Valley.Market(28.7f,1), Towards(Ason,Ason-StreetDetail.Across), .24f);
        await Shot("passage", Valley.Market(21.34f,-1), Towards(Ason,Ason+StreetDetail.Across), .1f);
        await Shot("court", Valley.Market(25,18.75f), Towards(Valley.Market(25,18.75f),StreetLife.CourtResident), .09f);
        await Shot("flowers", Valley.Market(16,0), Towards(Valley.Market(16,0),Valley.Market(14,-5)), -.04f);
        await Shot("junction", Valley.Market(10,0), Towards(Indra,Ason), .12f);
        await ThamelView("thamel");
        foreach (var (name, eye, target, high) in _valley.ElevationViews())
        {
            float pitch = Mathf.Atan2(high * .55f - 1.65f, eye.DistanceTo(target));
            await Shot(name, eye, Towards(eye, target), pitch);
        }
        await Shot("basantapur", Durbar + P(0, 14), .14f, .22f);
        await StreetView("asan", Ason, Ratna, 12, -.28f);
        await StreetView("indra", Ason, Durbar, 43, .36f);
        await Shot("boudha", Stupa + P(0, 55), 0, .35f);
        await Shot("boudha-outward", Stupa + P(0, -50), .21f, .22f);
        await Shot("swayambhu", P(-666, -154), Mathf.Pi / 2, .35f);
        await Shot("pashupati", P(493, -113), Mathf.Pi / 2, .18f);
        await Shot("patan", P(-40, 390), Towards(P(-40, 390), P(-55, 412)), .28f);
        await StreetView("bhaktapur", Koteshwor, Baneshwor, 26, -.37f);
        // The villas face their streets. Look back at them from the public side.
        await Shot("lazimpat", P(-292, -316), Towards(P(-292, -316), P(-265, -315)), .19f);
        await Shot("baluwatar", P(-35, -338), Towards(P(-35, -338), P(-49, -318)), .19f);
        await StreetView("baneshwor", Baneshwor, Maitighar, 32, .36f);
        await StreetView("new-road", NewRoad, Durbar, 53, -.33f);
        await StreetView("residential", Maitidevi, Dillibazar, 25, .31f);
        await Shot("singha", P(-90, 80), Towards(P(-90, 80), P(-45, 112)), .15f);
        await Shot("dharahara", P(-332, 147), Towards(P(-332, 147), P(-370, 130)), .5f);
        await Shot("aerial", P(-432, 192), .05f, -.51f, 93);

        // Keep a short continuous frame sequence in addition to the survey.
        // Walk from the landing past the flags with the actual first-person camera.
        _camera.MakeCurrent();
        if (!_traveller.Visible) throw new InvalidOperationException("Traveller missing from landing walk");
        _yaw = Mathf.Pi/2;
        _pitch = .29f;
        _feet.Velocity = Vector3.Zero;
        var hill = P(-703,-154);
        _feet.Position = hill + P(14.2f,0) + Vector3.Up*(_valley.Grade.Height(hill)+8.56f);
        _feet.ResetPhysicsInterpolation();
        await Draw();
        await Draw();
        void Forward(bool down)
        {
            using var key = new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = down };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
        Forward(true);
        try
        {
            for (int i = 0; i < 16; i++)
            {
                await Draw();
                using var frame = GetViewport().GetTexture().GetImage();
                if (frame.SavePng(Path.Combine(_probe,$"landing-{i:D2}.png")) != Error.Ok)
                    throw new IOException("Failed to save landing sequence");
                GD.Print($"KTM ARCH landing={i} position={_feet.Position} floor={_feet.IsOnFloor()}");
            }
        }
        finally { Forward(false); }
        if (!_feet.IsOnFloor() || _feet.Position.X > hill.X+11 || _feet.Position.X < hill.X+9)
            throw new InvalidOperationException($"Landing traversal stopped at {_feet.Position}");
        lens.MakeCurrent();

        await CheckOldTown();
        lens.MakeCurrent();
        day.Advance((float)((19.1 - day.LocalHour) * 300));
        await ThamelView("thamel-night");
        var wick = GetNode<OmniLight3D>("CourtVotive").Position;
        var turn = Valley.Market(22.36f,16.9f);
        await Shot("votive-night", turn, Towards(turn,wick), -.14f);
        await Shot("closed-flowers", Valley.Market(16,0), Towards(Valley.Market(16,0),Valley.Market(14,-5)), -.04f);
        if (day.Outage || day.Daylight > 0) throw new InvalidOperationException("Expected a powered night");
        day.Advance(14 * 5); // 19:20, inside the day-zero outage.
        await ThamelView("thamel-outage");
        if (!day.Outage) throw new InvalidOperationException("Expected the scheduled outage");
        _camera.MakeCurrent();
        lens.QueueFree();
        _hud.Visible = true;
        GD.Print("KTM ARCH COMPLETE");
        GetTree().Quit();
    }
}
