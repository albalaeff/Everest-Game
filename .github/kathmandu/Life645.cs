using Godot;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

// Replaces City.Check.cs in the disposable Windows build only. Move the
// observer once per view. City advances the actors, clock and physics as usual.
public partial class City
{
    private async void CheckCity()
    {
        if (!_checking) return;
        // Match the original eye-level recordings after the shoulder default changed.
        _outsideView = false;

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException(detail);
        }
        void Stand(Vector3 point, Vector3 target)
        {
            _feet.Velocity = Vector3.Zero;
            _feet.Position = point with { Y = _valley.Grade.Height(point) + .1f };
            _yaw = Mathf.Atan2(point.X - target.X, point.Z - target.Z);
            _pitch = -.14f;
            Toast = 0;
        }
        async Task Draw()
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        void Capture(string district, int frame, long ticks)
        {
            // Fixed 10 Hz rendering, six ordinary 60 Hz ticks per image interval.
            Require(Math.Abs(ticks - 6 * frame) <= 1, $"Unexpected pace at {district} {frame} ticks={ticks}");
            using var image = GetViewport().GetTexture().GetImage();
            var path = Path.Combine(_probe, $"{district}-{frame:D3}.jpg");
            if (image.SaveJpg(path, .88f) != Error.Ok) throw new IOException(path);
        }

