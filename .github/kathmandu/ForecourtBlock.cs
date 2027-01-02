#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    internal AnimatableBody3D Cab609 => _rankTaxi ?? throw new InvalidOperationException("Missing rank taxi");

    private readonly System.Collections.Generic.Dictionary<Walker, (int Began, float Peak)> _steps609 = [];
    private readonly System.Collections.Generic.HashSet<Walker> _inviting609 = [];
    private int _hails609;
    private bool _unasked609;

    internal void SampleWalks609()
    {
        foreach (var p in _near)
        {
            if (p.Driver == null || p.Shape is not { } s) continue;
            _unasked609 |= p.Chat > 0 || s.Line != null;
            if (!Asan.Acting.Sales(s.Clip)) _inviting609.Remove(p);
            else if (_inviting609.Add(p)) _hails609++;
        }
        foreach (var p in _pickupWalks.Keys)
        {
            if (!p.Body.Visible || p.Stride < .1f) continue;
            if (!_steps609.TryGetValue(p, out var step)) step.Began = Samples609;
            _steps609[p] = (step.Began, Math.Max(step.Peak, p.Going.Length()));
        }
    }

    internal bool DistinctWalks609()
    {
        foreach (var (p, step) in _steps609)
            GD.Print($"KTM609 WALK place={p.Place} start={step.Began} peak={step.Peak:F2} metres={p.Stride:F2} stops={p.Stops} rig={p.Shape?.Look.Rig.Id}");
        GD.Print($"KTM609 PASSING invitations={_hails609} active={_inviting609.Count} unsolicited={_unasked609}");
        return _hails609 == 1 && _inviting609.Count == 0 && !_unasked609 &&
            _steps609.Count == 4 && _steps609.Keys.All(p => p.Stops > 0 && p.Stride > 7) &&
            _steps609.Values.Select(v => v.Began).Distinct().Count() == 4 &&
            _steps609.Values.Select(v => Math.Round(v.Peak, 1)).Distinct().Count() >= 3;
    }
}

