using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

// This partial is compiled into the disposable inspection build only.
internal sealed partial class StreetLife
{
    internal void ReviewReflection() => _weather.ReviewReflection();

    internal void ReviewClock(int minute)
    {
        if (_day.Minute > minute) throw new InvalidOperationException("The city has passed this inspection time");
        _day.Advance((minute - _day.Minute) * 5f);
        GD.Print($"REVIEW CLOCK {_day.Minute} rain={_day.Rain} daylight={_day.Daylight}");
    }
}

// Run while the ground is wet. Advance only the capture scheduler, without
// adding 30 seconds of slow software draws to the measured transition.
internal sealed partial class StreetWeather
{
    internal void ReviewReflection()
    {
        var day = new Everest.Core.Kathmandu.CityDay(1) { Monsoon = true };
        day.Advance(12);
        var south = _centre + new Vector3(0, 1.7f, 68);
        var east = _centre + new Vector3(54, 1.7f, 0);
        Reflect(10, south, day);
        var initial = _probe.Position;
        if (!_probe.Visible || initial.DistanceSquaredTo(south) <= 13 * 13)
            throw new InvalidOperationException("Expected a wet lane outside the recapture radius");
        foreach (float bob in new[] { 0f, .025f })
        {
            Reflect(10, south + Vector3.Up * bob, day);
            if (_probe.Position != initial) throw new InvalidOperationException("Repeated stationary capture");
        }

        Reflect(.02f, east, day);
        var moved = _probe.Position;
        if (moved.DistanceSquaredTo(east) > 9)
            throw new InvalidOperationException("Reflection did not follow the circuit");
        day.Monsoon = false;
        day.Advance(7);
        Reflect(7, east, day);
        if (_probe.Position != moved) throw new InvalidOperationException("Reflection ignored cooldown");
        Reflect(3, east, day);
        if (_probe.Position == moved) throw new InvalidOperationException("Reflection ignored clearing sky");
        GD.Print($"REVIEW REFLECTION stationary=0 intervals=2 moved={moved} relit={_probe.Position}");
    }
}

// Copied into the disposable Windows build only. A waypoint supplies the forward
// axis to the stock on-foot controller. Physics, contacts and the camera stay live.
public partial class City
{
    private bool _reviewForward, _reviewRun;

    // Sample the post-filter rain and the complete game mix on the same
    // output clock. Only the isolated rain bus leaves the VM as a WAV.
    private async Task<double> ReviewRainAudio(int bus, string name)
    {
        int rate = (int)AudioServer.GetMixRate();
        int rainSlot = AudioServer.GetBusEffectCount(bus), masterSlot = AudioServer.GetBusEffectCount(0);
        using var rain = new AudioEffectCapture { BufferLength = 2 };
        using var master = new AudioEffectCapture { BufferLength = 2 };
        AudioServer.AddBusEffect(bus, rain);
        AudioServer.AddBusEffect(0, master);
        try
        {
            for (int i = 0; i < 20 && Math.Min(rain.GetFramesAvailable(), master.GetFramesAvailable()) < rate; i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            Vector2[] Read(AudioEffectCapture tap, string channel)
            {
                if (tap.GetFramesAvailable() < rate) throw new InvalidOperationException($"Short {channel} sample");
                var frames = tap.GetBuffer(rate);
                double left = 0, right = 0;
                float peak = 0;
                foreach (var frame in frames)
                {
                    left += frame.X * frame.X;
                    right += frame.Y * frame.Y;
                    peak = Math.Max(peak, Math.Max(Math.Abs(frame.X), Math.Abs(frame.Y)));
                }
                double l = Math.Sqrt(left / rate), r = Math.Sqrt(right / rate);
                GD.Print($"REVIEW PCM {name} {channel} frames={frames.Length} hz={rate} rmsL={l:F7} rmsR={r:F7} peak={peak:F5}");
                if (frames.Length != rate || !float.IsFinite(peak) || Math.Min(l, r) < .00001 || peak >= 1)
                    throw new InvalidOperationException($"Invalid, silent or clipped {channel} at {name}");
                return frames;
            }

            Read(master, "master");
            var samples = Read(rain, "rain");
            var pcm = new byte[rate * 4];
            double energy = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                var frame = samples[i];
                energy += frame.LengthSquared();
                BitConverter.TryWriteBytes(pcm.AsSpan(4 * i), (short)(frame.X * 32767));
                BitConverter.TryWriteBytes(pcm.AsSpan(4 * i + 2), (short)(frame.Y * 32767));
            }
            using var clip = new AudioStreamWav
            {
                MixRate = rate, Stereo = true, Format = AudioStreamWav.FormatEnum.Format16Bits, Data = pcm
            };
            if (clip.SaveToWav(Path.Combine(_probe, $"rain-{name}.wav")) != Error.Ok)
                throw new IOException($"Rain recording at {name}");
            return Math.Sqrt(energy / (2 * rate));
        }
        finally
        {
            AudioServer.RemoveBusEffect(0, masterSlot);
            AudioServer.RemoveBusEffect(bus, rainSlot);
        }
    }