        try
        {
            Require(Engine.PhysicsTicksPerSecond == 60 && Engine.TimeScale == 1, "Expected 60 Hz at 1x");
            if (DisplayServer.GetName() == "headless")
            {
                await LongWalk();
                await Approach(false);
                GD.Print("LIFE LONG WALK COMPLETE");
                GetTree().Quit();
                return;
            }
            await Draw();
            await Draw();
            if (OS.GetEnvironment("EVEREST_SIGHT") is { Length: > 0 } visit)
            {
                await CrossStreet(visit.EndsWith("-shoulder", StringComparison.Ordinal));
                GD.Print("SIGHT COMPLETE");
                GetTree().Quit();
                return;
            }
            if (Trip.Cleared)
            {
                Require(InTerminal && Player.DistanceTo(P(671.5f, 150)) < .2f, "Wrong return point");
                // Revisit the original curbside sightline after verifying the interior spawn.
                _feet.Position = P(661, 150) + Vector3.Up * .05f;
                await Draw();
                var curb = _life.AtPickup();
                long outside = (long)Engine.GetPhysicsFrames();
                int visible = 0;
                for (int i = 0; i <= 40; i++)
                {
                    if (i > 0) await Draw();
                    var now = _life.AtPickup();
                    Require(now.Length == 4, "Missing pickup group");
                    for (int j = 0; j < now.Length; j++)
                    {
                        Require(Math.Abs(now[j].Z - 150) > 2.8f, "Crossing obstructed");
                        if (_camera.IsPositionInFrustum(now[j] + Vector3.Up) && now[j].DistanceTo(curb[j]) > .65f)
                            visible |= 1 << j;
                    }
                    Capture("pickup", i, (long)Engine.GetPhysicsFrames() - outside);
                }
                GD.Print($"LIFE pickup visibleMask={visible}");
                Require((visible & 3) == 3, "No movement on both sides of the crossing");
                GD.Print("LIFE PICKUP COMPLETE");
                GetTree().Quit();
                return;
            }
            var boarding = _life.Passengers();
            long opened = (long)Engine.GetPhysicsFrames();
            int seen = 0;
            for (int i = 0; i <= 60; i++)
            {
                if (i > 0) await Draw();
                var crowd = _life.Passengers();
                Require(crowd.Length == 8, "Missing arrivals");
                for (int j = 0; j < crowd.Length; j++)
                {
                    var point = crowd[j].At;
                    Require(point.Z is < 147 or > 153 && crowd[j].Grounded, "Lane or floor contact lost");
                    if (boarding[j].At.DistanceTo(point) > .7f && _camera.IsPositionInFrustum(point + Vector3.Up))
                        seen |= 1 << j;
                }
                Capture("arrivals", i, (long)Engine.GetPhysicsFrames() - opened);
            }
            int moved = _life.Passengers().Count(p => p.Metres > .9f);
            GD.Print($"LIFE arrivals moved={moved} visibleMask={seen}");
            Require(moved == 8 && (seen & 17) == 17, "The opening view is still static");
            Trip.Clear();
            _valley.GateDoor.QueueFree();
            // Beside the path, looking the way they go.
            Stand(Stupa + P(-2, BoudhaPlan.Kora + 4.5f), Stupa + P(-17, BoudhaPlan.Kora - 3));
            await Draw();
            var start = (long)Engine.GetPhysicsFrames();
            // Whoever walks round goes on clockwise, without a leap. Some come, some stop at the wheels or a shop, and some go home.
            var last = Rounding();
            var gone = new Dictionary<Soul, float>();
            for (int i = 0; i <= 40; i++)
            {
                if (i > 0) await Draw();
                var ticks = (long)Engine.GetPhysicsFrames() - start;
                Capture("boudha", i, ticks);
                var now = Rounding();
                int seenHere = now.Values.Count(at => _camera.IsPositionInFrustum(Stupa + at with { Y = _valley.Grade.Height(Stupa + at) + 1 }));
                foreach (var (who, at) in now)
                {
                    if (!last.TryGetValue(who, out var was)) continue;
                    float arc = -was.SignedAngleTo(at, Vector3.Up) * at.Length();
                    // Round somebody who stands in the way one may give a few centimetres back.
                    Require(arc > -.06f && at.DistanceTo(was) < .3f, $"Visitor {who.Id} turned back or leapt, {arc:F3} m in one draw");
                    gone[who] = gone.GetValueOrDefault(who) + arc;
                }
                last = now;
                GD.Print($"LIFE boudha {i} ticks={ticks} walkers={now.Count} visible={seenHere} clockwise_m={gone.Values.DefaultIfEmpty().Max():F3}");
                Require(now.Count >= 6 && seenHere >= 2, "Nobody walks round");
            }
            int passed = gone.Values.Count(m => m > 2);
            GD.Print($"LIFE {passed} of {gone.Count} near walkers went on for more than two metres");
            Require(passed >= 4, "No sustained clockwise movement");

            var along = Ason.DirectionTo(Durbar);
            var side = along.Cross(Vector3.Up);
            var stall = Ason + along * 56.64f + side * 4.42f;
            Stand(stall - side * 6.5f, stall);
            await Draw();
            start = (long)Engine.GetPhysicsFrames();
            var first = _life.LifeSample();
            int tradeFrame = -1;
            for (int i = 0; i <= 200; i++)
            {
                if (i > 0) await Draw();
                var ticks = (long)Engine.GetPhysicsFrames() - start;
                var s = _life.LifeSample();
                Capture("ason", i, ticks);
                if (i % 10 == 0)
                    GD.Print($"LIFE ason {i} ticks={ticks} visits={s.Visits} trades={s.Trades}");
                if (s.Trades <= first.Trades || tradeFrame >= 0) continue;
                tradeFrame = i;
                int present = _life.Participants(_camera);
                GD.Print($"LIFE trade {i} ticks={ticks} people={present} visits={s.Visits} trades={s.Trades}");
                Require(present >= 2, "Trade without visible participants at Ason");
            }
            Require(tradeFrame >= 0 && _life.LifeSample().Visits > first.Visits, "No completed trade and visit at Ason");
            Require(_life.MarketSupported(), "Market participants lost ground support");
            Require(_life.MarketComplete(), "Expected a sale, a delivery and departure after service");

            // Exercise the separate full skeleton after the two scheduled
            // exchanges. Leave before the price reply would normally finish.
            Stand(stall + side * 2.3f, stall);
            await Draw();
            for (int i = 0; i < 65 && !_life.BetweenSamples; i++) await Draw();
            Require(_life.BetweenSamples, "No pause between samples at Mira's tray");
            var hand = _life.AskForPrice(_feet.Position);
            start = (long)Engine.GetPhysicsFrames();
            Capture("mira", 0, 0);
            var rest = hand().Origin;
            float reach = 0, normal = 0;
            for (int i = 0; i < 10; i++)
            {
                await Draw();
                Capture("mira", i + 1, (long)Engine.GetPhysicsFrames() - start);
                var wrist = hand();
                float from = wrist.Origin.DistanceTo(rest);
                if (from > reach) (reach, normal) = (from, wrist.Basis.Y.Y);
            }
            Stand(stall - side * 6.5f, stall);
            for (int i = 0; i < 7; i++)
            {
                await Draw();
                Capture("mira", i + 11, (long)Engine.GetPhysicsFrames() - start);
            }
            float back = hand().Origin.DistanceTo(rest);
            GD.Print($"LIFE Mira wrist travel={reach:F3} palm up={normal:F3} departure={back:F3}");
            Require(reach > .09f && normal < .62f && back < .07f && _life.MarketComplete(),
                "Mira did not gesture and release cleanly or the quote changed the sale");
            Stand(P(-469, -306), P(-470, -325));
            await Draw();
            start = (long)Engine.GetPhysicsFrames();
            for (int i = 0; i <= 30; i++)
            {
                if (i > 0) await Draw();
                Capture("thamel", i, (long)Engine.GetPhysicsFrames() - start);
            }
            await Approach(true);
            GD.Print("LIFE COMPLETE");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }

    // Isolated Windows visits. Stage only the start point; every subsequent
    // position and camera change comes from the ordinary movement and look paths.
    private async Task CrossStreet(bool shoulder)
    {
        static void KeyDown(Key code, bool down)
        {
            using var key = new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = down };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
        void Turn(float radians)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
            using var motion = new InputEventMouseMotion { Relative = new Vector2(-radians / .0026f, 0) };
            Handle(motion);
        }
        async Task Draw() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        void Stage(Vector3 at, Vector3 toward)
        {
            ResetFlight();
            ResetOnFootCamera();
            _passage.Press.Reset();
            _traveller.ResetStance();
            _feet.Position = at with { Y = _valley.Grade.Height(at) + .065f };
            _feet.ResetPhysicsInterpolation();
            _feet.Velocity = Vector3.Zero;
            _yaw = Mathf.Atan2(at.X - toward.X, at.Z - toward.Z);
            _pitch = -.055f;
            Toast = 0;
        }
        Trip.Clear();
        Trip.Stow();
        _valley.GateDoor.QueueFree();
        _outsideView = shoulder;
        var along = Thamel.DirectionTo(Ason);
        var shop = _valley.FrontsNear(Thamel + along * 44, 35)
            .Where(f => Mathf.Abs(Vector3.Back.Rotated(Vector3.Up, f.Yaw).Dot(along)) < .05f &&
                (Thamel - f.At).Dot(Vector3.Back.Rotated(Vector3.Up, f.Yaw)) is > 4 and < 9)
            .OrderBy(f => f.At.X < Thamel.X).ThenBy(f => f.Glazed)
            .ThenBy(f => f.At.DistanceSquaredTo(Thamel + along * 44)).First();
        var centre = Thamel + along * (shop.At - Thamel).Dot(along);
        var side = (shop.At - centre) with { Y = 0 };
        var end = centre + side.Normalized() * 1.65f;
        var place = centre + side.Normalized() * 3.75f;
        var mark = shop.At + Vector3.Up * 1.25f;
        Stage(end + along * 89, end);
        var person = _life.Extra(place, place, _yaw + Mathf.Pi);
        GD.Print($"SIGHT ROUTE shoulder={shoulder} shop={shop.At} trade={shop.Trade} actor={place} end={end}");
        for (int i = 0; i < 5; i++) await Draw();
        if (_showShoulder != shoulder) throw new InvalidOperationException("Wrong starting camera");
        var shape = _life.Sights().Single(f => f.Pass == person).Shape;
        int frame = 0, built = 0, over = 0, toggles = 0, transfers = 0, returned = 0;
        float closest = float.MaxValue;
        bool displayed = _valley.Shows(shop), near = false, away = false;
        double worst = 0, total = 0;
        using var strip = Image.CreateEmpty(1536, 576, false, Image.Format.Rgb8);
        string Sheet() => Path.Combine(_probe, $"strip-{(frame - 1) / 64:D2}.png");
        async Task Record(string leg)
        {
            await Draw();
            var actor = _life.Sights().Single(f => f.Pass == person);
            var chest = actor.At + Vector3.Up;
            var eye = _camera.GlobalPosition;
            bool inView = _camera.IsPositionInFrustum(chest), sent = _troupe.Drew(actor.Shape);
            if (actor.Shape != shape || (inView && !sent)) throw new InvalidOperationException($"Lost walker at frame {frame}");
            if (leg == "turn" && !inView) away = true;
            if (leg == "return" && away && inView) returned++;
            if (displayed != _valley.Shows(shop)) { displayed = !displayed; toggles++; }
            if (near != actor.Near) { near = actor.Near; transfers++; }
#if STOCK
            (int Built, double Milliseconds, bool Jump) cost = default;
#else
            var cost = _valley.LastFrontPass;
#endif
            if (cost.Jump) throw new InvalidOperationException("Non-continuous viewpoint");
            built += cost.Built;
            total += cost.Milliseconds;
            if (cost.Milliseconds > 3) over++;
            worst = Math.Max(worst, cost.Milliseconds);
            float distance = shop.At.DistanceTo(eye);
            closest = Math.Min(closest, distance);
            using var image = GetViewport().GetTexture().GetImage();
            if (image.SaveJpg(Path.Combine(_probe, $"walk-{frame:D4}.jpg"), .95f) != Error.Ok) throw new IOException(_probe);
            image.Convert(Image.Format.Rgb8);
            if (frame % 64 == 0) strip.Fill(Colors.Black);
            void Tile(Vector3 at, int offset)
            {
                if (!_camera.IsPositionInFrustum(at)) return;
                var pos = (Vector2I)_camera.UnprojectPosition(at);
                var rect = new Rect2I(Math.Clamp(pos.X - 48, 0, image.GetWidth() - 96),
                    Math.Clamp(pos.Y - 36, 0, image.GetHeight() - 72), 96, 72);
                strip.BlitRect(image, rect, new Vector2I(frame % 8 * 192 + offset, frame / 8 % 8 * 72));
            }
            Tile(chest, 0);
            Tile(mark, 96);
            GD.Print($"SIGHT FRAME {frame} {leg} shop={distance:F2} visible={displayed} actor={chest.DistanceTo(eye):F2} near={near} inView={inView} sent={sent} stock={cost.Built} ms={cost.Milliseconds:F2}");
            frame++;
            if (frame % 64 == 0 && strip.SavePng(Sheet()) != Error.Ok) throw new IOException(_probe);
            if (frame > 510) throw new InvalidOperationException("Street blocked");
        }
        float Remaining() => (Player - end).Dot(along);
        try
        {
            await Record("start");
            KeyDown(Key.Shift, true);
            KeyDown(Key.W, true);
            while (Remaining() > 61) await Record("in");
            KeyDown(Key.W, false);
            Turn(2.75f);
            for (int i = 0; i < 6; i++) await Record("turn");
            Turn(-2.75f);
            for (int i = 0; i < 7; i++) await Record("return");
            if (_showShoulder != shoulder) throw new InvalidOperationException("Wrong return camera");
            KeyDown(Key.W, true);
            while (Remaining() > 3) await Record("in");
            KeyDown(Key.W, false);
            float glance = -Mathf.Sign(side.X) * .83f;
            Turn(glance);
            for (int i = 0; i < 6; i++) await Record("door");
            Turn(-glance);
            for (int i = 0; i < 5; i++) await Record("door");
            KeyDown(Key.S, true);
            while (Remaining() < 88) await Record("out");
        }
        finally
        {
            foreach (var key in new[] { Key.W, Key.S, Key.Shift }) KeyDown(key, false);
            if (frame % 64 != 0 && strip.SavePng(Sheet()) != Error.Ok) throw new IOException(_probe);
        }
        GD.Print($"SIGHT SUMMARY draws={frame} shop changes={toggles} near changes={transfers} closest={closest:F2} returned={returned}");
#if !STOCK
        GD.Print($"SIGHT BUDGET built={built} mean={total/frame:F3}ms max={worst:F3}ms above3ms={over} passes={frame}");
#endif
        if (toggles != 2 || transfers != 2 || closest >= 9 || returned == 0)
            throw new InvalidOperationException("Missing crossing or repeated transition");
        _life.Dismiss();
        if (shoulder) return;

