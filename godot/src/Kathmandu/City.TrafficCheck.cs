using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Everest.Core.Kathmandu.Traffic;
using Godot;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

public partial class City
{
    /// <summary>Watch the streets for EVEREST_KTM_TRAFFIC seconds from one busy corner after another, and stop with an
    /// error if anybody drives through anything, turns up out of nowhere, jumps, or never gets on. Run it with
    /// --headless --fixed-fps 60, which is faster than the clock.</summary>
    private async void WatchTraffic()
    {
        var c = CultureInfo.InvariantCulture;
        string[] ask = OS.GetEnvironment("EVEREST_KTM_TRAFFIC").Split(',');
        float seconds = float.Parse(ask[0], c), stay = ask.Length > 1 ? float.Parse(ask[1], c) : 45;
        if (OS.GetEnvironment("EVEREST_KTM_HOUR") is { Length: > 0 } hour) _valley.Day.Advance((float)((float.Parse(hour, c) - _valley.Day.LocalHour + 24) % 24 * 300));
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        _feet.CollisionLayer = _feet.CollisionMask = 0;
        SetPhysicsProcess(true);
        var watch = new TrafficWatch(_life, GetWorld3D().DirectSpaceState);
        var corners = _life.City.Map.Crossroads.Where(n => n.In.Count > 2).OrderByDescending(n => n.Officer != null)
            .ThenByDescending(n => Streets.Busy(n.Middle)).ToArray();
        Flat edge = default;
        int ticks = (int)(seconds * 60), each = (int)(stay * 60);
        for (int t = 0; t < ticks; t++)
        {
            if (t % each == 0)
            {
                var node = corners[t / each % corners.Length];
                edge = node.Middle + node.Out[0].Along * (node.Out[0].Start + 4) + node.Out[0].Left * (node.Out[0].Half + 1.6f);
                watch.Moved();
            }
            var at = new Vector3(edge.X, 0, edge.Y);
            _feet.Position = at with { Y = _valley.Grade.Height(at) + .1f };
            _feet.Velocity = Vector3.Zero;
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            watch.Look(Player);
        }
        foreach (string line in watch.Report()) GD.Print(line);
        GetTree().Quit(watch.Failed ? 1 : 0);
    }
}

/// <summary>Measures the traffic as it is drawn, against the houses, against itself and from tick to tick.</summary>
internal sealed class TrafficWatch(StreetLife life, PhysicsDirectSpaceState3D space)
{
    private sealed class Seen
    {
        internal Vector3 At;
        internal float Yaw, Speed;
        internal bool Out;
    }

    private readonly Dictionary<Vehicle, Seen> _last = [];
    private readonly Dictionary<string, (int Count, string First)> _found = [];
    private readonly HashSet<(string, int, int)> _told = [];
    private readonly SortedDictionary<string, int> _standing = [];
    private int _ticks, _moved, _samples, _still, _hits, _walkers, _crossings, _strollers;
    private float _speed, _longest;
    private readonly HashSet<Vehicle> _met = [];

    internal bool Failed => _found.Count > 0;
    internal void Moved() => _moved = _ticks;

    private void Tell(string what, int a, int b, string where)
    {
        if (!_told.Add((what, a, b))) return;
        _found[what] = _found.TryGetValue(what, out var f) ? (f.Count + 1, f.First) : (1, where);
        if (_found[what].Count <= 6) GD.Print($"KTM TRAFFIC saw: {what}: {where}");
    }

