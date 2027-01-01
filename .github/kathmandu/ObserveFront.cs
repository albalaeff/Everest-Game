using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Everest.Kathmandu.Streets;
namespace Everest.Kathmandu;

// Compiled only into the disposable #823 Windows observation build.
public partial class City
{
    private async void ObserveFront()
    {
        try
        {
            if (!_checking) throw new InvalidOperationException("Missing output folder");
            var day = _valley.Day;
            var centre = _valley.Boudhanath.Centre;
            var lens = centre + P(0, 54);
            var probe = GetNode<ReflectionProbe>("SquareReflection");
            var drops = GetNode<MultiMeshInstance3D>("StreetRain").Multimesh;
            var bed = GetNode<AudioStreamPlayer>("RainAmbience");
            int bus = AudioServer.GetBusIndex(bed.Bus);
            var filter = (AudioEffectLowPassFilter)AudioServer.GetBusEffect(bus, 0);
            async Task Ticks(int n)
            {
                for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            void At(Vector3 point, float yaw, float pitch)
            {
                _feet.Velocity = Vector3.Zero;
                _feet.Position = point with { Y = _valley.Grade.Height(point) + .1f };
                _feet.ResetPhysicsInterpolation();
                _yaw = yaw;
                _pitch = pitch;
            }
            var rows = new List<string> { "phase,elapsed_ms,frame_ms,physics_ticks,rain,pools,drops,reflection,focus" };
            async Task TimeDraws(string phase, ulong ticks)
            {
                var ms = new List<double>();
                var begin = Time.GetTicksUsec();
                var previous = begin;
                var start = Engine.GetPhysicsFrames();
                while (Engine.GetPhysicsFrames() - start < ticks)
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var now = Time.GetTicksUsec();
                    double dt = (now - previous) * .001;
                    previous = now;
                    ms.Add(dt);
                    rows.Add(FormattableString.Invariant($"{phase},{(now-begin)*.001:F3},{dt:F3},{Engine.GetPhysicsFrames()-start},{day.Rain:F5},{day.Puddles:F5},{drops.VisibleInstanceCount},{probe.Visible},{DisplayServer.WindowIsFocused(0)}"));
                }
                ms.Sort();
                GD.Print($"FRONT {phase} n={ms.Count} p50={ms[ms.Count/2]:F2} p95={ms[(int)(ms.Count*.95)]:F2} max={ms[^1]:F2} rain={day.Rain} water={day.Puddles} wetness={day.Wetness} probe={probe.Visible}");
                File.WriteAllLines(Path.Combine(_probe, "frames.csv"), rows);
            }
            async Task Shot(string name)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                image.SavePng(Path.Combine(_probe, name + ".png"));
            }
            async Task Capture(string place)
            {
                int rate = (int)AudioServer.GetMixRate(), n = 3 * rate;
                int slot = AudioServer.GetBusEffectCount(bus), master = AudioServer.GetBusEffectCount(0);
                using var tap = new AudioEffectCapture { BufferLength = 6 };
                using var mix = new AudioEffectCapture { BufferLength = 6 };
                AudioServer.AddBusEffect(bus, tap);
                AudioServer.AddBusEffect(0, mix);
                try
                {
                    var until = Time.GetTicksMsec() + 8000;
                    while (Math.Min(tap.GetFramesAvailable(), mix.GetFramesAvailable()) < n && Time.GetTicksMsec() < until)
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    void Save(AudioEffectCapture cap, string source)
                    {
                        if (cap.GetFramesAvailable() < n) { GD.Print($"FRONT short sample {place} {source}"); return; }
                        var frames = cap.GetBuffer(n);
                        byte[] data = new byte[n * 4];
                        double l = 0, r = 0;
                        float peak = 0;
                        for (int i = 0; i < n; i++)
                        {
                            float a = frames[i].X, b = frames[i].Y;
                            l += a * a;
                            r += b * b;
                            peak = Math.Max(peak, Math.Max(Math.Abs(a), Math.Abs(b)));
                            BitConverter.TryWriteBytes(data.AsSpan(i*4), (short)(Math.Clamp(a,-1,1) * 32767));
                            BitConverter.TryWriteBytes(data.AsSpan(i*4+2), (short)(Math.Clamp(b,-1,1) * 32767));
                        }
                        using var clip = new AudioStreamWav { MixRate = rate, Stereo = true, Format = AudioStreamWav.FormatEnum.Format16Bits, Data = data };
                        clip.SaveToWav(Path.Combine(_probe, $"{source}-{place}.wav"));
                        GD.Print($"FRONT AUDIO {place} {source} n={n} rmsL={Math.Sqrt(l/n):F6} rmsR={Math.Sqrt(r/n):F6} peak={peak:F6} db={10*Math.Log10((l+r)/(2*n)):F2} cutoff={filter.CutoffHz:F0} cover={StreetWeather.CoverAt(Player+Vector3.Up)}");
                    }
                    Save(tap,"rain");
                    Save(mix,"mix");
                }
                finally
                {
                    AudioServer.RemoveBusEffect(bus,slot);
                    AudioServer.RemoveBusEffect(0,master);
                }
                await Shot(place);
            }
            GD.Print($"FRONT GPU {RenderingServer.GetVideoAdapterName()} resolution={GetViewport().GetVisibleRect().Size} scale={GetViewport().Scaling3DScale} driver={AudioServer.GetDriverName()} output={AudioServer.OutputDevice} mix={AudioServer.GetMixRate()} physics={Engine.PhysicsTicksPerSecond}");
            _guruControl = true;
            _guruWalk = Vector3.Zero;
            Trip.Clear();
            Trip.Stow();
            _outsideView = false;
            _camera.MakeCurrent();
            day.Advance((float)((24 - day.LocalHour + 8.25) * 300));
            At(lens,0,.15f);
            ResetLuggage();
            await Ticks(180);
            await Shot("clear");
            await Ticks(36);
            await TimeDraws("dry",240);
            using var key = new InputEventKey { Keycode = Key.F7, Pressed = true };
            Handle(key);
            await TimeDraws("front",720);
            await TimeDraws("storm",240);
            await Capture("outside");
            var front = _valley.FrontsNear(centre,67).Where(f=>f.Awning).OrderBy(f=>f.At.DistanceSquaredTo(lens)).First();
            var normal = Vector3.Back.Rotated(Vector3.Up, front.Yaw);
            At(front.At + normal * .56f, front.Yaw + Mathf.Pi,-.1f);
            await Ticks(105);
            await Capture("shelter");
            At(front.At + normal * 2.15f, front.Yaw,-.32f);
            await Ticks(105);
            await Capture("return");
            var guru = GetNode<Node3D>("Boudhanath/GuruLhakhang").GlobalTransform;
            At(guru * new Vector3(0,0,3.62f),guru.Basis.GetEuler().Y,-.44f);
            await Ticks(80);
            await Shot("entrance");
            GD.Print($"FRONT GURU tread={StreetWeather.CoverAt(guru * new Vector3(0,.17f,.48f))} upper={StreetWeather.CoverAt(guru * new Vector3(0,6.38f,.75f))}");
            async Task Cross(string label, float goal)
            {
                var local = guru.AffineInverse();
                int changes = 0, dry = 0, wet = 0, lost = 0;
                float original = (local * Player).Z;
                float direction = Math.Sign(goal - original);
                float prev = StreetWeather.CoverAt(Player + Vector3.Up);
                for (int frame = 0; frame < 190; frame++)
                {
                    var position = local * Player;
                    if ((goal-position.Z) * direction < .1f) break;
                    _guruWalk = guru.Basis.Z * direction;
                    await Ticks(1);
                    var current = StreetWeather.CoverAt(Player+Vector3.Up);
                    if (current != prev) changes++;
                    prev = current;
                    if (current > 0) dry++; else wet++;
                    if (!_feet.IsOnFloor()) lost++;
                }
                _guruWalk = Vector3.Zero;
                await Ticks(65);
                GD.Print($"FRONT WALK {label} local={local*Player} changes={changes} covered={dry} exposed={wet} lost={lost} filter={filter.CutoffHz:F0}");
                await Shot(label);
            }
            await Cross("entry", -1.1f);
            using var cameraKey = new InputEventKey { Keycode = Key.C, Pressed = true };
            Handle(cameraKey);
            _yaw += Mathf.Pi;
            _pitch = -.18f;
            await Ticks(45);
            await Cross("exit", 3.0f);
            Handle(cameraKey);
            At(lens,0,.15f);
            await Ticks(150);
            Handle(key);
            await TimeDraws("recovery",510);
            await Shot("after");
            GD.Print($"FRONT COMPLETE rain={day.Rain} pools={day.Puddles} drops={drops.VisibleInstanceCount}");
            GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