        // The long straight sightline crosses the outer two fade bands.
        // Both actors follow normal on-foot plans. No per-frame pose controls.
        var across = along.Cross(Vector3.Up);
        var start = Thamel + along * 140;
        var farStart = Thamel - along * 66 + across * 1.5f;
        var rigStart = Thamel + along * 17 - across * 1.5f;
        Stage(start, Thamel);
        var walker = _life.Extra(farStart, farStart + along * 35, _yaw + Mathf.Pi);
        var farBody = _life.ReviewBody(walker);
        var native = _life.ReviewBuyer(rigStart, rigStart + along * 35, _yaw + Mathf.Pi);
        int distant = 0, rig = 0;
        using var tiles = Image.CreateEmpty(1536, 720, false, Image.Format.Rgb8);
        KeyDown(Key.Shift, true);
        KeyDown(Key.W, true);
        try
        {
            for (int i = 0; i < 80; i++)
            {
                await Draw();
                using var image = GetViewport().GetTexture().GetImage();
                image.Convert(Image.Format.Rgb8);
                float Sample(CharacterBody3D body, int x)
                {
                    var target = body.Position + Vector3.Up;
                    if (!_camera.IsPositionInFrustum(target)) throw new InvalidOperationException("Street sightline lost");
                    var pixel = (Vector2I)_camera.UnprojectPosition(target);
                    tiles.BlitRect(image, new Rect2I(pixel.X - 48, pixel.Y - 36, 96, 72), new Vector2I(i % 8 * 192 + x, i / 8 * 72));
                    return _camera.GlobalPosition.DistanceTo(target);
                }
                float far = Sample(farBody, 0), close = Sample(native, 96);
                bool shown = _life.Sights().Any(f => f.Pass == walker && _troupe.Drew(f.Shape));
                GD.Print($"SIGHT DIST {i} far={far:F1} submitted={shown} native={close:F1} rig={native.Visible}");
                if (far is > 172 and < 194 && shown) distant++;
                if (close is > 86 and < 108 && native.Visible) rig++;
                if (i % 20 == 0 || i == 79)
                    if (image.SavePng(Path.Combine(_probe, $"moving-{i:D2}.png")) != Error.Ok) throw new IOException(_probe);
            }
        }
        finally
        {
            KeyDown(Key.W, false);
            KeyDown(Key.Shift, false);
        }
        if (tiles.SavePng(Path.Combine(_probe, "moving-strip.png")) != Error.Ok) throw new IOException(_probe);
        float travel = (farBody.Position - farStart).Dot(along), nativeTravel = (native.Position - rigStart).Dot(along);
        GD.Print($"SIGHT MOTION farDraws={distant} rigDraws={rig} travel={travel:F2} nativeTravel={nativeTravel:F2}");
#if !STOCK
        if (distant < 12 || rig < 12 || travel < 1 || nativeTravel < 1)
            throw new InvalidOperationException("Moving actors missed fade bands");
        _life.EndReviewWalk();

