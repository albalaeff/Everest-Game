using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu.Birds;
using Godot;
using static Everest.Kathmandu.PigeonLoft;

namespace Everest.Kathmandu;

public partial class City
{
    // The birds against the real river, bridges, houses and poles. How they move is tested without the engine.
    private void CheckBirds()
    {
        const float dt = 1 / 60f, water = ValleyTerrain.Waterline;
        var birds = _valley.Birds;
        void Fail(string what) => throw new InvalidOperationException(what);
        // Seen from the air, where nobody frightens them.
        var anchor = Streets.P(477, 74) + Vector3.Up * 20;
        var wildlife = GetNode<Node3D>("ValleyBirds");
        var duck = wildlife.GetNode<Node3D>("Shelduck4");
        var mate = wildlife.GetNode<Node3D>("Shelduck5");
        var previous = Vector3.Zero;
        float apart = 20;
        for (int i = 0; i < 3600; i++)
        {
            birds.Step(dt, anchor, 0, 8);
            var position = duck.Position;
            apart = Math.Min(apart, position.DistanceTo(mate.Position));
            if (!duck.Visible || !mate.Visible || _valley.Terrain.Sample(position.X, position.Z).Bank > -1 || Math.Abs(position.Y - water) > .001f || i > 0 && position.DistanceTo(previous) > .04f)
                Fail($"Shelduck lost river contact at {i}: {position}, {duck.Visible}, {mate.Visible}, bank {_valley.Terrain.Sample(position.X, position.Z).Bank}");
            previous = position;
        }
        if (apart < .5f) Fail($"Shelducks {apart:F2} m apart");

        // Somebody runs at each pair along the bank, from either side.
        int flights = 0;
        float lowest = 99, longest = 0;
        for (int run = 0; run < birds.Raft.Pairs.Count * 2; run++)
        {
            var pair = birds.Raft.Pairs[run / 2];
            Shelduck[] both = [pair.Drake, pair.Duck];
            float z = pair.Drake.At.Z, side = run % 2 == 0 ? 1 : -1, t = 0;
            for (; t < 90 && (t < 8 || both.Any(b => b.Flying)); t += dt)
            {
                birds.Raft.People.Clear();
                birds.Raft.People.Add(new(481, water + 1.2f, z + side * Math.Max(1.5f, 24 - 6 * t)));
                birds.Raft.Step(dt);
                foreach (var b in both.Where(b => b.Doing == Paddling.Fly))
                {
                    float over = b.At.Y - birds.Under(b.At);
                    if (over < .02f) Fail($"Shelduck {over:F2} m over what lies below {G(b.At)}");
                    if (Math.Abs(b.At.X - 477) > 9) lowest = Math.Min(lowest, over);
                }
            }
            if (both.Any(b => b.Flying) || both.Any(b => Math.Abs(b.At.Z - z) < 25)) Fail($"Shelducks of reach {run / 2} did not get away: {pair.Drake.Doing} at {G(pair.Drake.At)}, {pair.Duck.Doing} at {G(pair.Duck.At)}");
            (flights, longest) = (flights + 1, Math.Max(longest, t));
        }
        birds.Raft.People.Clear();
        GD.Print($"KTM PASS river birds {apart:F2} m apart, {flights} flights of up to {longest:F0} s, {lowest:F1} m over the roofs");

        // The kites through a day and into the night.
        var perched = birds.Air.Kites.ToDictionary(k => k, _ => 0f);
        float near = 99, caught = 0;
        void Live(float seconds, float day)
        {
            birds.Air.Day = day;
            birds.Air.People.Clear();
            for (int i = 0; i < seconds * 60; i++)
            {
                birds.Air.Step(dt);
                foreach (var k in birds.Air.Kites)
                {
                    if (!k.Flying) perched[k] += dt;
                    caught += k.Cues.Count(c => c.What == "splash");
                    k.Cues.Clear();
                    if (i % 12 != 0 || !k.Flying || k.Doing is Soaring.Leave or Soaring.Land or Soaring.Stoop or Soaring.Climb) continue;
                    float over = k.At.Y - birds.Under(k.At);
                    if (over < (k.Doing == Soaring.Come ? .4f : 2)) Fail($"Kite {over:F2} m over what lies below {G(k.At)}, {k.Doing} for {k.Since:F1} s");
                    near = Math.Min(near, over);
                }
            }
        }
        Live(420, 1);
        int sat = perched.Count(p => p.Value > 3);
        Live(300, 0);
        int asleep = birds.Air.Kites.Count(k => k.Doing == Soaring.Sleep);
        birds.Air.Day = 1;
        GD.Print($"KTM PASS kites {near:F1} m over the city at the lowest, {sat} on poles by day and {asleep} asleep there at night, {caught:F0} catches off the river");
        if (sat < 3 || asleep < birds.Air.Kites.Count - 2) Fail("Kites found no poles");
    }