    internal void Look(Vector3 eye)
    {
        _ticks++;
        const float dt = CityTraffic.Tick;
        bool wide = _ticks % 15 == 0;
        var city = life.City;
        foreach (var (v, body) in life.Rolling)
        {
            if (!_last.TryGetValue(v, out var last)) _last[v] = last = new Seen();
            var pose = body.Transform;
            float yaw = MathF.Atan2(-pose.Basis.Z.X, -pose.Basis.Z.Z), far = pose.Origin.DistanceTo(eye);
            bool here = v.Active;
            string where = $"{v.Machine.Name} {v.Index} at {pose.Origin.X:F1} {pose.Origin.Z:F1}, {far:F0} m from the eye, {v.Speed:F1} m/s, {v.Cause}, t {_ticks / 60f:F1}";
            if (last.Out != here && _ticks - _moved > 2 && Flat.Distance(v.Front, city.Viewer) < CityTraffic.Unseen - 12 && here) Tell("turned up in view", v.Index, 0, where);
            if (last.Out && !here && _ticks - _moved > 2 && last.At.DistanceTo(eye) < CityTraffic.Unseen - 14) Tell("vanished in view", v.Index, 0, where);
            if (last.Out && here)
            {
                float step = ((pose.Origin - last.At) with { Y = 0 }).Length(), turn = MathF.Abs(Mathf.AngleDifference(last.Yaw, yaw));
                if (step > Math.Max(MathF.Abs(v.Speed), last.Speed) * dt * 1.35f + .02f) Tell("jumped", v.Index, _ticks / 60, $"{step:F3} m in a tick, " + where);
                if (turn > .06f) Tell("spun", v.Index, _ticks / 60, $"{turn:F2} rad in a tick, " + where);
                if (MathF.Abs(pose.Origin.Y - last.At.Y) > .06f && step < .5f) Tell("dropped", v.Index, _ticks / 60, where);
            }
            (last.At, last.Yaw, last.Out, last.Speed) = (pose.Origin, yaw, here, v.Speed);
            if (!here) continue;
            _longest = Math.Max(_longest, v.Waited);
            if (v.Waited > 300) Tell("never got on", v.Index, 0, where);
            if (far < 120) _met.Add(v);
            if (!wide) continue;
            _samples++;
            _speed += v.Speed;
            if (v.Speed < .2f)
            {
                _still++;
                _standing[v.Cause.ToString()] = _standing.GetValueOrDefault(v.Cause.ToString()) + 1;
            }
            // Into the houses, walls, trees and whatever else stands in the city.
            var shape = body.GetChild<CollisionShape3D>(0);
            using var query = new PhysicsShapeQueryParameters3D
            {
                // A bike leans, and its box with it, further out at the top than the rider is.
                Shape = new BoxShape3D { Size = ((BoxShape3D)shape.Shape).Size - new Vector3(v.Machine.Bike ? .14f : .02f, .7f, .02f) }, CollisionMask = 1 | 4 | 8 | 16 | 32,
                Transform = pose * shape.Transform.Translated(Vector3.Up * .3f), Exclude = [body.GetRid()]
            };
            foreach (var hit in space.IntersectShape(query, 6))
            {
                var other = hit["collider"].As<CollisionObject3D>();
                string node = other.Name;
                if (node.Contains("Ground")) continue;
                // Somebody who turned up where it already stood: the check jumps from place to place, a player doesn't.
                if (other is CharacterBody3D && v.Waited > (_ticks - _moved) / 60f) continue;
                var met = life.Rolling.FirstOrDefault(r => r.Body == other).Self;
                // The other's bike leans as well: with a hand's breadth between their wheels they haven't touched.
                if (met is { Machine.Bike: true } && v.Box.Into(met.Box) < -.04f) continue;
                _hits++;
                string name = other is AnimatableBody3D ? "another vehicle" : other is CharacterBody3D ? "somebody on foot"
                    : node.Contains("Officer") ? "the policeman" : node.StartsWith("Cow", StringComparison.Ordinal) || node.StartsWith("Dog", StringComparison.Ordinal) ? "an animal" : "something standing there";
                Tell("drove into " + name, v.Index, (int)(other.GetInstanceId() % 1000003), $"{other.Name} at {other.GlobalPosition.X:F1} {other.GlobalPosition.Z:F1}, layer {other.CollisionLayer}: {(met == null ? "" : $"{met.Machine.Name} {met.Index}, ")}" + where);
            }
        }
        if (!wide) return;
        _walkers = Math.Max(_walkers, life.Afoot);
        _strollers += city.Strollers.Count(s => s.Walking);
        _crossings = Math.Max(_crossings, city.Strollers.Count);
    }

    internal IEnumerable<string> Report()
    {
        var c = CultureInfo.InvariantCulture;
        yield return string.Create(c, $"KTM TRAFFIC {_ticks / 60f:F0} s, {life.City.Vehicles.Count(v => v.Active)} on the road, {_met.Count} came by, mean speed {_speed / Math.Max(1, _samples):F2} m/s, {100f * _still / Math.Max(1, _samples):F0} % standing, longest wait {_longest:F0} s, walkers {_walkers}, at the kerb {_crossings}, crossing samples {_strollers}");
        yield return "KTM TRAFFIC standing for: " + string.Join(", ", _standing.OrderByDescending(s => s.Value).Select(s => $"{s.Key} {s.Value}"));
        yield return $"KTM TRAFFIC yielded {life.City.Yielded}, backed {life.City.Backed}, rerouted {life.City.Rerouted}, recalled {life.City.Recalled}";
        foreach (var (what, (count, first)) in _found) yield return $"KTM TRAFFIC FAIL {what}: {count}, first {first}";
        yield return Failed ? "KTM TRAFFIC FAILED" : "KTM TRAFFIC PASS";
    }
}
