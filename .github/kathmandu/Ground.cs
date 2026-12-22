using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

// Copied into the hosted review build only. Keep the camera and weather reproducible.
public partial class City
{
    private async void ReviewGround()
    {
        if (!_checking) return;
        try
        {
            var lens = new Camera3D { Near = .055f, Far = 18000, Fov = 68 };
            AddChild(lens);
            lens.MakeCurrent();
            _hud.Hide();
            async Task Shot(string name, Vector3 eye, Vector3 aim)
            {
                lens.Position = eye;
                lens.LookAt(aim);
                lens.ResetPhysicsInterpolation();
                ulong start = Time.GetTicksMsec();
                for (int i = 0; i < 4; i++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = GetViewport().GetTexture().GetImage();
                if (frame.SavePng(Path.Combine(_probe, name + ".png")) != Error.Ok) throw new IOException(name);
                GD.Print($"GROUND {name} eye={eye} rain={_valley.Day.Rain:F2} four_frames_ms={Time.GetTicksMsec()-start} " +
                    $"draws={Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} " +
                    $"triangles={Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)}");
            }
            async Task Lane(string name, Vector3 a, Vector3 b, float station, float across, float ahead)
            {
                var d = a.DirectionTo(b);
                var side = d.Cross(Vector3.Up);
                var eye = a + d * station + side * across;
                var aim = a + d * (station + ahead) + side * (across * .67f);
                await Shot(name, eye + Vector3.Up * (_valley.Grade.Height(eye) + 1.57f),
                    aim + Vector3.Up * _valley.Grade.Height(aim));
            }
            await Shot("basin", new(-185, 555, 721), new(65, 0, -180));
            await Shot("terrace", new(-590, 96, 142), new(-513, 0, -16));
            await Shot("confluence", new(-560,160,1190), new(-612,0,939));
            await Shot("dhobi", new(20,110,-813), new(140,0,-1030));
            var yard = StreetDetail.Centre;
            yard.Y = _valley.Grade.Height(yard);
            await Shot("courtyard", yard - StreetDetail.Axis * 5 + Vector3.Up * 1.72f, yard + StreetDetail.Across * 2);
            var plaza = P(-40, 390);
            var shrine = P(-55, 412);
            await Shot("patan", plaza + Vector3.Up * (_valley.Grade.Height(plaza) + 1.65f),
                shrine + Vector3.Up * (_valley.Grade.Height(shrine) + 2.9f));
            var ring = Stupa + P(16, 20);
            await Shot("boudha", ring + Vector3.Up * (_valley.Grade.Height(ring) + 1.52f),
                ring + P(-5, 1) + Vector3.Up * _valley.Grade.Height(ring));
            var street = Array.Find(RoadSurface.Strips, r => r.Road.A == Gaushala && r.Road.B == Maitidevi);
            async Task Detail(string name, int bay)
            {
                var (stamp, type) = street.Stamp(bay);
                var target = street.Road.A + stamp.Y * street.Along + stamp.X * street.Side;
                var eye = target - street.Along * 1.65f + street.Side * .58f;
                GD.Print($"GROUND detail {name} station={stamp} type={type}");
                await Shot(name, eye + Vector3.Up * (_valley.Grade.Height(eye) + 1.31f),
                    target + Vector3.Up * _valley.Grade.Height(target));
            }
            await Detail("cover", 3);
            await Detail("repair", 2);
            await Lane("descent", Gate, Bridge, 18, 3.8f, 9);
            await Lane("brick", P(-582,-122), Ason, 32, -2.6f, 3.9f);
            await Lane("slab", P(-107,-395), Naxal, 35, 2.4f, 4);
            foreach (string phase in new[] { "dry", "rain" })
            {
                if (phase == "rain")
                {
                    _valley.Day.Monsoon = true;
                    _valley.Day.Advance(7.1f);
                    _valley.Sky.Step(.2f);
                }
                await Detail("pothole-"+phase, 0);
                await Lane("avenue-"+phase, Gaushala, Maitidevi, 24, 4.85f, 4.7f);
                if (phase == "rain")
                {
                    var rain = GetNode<MultiMeshInstance3D>("StreetRain").Multimesh;
                    int close = 0;
                    for (int i = 0; i < rain.VisibleInstanceCount; i++)
                    {
                        var drop = rain.GetInstanceTransform(i).Origin;
                        float height = drop.Y - _valley.Grade.Height(drop);
                        if (height is > 0 and < .75f) close++;
                    }
                    GD.Print($"GROUND rain within 75 cm of grade={close}");
                    if (close == 0) throw new InvalidOperationException("Rain ends above the road");
                }
                await Lane("stone-"+phase, Ason, Durbar, 65, -2.7f, 4);
                await Lane("earth-"+phase, P(-61,371), P(181,366), 25, -2.65f, 4.8f);
            }
            GD.Print("GROUND COMPLETE");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }
}
