using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class ValleyFlora
{
    internal IEnumerable<ulong> Tiles() => _meadows.Values.Concat(_woods.Values).Select(n => n.GetInstanceId());
}

internal sealed partial class Valley
{
    internal double FloraCost;
    internal HashSet<ulong> Tiles() => _flora.Tiles().ToHashSet();
    internal (int Missing, int Side, int AbsentSide) Stock(Vector3 eye, int frame)
    {
        int missing = 0, side = 0, absent = 0;
        foreach (var f in FrontsNear(eye, 78))
        {
            if (!Displayed(f, eye)) continue;
            bool outside = InFront(f, eye) <= -.3f;
            if (outside) side++;
            if (_setOut.TryGetValue(f, out var shop) && shop.Visible) continue;
            missing++;
            if (outside) absent++;
            GD.Print($"APPROACH FRONT {frame} {f.At} distance={f.At.DistanceTo(eye):F2} face={InFront(f, eye):F2} outside={f.Outside}");
        }
        return (missing, side, absent);
    }
}

public partial class City
{
    private bool _reviewForward, _reviewRun;

    private async void ReviewCity()
    {
        if (!_checking) return;
        try
        {
            bool shoulder = OS.GetEnvironment("VIEW_MODE") == "shoulder";
            _outsideView = shoulder;
            var centre = _valley.Boudhanath.Centre;
            var shrine = GetNode<Node3D>("Boudhanath");
            var guru = shrine.GetNode<Node3D>("GuruLhakhang");
            var process = System.Diagnostics.Process.GetCurrentProcess();
            int index = 0;
            HashSet<ulong> previous = [];
            var rows = new List<string> { "frame,leg,x,z,eyeZ,ms,rssMB,staticMB,fronts,prepMS,jump,tiles,newTiles,guests,inView,missing,stockMissing,draws,tris,third,floraMS,side,absentSide" };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var lane = BoudhaHouses.Alleys[0].Bearing;
            Vector3 Axis(float a) => new(Mathf.Sin(a), 0, Mathf.Cos(a));
            void Stage(Vector3 p, float yaw)
            {
                _feet.Velocity = Vector3.Zero;
                _feet.Position = p + Vector3.Up * .055f;
                ResetOnFootCamera();
                _yaw = yaw;
                _pitch = -.04f;
            }
            async Task Frame(string leg, bool save = false)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                double ms = clock.Elapsed.TotalMilliseconds;
                process.Refresh();
                var eye = _camera.GlobalPosition;
                var tiles = _valley.Tiles();
                var front = _valley.LastFrontPass;
                int total = 0, seen = 0, missing = 0;
                foreach (var g in _visitors.Sights())
                {
                    total++;
                    var at = g.At + Vector3.Up * .9f;
                    if (at.DistanceTo(eye) > 170 || at.DistanceTo(eye) < 1.6f || !_camera.IsPositionInFrustum(at)) continue;
                    seen++;
                    if (!_troupe.Drew(g.Shape)) missing++;
                }
                var cost = ViewCost.Drawn();
                var stock = _valley.Stock(eye, index);
                string row = FormattableString.Invariant($"{index},{leg},{Player.X:F2},{Player.Z:F2},{eye.Z:F2},{ms:F2},{process.WorkingSet64 / 1048576},{OS.GetStaticMemoryUsage() / 1048576},{front.Built},{front.Milliseconds:F3},{(front.Jump?1:0)},{tiles.Count},{tiles.Except(previous).Count()},{total},{seen},{missing},{stock.Missing},{cost.Calls},{cost.Faces},{(_showShoulder?1:0)},{_valley.FloraCost:F3},{stock.Side},{stock.AbsentSide}");
                rows.Add(row);
                GD.Print("APPROACH " + row);
                previous = tiles;
                if (save)
                {
                    using var image = GetViewport().GetTexture().GetImage();
                    if (image.SaveJpg(Path.Combine(_probe, $"{index:D3}-{leg}.jpg"), .91f) != Error.Ok) throw new IOException(leg);
                }
                index++;
                clock.Restart();
            }
            GD.Print($"APPROACH {RenderingServer.GetVideoAdapterName()} {GetViewport().GetVisibleRect().Size} shoulder={shoulder}");
            await Frame("fresh", true);
            await Frame("fresh");
            Stage(P(677.55f, 150.5f) with { Y = .02f }, 1.06f);
            await Frame("passport");
            await Frame("passport");
            Interact();
            if (Panel != Page.Passport) throw new InvalidOperationException("Passport");
            Select();
            await Frame("passport");
            Trip.Stow();
            Toast = 0;
            var entry = centre + Axis(lane) * (BoudhaPlan.Backs + 1);
            Stage(entry with { Y = _valley.Grade.Height(entry) }, lane);
            await Frame("arrival", true);
            for (int i = 0; i < 8; i++) await Frame("settle", i == 7);
            _reviewRun = _reviewForward = true;
            for (int i = 0; i < 38 && (Player - centre).Length() > 52.7f; i++) await Frame("sprint", true);
            _reviewRun = _reviewForward = false;
            await Frame("square", true);
            await Frame("square", true);
            if ((Player - centre).Length() > 56) throw new InvalidOperationException($"Alley blocked at {Player}");
            for (int i = 0; i < 4; i++)
            {
                _yaw = lane + (i % 2 == 0 ? Mathf.Pi : 0);
                await Frame("turn", true);
                await Frame("hold", true);
                await Frame("hold", true);
            }
            Stage(centre + P(0, 68), 0);
            for (int i = 0; i < 6; i++) await Frame("start", i == 0);
            _guruControl = true;
            _reviewRun = true;
            for (int leg = 0; leg < 4; leg++)
            {
                _guruWalk = leg % 2 == 0 ? Vector3.Forward : Vector3.Back;
                for (int i = 0; i < 32; i++)
                {
                    await Frame("boundary" + leg, i % 3 == 0);
                    if (leg % 2 == 0 ? Player.Z < -340 : Player.Z > -332) break;
                }
            }
            _guruControl = _reviewRun = false;
            _guruWalk = Vector3.Zero;
            var roof = guru.ToGlobal(new(2.8f, 10.42f, -.84f));
            float bearing = Mathf.Atan2(roof.X - centre.X, roof.Z - centre.Z);
            Stage(roof, bearing);
            _pitch = .095f;
            for (int i = 0; i < 16; i++)
            {
                _yaw = bearing + .09f * (i - 7);
                await Frame("roof", true);
            }
            File.WriteAllLines(Path.Combine(_probe, "route.csv"), rows);
            foreach (string part in new[] { "Dome", "Harmika", "Spire", "Parasol", "Plinths" })
            {
                var chain = shrine.GetChildren().OfType<MeshInstance3D>().Where(n => n.Name.ToString().StartsWith(part, StringComparison.Ordinal) && n.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly).ToArray();
                var points = chain.Select(n => n.GlobalTransform * (n.CustomAabb.Size == Vector3.Zero ? n.GetAabb() : n.CustomAabb).GetCenter()).ToArray();
                int gaps = 0, doubles = 0;
                for (int r = 7000; r < 21300; r++)
                {
                    var eye = centre + new Vector3(0, 12, r * .01f);
                    int count = 0;
                    for (int j = 0; j < chain.Length; j++)
                    {
                        float d = points[j].DistanceTo(eye);
                        if (d >= chain[j].VisibilityRangeBegin && (chain[j].VisibilityRangeEnd == 0 || d < chain[j].VisibilityRangeEnd)) count++;
                    }
                    if (count == 0) gaps++;
                    if (count > 1) doubles++;
                }
                GD.Print($"APPROACH LOD {part} levels={chain.Length} gaps={gaps} doubles={doubles} spread={points.Max(p => p.DistanceTo(points[0])):F4}");
            }
            GD.Print("APPROACH COMPLETE");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
