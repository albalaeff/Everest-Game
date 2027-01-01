using System;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    private bool _guruControl;
    private Vector3 _guruWalk;

    // Test the assembled stone panels, including the sloping supports.
    // A single visible overlap is enough to shimmer beside the handrail.
    private static bool GuruStairSurfaces(Node3D building)
    {
        var seams = new Houses.Seams(null, 0, _ => 0);
        int piece = 0;
        foreach (string name in new[] { "EntrancePanelStone0", "StepsPanelStone0" })
        {
            var batch = building.GetNode<MultiMeshInstance3D>(name).Multimesh;
            if (batch.InstanceCount == 0) return false;
            for (int i = 0; i < batch.InstanceCount; i++)
                seams.Box(name, ++piece, batch.GetInstanceColor(i).GetHashCode(), batch.GetInstanceTransform(i));
        }
        return seams.Report(.001f, minimumArea: 0) == 0;
    }

    // Only the isolated debug visit stages the player. From the square onwards
    // this steers the ordinary walking controller, including braking at each turn.
    private async Task CheckGuru(Func<int, Task> frames, Action<string, Image>? render, Action<bool, string> verify)
    {
        if (!_checking || _checkFolder is null || Driving) throw new InvalidOperationException("Guru visit requires a private on-foot session");
        var view = GetViewport();
        bool disabled = view.Disable3D, requested = _outsideView;
        var building = GetNode<Node3D>("Boudhanath/GuruLhakhang");
        verify(GuruStairSurfaces(building), "no competing stone faces on the entrance or internal stairs");
        var wind = GetNode<AudioStreamPlayer>("RoofWind");
        var rain = GetNode<AudioStreamPlayer>("RainAmbience");
        var hall = building.GetNode<Node3D>("Hall");
        var upper = building.GetNode<Node3D>("UpperRoom");
        var world = building.GlobalTransform;
        var local = world.AffineInverse();
        var centre = _valley.Boudhanath.Centre;
        var day = _valley.Day;
        var space = GetWorld3D().DirectSpaceState;
        using var head = new CylinderShape3D { Radius = .34f, Height = 1.07f };
        using var width = new PhysicsShapeQueryParameters3D { Shape = head, CollisionMask = 1 };
        using var lens = new PhysicsShapeQueryParameters3D { CollisionMask = 1 | 2 | 4 | 8 };
        using var support = PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Zero, 1 | 2);
        Vector3 Here() => local * Player;
        static Vector3 Flat(Vector3 p) => p with { Y = 0 };
        var top = centre + Vector3.Up * BoudhaPlan.Finial;
        // Middle of the north pair of irises, using the painted grid in
        // tools/boudha/eyes.py and the face plane in build.py: its own bearing
        // differs from the line between the monastery and the spire.
        var irises = centre + new Vector3(0, 18.65f + (1085 - 465) / 281f, -BoudhaPlan.Harmika / 2);
        GD.Print($"KTM GURU adapter={RenderingServer.GetVideoAdapterName()} viewport={view.GetVisibleRect().Size} scale={view.Scaling3DScale} physics={Engine.PhysicsTicksPerSecond} origin={world.Origin}");
        verify(Engine.PhysicsTicksPerSecond == 60 && Engine.TimeScale == 1, "Guru visit uses normal physics");

        // Keep the full ordinary gameplay shot as well as a 4:3 crop at the
        // estimated field of the comparison photograph. No camera overrides.
        void ComparePhoto(Image image, Action<string, Image> save)
        {
            var size = image.GetSize();
            float scale = Mathf.Tan(Mathf.DegToRad(37f / 2)) / Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2));
            int units = Mathf.Max(1, Mathf.RoundToInt(size.Y * scale / 3));
            var crop = new Vector2I(4 * units, 3 * units);
            var origin = (size - crop) / 2;
            using var comparison = image.GetRegion(new Rect2I(origin, crop));
            save("guru-eye-photo-crop", comparison);
            Vector2 Frame(Vector3 p)
            {
                var pixel = _camera.UnprojectPosition(p);
                return new((pixel.X - origin.X) / crop.X, (pixel.Y - origin.Y) / crop.Y);
            }
            var from = _camera.GlobalPosition - centre;
            var foot = centre + Flat(from).Normalized() * BoudhaPlan.DomeRadius + Vector3.Up * BoudhaPlan.DomeFoot;
            // Measure the actual placed cast at the outer rim from dharma.py.
            var wheel = (Node3D)building.GetParent().FindChild("Dharma*", false, false);
            var a = Frame(wheel.ToGlobal(new(-.534f, 1.023f, 0)));
            var b = Frame(wheel.ToGlobal(new(.534f, 1.023f, 0)));
            GD.Print($"KTM GURU PHOTO local={local * _camera.GlobalPosition} distance={Flat(from).Length():F2} height={from.Y:F2} " +
                $"crop={origin}+{crop} finial={Frame(top)} eyes={Frame(irises)} dome={Frame(foot)} hub={(a + b) / 2} wheel_width={Mathf.Abs(b.X - a.X):F3}");
        }

        async Task Visit(bool outside)
        {
            string mode = outside ? "shoulder" : "eye";
            string mark = "plaza";
            int blocked = 0, clipped = 0, changed = 0, lost = 0, ticks = 0, samples = 0;
            int rises = 0, drops = 0, loaded = 0, collar = 0;
            float contact = 0, ankle = 0, peak = 0, exposedRain = 0;
            ulong previousFrame = Engine.GetProcessFrames();
            var previousEye = Vector3.Zero;

            float Clearance(Vector3 p)
            {
                support.From = p + Vector3.Up * .3f;
                support.To = p - Vector3.Up * .45f;
                using var hit = space.IntersectRay(support);
                return hit.Count == 0 ? 1 : p.Y - hit["position"].AsVector3().Y;
            }

            void Observe()
            {
                ticks++;
                width.Transform = new(Basis.Identity, Player + Vector3.Up * 1.335f);
                if (space.IntersectShape(width, 1).Count > 0 && blocked++ == 0)
                    GD.Print($"KTM GURU {mode} body obstruction {mark} at {Here()}");
                if ((!_feet.IsOnFloor() || FlightActive) && lost++ == 0)
                    GD.Print($"KTM GURU {mode} lost floor {mark} at {Here()}");
                // A slow hosted renderer may process several physics ticks per pose.
                if (Engine.GetProcessFrames() == previousFrame) return;
                previousFrame = Engine.GetProcessFrames();
                var eye = _camera.GlobalPosition;
                if (samples++ > 0)
                {
                    float motion = previousEye.DistanceTo(eye);
                    if (motion > Mathf.Max(peak, .45f))
                        GD.Print($"KTM GURU {mode} camera {mark} step={motion:F3} player={Here()} lens={local * previousEye}..{local * eye}");
                    peak = Mathf.Max(peak, motion);
                }
                previousEye = eye;
                lens.Shape = _showShoulder ? _lens : _closeLens;
                lens.Transform = new(Basis.Identity, eye);
                if (space.IntersectShape(lens, 1).Count > 0 && clipped++ == 0)
                    GD.Print($"KTM GURU {mode} lens obstruction {mark} at {local * eye}");
                if ((_showShoulder != outside || _outsideView != outside) && changed++ == 0)
                    GD.Print($"KTM GURU {mode} changed view {mark} at {Here()} arm={_followDistance:F3}");

                var feet = local * _visualFeet;
                if (feet.X < 4.4f || feet.Z is < -6.05f or > -2.09f || Mathf.Abs(_traveller.StairGrade) < .35f) return;
                if (_traveller.StairGrade > 0) rises++;
                else drops++;
                for (int side = 0; side < 2; side++)
                {
                    var (down, heel, toe, _) = _traveller.WalkSample(side);
                    if (!down) continue;
                    loaded++;
                    ankle = Mathf.Max(ankle, _traveller.SupportError);
                    // Test the planted sole against the actual horizontal treads,
                    // independently of the smooth ramp supporting the walking body.
                    var ball = _traveller.BallSample(side);
                    float gap = Mathf.Min(Clearance(heel), Mathf.Min(Clearance(ball), Clearance(toe)));
                    if (Mathf.Abs(gap) > Mathf.Max(.02f, contact))
                        GD.Print($"KTM GURU {mode} contact {mark} gap={gap:F4} heel={local * heel} toe={local * toe}");
                    contact = Mathf.Max(contact, Mathf.Abs(gap));
                }
            }

            async Task Wait(int n)
            {
                for (int i = 0; i < n; i++)
                {
                    await frames(1);
                    Observe();
                }
            }

            async Task Picture(string name)
            {
                if (render == null) return;
                view.Disable3D = false;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Observe();
                if (!outside && _traveller.BodyInView(_camera, .12f)) collar++;
                var (draws, faces) = ViewCost.Drawn();
                using var image = view.GetTexture().GetImage();
                render($"guru-{mode}-{name}", image);
                if (name == "photo") ComparePhoto(image, render);
                GD.Print($"KTM GURU {mode} {name} player={Here()} lens={local * _camera.GlobalPosition} FOV={_camera.Fov:F1} draws={draws} primitives={faces} rain={day.Rain:F2}");
                view.Disable3D = true;
            }

            async Task Face(Vector3 target, float pitch)
            {
                var delta = world * target - Player;
                float yaw = Mathf.Atan2(-delta.X, -delta.Z);
                int steps = Mathf.Max(5, Mathf.CeilToInt(Mathf.Abs(Mathf.AngleDifference(_yaw, yaw)) / .075f));
                float from = _yaw, tilt = _pitch;
                for (int i = 1; i <= steps; i++)
                {
                    _yaw = Mathf.LerpAngle(from, yaw, (float)i / steps);
                    _pitch = Mathf.Lerp(tilt, pitch, (float)i / steps);
                    await Wait(1);
                }
                await Wait(10);
            }

            async Task Go(string name, Vector3 to, string? motion = null)
            {
                mark = name;
                var start = Here();
                float rise = to.Y - start.Y;
                await Face(to, rise > .25f ? .13f : rise < -.25f ? -.56f : -.09f);
                var way = Flat(to - start).Normalized();
                int limit = 100 + Mathf.CeilToInt(Flat(to - start).Length() * 82);
                bool shot = false;
                for (int i = 0; i < limit; i++)
                {
                    var gap = Flat(to - Here());
                    float speed = Flat(_feet.Velocity).Length();
                    if (gap.Dot(way) <= Mathf.Max(.05f, speed * speed / 44)) break;
                    _guruWalk = world.Basis * gap.Normalized();
                    await Wait(1);
                    if (!shot && motion != null && gap.Length() < Flat(to - start).Length() * .53f)
                    {
                        shot = true;
                        await Picture(motion);
                        if (motion is "ground-up" or "upper-down")
                        {
                            await Picture(motion + "-01");
                            await Picture(motion + "-02");
                        }
                    }
                }
                _guruWalk = Vector3.Zero;
                await Wait(18);
                GD.Print($"KTM GURU {mode} at {name} local={Here()} expected={to} cover={StreetWeather.CoverAt(Player + Vector3.Up)}");
                if (Flat(to - Here()).Length() > .22f || Mathf.Abs(to.Y - Here().Y) > .19f || !_feet.IsOnFloor())
                {
                    await Picture("blocked-" + name);
                    throw new InvalidOperationException($"Guru {mode} could not reach {name} from {start}, got {Here()}, wanted {to}");
                }
            }

            async Task Room(string floor, float h)
            {
                if (!outside && floor == "upper")
                {
                    await Face(new(0, h, 10), -.09f);
                    await Picture("balcony");
                    await Go("upper-threshold", new(0, h, -2.59f));
                    await Face(new(0, h, -6.9f), .03f);
                    await Picture("upper-entry");
                    await Face(new(0, h, -4.36f), .86f);
                    await Picture("beam");
                }
                await Go(floor + "-room", new(0, h, -4.33f));
                verify(StreetWeather.CoverAt(Player + Vector3.Up) > 0, floor + " room under cover");
                await Face(new(0, h, -6.9f), .24f);
                await Picture(floor + "-altar");
                if (!outside)
                {
                    await Face(new(1.9f, h, -6.14f), floor == "upper" ? -.21f : .01f);
                    await Picture(floor == "upper" ? "offerings" : "shelves");
                    if (floor == "ground")
                        await Face(new(-2.72f, h, -3.4f), -.4f);
                    else
                        await Face(new(-2.45f, h, -3.12f), -.2f);
                    await Picture(floor == "ground" ? "desk" : "drum");
                    await Face(new(0, h, -2.15f), .04f);
                    await Picture(floor + "-doors");
                }
                // Turn around the ends of the reading desks, including the tight
                // gap between the altar and the bound books in the upper room.
                await Go(floor + "-case", new(0, h, -5.57f));
                if (!outside && floor == "upper")
                {
                    await Face(new(0, h, -2.15f), -.07f);
                    await Picture("drums");
                }
                await Go(floor + "-aisle", new(3.51f, h, -5.57f));
                await Go(floor + "-window", new(3.51f, h, -3.49f));
                await Face(new(2.72f, h, -3.12f), -.45f);
                await Picture(floor + "-detail");
                await Go(floor + "-aisle-return", new(3.51f, h, -5.57f));
                await Go(floor + "-case-return", new(0, h, -5.57f));
                await Go(floor + "-lobby", new(0, h, -1.1f));
            }

            async Task Up(string floor, float h)
            {
                await Go(floor + "-start", new(5.22f, h, -1.1f));
                if (floor == "ground")
                {
                    await Go("halt", new(5.22f, h + 1.17f, -4.07f));
                    await Picture("halt");
                    await Go("turn-back", new(5.22f, h + .52f, -2.94f));
                }
                await Go(floor + "-rear", new(5.22f, h + 2.34f, -6.84f), floor + "-up");
                await Go(floor + "-return", new(7.06f, h + 2.7f, -6.84f));
                if (!outside && floor == "upper")
                {
                    await Face(new(4.34f, h + 3.84f, -6.4f), -.17f);
                    await Picture("elephant");
                }
                await Go(floor + "-front", new(7.06f, h + 5.04f, -1.1f), floor + "-return-flight");
            }

            async Task Down(string floor, float h)
            {
                await Go(floor + "-descent", new(7.06f, h + 5.04f, -1.1f));
                await Go(floor + "-back", new(7.06f, h + 2.7f, -6.84f), floor + "-down");
                await Go(floor + "-turn", new(5.22f, h + 2.34f, -6.84f));
                await Go(floor + "-bottom", new(5.22f, h, -1.1f));
            }

            // Keep the real camera moving through the exit. Exclude initial draws,
            // pixel readback and PNG encoding from the elapsed draw intervals.
            async Task ExitRoof()
            {
                const float roof = 10.42f;
                await Go("inside-roof-door", new(4.88f, roof, -1.14f));
                verify(StreetWeather.CoverAt(Player + Vector3.Up) > 0, "stairwell sheltered at roof");
                await Picture("roof-door");
                if (render != null)
                {
                    view.Disable3D = false;
                    for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var begin = Here();
                    ulong start = Time.GetTicksUsec(), last = start, worst = 0;
                    int n = 0;
                    _guruWalk = -world.Basis.X;
                    while (Here().X > 3.65f && n < 60)
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        ulong now = Time.GetTicksUsec();
                        worst = Math.Max(worst, now - last);
                        last = now;
                        var (calls, primitives) = ViewCost.Drawn();
                        GD.Print($"KTM GURU EXIT {mode} frame={++n} x={Here().X:F2} calls={calls} primitives={primitives}");
                        Observe();
                    }
                    _guruWalk = Vector3.Zero;
                    view.Disable3D = true;
                    GD.Print($"KTM GURU EXIT {mode} x={begin.X:F2}..{Here().X:F2} n={n} mean_ms={(last - start) / (1000d * n):F2} max_ms={worst / 1000d:F2}");
                    await Wait(15);
                    verify(Here().X < 4 && n > 1, "continuous rendered crossing of the roof door");
                }
                await Go("parapet", new(2.8f, roof, -.84f));
                verify(StreetWeather.CoverAt(Player + Vector3.Up) == 0, "open to the rain at parapet");
                var target = local * centre;
                await Face(target, outside ? .34f : .1f);
                await Picture("clear");
                verify(_camera.IsPositionInFrustum(top) && _camera.IsPositionInFrustum(irises), mode + " sees the spire and eyes within the frame");
                GD.Print($"KTM GURU panorama {mode} distance={Flat(_camera.GlobalPosition - centre).Length():F2} height={_camera.GlobalPosition.Y - centre.Y:F2} top={_camera.UnprojectPosition(top)} eyes={_camera.UnprojectPosition(irises)}");
                await Go("right-deer", new(.9f, roof, -2.55f));
                await Face(target, .1f);
                await Picture("right-deer");
                await Go("left-deer", new(-.88f, roof, -2.55f));
                await Face(target, .1f);
                await Picture("reference");
                if (!outside)
                {
                    // Frame the tip just right of centre, looking out between
                    // the lamp tables. The eye stays at its natural resting height.
                    await Go("photo-position", new(-1.016f, roof, -3.70f));
                    await Face(target + Vector3.Right * 2.32f, .139f);
                    await Picture("photo");
                    await Go("rear-room", new(-.8f, roof, -5.62f));
                    verify(StreetWeather.CoverAt(Player + Vector3.Up) > 0, "rear chamber sheltered");
                    await Face(new(-.8f, roof, -7.02f), -.2f);
                    await Picture("rear-room");
                    verify(!hall.Visible && !upper.Visible, "both lower rooms culled from the roof chamber");
                }
                await Go("lamps", new(-1, roof, -1));
                await Face(new(-2.6f, roof, -5.9f), -.09f);
                await Picture("lamps");
                if (!outside)
                {
                    await Go("lamp-table", new(-3.14f, roof, -2.18f));
                    await Face(new(-3.14f, roof, -3.61f), -.58f);
                    await Picture("brass-cups");
                    await Go("back-to-deer", new(-1, roof, -1));
                }
                day.Monsoon = true;
                day.Advance(9);
                await Wait(20);
                await Face(target, .1f);
                await Picture("rain");
                exposedRain = rain.VolumeLinear;
                GD.Print($"KTM GURU {mode} roof wind={wind.VolumeDb:F1}dB rain={rain.VolumeDb:F1}dB");
                verify(wind.VolumeLinear > .02f && exposedRain > .06f, "rain and wind exposed on roof");
                await Go("roof-return", new(2.8f, roof, -1.14f));
            }

            day.Monsoon = false;
            ResetFlight();
            _traveller.ResetStance();
            _passage.Press.Reset();
            _outsideView = outside;
            _feet.Position = world * new Vector3(0, .06f, outside ? 3.2f : 8.05f);
            _feet.Velocity = Vector3.Zero;
            _feet.ResetPhysicsInterpolation();
            _yaw = world.Basis.GetEuler().Y;
            _pitch = outside ? .23f : .43f;
            ResetLuggage();
            await frames(24);
            await Picture("facade");
            if (!outside)
            {
                await Go("right-arcade", new(3.64f, 0, 3.62f));
                await Face(new(5.02f, 2.62f, 1.27f), .37f);
                await Picture("bell");
                await Face(new(1.82f, 3.75f, -.18f), .54f);
                await Picture("brackets");
                await Go("square-centre", new(0, 0, 3.62f));
            }
            support.From = world * new Vector3(5.02f, 1.4f, 1.27f);
            support.To = support.From + Vector3.Up * .39f;
            using (var bell = space.IntersectRay(support))
                verify(bell.Count != 0, "bell clapper has head contact");
            await Go("threshold", new(0, .34f, -1.1f));
            if (!outside)
            {
                await Face(new(0, 2.35f, -2.15f), .22f);
                await Picture("portal");
            }
            await Room("ground", .34f);
            await Up("ground", .34f);
            await Go("upper-landing", new(0, 5.38f, -1.1f));
            await Room("upper", 5.38f);
            await Up("upper", 5.38f);
            await ExitRoof();
            await Down("upper", 5.38f);
            await Go("shelter", new(0, 5.38f, -1.1f));
            verify(day.Rain > .9f && StreetWeather.CoverAt(Player + Vector3.Up) > 0, "sheltered upper landing in the rain");
            await Picture("shelter");
            GD.Print($"KTM GURU {mode} sheltered wind={wind.VolumeDb:F1}dB rain={rain.VolumeDb:F1}dB");
            verify(wind.VolumeLinear < .002f && rain.VolumeLinear < exposedRain * .45f, "wind fades and rain attenuates under cover");
            await Down("ground", .34f);
            await Go("door", new(0, .34f, -1.1f));
            await Go("square", new(0, 0, 2.4f));
            await Picture("square");
            GD.Print($"KTM GURU {mode} ticks={ticks} poses={samples} lost={lost} body={blocked} lens={clipped} collar={collar} switched={changed} up={rises} down={drops} planted={loaded} ankle_mm={ankle * 1000:F2} sole_mm={contact * 1000:F2} peak_camera_delta={peak:F3}");
            verify(blocked == 0 && clipped == 0 && collar == 0 && changed == 0 && lost == 0, mode + " continuous floor, shoulder, head and lens clearance");
            verify(peak < (outside ? .53f : .18f), mode + " no abrupt camera jumps on the fixed 30 fps walk");
            verify(rises > 20 && drops > 20 && loaded > 40 && ankle < .018f && contact < .025f, mode + " loaded shoes meet treads in both directions");
        }

        try
        {
            Open(Page.Play);
            Trip.Clear();
            Trip.Stow();
            _camera.MakeCurrent();
            _hud.Visible = false;
            view.Disable3D = true;
            _guruControl = true;
            day.SkipHours(4);
            var failures = new System.Collections.Generic.List<Exception>();
            // Let hosted software renderers divide the capture work. By default
            // both views run in the same process, in the same city.
            string only = OS.GetEnvironment("EVEREST_KTM_GURU_VIEW");
            foreach (bool outside in new[] { false, true })
            {
                if (only == (outside ? "eye" : "shoulder")) continue;
                try { await Visit(outside); }
                catch (InvalidOperationException failure)
                {
                    _guruWalk = Vector3.Zero;
                    GD.Print($"KTM GURU FAILED {failure.Message}");
                    failures.Add(failure);
                }
            }
            if (failures.Count != 0) throw new AggregateException(failures);
            day.Monsoon = false;
            day.Advance(9);
            GD.Print("KTM GURU COMPLETE");
        }
        finally
        {
            _guruWalk = Vector3.Zero;
            _guruControl = false;
            _outsideView = requested;
            ResetOnFootCamera();
            _hud.Visible = true;
            view.Disable3D = disabled;
        }
    }
}

internal sealed partial class Traveller
{
    // Use the actual sole marker. A line from the heel to the toe misses
    // the ball and can put the sample on the wrong side of a stair edge.
    internal Vector3 BallSample(int side) => _root.GlobalTransform * (Pose(_sides[side].Foot) * Ball);
}
