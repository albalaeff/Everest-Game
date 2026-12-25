using Godot;
using Everest.Core.Kathmandu;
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
            Stand(Stupa + P(-2, BoudhaPlan.Kora + 4.5f), Stupa + P(-2, BoudhaPlan.Kora));
            await Draw();
            var start = (long)Engine.GetPhysicsFrames();
            var first = _life.LifeSample();
            var initial = _life.CircuitPositions();
            float previous = first.Angle, travel = 0;
            for (int i = 0; i <= 40; i++)
            {
                if (i > 0) await Draw();
                var ticks = (long)Engine.GetPhysicsFrames() - start;
                var s = _life.LifeSample();
                Capture("boudha", i, ticks);
                float delta = previous - s.Angle;
                float arc = Mathf.Atan2(Mathf.Sin(delta), Mathf.Cos(delta)) * s.Radius;
                travel += arc;
                previous = s.Angle;
                GD.Print($"LIFE boudha {i} ticks={ticks} walkers={s.Pilgrims} radius={s.Radius:F3} clockwise_m={travel:F3}");
                var point = Stupa + P(Mathf.Sin(s.Angle), Mathf.Cos(s.Angle)) * s.Radius;
                Require(s.Pilgrims >= 4 && Mathf.Abs(s.Radius - BoudhaPlan.Kora) < .35f, "Kora count or radius");
                point.Y = _valley.Grade.Height(point);
                Require(_camera.IsPositionInFrustum(point + Vector3.Up), "First walker out of view");
                Require(arc >= -.01f && arc < .3f, "Reversed or jumped around stupa");
            }
            Require(travel > 3.2f, "No sustained clockwise movement");
            var final = _life.CircuitPositions();
            // Those on the far side of the stupa rest until somebody comes near.
            var both = initial.Keys.Intersect(final.Keys).ToArray();
            Require(both.Length >= 4, "Missing walker");
            foreach (int id in both)
            {
                // One may step out round somebody who stands in the way.
                float arc = initial[id].SignedAngleTo(final[id], Vector3.Up) * -BoudhaPlan.Kora, out_ = final[id].Length() - BoudhaPlan.Kora;
                Require(arc is > 3.2f and < 4.6f && out_ is > -.35f and < 1.3f,
                    $"Walker {id} did not continue clockwise past the first arc, metres={arc}, out={out_}");
            }
            GD.Print($"LIFE all {both.Length} near walkers passed the first arc");

            var along = Ason.DirectionTo(Durbar);
            var side = along.Cross(Vector3.Up);
            var stall = Ason + along * 56.64f + side * 4.42f;
            Stand(stall - side * 6.5f, stall);
            await Draw();
            start = (long)Engine.GetPhysicsFrames();
            first = _life.LifeSample();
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
            Stand(P(-469, -306), P(-470, -325));
            await Draw();
            start = (long)Engine.GetPhysicsFrames();
            for (int i = 0; i <= 30; i++)
            {
                if (i > 0) await Draw();
                Capture("thamel", i, (long)Engine.GetPhysicsFrames() - start);
            }
            GD.Print("LIFE COMPLETE");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }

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

    // The twelve on the middle of the path; companies walk on both sides of them.
    private static bool MidPath(Walker p) => p.Person.Job == Trade.Pilgrim && !p.ByWall && Math.Abs(p.Orbit - BoudhaPlan.Kora) < .01f;

    internal Dictionary<int, Vector3> CircuitPositions() => _near.Where(MidPath)
        .ToDictionary(p => p.Person.Id, p => (p.Body.Position - Stupa) with { Y = 0 });

    internal int Participants(Camera3D camera) => _near.Count(p =>
        p.Person.Job is Trade.Vendor or Trade.Buyer or Trade.Supplier &&
        p.Person.Visits > 0 && p.Body.Position.DistanceTo(Ground(Stall)) < 3 &&
        p.Body.IsVisibleInTree() && camera.IsPositionInFrustum(p.Body.Position + Vector3.Up));

    internal bool MarketSupported() => _near.Where(p => p.Person.Job is Trade.Vendor or Trade.Buyer or Trade.Supplier)
        .Count(p => p.Body.Position.DistanceTo(Ground(p.Body.Position)) < .002f) == 3;

    internal bool MarketComplete() => _trades == 2 && _day.Stock == 8 &&
        _near.Exists(p => p.Person.Job == Trade.Buyer && p.Person.Visits == 1 && p.Body.Position.DistanceTo(Ground(Stall)) > 3);

    internal (int Pilgrims, int Visits, int Trades, float Angle, float Radius) LifeSample()
    {
        int count = 0, visits = 0;
        Vector3 offset = default;
        foreach (var p in _near)
        {
            visits += p.Person.Visits;
            if (MidPath(p) && count++ == 0) offset = (p.Body.Position - Stupa) with { Y = 0 };
        }
        return (count, visits, _trades, Mathf.Atan2(offset.X, offset.Z), offset.Length());
    }
}
