using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class City
{
    // For ShootBazaar: "name:=Walk:way[:every]" walks the player along a way as one does with W and the mouse: straight on, and round
    // whoever is in the way. It says where they were held up, and by what. The way is one of those below or places like
    // "x,z;x,z;x,z", in metres from Asan. With every, a picture of what they see is taken each so many metres and once at the
    // end; without, it runs --headless. Round the stupa it also looks for anything solid on the lines that are to stay free.
    private async Task Walk(string folder, string name, string way, float every, int settle)
    {
        const float pace = 2.55f, ahead = 1.8f;
        static void Forward(bool down)
        {
            using var key = new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = down };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
        var path = KnownWay(way);
        List<string> faults = way == "round" ? [.. RoundObstacles()] : [];
        var waits = new List<string>();
        var along = new float[path.Length];
        for (int i = 1; i < path.Length; i++) along[i] = along[i - 1] + path[i - 1].DistanceTo(path[i]);
        float far = along[^1];
        Vector3 On(float metres)
        {
            int i = Array.FindIndex(along, a => a > metres);
            return i < 0 ? path[^1] : path[i - 1].Lerp(path[i], (metres - along[i - 1]) / (along[i] - along[i - 1]));
        }
        GetViewport().Disable3D = true;
        if (GetNodeOrNull<Node3D>("Suitcase") is { } bag) bag.Visible = false;
        Trip.Clear();
        Trip.Stow();
        Vehicle.Driving = _outsideView = _turning = false;
        (_feet.CollisionLayer, _feet.CollisionMask) = (32, Walls | 4 | Traffic | People);
        var first = path[0].DirectionTo(On(1));
        (_yaw, _pitch) = (Atan2(-first.X, -first.Z), -.06f);
        for (int i = 0; i < settle; i++)
        {
            _feet.Position = path[0] with { Y = _valley.Grade.WalkHeight(path[0]) + .05f };
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        _camera.MakeCurrent();
        async Task Picture(float metres)
        {
            GetViewport().Disable3D = false;
            for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            image.SaveJpg(Path.Combine(folder, $"{name}-{metres:000}.jpg"), .93f);
            GetViewport().Disable3D = true;
        }
        float gone = 0, seconds = 0, held = 0, longest = 0, all = 0, next = every > 0 ? 0 : float.MaxValue;
        string by = "nothing";
        Forward(true);
        for (; gone < far - .3f && seconds < 10 + 2 * far / pace; seconds += 1 / 60f)
        {
            // How far along they are: the nearest point of the way from where they were.
            var here = Player with { Y = 0 };
            float was = gone;
            for (float g = was; g < Min(far, was + ahead); g += .05f) if (here.DistanceSquaredTo(On(g)) < here.DistanceSquaredTo(On(gone))) gone = g;
            // Straight for a point further on; round whoever is in the way, by the smaller turn.
            var at = _feet.GlobalTransform.Translated(Vector3.Up * .1f);
            var on = On(Min(far, gone + ahead)) - here;
            if (_feet.TestMove(at, on)) on = On(Min(far, gone + ahead / 2)) - here;
            float turn = new[] { 0, .35f, -.35f, .7f, -.7f, 1.05f, -1.05f }.FirstOrDefault(t => !_feet.TestMove(at, on.Rotated(Vector3.Up, t)));
            on = on.Rotated(Vector3.Up, turn);
            _yaw = Mathf.RotateToward(_yaw, Atan2(-on.X, -on.Z), 4 / 60f);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (seconds > .5f && _feet.Velocity with { Y = 0 } is var v && v.Length() < .6f)
            {
                (held, all) = (held + 1 / 60f, all + 1 / 60f);
                longest = Max(longest, held);
                var hits = Enumerable.Range(0, _feet.GetSlideCollisionCount()).Select(i => _feet.GetSlideCollision(i)).Where(c => Abs(c.GetNormal().Y) < .7f);
                if (hits.FirstOrDefault() is { } hit) by = Called(hit.GetCollider());
                if (held > 8) break;
            }
            else
            {
                if (held > .4f) waits.Add($"{held:F1} s after {gone:F0} m by {by}");
                held = 0;
            }
            if (gone < next) continue;
            await Picture(next);
            next += every;
        }
        Forward(false);
        if (every > 0) await Picture(gone);
        if (gone < far - .3f) faults.Add($"came only {gone:F0} m of {far:F0}, to {Player - Ason}, held by {by}");
        if (longest > 2.5f) faults.Add($"stood still for {longest:F1} s");
        GD.Print($"WALK {name}: {gone:F0} m in {seconds:F0} s ({far / pace:F0} s with nobody about), held up for {all:F1} s in all, {longest:F1} s at most");
        foreach (string line in waits) GD.Print("WALK   " + line);
        foreach (string line in faults) GD.Print("WALK FAULT " + line);
        GD.Print($"WALK {name} {(faults.Count == 0 ? "PASS" : "FAIL")}");
    }

    // Once round the stupa with it on the right, past the tables before the shops in the south-west, round the great wheel in
    // its room, or out by one of the four alleys and back.
    private static Vector3[] KnownWay(string name)
    {
        static Vector3 At(float house, float far, float aside = 0)
        {
            float bearing = house * BoudhaSquare.House;
            return (Stupa + Shrine.Kit.Way(bearing) * far + new Vector3(Cos(bearing), 0, -Sin(bearing)) * aside) with { Y = 0 };
        }
        const float beside = BoudhaSquare.GreatWheel + .75f, room = BoudhaSquare.WheelRoom, behind = BoudhaSquare.WheelRoomOut + 1.3f;
        if (name.StartsWith("alley", StringComparison.Ordinal))
        {
            float house = BoudhaHouses.Alleys[name[^1] - '0'].Bearing / BoudhaSquare.House;
            return [.. new[] { BoudhaPlan.Kora, BoudhaPlan.Fronts, BoudhaPlan.Backs + 1, BoudhaPlan.Fronts, BoudhaPlan.Kora }.Select(r => At(house, r))];
        }
        return name switch
        {
            "shechen" => [Stupa + P(0, -BoudhaPlan.Kora), .. ShechenPlan.Approach.Select(Shechen.Site.World),
                Shechen.Site.Point(0, 23), Shechen.Site.Point(0, 11), Shechen.Site.Point(0, 3),
                Shechen.Site.Point(0, -2), Shechen.Site.Point(0, -13.8f)],
            "round" => [.. Enumerable.Range(0, 361).Select(i => At(-i * BoudhaPlan.Houses / 360f, BoudhaPlan.Kora))],
            "tables" => [.. Enumerable.Range(0, 21).Select(i => At(43.7f - i * .25f, BoudhaSquare.TableOut - 1.2f))],
            "wheel" => [At(room, BoudhaPlan.Kora, -beside), At(room, behind - 1.2f, -beside), At(room, behind, -1), At(room, behind, 1), At(room, behind - 1.2f, beside), At(room, BoudhaPlan.Kora, beside)],
            _ => [.. name.Split(';').Select(p => p.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray()).Select(p => (Ason + P(p[0], p[1])) with { Y = 0 })]
        };
    }

    private static string Called(GodotObject thing) => thing is Node node ? $"{node.GetParent()?.Name}/{node.Name}" : "nothing";

    // Every solid thing on the lines that are to stay free: by the wheels, along the band where the pilgrims walk, and down the lanes.
    private IEnumerable<string> RoundObstacles()
    {
        const float step = .25f, slice = Tau / BoudhaPlan.Sides;
        var lines = new List<(string Line, Vector3 At)>();
        for (float a = 0; a < Tau; a += step / BoudhaPlan.Kora)
        {
            var way = Shrine.Kit.Way(a);
            lines.Add(("by the wheels", way * ((BoudhaPlan.Wall + Beside) / Cos(a - Round(a / slice) * slice))));
            foreach (float r in new[] { BoudhaPlan.KoraIn, BoudhaPlan.Kora, BoudhaPlan.KoraOut }) lines.Add(($"{r} m out", way * r));
        }
        for (int lane = 0; lane < 4; lane++)
            for (float r = BoudhaPlan.KoraOut; r < BoudhaPlan.LaneEnd; r += step)
                foreach (float aside in new[] { -1.2f, 0, 1.2f }) lines.Add(($"in lane {lane}", new Vector3(aside, 0, r).Rotated(Vector3.Up, lane * PI / 2)));
        void ClearWalk(Vector3[] path)
        {
            for (int i = 1; i < path.Length; i++)
            {
                var from = path[i-1];
                var to = path[i];
                for (float t = 0; t < from.DistanceTo(to); t += step)
                    lines.Add(("on the walk to Shechen", from.MoveToward(to,t) - Stupa));
            }
        }
        ClearWalk(KnownWay("shechen"));
        // Test both shoulders past the stepped shops, the narrow drain
        // covers and the two open iron leaves as well as the walking line.
        for (int i=4;i<=ShechenPlan.Approach.Length-3;i++)
        {
            var a = Shechen.Site.World(ShechenPlan.Approach[i-1]);
            var b = Shechen.Site.World(ShechenPlan.Approach[i]);
            var d = a.DirectionTo(b);
            foreach (int s in new[] {-1,1})
            {
                var shoulder = d.Cross(Vector3.Up)*(.74f*s);
                ClearWalk([a+d+shoulder,b-d+shoulder]);
            }
        }
        ClearWalk([Shechen.Site.Point(0,-13.8f), Shechen.Site.Point(9.5f,-13.85f), Shechen.Site.Point(9.5f,-3),
            Shechen.Site.Point(0,-2), Shechen.Site.Point(-4.83f,-3.85f)]);
        using var shape = new CapsuleShape3D { Radius = .25f, Height = 1.6f };
        using var wide = new CapsuleShape3D { Radius = .34f, Height = 1.90f };
        using var query = new PhysicsShapeQueryParameters3D { Shape = shape, CollisionMask = 1 | 4 };
        var found = new Dictionary<(string, string), (int Count, Vector3 First)>();
        foreach (var (line, p) in lines)
        {
            var at = Stupa + p;
            bool compound = line == "on the walk to Shechen";
            if (compound && query.Shape != wide) query.Shape = wide;
            query.Transform = new(Basis.Identity, at with { Y = _valley.Grade.WalkHeight(at) + 1.05f });
            foreach (var hit in GetWorld3D().DirectSpaceState.IntersectShape(query, 4))
            {
                var key = (line, Called(hit["collider"].AsGodotObject()));
                found[key] = found.TryGetValue(key, out var f) ? f with { Count = f.Count + 1 } : (1, p);
            }
        }
        return found.Select(f => $"{f.Key.Item2} stands {f.Key.Item1}, at {f.Value.First:F1} and {f.Value.Count - 1} more places");
    }
}