    private async void ReviewCity()
    {
        if (!_checking) return;
        // Keep the established eye-level baselines and enter the 4×4 in the cockpit.
        _outsideView = false;

        async Task Ticks(int n)
        {
            for (int i = 0; i < n; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        void StartAt(Vector3 point, float yaw)
        {
            _feet.Velocity = Vector3.Zero;
            _feet.Position = point with { Y = _valley.Grade.Height(point) + .1f };
            _yaw = yaw;
            _pitch = -.045f;
        }
        float[]? priorSky = null;
        async Task View(string name, float yaw, float pitch, int settleTicks = 6)
        {
            _yaw = yaw;
            _pitch = pitch;
            await Ticks(settleTicks);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            if (image.SavePng(Path.Combine(_probe, name + ".png")) != Error.Ok)
                throw new IOException(name);
            GD.Print($"REVIEW VIEW {name} eye={_camera.Position} player={Player} yaw={yaw}");
            // In the fixed upward view, measure away from roofs and the HUD.
            // A field reset, flashing sky or failed shader must not pass on
            // the strength of a valid looking street below it.
            if (name == "skyBank" || name.StartsWith("skyDrift", StringComparison.Ordinal))
            {
                var pixels = new float[64 * 24];
                for (int y = 0; y < 24; y++)
                    for (int x = 0; x < 64; x++)
                        pixels[y * 64 + x] = image.GetPixel(image.GetWidth() * (40 + x) / 120, image.GetHeight() * (6 + y) / 90).G;
                float span = pixels.Max() - pixels.Min();
                float delta = priorSky == null ? 0 : pixels.Zip(priorSky, (a, b) => Math.Abs(a - b)).Average();
                GD.Print($"REVIEW SKY {name} span={span:F5} mean-step={delta:F6}");
                if (span < .02f || delta > .04f) throw new InvalidOperationException("Blank or discontinuous sky");
                priorSky = pixels;
            }
            // Keep a compact visual sample alongside the measurements even
            // after the one-day full-resolution artifacts have expired.
            if (name.StartsWith("sky", StringComparison.Ordinal) || name.StartsWith("taper", StringComparison.Ordinal) || name is "squareSun" or "squareFront" or "squareRain" or "squareAfter" or "wetStone"
                or "guruRain" or "guruSteps" or "poolRain" or "poolAfter" or "wetRings" or "wetStatue" or "afterStatue" or "dripline" or "underAwning" or "runFirst" or "runThird" or "hoodImpact")
            {
                image.Resize(704, 396, Image.Interpolation.Lanczos);
                string jpg = Convert.ToBase64String(image.SaveJpgToBuffer(.80f));
                for (int offset = 0; offset < jpg.Length; offset += 6000)
                    GD.Print($"REVIEW SAMPLE {name} {offset} {jpg.Substring(offset, Math.Min(6000, jpg.Length - offset))}");
            }
        }
        async Task Parked(string name, Vector3 at, float yaw, float pitch, params string[] labels)
        {
            StartAt(at, yaw);
            await View(name, yaw, pitch);
            foreach (string label in labels)
            {
                var vehicle = GetNodeOrNull<Node3D>("ParkedTransport/" + label);
                if (vehicle == null || !vehicle.IsVisibleInTree() ||
                    !_camera.IsPositionInFrustum(vehicle.GlobalPosition + Vector3.Up * .72f) ||
                    !vehicle.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
                        .Any(mesh => mesh.Mesh != null && mesh.IsVisibleInTree()))
                    throw new InvalidOperationException($"Missing parked {label} in {name}");
            }
            GD.Print($"REVIEW PARKED {name} {string.Join(" ", labels)}");
        }
        async Task Walk(Vector3 target)
        {
            var origin = Player;
            int ticks = 0;
            float remaining;
            do
            {
                var delta = target - Player;
                delta.Y = 0;
                remaining = delta.Length();
                if (remaining < .18f) break;
                _yaw = Mathf.Atan2(-delta.X, -delta.Z);
                _reviewForward = true;
                await Ticks(1);
            } while (++ticks < 600);
            _reviewForward = false;
            await Ticks(10);
            var distance = P(Player.X, Player.Z).DistanceTo(target);
            GD.Print($"REVIEW WALK {origin} to {target} stopped={Player} gap={distance:F3} ticks={ticks}");
            if (distance > .35f) throw new InvalidOperationException($"Walk blocked near {Player}");
        }
        try
        {
            await Ticks(10);
            StartAt(P(677.55f, 150.5f), 1.06f);
            await Ticks(10);
            Interact();
            if (Panel != Page.Passport) throw new InvalidOperationException("Passport");
            Select();
            await Ticks(8);
            if (!Trip.Cleared) throw new InvalidOperationException("Clearance");
            // This visit jumps straight to traffic and the stores. The Windows scene plays the loading sequence.
            Trip.Stow();
            Toast = 0;

            if (OS.GetEnvironment("EVEREST_KTM_WEATHER_CHECK") == "1")
            {
                // Stream the real facade into the same shelter atlas sampled by
                // drops, foot contacts and the listener. The two eaves differ in depth.
                var guru = GetNode<Node3D>("Boudhanath/GuruLhakhang").GlobalTransform;
                StartAt(guru * new Vector3(0, 0, 3), guru.Basis.GetEuler().Y);
                await Ticks(24);
                var stairs = Everest.Core.Kathmandu.GuruPlan.Entrance;
                float upper = Everest.Core.Kathmandu.GuruPlan.Balcony + 1;
                int misses = 0;
                void Shelter(float x, float y, float z, bool expected)
                {
                    var at = new Vector3(x, y, z);
                    float cover = StreetWeather.CoverAt(guru * at);
                    GD.Print($"REVIEW GURU shelter local={at} cover={cover} expected={expected}");
                    if ((cover > .5f) != expected) misses++;
                }
                for (int i = 0; i < stairs.Count; i++)
                {
                    float z = stairs.Z - (i + .5f) * stairs.Going;
                    float y = stairs.Base + (i + 1) * stairs.Rise;
                    Shelter(0, y, z, true);
                    Shelter(0, y + 1, z, true);
                }
                Shelter(0, upper, .32f, true);
                // The same column is dry on the stairs and open above the balcony.
                Shelter(0, 1, .75f, true);
                Shelter(0, upper, .75f, false);
                foreach (float side in new[] { -1f, 1f })
                {
                    Shelter(side * 4, 1, .68f, true);
                    Shelter(side * 6.4f, 1, .26f, true);
                    Shelter(side * 6.4f, 1, .74f, false);
                }
                Shelter(0, 1, 1.2f, false);
                if (misses != 0) throw new InvalidOperationException($"Guru shelter mismatches: {misses}");

                // The next day has a clear morning. Drive the real F7 front at
                // normal physics rate, including the reverse while water remains.
                var day = _valley.Day;
                day.Advance((float)((24 - day.LocalHour + 8.25) * 300));
                if (_outsideView) Handle(new InputEventKey { Keycode = Key.C, Pressed = true });
                var centre = _valley.Boudhanath.Centre;
                var lens = centre + P(0, 54);
                StartAt(lens, 0);
                await View("squareSun", 0, .23f, 32);
                var rain = GetNode<MultiMeshInstance3D>("StreetRain").Multimesh;
                var bed = GetNode<AudioStreamPlayer>("RainAmbience");
                int bus = AudioServer.GetBusIndex(bed.Bus);
                if (bus < 1) throw new InvalidOperationException("Missing rain bus");
                var lowPass = (AudioEffectLowPassFilter)AudioServer.GetBusEffect(bus, 0);
                void Meter(string where) =>
                    GD.Print($"REVIEW MIX {where} gain={bed.VolumeDb:F2} cutoff={lowPass.CutoffHz:F0} exposure={GetWorld3D().Environment?.TonemapExposure:F3}");
                if (day.Rain > 0 || rain.VisibleInstanceCount != 0) throw new InvalidOperationException("Morning rain");
                var times = new double[120];
                using var key = new InputEventKey { Keycode = Key.F7, Pressed = true };
                Handle(key);
                float previous = 0;
                for (int frame = 0; frame < times.Length; frame++)
                {
                    if (frame == 35) await View("squareFront", 0, .23f, 0);
                    ulong started = Time.GetTicksUsec();
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    times[frame] = (Time.GetTicksUsec() - started) * .001;
                    if (day.Rain < previous || day.Rain - previous > .07f)
                        throw new InvalidOperationException($"Rain discontinuity {previous} -> {day.Rain}");
                    previous = day.Rain;
                }
                for (int f = 0; f < times.Length; f++)
                    GD.Print($"REVIEW FRAME {f} {times[f]:F1}");
                Array.Sort(times);
                GD.Print($"REVIEW WEATHER transition 120 fixed frames wall-ms p50={times[60]:F1} p95={times[114]:F1} max={times[^1]:F1}");
                if (day.Wetness < .95f || day.Puddles < .9f || rain.VisibleInstanceCount < 1 ||
                    !GetNode<ReflectionProbe>("SquareReflection").Visible)
                    throw new InvalidOperationException("Missing rain, pools or probe");
                await View("squareRain", 0, .23f);
                Meter("open");
                double outsideRms = await ReviewRainAudio(bus, "open");
                float openDb = bed.VolumeDb;
                if (lowPass.CutoffHz < 15000) throw new InvalidOperationException("Muffled outdoor rain");
                await View("wetStone", 0, -.55f);
                await View("wetRings", 0, -.55f, 12);

                // Test the same bay on both sides of its dripline, using actual shop placements.
                var front = _valley.FrontsNear(centre, 67).Where(f => f.Awning)
                    .OrderBy(f => f.At.DistanceSquaredTo(lens)).First();
                var outwards = Vector3.Back.Rotated(Vector3.Up, front.Yaw);
                var underneath = front.At + outwards * .56f;
                var beyond = front.At + outwards * 2.15f;
                StartAt(beyond, front.Yaw);
                await View("dripline", front.Yaw, -.46f, 20);
                float under = StreetWeather.CoverAt(underneath), open = StreetWeather.CoverAt(beyond);
                GD.Print($"REVIEW WEATHER awning {underneath} cover={under} street={open} fill={day.Puddles}");
                if (under < .99f || open > .01f || StreetWeather.WaterAt(underneath) > 0)
                    throw new InvalidOperationException("Shelter missed the awning");
                StartAt(underneath, front.Yaw + Mathf.Pi);
                await View("underAwning", front.Yaw + Mathf.Pi, -.12f, 78);
                Meter("awning");
                double shelteredRms = await ReviewRainAudio(bus, "awning");
                if (lowPass.CutoffHz > 2400 || bed.VolumeDb > openDb - 8)
                    throw new InvalidOperationException("Rain mix did not follow the listener under cover");

                // Look over a filled hollow toward the spire at the southwest corner.
                const float bearingFromCentre = -.75f;
                var stone = centre + Vector3.Back.Rotated(Vector3.Up, bearingFromCentre) * 56.2f;
                StartAt(stone, bearingFromCentre);
                await View("poolRain", bearingFromCentre, -.49f, 84);
                Meter("return");
                double returnedRms = await ReviewRainAudio(bus, "return");
                if (shelteredRms >= .5 * Math.Min(outsideRms, returnedRms))
                    throw new InvalidOperationException("Rain output did not fall under cover and return outside");
                if (lowPass.CutoffHz < 15000 || Math.Abs(openDb - bed.VolumeDb) > 1)
                    throw new InvalidOperationException("Rain stayed muffled after leaving the shop");

                float angle = Mathf.Pi / 16;
                StartAt(centre + Vector3.Back.Rotated(Vector3.Up, angle) * 50.15f, angle);
                await View("wetStatue", angle, -.23f, 20);
                if (StreetWeather.CoverAt(centre + Vector3.Back.Rotated(Vector3.Up, angle) * 48.55f + Vector3.Up * 1.22f) < .99f)
                    throw new InvalidOperationException("Rain in the niche");

                // Use the real controller on the south approach, both cameras.
                StartAt(centre + P(0, 68), 0);
                await Ticks(25);
                var start = Player;
                _reviewRun = _reviewForward = true;
                await View("runFirst", 0, -.19f, 32);
                Handle(new InputEventKey { Keycode = Key.C, Pressed = true });
                await View("runThird", 0, -.13f, 36);
                _reviewRun = _reviewForward = false;
                await Ticks(10);
                float distance = Player.DistanceTo(start);
                GD.Print($"REVIEW WEATHER run={distance:F2}m grounded={_feet.IsOnFloor()}");
                if (distance < 2.9f || !_feet.IsOnFloor()) throw new InvalidOperationException("Blocked in rain");
                Handle(new InputEventKey { Keycode = Key.C, Pressed = true });

                // Drop onto the approach with the regular support solver.
                int contacts = 0;
                void Count(Vector3 at, float power) { if (power > .3f) contacts++; }
                StartAt(lens, 0);
                await Ticks(18);
                _life.Contacts.PlayerSplash += Count;
                _feet.Position += Vector3.Up * .78f;
                await Ticks(55);
                if (contacts != 1 || !_feet.IsOnFloor()) throw new InvalidOperationException($"Landing contacts {contacts}");
                GD.Print($"REVIEW WEATHER landing={contacts} supported={_feet.IsOnFloor()}");
                _life.Contacts.PlayerSplash -= Count;

                // Exercise a held support twice on the same bonnet. The
                // hand contact and dry control must produce one impact total.
                var hood = Vehicle.ToGlobal(new(0, .44f, -1.65f));
                var lookFrom = Vehicle.ToGlobal(new(1.72f, 0, -2.6f));
                float bearing = Mathf.Atan2(lookFrom.X - hood.X, lookFrom.Z - hood.Z);
                StartAt(lookFrom, bearing);
                await Ticks(24);
                if (!StreetWeather.OnHood(hood)) throw new InvalidOperationException("Hood coordinates");
                contacts = 0;
                _life.Contacts.PlayerSplash += Count;
                _life.Contacts.Palm(hood);
                _life.Contacts.Palm(hood);
                _life.Contacts.HoodContact(hood, 0);
                _life.Contacts.PlayerSplash -= Count;
                if (contacts != 1) throw new InvalidOperationException($"Hood contacts {contacts}");
                await View("hoodImpact", bearing, -.32f, 2);

                float portal = guru.Basis.GetEuler().Y;
                StartAt(guru * new Vector3(0, 0, 3.62f), portal);
                await View("guruRain", portal, .35f, 24);
                await View("guruSteps", portal, -.44f);
                var tread = guru * new Vector3(0, stairs.Rise, stairs.Z - stairs.Going / 2);
                if (day.Rain < .99f || StreetWeather.CoverAt(tread) == 0 || StreetWeather.WaterAt(tread) > 0)
                    throw new InvalidOperationException("Wet entrance under the Guru balcony");

                StartAt(lens, 0);
                await Ticks(22);
                Handle(key);
                await Ticks(450);
                await View("squareAfter", 0, .23f);
                GD.Print($"REVIEW WEATHER dry rain={day.Rain} wet={day.Wetness} pools={day.Puddles} contacts={contacts}");
                if (day.Rain != 0 || day.Puddles < .5f || rain.VisibleInstanceCount > 0)
                    throw new InvalidOperationException("Rain did not leave water behind");
                StartAt(centre + Vector3.Back.Rotated(Vector3.Up, angle) * 50.15f, angle);
                await View("afterStatue", angle, -.23f, 16);
                StartAt(stone, bearingFromCentre);
                await View("poolAfter", bearingFromCentre, -.49f, 78);
                _life.ReviewReflection();

                // The ordinary afternoon shower takes 150 s to ease. Sample both
                // sides of its last drop without skipping across the transition.
                var mistNode = GetNode<MeshInstance3D>("MorningMist");
                var mist = (ShaderMaterial)mistNode.MaterialOverride;
                float Layer(string channel) => mistNode.Visible ? mist.GetShaderParameter(channel).AsSingle() : 0;
                async Task<float> Clearing(string name, float yaw, float pitch, int ticks = 24)
                {
                    await View("taper" + name, yaw, pitch, ticks);
                    float steam = Layer("steam");
                    GD.Print($"REVIEW TAPER {name} hour={day.LocalHour:F5} rain={day.Rain:F4} cloud={day.CloudCover:F4} film={day.Wetness:F4} pools={day.Puddles:F4} spray={Layer("spray"):F5} steam={steam:F5}");
                    return steam;
                }
                void Afternoon(float secondsFromEnd) =>
                    day.Advance((float)((15.5 - day.LocalHour) * 300 + secondsFromEnd));

                StartAt(stone, bearingFromCentre);
                Afternoon(-135);
                float grey = await Clearing("Cloud", bearingFromCentre, -.12f, 60);
                Afternoon(-32);
                float lastRain = await Clearing("Shower", bearingFromCentre, -.32f);
                Afternoon(-1.6f);
                float last = await Clearing("Last", bearingFromCentre, -.32f);
                float prior = last, jump = 0;
                for (int i = 0; i < 26; i++)
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    float current = Layer("steam");
                    jump = Math.Max(jump, Math.Abs(current - prior));
                    prior = current;
                }
                float near = await Clearing("Near", bearingFromCentre, -.32f, 0);
                bool sun = day.Rain == 0 && day.Puddles > .35f && Layer("spray") == 0;
                await Clearing("Far", bearingFromCentre, .09f);
                float lane = await Clearing("Lane", bearingFromCentre + 1.36f, -.12f);
                StartAt(underneath, front.Yaw + Mathf.Pi);
                float covered = await Clearing("Cover", front.Yaw + Mathf.Pi, -.12f, 84);
                StartAt(stone, bearingFromCentre);
                float outside = await Clearing("Return", bearingFromCentre, -.32f, 84);
                Afternoon(50);
                float fading = await Clearing("Fading", bearingFromCentre, -.32f);
                Afternoon(110);
                float dry = await Clearing("Dry", bearingFromCentre, -.32f);
                await Clearing("LaneDry", bearingFromCentre + 1.36f, -.12f);
                GD.Print($"REVIEW TAPER peak-step={jump:F6}");
                if (!sun || grey >= .01f || lastRain <= .01f || last <= .01f || near <= .01f || lane <= .01f ||
                    Math.Abs(last - near) >= .02f || jump >= .02f)
                    throw new InvalidOperationException("Missing or abrupt evaporation across the last shower");
                if (covered >= .005f || outside <= fading || fading <= 0 || dry != 0 || day.Puddles != 0)
                    throw new InvalidOperationException("Evaporation missed shelter, return or drying");
                // Look across the roofline and then up, without changing the F7
                // sequence, its exposure, or the timing of the drying checks.
                StartAt(lens, 0);
                const float roofs = 1.43f;
                await View("skyClear", roofs, .53f, 24);
                _life.ReviewClock(17 * 60 + 10);
                await View("skyDusk", roofs, .53f, 18);
                _life.ReviewClock(21 * 60);
                await View("skyNight", roofs, .53f, 18);
                // Next morning's bank reaches the city before the rain starts.
                day.Advance((float)((24 - day.LocalHour + 7.65) * 300));
                await View("skyBank", roofs, .53f, 18);
                if (day.Rain != 0 || day.CloudCover is < .3f or > .37f)
                    throw new InvalidOperationException("Expected broken cloud before the shower");
                GD.Print($"REVIEW SKY hour={day.LocalHour:F4} cloud={day.CloudCover:F4} rain={day.Rain:F4}");
                for (int i = 0; i < 3; i++) await View("skyDrift" + i, roofs, .53f, 0);
                await View("skyOverhead", roofs, 1.25f, 12);
                GD.Print("REVIEW WEATHER COMPLETE");
                GD.Print("REVIEW COMPLETE");
                GetTree().Quit();
                return;
            }

            StartAt(P(619.4f, 145.4f), .338f);
            await View("parked", .338f, -.14f);
            // Use the simulator's vehicle kind and route, independent of the parked
            // display vehicles and the meshes chosen by the level-of-detail system.
            AnimatableBody3D? car = null;
            Vector3 spot = default, forward = default;
            int carIndex = -1;
            for (int tick = 0; tick < 240 && car == null; tick += 6)
            {
                foreach (var (run, body) in _life.Rolling)
                {
                    if (run.Machine.Name != "Kite" || !run.Active || body.CollisionLayer != 8 ||
                        !body.IsVisibleInTree() || run.Crossing || run.Cause != Everest.Core.Kathmandu.Traffic.Cause.None || run.Dwell > 0 || run.Speed is < 2f or > 8f ||
                        run.Way.Half < 6f || run.S - run.Way.Start < 15f || run.Way.End - run.S < 30f ||
                        (run.Next == null && run.Goal - run.S < 20f) ||
                        System.Numerics.Vector2.Dot(run.Heading, run.Way.Along) < .995f)
                        continue;

                    var beside = run.Way.At(run.S + 5.5f, MathF.CopySign(run.Way.Half + 2f, run.Left));
                    var at = P(beside.X, beside.Y);
                    at.Y = _valley.Grade.Height(at);
                    using var sight = PhysicsRayQueryParameters3D.Create(
                        at + Vector3.Up * 1.63f, body.Position + Vector3.Up * .75f, 1 | 2);
                    if (GetWorld3D().DirectSpaceState.IntersectRay(sight).Count != 0) continue;

                    car = body;
                    spot = at;
                    forward = P(run.Way.Along.X, run.Way.Along.Y);
                    carIndex = run.Index;
                    GD.Print($"REVIEW CAR selected kind={run.Machine.Name} index={carIndex} speed={run.Speed:F2}");
                    break;
                }
                if (car == null) await Ticks(6);
            }
            var subject = car ?? throw new InvalidOperationException(
                "No moving Kite with a clear roadside view and a straight section ahead");

            float Along() => (subject.Position - spot).Dot(forward);
            float LookAtCar() => Mathf.Atan2(spot.X - subject.Position.X, spot.Z - subject.Position.Z);
            StartAt(spot, LookAtCar());
            // Trigger each view on signed distance and take the next rendered frame,
            // so the car's movement does not consume six extra settling ticks.
            foreach (var (name, trigger, low, high) in new[]
            {
                ("approach", -5f, -6f, -2.5f),
                ("passing", -.75f, -1.5f, 1.5f),
                ("depart", 2.7f, 2.5f, 5f)
            })
            {
                for (int tick = 0; tick < 300 && Along() < trigger; ++tick) await Ticks(1);
                await View(name, LookAtCar(), -.16f, settleTicks: 0);
                float offset = Along();
                GD.Print($"REVIEW CAR {name} index={carIndex} position={subject.Position} offset={offset:F3}");
                if (!subject.IsVisibleInTree() || subject.CollisionLayer != 8 ||
                    !_camera.IsPositionInFrustum(subject.Position + Vector3.Up * .75f) || offset < low || offset > high)
                    throw new InvalidOperationException($"Incomplete traffic pass at {name}");
            }

            StartAt(Durbar + P(22, 6), Mathf.Pi);
            await View("durbarApproach", Mathf.Pi, .14f);
            await Walk(Durbar + P(22, 9));
            await View("durbarNorth", Mathf.Pi, .14f);

            StartAt(P(-472.8f, -287.4f), .58f);
            await View("thamelSouth", .58f, .24f);
            await Walk(P(-474, -288));
            await Walk(P(-474, -296));
            await Walk(P(-472.8f, -296.6f));
            await View("thamelNorth", 2.56f, .24f);
            await Walk(P(-474, -292));
            await View("shopDoor", Mathf.Pi / 2, .07f);
            await Walk(Shops[0].Inside);
            if (Shop != Shops[0]) throw new InvalidOperationException("Shop entrance");
            await View("shopInside", Mathf.Pi / 2, 0);
            await Walk(P(-473, -292));

            // Walk under the new lintel, turn along the stone course and descend
            // the original ramp. Return through the same five clear openings.
            Vector3[] path = [Valley.Market(21.34f,3.8f), Valley.Market(21.34f,8.5f),
                Valley.Market(21.34f,13.4f), Valley.Market(22.36f,16.9f),
                Valley.Market(24.6f,17.8f), Valley.Market(28.1f,17.8f)];
            StartAt(path[0], 1.07f);
            await View("courtEntrance", 1.07f, 0);
            for (int i = 1; i < path.Length; ++i) await Walk(path[i]);
            await View("courtBays", -2.4294224f, .09f);
            await View("courtRelief", -.4993467f, -.045f);
            for (int i = path.Length - 2; i >= 0; --i) await Walk(path[i]);
            await View("courtReturn", 1.07f, 0);
            // Sample the new stops last so the timed traffic pass and all walks keep their original ticks.
            if (OS.GetEnvironment("EVEREST_KTM_PARKED_CHECK") == "1")
            {
                async Task DoorTransition(bool entering)
                {
                    Interact();
                    if (!AtDoor || Driving == entering)
                        throw new InvalidOperationException(entering ? "Rain boarding did not start" : "Night exit did not start");
                    GD.Print($"REVIEW DOOR started entering={entering} driving={Driving} atDoor={AtDoor}");
                    for (int tick = 0; tick < 900 && AtDoor; tick++) await Ticks(1);
                    if (AtDoor || Driving != entering || Vehicle.Door.Angle != 0 ||
                        (entering ? _feet.CollisionLayer != 0 || !_driverView : _feet.CollisionLayer != 32))
                        throw new InvalidOperationException(entering ? "Rain boarding did not finish" : "Night exit did not finish");
                    GD.Print($"REVIEW DOOR finished entering={entering} driving={Driving} layer={_feet.CollisionLayer}");
                }

                await Parked("airportTransit", P(633.15f, 155.25f), 2.94f, -.149f, "Bus", "Tempo");
                await Parked("airportCycles", P(651.15f, 159.45f), -3.071f, -.345f,
                    "Moto", "Scooter", "Bicycle", "Moto2", "Scooter2", "Freight");
                await Parked("durbarRickshaw", P(-640, 57), 1.32f, -.21f, "Rickshaw", "SquareScooter");

                // Keep all clock changes in this disposable run. Use the actual car,
                // materials, lighting, glass and key handling at each inspection.
                var goldSpot = Car + P(-3.67f, 3.17f);
                float facing = Mathf.Atan2(goldSpot.X - Car.X, goldSpot.Z - Car.Z);
                StartAt(goldSpot, facing);
                await View("goldDry", facing, -.154f);
                _life.ReviewClock(472);
                await Ticks(18);
                await View("goldWet", facing, -.154f);
                var pane = Vehicle.GetNode<MeshInstance3D>("Windscreen");
                var glass = (ShaderMaterial)pane.MaterialOverride;
                if (glass.GetShaderParameter("rain").AsSingle() < .99f)
                    throw new InvalidOperationException("Dry paint test advanced but glass stayed dry");

                StartAt(Vehicle.ToGlobal(new(1.7f, 0, 1.3f)), Vehicle.Rotation.Y);
                await Ticks(20);
                await DoorTransition(entering: true);
                await Ticks(12);
                await View("rainCockpit", Vehicle.Rotation.Y, 0);
                var arm = Vehicle.GetNode<Node3D>("RightWiper").GetChild<MeshInstance3D>(0);
                float sweep = arm.Rotation.Z;
                await Ticks(24);
                await View("rainReturn", Vehicle.Rotation.Y, 0);
                GD.Print($"REVIEW WIPERS {sweep:F3} {arm.Rotation.Z:F3}");
                if (!glass.GetShaderParameter("cockpit").AsBool() || !pane.IsVisibleInTree() ||
                    Math.Abs(sweep - arm.Rotation.Z) < .15f)
                    throw new InvalidOperationException("No visible wipe in heavy rain");

                _life.ReviewClock(1200);
                Handle(new InputEventKey { Keycode = Key.L, Pressed = true });
                await Ticks(65);
                await View("nightCockpit", Vehicle.Rotation.Y, 0);
                Handle(new InputEventKey { Keycode = Key.C, Pressed = true });
                await View("nightBeams", Vehicle.Rotation.Y, -.04f);
                if (Math.Abs(arm.Rotation.Z + .108f) > .002f ||
                    Vehicle.GetChildren().OfType<SpotLight3D>().Count(beam => beam.Visible) != 2)
                    throw new InvalidOperationException("Dry wiper park or headlamp pair");
                await DoorTransition(entering: false);
                await Ticks(8);
                if (!_feet.IsOnFloor()) throw new InvalidOperationException("Night exit did not ground the player");
                if (Vehicle.GetChildren().OfType<SpotLight3D>().Any(beam => beam.Visible))
                    throw new InvalidOperationException("Headlamps on after exit");
            }
            GD.Print("REVIEW COMPLETE");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }
}
