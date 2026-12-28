using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Everest.Interface;
using Godot;
using N2 = System.Numerics.Vector2;

namespace Everest.Kathmandu;

public partial class City
{
    // Exercise the actual indexed meshes, not a list of expected recipes. Include the
    // reduced levels because a broken bone id there is only seen on approach.
    private static IEnumerable<string> CheckClothing(IReadOnlyList<Look> looks)
    {
        var fabrics = new HashSet<Weave>();
        int checkedMeshes = 0;
        foreach (var look in looks)
        {
            string id = look.Rig.Id + look.Cut;
            var room = look.Room(1);
            if (look.Behind > room.Deep + Math.Max(.05f, room.Pack) + .035f)
                yield return $"garment outside the passage profile: {id}";
            if ((look.Cut == 'm') != look.Role.HasFlag(Role.Monk)) yield return $"robe assigned outside its role: {id}";
            if (look.Meshes.Length != 4) yield return $"missing clothing level: {id}";
            for (int l = 0; l < look.Meshes.Length; l++)
            {
                using var a = look.Meshes[l].SurfaceGetArrays(0);
                var positions = a[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var uv = a[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                var kind = a[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
                var bones = a[(int)Mesh.ArrayType.Custom0].AsByteArray();
                var weights = a[(int)Mesh.ArrayType.Custom1].AsByteArray();
                // An unequipped prop collapses to one point before skinning. A
                // triangle shared with the body would still need its original shading.
                var indices = a[(int)Mesh.ArrayType.Index].AsInt32Array();
                int PropAt(int k) => (int)(kind[indices[k]].Y + .5f) & 15;
                for (int k = 0; k < indices.Length; k += 3)
                {
                    if (PropAt(k) == PropAt(k + 1) && PropAt(k) == PropAt(k + 2)) continue;
                    yield return $"mixed prop triangle {id} level {l} at {k / 3}";
                    break;
                }
                // A load-bearing strap stays on each side of the chest. It may follow the
                // skeleton, but must never receive the flutter of a scarf or skirt.
                int left = 0, right = 0, shell = 0;
                bool slider = false;
                int cloth = 0;
                for (int i = 0; i < positions.Length; i++)
                {
                    int bits = Mathf.RoundToInt(kind[i].X);
                    var surface = (Weave)((bits >> 3) & 31);
                    Vector3 at = positions[i];
                    if (surface == Weave.Steel && at.Z < -.12f) slider = true;
                    if (surface == Weave.Shell && at.Z < -.12f) shell++;
                    if (surface == Weave.Binding && at.Z > .06f && at.Y > 1.08f && at.Y < 1.55f && kind[i].Y < 64)
                    {
                        if (at.X < -.04f) left++;
                        if (at.X > .04f) right++;
                    }
                    if ((bits & 7) != (int)Part.Cloth) continue;
                    cloth++;
                    var weave = surface;
                    fabrics.Add(weave);
                    int total = 0;
                    bool valid = true;
                    for (int j = i * 4; j < i * 4 + 4; j++)
                    {
                        total += weights[j];
                        valid &= bones[j] < look.Rig.Count;
                    }
                    if (!valid || total != 255 || !positions[i].IsFinite() || !uv[i].IsFinite() || !Enum.IsDefined(weave))
                    {
                        yield return $"broken garment {id} level {l} vertex {i}";
                        break;
                    }
                }
                if (cloth == 0) yield return $"missing garment {id} level {l}";
                if (l == 0 && look.Cut is ('b' or 'g' or 't' or 'x') &&
                    (!slider || shell < 100 || Math.Min(left, right) < 18))
                    yield return $"incomplete pack {id} shell {shell} slider {slider} fitted straps {left}/{right}";
                checkedMeshes++;
            }
        }
        foreach (var fabric in new[] { Weave.Denim, Weave.Twill, Weave.Shell, Weave.Rib, Weave.Cotton, Weave.Leather, Weave.Rubber })
            if (!fabrics.Contains(fabric)) yield return $"no clothes using {fabric}";
        GD.Print($"KTM CROWD wardrobe: {looks.Count} looks, {checkedMeshes} meshes, {fabrics.Count} weaves");
    }

    // Where people are watched: a street of Thamel, an ordinary road, the lane to the palace, the stupa's path and the hall.
    private static readonly (string Name, Vector3 At)[] Watched =
    [
        ("thamel", Streets.Thamel + Streets.P(2.85f, -34)), ("road", Streets.NewRoad + Streets.P(-20, 4.1f)), ("durbar", Streets.Durbar + Streets.P(18, 9.2f)),
        ("stupa", Streets.Stupa + Streets.P(0, 55.4f)), ("hall", Streets.P(683, 151.2f))
    ];

    /// <summary>The player walks through people case by case (City.CrowdCases.cs), and the people of the streets are watched for
    /// EVEREST_KTM_CROWD seconds a place with the player standing by. "20,cases,thamel" does only some of it, "0,cases:gap+back"
    /// only some cases, and "0,talk" is a word with somebody here and there (City.TalkCheck.cs). Run it with --headless --fixed-fps 60, which is faster than the clock.</summary>
    private async void WatchCrowd()
    {
        var c = CultureInfo.InvariantCulture;
        string[] ask = OS.GetEnvironment("EVEREST_KTM_CROWD").Split(',');
        int ticks = (int)(float.Parse(ask[0], c) * 60);
        if (OS.GetEnvironment("EVEREST_KTM_HOUR") is { Length: > 0 } hour) _valley.Day.Advance((float)((float.Parse(hour, c) - _valley.Day.LocalHour + 24) % 24 * 300));
        Trip.Clear();
        Trip.Stow();
        Vehicle.Driving = false;
        // Only what is filmed is drawn.
        GetViewport().Disable3D = OS.GetEnvironment("EVEREST_KTM_BAZAAR") != "";
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        bool failed = false;
        if (ask.Length == 1 || ask.Contains("stupa"))
        {
            foreach (var fault in CheckClothing(_troupe.Looks))
            {
                GD.Print("KTM CROWD FAIL " + fault);
                failed = true;
            }
        }
        if ((ask.Length == 1 ? "cases" : ask.FirstOrDefault(a => a.StartsWith("cases", StringComparison.Ordinal))) is { } cases)
        {
            var wrong = await Cases(cases.Contains(':') ? cases.Split(':')[1] : "");
            foreach (string what in wrong) GD.Print("KTM CROWD FAIL " + what);
            failed |= wrong.Count > 0;
        }
        if (ask.FirstOrDefault(a => a.StartsWith("talk", StringComparison.Ordinal)) is { } talk)
        {
            var wrong = await Talks(talk.Contains(':') ? talk.Split(':')[1] : "");
            foreach (string what in wrong) GD.Print("KTM CROWD FAIL " + what);
            failed |= wrong.Count > 0;
        }
        foreach (var (name, at) in Watched)
        {
            if (ask.Length > 1 && !ask[1..].Contains(name)) continue;
            var watch = new CrowdWatch(() => _life.Sights().Concat(_visitors.Sights()), GetWorld3D().DirectSpaceState);
            var spot = at with { Y = _valley.Grade.Height(at) + .03f };
            for (int i = 0; i < ticks + 120; i++)
            {
                _feet.Position = spot;
                _feet.Velocity = Vector3.Zero;
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                if (i > 120) watch.Look(Player);
            }
            foreach (string line in watch.Report(name)) GD.Print(line);
            failed |= watch.Failed;
        }
        GD.Print(failed ? "KTM CROWD FAILED" : "KTM CROWD PASS");
        Screens.Leave(GetTree(), failed ? 1 : 0);
    }
}

/// <summary>Watches people as they are drawn, against each other, against the walls and from tick to tick.</summary>
internal sealed class CrowdWatch(Func<IEnumerable<StreetLife.Folk>> sights, PhysicsDirectSpaceState3D space)
{
    private sealed class Seen
    {
        internal Vector3 At;
        internal float Yaw, Swing, Moon, Tread, Still;
        internal bool Near;
        internal int Tick;
    }

    private readonly Dictionary<object, Seen> _last = [];
    private readonly SortedDictionary<string, (int Count, float Worst, string First)> _found = [];
    private readonly HashSet<(string, object)> _told = [];
    private readonly SortedDictionary<string, int> _clips = [];
    private ulong _frame;
    private int _ticks, _samples, _walking, _talking, _aside, _middle, _most;
    private float _speed;
    private readonly HashSet<object> _met = [];

    internal bool Failed => _found.Keys.Any(k => !k.StartsWith('('));

    private void Tell(string what, object who, float bad, string where)
    {
        bool fresh = _told.Add((what, who));
        var (count, worst, first) = _found.TryGetValue(what, out var f) ? f : (0, bad, "");
        _found[what] = (count + (fresh ? 1 : 0), Math.Max(worst, bad), bad > worst || first == "" ? $"{bad:0.00}, {where}, t {_ticks / 60f:0.0}" : first);
    }

    internal void Look(Vector3 eye)
    {
        const float dt = 1 / 60f;
        // Some of them move with the engine's ticks and some with its pictures. Where the two come out of step nothing can be told.
        ulong frame = Engine.GetProcessFrames();
        _ticks += frame - _frame == 1 ? 1 : 2;
        _frame = frame;
        var all = sights().ToList();
        _most = Math.Max(_most, all.Count);
        foreach (var p in all)
        {
            _met.Add(p.Who);
            float far = p.At.DistanceTo(eye);
            if (!_last.TryGetValue(p.Who, out var last)) _last[p.Who] = last = new Seen { At = p.At, Yaw = p.Yaw, Swing = 99, Tick = _ticks, Near = p.Near };
            string where = $"{p.What}, {far:0} m off";
            if (last.Tick == _ticks - 1)
            {
                float step = ((p.At - last.At) with { Y = 0 }).Length(), swing = Mathf.AngleDifference(last.Yaw, p.Yaw) / dt;
                if (step > .05f) Tell("jumps, m a tick", p.Who, step, where);
                if (Math.Abs(swing) > 3.6f) Tell("spins, rad/s", p.Who, Math.Abs(swing), where);
                if (last.Swing < 90 && Math.Abs(swing - last.Swing) > 1.2f && far < 40) Tell("turns with a jerk, rad/s a tick", p.Who, Math.Abs(swing - last.Swing), where);
                bool gait = Acting.Gait(p.Shape.Clip);
                last.Moon = step / dt > .5f && !gait ? last.Moon + dt : 0;
                last.Tread = step / dt < .03f && gait ? last.Tread + dt : 0;
                if (last.Moon > .3f) Tell("goes on without walking, s", p.Who, last.Moon, where);
                if (last.Tread > .6f) Tell("walks on the spot, s", p.Who, last.Tread, where);
                last.Still = !p.Standing && step / dt < .05f ? last.Still + dt : 0;
                if (p.Stuck > 6) Tell("stuck, s", p.Who, p.Stuck, where);
                last.Swing = swing;
            }
            else if (last.Tick < _ticks - 2 && far < 100) Tell("(comes back into sight)", p.Who, far, where);
            (last.At, last.Yaw, last.Tick, last.Near) = (p.At, p.Yaw, _ticks, p.Near);
        }
        foreach (var (who, last) in _last)
            if (last.Tick is var t && t < _ticks && t >= _ticks - 2 && last.At.DistanceTo(eye) is var far && far < 100) { Tell("(goes out of sight)", who, 100 - far, $"{far:0} m off"); last.Tick -= 3; }
        if (_ticks % 6 != 0) return;
        foreach (var p in all)
        {
            _samples++;
            if (!p.Standing) { _walking++; _speed += p.Speed; }
            if (p.Talks) _talking++;
            if (p.Standing && Math.Abs(p.Kerb) < 1.2f) { if (p.Kerb > .3f) _aside++; else _middle++; }
            if (p.Standing && Math.Abs(p.Kerb) < .3f && p.Shape.Clip != Clip.Shuffle && _ticks % 60 == 0) Tell("(stands in the way)", p.Who, .3f - p.Kerb, p.What);
            _clips[p.Shape.Clip.ToString()] = _clips.GetValueOrDefault(p.Shape.Clip.ToString()) + 1;
            if (_ticks % 60 == 0)
                foreach (var q in all)
                    if (q.Who != p.Who && q.At.DistanceSquaredTo(p.At) < 2.5f * 2.5f && q.Shape.Look.Rig == p.Shape.Look.Rig)
                        Tell(q.Shape.Look == p.Shape.Look ? "(look alike, side by side)" : "(one face, side by side)", p.Who, 2.5f - q.At.DistanceTo(p.At), $"{p.Shape.Look.Rig.Id}{p.Shape.Look.Cut} {p.What} and {q.What}");
            if (!p.Near) continue;
            var body = new Body(new(p.At.X, p.At.Z), p.Yaw, p.Pass.Build);
            using var query = new PhysicsShapeQueryParameters3D
            {
                Shape = new CylinderShape3D { Height = .9f, Radius = .12f }, CollisionMask = 1 | 8, Transform = new(Basis.Identity, p.At + Vector3.Up * 1.1f)
            };
            if (space.IntersectShape(query, 1) is { Count: > 0 } wall) Tell("in a wall", p.Who, 1, $"{p.What}, in {((Node)wall[0]["collider"].AsGodotObject()).Name}");
            foreach (var q in all)
            {
                if (!q.Near || q.Who == p.Who || q.At.DistanceSquaredTo(p.At) > 1 || p.Who.GetHashCode() > q.Who.GetHashCode()) continue;
                float gap = body.From(new Body(new(q.At.X, q.At.Z), q.Yaw, q.Pass.Build)).Gap;
                if (gap < -.03f) Tell("in one another, m", p.Who, -gap, $"{p.What} and {q.What}");
                else if (gap < .05f) Tell("(shoulder to shoulder, m)", p.Who, -gap, $"{p.What} and {q.What}");
            }
        }
    }

    internal IEnumerable<string> Report(string name)
    {
        yield return $"KTM CROWD {name}: {_ticks / 60f:0} s, {_met.Count} people, at most {_most} in sight, {100f * _walking / Math.Max(1, _samples):0} % walking at {_speed / Math.Max(1, _walking):0.00} m/s, {100f * _talking / Math.Max(1, _samples):0} % talking, standing by the wall {_aside}, in the way {_middle}";
        yield return $"KTM CROWD {name}: " + string.Join(", ", _clips.OrderByDescending(s => s.Value).Select(s => $"{s.Key} {100f * s.Value / Math.Max(1, _samples):0.0} %"));
        foreach (var (what, (count, worst, first)) in _found) yield return $"KTM CROWD {name} {(what[0] == '(' ? "note" : "FAIL")} {what}: {count} people, worst {first}";
    }
}