    // EVEREST_KTM_SHOTS "name:%Dabble:bearing,height,metres:fov:seconds[:pictures,ticks[:run]]": the next duck or kite that has been
    // at that for so long, from a bearing off its heading. A film stays with it; with "run" somebody runs at the ducks. --fixed-fps 60.
    private async Task ShootBird(Camera3D view, string[] part, string name)
    {
        float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        var from = part[2].Split(',').Select(Number).ToArray();
        int[] film = part.Length > 5 ? [.. part[5].Split(',').Select(int.Parse)] : [1, 1];
        bool run = part.Length > 6 && part[6] == "run";
        var birds = _valley.Birds;
        var far = Streets.P(477, 74) + Vector3.Up * 400;
        birds.Visitor = far;
        GetViewport().Disable3D = true;
        Winged? who = null;
        float z = birds.Raft.Birds[4].At.Z + 40;
        for (int i = 0; i < 60 * 600 && who is null; i++)
        {
            view.Position = Streets.P(477, 74) + Vector3.Up * 20;
            _feet.Position = view.Position + Vector3.Up * 14;
            if (run) birds.Visitor = new(480, ValleyTerrain.Waterline + 1, z -= 6 / 60f);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            who = part[1] == "%Skim"
                ? birds.Air.Kites.Find(k => k.Doing == Soaring.Stoop && k.At.Y - ValleyTerrain.Waterline < Number(part[4])
                    && k.Going.Y < -2 && Math.Abs(k.At.X - birds.Air.River.X) < 4)
                : birds.Find(part[1][1..], Number(part[4]));
        }
        if (who is null) { GD.Print($"BAZAAR {part[0]} no such bird"); return; }
        if (film[0] > 1) System.IO.Directory.CreateDirectory(name);
        float yaw = who.Yaw + Mathf.DegToRad(from[0]);
        view.Fov = Number(part[3]);
        for (int i = 0; i < film[0]; i++)
        {
            for (int k = 1; k < film[1]; k++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var at = G(who.At) + Vector3.Up * .05f;
            view.Position = at + new Vector3(MathF.Sin(yaw) * from[2], from[1], MathF.Cos(yaw) * from[2]);
            view.LookAt(at);
            _feet.Position = view.Position + Vector3.Up * 14;
            GetViewport().Disable3D = false;
            for (int k = i == 0 ? 0 : 1; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (who is Kite kite)
            {
                float water = ValleyTerrain.Waterline;
                float foot = Math.Min(kite.Pose.LeftFoot.At.Y, kite.Pose.RightFoot.At.Y);
                GD.Print(FormattableString.Invariant($"RIVER {i} {Engine.GetPhysicsFrames()} {kite.Doing} {kite.Since:F4} {kite.At.X:F4} {kite.At.Y-water:F4} {kite.At.Z:F4} {kite.Going.Y:F4} {kite.At.Y+foot-water:F4} {kite.Holding}"));
            }
            using var image = GetViewport().GetTexture().GetImage();
            image.SaveJpg(film[0] > 1 ? $"{name}/{i:000}.jpg" : name + ".jpg", .93f);
            GetViewport().Disable3D = true;
        }
        GetViewport().Disable3D = false;
        birds.Visitor = null;
        GD.Print($"BAZAAR {part[0]} t={Time.GetTicksMsec()} {who.At}");
    }
}