        var lane = Ason.DirectionTo(Durbar);
        var here = Ason + lane * 6;
        var spot = _crowd.WareSpots.Where(s => !s.Offer && !s.Keeper && s.Available >= 2 &&
            s.At.DistanceTo(here) is > 42 and < 54)
            .OrderBy(s => Mathf.Abs((s.At - here).Dot(lane.Cross(Vector3.Up))) + (s.At - here).Length() - (s.At - here).Dot(lane))
            .First();
        Stage(here, spot.At);
        for (int i = 0; i < 3; i++) await Draw();
        // Track the same loose goods, across at least one timed restock on
        // either side of a brief turn. A different sale cannot mask an empty
        // frame at the stand we keep as evidence.
        var stable = _crowd.WareSpots.Where(s => !s.Keeper && !s.Offer && s.Available >= 2 &&
                _camera.IsPositionInFrustum(s.At) && s.At.DistanceTo(_camera.GlobalPosition) is > 41 and < 56)
            .DistinctBy(s => s.At).ToDictionary(s => s.At, s => s.Available);
        int facing = 0;
        for (int i = 0; i < 36; i++)
        {
            if (i == 16) Turn(2.9f);
            if (i == 20) Turn(-2.9f);
            await Draw();
            var counts = _crowd.WareCounts;
            bool looking = i < 16 || i >= 20;
            if (looking) facing++;
            foreach (var s in _crowd.WareSpots)
            {
                if (s.Keeper || s.Offer || !stable.TryGetValue(s.At, out int initial)) continue;
                if (s.Available != initial || _camera.IsPositionInFrustum(s.At) != looking)
                {
                    stable.Remove(s.At);
                    continue;
                }
                if (looking && s.Submitted != initial)
                    throw new InvalidOperationException($"Lost facing stock at {s.At}");
            }
            if (counts.Dropped != 0 || stable.Count == 0 || looking && counts.Submitted == 0)
                throw new InvalidOperationException("No continuously stocked counter or dropped instances");
            GD.Print($"SIGHT WARE {i} facing={looking} stable={stable.Count} requested={counts.Requested} submitted={counts.Submitted} dropped={counts.Dropped}");
            using var image = GetViewport().GetTexture().GetImage();
            if (image.SaveJpg(Path.Combine(_probe, $"stall-{i:D2}.jpg"), .95f) != Error.Ok) throw new IOException(_probe);
        }
        var held = stable.OrderBy(p => p.Key.DistanceSquaredTo(spot.At)).First();
        GD.Print($"SIGHT WARE sustained at={held.Key} distance={held.Key.DistanceTo(_camera.GlobalPosition):F1} initial={held.Value} submitted={held.Value} facingDraws={facing}");
        var root = new Node3D();
        using var surface = new StandardMaterial3D();
        try
        {
            var goods = new Crowds.Handful(root, "Inspect", Vector3.Zero, surface, [Asan.Good.Tomato]);
            foreach (int n in new[] { 389, 3, 0 })
            {
                for (int i = 0; i < n; i++) goods.Show(Asan.Good.Tomato, Transform3D.Identity, Colors.White, 47);
                goods.Send();
                GD.Print($"SIGHT WARE stress={n} counts={goods.Counts}");
                if (goods.Counts != (n, n, 0)) throw new InvalidOperationException("Handful capacity");
            }
        }
        finally { root.Free(); }
#endif
    }

    // After the timed sequences, follow one identity across both streaming boundaries.
    private async Task Approach(bool rendered)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