public partial class City
{
    // Run on the ordinary physics clock between passport clearance and the unimpeded reload.
    // Walk into the straight before the pickup bend, wait for the driver, then step back south.
    private async Task BlockForecourt609(Func<Key, Func<Vector3, bool>, int, Task> walk, Func<Task> tick, Action ground)
    {
        var cab = _life.Cab609;
        var solid = cab.GetChildren().OfType<CollisionShape3D>().Single();
        var half = ((BoxShape3D)solid.Shape).Size * .5f;
        half.X = Math.Max(half.X, .88f); // Include the Rank's mirrors.
        var tree = GetTree();
        int start = _life.Samples609, samples = 0;
        ulong began = Time.GetTicksUsec(), last = began, worst = 0;
        float playerGap = float.PositiveInfinity, bagGap = float.PositiveInfinity, dogGap = float.PositiveInfinity;
        double PathMetres() => cab.Get("travelled").AsDouble();
        double Speed() => cab.Get("_speed").AsDouble();
        bool Braking() => cab.Get("braking").AsBool();

        void Require(bool ok, string check)
        {
            if (ok) return;
            GD.Print($"KTM609 ASSERT block={check} sample={_life.Samples609} phase={_life.Phase609} " +
                $"player={Player} taxi={cab.GlobalPosition} gaps={playerGap:F3}/{bagGap:F3}/{dogGap:F3}");
            throw new InvalidOperationException(check);
        }

        Require(DisplayServer.GetName() == "headless" && !OS.GetCmdlineArgs().Any(a =>
            a.StartsWith("--fixed-fps", StringComparison.Ordinal)), "expected unfixed headless clock");
        string receipt = Trip.Write();
        int cash = Trip.Cash;
        Require(Trip.Cleared && !Trip.Stowed && _life.Phase609 == 0, "initial state");

        // Observe the preceding physics step even while Walk owns the keys. Enclose each
        // tilted luggage shape in a sphere, and use the same footprint as RudiClear.
        bool continuous = true;
        void Sample()
        {
            ulong now = Time.GetTicksUsec();
            worst = Math.Max(worst, now - last);
            last = now;
            samples++;
            _life.SampleWalks609();
            continuous &= _life.Samples609 == start + samples && _life.Id609 == cab.GetInstanceId() &&
                Engine.TimeScale == 1 && Engine.PhysicsTicksPerSecond == 60 && _feet.CollisionLayer == 32 &&
                _caseBody.CollisionLayer == 32 && _case.World.Origin.DistanceTo(_caseBody.GlobalPosition) < .01f &&
                Trip.Cleared && !Trip.Stowed && Trip.Cash == cash;
            if (_life.Phase609 is not (1 or 2 or 3)) return;
            float Gap(Vector3 at, float radius)
            {
                var p = solid.ToLocal(at).Abs() - half;
                return new Vector2(Math.Max(0, p.X), Math.Max(0, p.Z)).Length() - radius;
            }
            playerGap = Math.Min(playerGap, Gap(Player, StandingRadius));
            // Fits checks the handle separately from the shell collider.
            bagGap = Math.Min(bagGap, Gap(_case.World * (Vector3.Up * .33f), _caseShell.Size.Length() * .5f));
            bagGap = Math.Min(bagGap, Gap(_case.World * new Vector3(0, .785f, -.078f), _caseHandle.Size.Length() * .5f));
            if (_rudi.Root.Visible) dogGap = Math.Min(dogGap, Gap(_rudiAt, .28f));
        }

        // Check the driver's actual first obstructed pose, without moving its query.
        bool BlockedByTraveller()
        {
            if (cab.Get("_query").AsGodotObject() is not PhysicsShapeQueryParameters3D query) return false;
            var hits = GetWorld3D().DirectSpaceState.IntersectShape(query, 4);
            return hits.Count > 0 && hits.All(hit =>
            {
                var body = hit["collider"].AsGodotObject();
                return body == _feet || body == _caseBody;
            });
        }

        async Task Step()
        {
            await tick();
            ground();
        }

        tree.PhysicsFrame += Sample;
        try
        {
            await walk(Key.W, p => p.X <= 649.4f, 650);
            await walk(Key.D, p => p.Z <= 144.25f, 190);
            Require(_life.Phase609 == 1 && Speed() > 0 && Math.Abs(Player.Z - 144) < .4f, "approach");
            for (int i = 0; i < 240 && Speed() > 0; i++) await Step();
            var held = cab.GlobalTransform;
            var standing = Player;
            double stopped = PathMetres();
            int stopTick = _life.Samples609;
            for (int i = 0; i < 45; i++)
            {
                Require(_life.Phase609 == 1 && Speed() == 0 && Braking() && BlockedByTraveller(), "yield");
                Require(cab.GlobalTransform.IsEqualApprox(held) && PathMetres() == stopped &&
                    Player.DistanceTo(standing) < .02f, "creep");
                await Step();
            }
            GD.Print($"KTM609 YIELD ticks={_life.Samples609 - stopTick} at={held.Origin} player={Player} path={stopped:F3}");
            await walk(Key.A, p => p.Z >= 147.7f, 160);
            int clearTick = _life.Samples609;
            for (int i = 0; i < 150 && PathMetres() < stopped + 1; i++) await Step();
            Require(_life.Phase609 == 1 && PathMetres() >= stopped + 1 && Speed() > 0 && !Braking(), "restart");
            GD.Print($"KTM609 RESTART path={PathMetres():F3} ticksAfterRetreat={_life.Samples609 - clearTick}");
            for (int i = 0; i < 1500 && _life.Phase609 != 4; i++) await Step();
            Require(_life.Cycle609 && cab.Get("_wait").AsDouble() <= 5.62, "return to bay");
            for (int i = 0; i < 120; i++) await Step();
            Require(_life.Cycle609 && Speed() == 0 && !Braking(), "service repeated");
            var saved = Arrival.Load(SaveFolder);
            Require(saved.Write() == receipt && Trip.Write() == receipt && saved.Cash == cash, "save changed");
            double wall = (last - began) / 1e6, simulation = samples / 60d;
            GD.Print($"KTM609 CLOCK sim={simulation:F3}s wall={wall:F3}s maxTickMs={worst / 1000d:F2} samples={samples} " +
                $"playerGap={playerGap:F3} bagGap={bagGap:F3} dogGap={dogGap:F3} cash={cash} continuous={continuous}");
            Require(continuous && samples == _life.Samples609 - start, "physics continuity");
            Require(_life.DistinctWalks609(), "pickup foot traffic");
            Require(playerGap > 0 && bagGap > 0 && dogGap > 0 &&
                float.IsFinite(playerGap + bagGap + dogGap), "clearance");
            Require(wall >= simulation * .95 && wall <= simulation * 1.15, "real-time pace");
        }
        finally { tree.PhysicsFrame -= Sample; }
    }
}
#endif
