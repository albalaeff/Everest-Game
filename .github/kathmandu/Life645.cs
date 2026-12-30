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

    // After the timed sequences, follow one identity across both streaming boundaries.
    private async Task Approach(bool rendered)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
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