#if !STOCK
        // The previous stop is the Thamel block. Check every exposed window,
        // including fronts outside the old one-cell search and 46 m cut.
        int distant = 0;
        var eye = _camera.GlobalPosition;
        foreach (var front in _valley.FrontsNear(eye, 74))
        {
            var toward = Vector3.Back.Rotated(Vector3.Up, front.Yaw);
            if ((eye - front.At).Dot(toward) < 0 || eye.DistanceTo(front.At) < 50) continue;
            if (!_valley.Shows(front)) throw new InvalidOperationException($"Unstocked shop at {front.At}");
            distant++;
        }
        if (distant == 0) throw new InvalidOperationException("No distant Thamel shops exercised");
        GD.Print($"LIFE stocked {distant} exposed fronts from 50 to 74 m");
        // A turn on foot is independent of the suitcase's slower towing arc.
        Trip.Stow();
        if (rendered) _valley.CheckStreetEdges();
        var at = Lawn();
        var person = _life.Extra(at, at, Mathf.Pi);
        object? first = null;
        foreach (int metres in new[] { 212, 170, 115, 80, 62, 40, 7, 69, 78, 165 })
        {
            var point = at + Vector3.Back * metres;
            _feet.Position = point with { Y = _valley.Grade.Height(point) + .1f };
            _feet.Velocity = Vector3.Zero;
            _feet.ResetPhysicsInterpolation();
            _yaw = metres == 212 ? Mathf.Pi : 0;
            _pitch = -.08f;
            for (int tick = 0; tick < 3; tick++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (rendered) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var folk = _life.Sights().SingleOrDefault(f => f.Pass == person);
            if (folk.Shape is null) throw new InvalidOperationException($"Pedestrian missing at {metres} m");
            first ??= folk.Shape;
            bool near = metres < 65 || metres == 69;
            if (!ReferenceEquals(first, folk.Shape) || folk.Near != near || folk.At.DistanceTo(at) > .2f)
                throw new InvalidOperationException($"Pedestrian changed at {metres} m");
            bool submitted = _troupe.Drew(folk.Shape);
            if (rendered && (metres is 40 or 115) && !_troupe.Watched(folk.At))
                throw new InvalidOperationException($"Market gate could recycle a visible pedestrian at {metres} m");
            if (rendered && (submitted != (metres != 212) || submitted && !_camera.IsPositionInFrustum(folk.At + Vector3.Up)))
                throw new InvalidOperationException($"Unexpected draw at {metres} m");
            GD.Print($"LIFE approach {metres} m near={folk.Near} submitted={submitted}");
            if (rendered && metres == 115)
            {
                foreach (bool shoulder in new[] { false, true })
                {
                    _outsideView = shoulder;
                    foreach (bool back in new[] { true, false })
                    {
                        _yaw = back ? Mathf.Pi : 0;
                        ResetOnFootCamera();
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        if (_troupe.Drew(folk.Shape) == back || !_life.Sights().Any(f => f.Pass == person && f.Shape == folk.Shape))
                            throw new InvalidOperationException($"Lost pedestrian on turn shoulder={shoulder} back={back}");
                    }
                }
                GD.Print("LIFE turn eye and shoulder returned on the first draw");
            }
        }
        _life.Dismiss();
#endif
    }

    // The visitors within thirty metres of the player who walk round the stupa just now, and where, from its middle.
    private Dictionary<Soul, Vector3> Rounding() => _visitors.Sights()
        .Where(f => f.Who is Soul { Deed: Deed.Walk, Party.Stage: Stage.Round } && f.At.DistanceSquaredTo(Player) < 30 * 30)
        .ToDictionary(f => (Soul)f.Who, f => (f.At - Stupa) with { Y = 0 });

    // Same scene at 60 Hz without the cost of rendering two minutes of desktop frames.
    private async Task LongWalk()
    {
        async Task Tick() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        for (int i = 0; i < 3; i++) await Tick();
        var previous = _life.Passengers();
        for (int tick = 0; tick < 30 * 60; tick++)
        {
            await Tick();
            var passengers = _life.Passengers();
            if (passengers.Length != 8) throw new InvalidOperationException("Lost passenger");
            for (int i = 0; i < passengers.Length; i++)
            {
                var p = passengers[i];
                if (p.At.DistanceTo(previous[i].At) > .024f || !p.Grounded || p.At.Z is >= 147 and <= 153 ||
                    passengers.Where((_, j) => i != j).Any(q => q.At.DistanceTo(p.At) < 1.1f))
                    throw new InvalidOperationException($"Passenger {i} jumped, crossed the lane or lost clearance");
            }
            previous = passengers;
        }
        GD.Print($"LIFE hall minimum travel={previous.Min(p => p.Metres):F2} minimum stops={previous.Min(p => p.Stops)}");
        if (previous.Any(p => p.Stops < 2 || p.Metres < 4 || p.Visits != 1))
            throw new InvalidOperationException("No repeat movement or duplicate arrival");
        _life.CheckPickup();
        Trip.Clear();
        _valley.GateDoor.QueueFree();
        _feet.Position = P(-469, -306) + Vector3.Up * (_valley.Grade.Height(P(-469, -306)) + .1f);
        _feet.Velocity = Vector3.Zero;
        for (int i = 0; i < 3; i++) await Tick();
        _valley.Day.Monsoon = true;
        for (int i = 0; i < 75 * 60; i++) await Tick();
        var late = _life.ThamelSteps();
        _valley.Day.Monsoon = false;
        for (int i = 0; i < 20 * 60; i++) await Tick();
        var after = _life.ThamelSteps();
        int restarted = late.Count(p => p.Stops >= 2 && after.Any(q =>
            q.Id == p.Id && q.Metres > p.Metres + 4 && q.Visits == 1 && q.Supported));
        GD.Print($"LIFE Thamel repeat walkers={restarted} of {late.Length} after 75 seconds");
        if (restarted < 4) throw new InvalidOperationException("Thamel stopped between appointments");
    }
}

internal sealed partial class Valley
{
    internal void CheckStreetEdges()
    {
        int count = 0;
        foreach (var node in _root.GetChildren().OfType<MultiMeshInstance3D>())
        {
            if (node.MaterialOverride != _m.Surface || !node.Multimesh.UseCustomData || node.VisibilityRangeEnd == 0) continue;
            float radius = node.Multimesh.GetAabb().Size.Length() * .5f;
            if (node.VisibilityRangeEnd - radius < 35.99f)
                throw new InvalidOperationException($"Street detail drops inside 36 m at {node.Name}");
            count++;
        }
        if (count == 0) throw new InvalidOperationException("No street batches exercised");
        GD.Print($"LIFE street batch edges protected={count}");
    }
}

internal sealed partial class StreetLife
{
#if !STOCK
    internal void EndReviewWalk()
    {
        foreach (var p in _people.Skip(_own))
            if (_fadingOutdoors.Remove(p)) OutdoorSurfaces(p, false);
        Dismiss();
    }
#endif

    internal CharacterBody3D ReviewBody(object pass) => _people.Single(p => ReferenceEquals(p.Pass, pass)).Body;
    internal CharacterBody3D ReviewBuyer(Vector3 from, Vector3 to, float yaw)
    {
        var p = Person(from, to, yaw, 1, Trade.Buyer);
        p.Cooldown = 1e6f;
        return p.Body;
    }

    private static bool PickupParty(Walker p) => p.Person.Job == Trade.Passenger && !p.InHall && p.Place != "the pickup lane";

    internal Vector3[] AtPickup() => _near.Where(PickupParty).Select(p => p.Body.Position).ToArray();

    internal void CheckPickup()
    {
        var parties = _near.Where(PickupParty).ToArray();
        if (parties.Length != 4 || parties.Any(p => p.Stops < 1 || p.Stride < 7 || p.Person.Visits != 1
            || p.Body.Position.DistanceTo(Ground(p.Body.Position)) > .002f))
            throw new InvalidOperationException("Pickup walk blocked or ungrounded");
        GD.Print($"LIFE pickup minimum travel={parties.Min(p => p.Stride):F2}");
    }

    internal (Vector3 At, float Metres, int Stops, int Visits, bool Grounded)[] Passengers() =>
        _near.Where(p => p.InHall).Select(p => (p.Body.Position, p.Stride, p.Stops, p.Person.Visits,
            p.Body.Position.DistanceTo(Ground(p.Body.Position)) < .002f)).ToArray();

    internal (int Id, float Metres, int Stops, int Visits, bool Supported)[] ThamelSteps() =>
        _near.Where(p => Math.Abs(Math.Abs(p.A.X + 469) - 2.85f) < .02f)
            .Select(p => (p.Person.Id, p.Stride, p.Stops, p.Person.Visits,
                p.Body.Position.DistanceTo(Ground(p.Body.Position)) < .002f)).ToArray();

    internal int Participants(Camera3D camera) => _near.Count(p =>
        p.Person.Job is Trade.Vendor or Trade.Buyer or Trade.Supplier &&
        p.Person.Visits > 0 && p.Body.Position.DistanceTo(Ground(Stall)) < 3 &&
        p.Body.IsVisibleInTree() && camera.IsPositionInFrustum(p.Body.Position + Vector3.Up));

    internal bool MarketSupported() => _near.Where(p => p.Person.Job is Trade.Vendor or Trade.Buyer or Trade.Supplier)
        .Count(p => p.Body.Position.DistanceTo(Ground(p.Body.Position)) < .002f) == 3;

    internal bool BetweenSamples => _vendor?.Hands?.BetweenSamples == true;

    internal Func<Transform3D> AskForPrice(Vector3 viewer)
    {
        if (_vendor is not { Model: { } model } seller || _guest is not null || seller.Chat > 0)
            throw new InvalidOperationException("Mira still serving another customer");
        var rig = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
        int wrist = rig.FindBone("Bip01 R Hand");
        if (wrist < 0) throw new InvalidOperationException("No price hand");
        ((Crowds.IHosts)this).Hear(Tell(seller), viewer);
        return () => (seller.Body.GlobalTransform.AffineInverse() * rig.GlobalTransform * rig.GetBoneGlobalPose(wrist)).Orthonormalized();
    }

    internal bool MarketComplete() => _trades == 2 && _day.Stock == 8 &&
        _near.Exists(p => p.Person.Job == Trade.Buyer && p.Person.Visits == 1 && p.Body.Position.DistanceTo(Ground(Stall)) > 3);

    internal (int Visits, int Trades) LifeSample() => (_near.Sum(p => p.Person.Visits), _trades);
}
