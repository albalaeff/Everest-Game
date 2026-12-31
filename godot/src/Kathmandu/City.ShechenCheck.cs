using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using static Everest.Kathmandu.Shechen.Site;
using Plan = Everest.Core.Kathmandu.ShechenPlan;
using Info = Godot.RenderingServer.RenderingInfo;

namespace Everest.Kathmandu;

public partial class City
{
    // An isolated Windows walkthrough. Each trip begins at the
    // kora. Use the normal controller for both directions, including every turn.
    private async Task CheckShechen()
    {
        var view = GetViewport();
        var day = _valley.Day;
        day.Advance((float)(((day.LocalHour < 10 ? 10 : 34) - day.LocalHour) * 300));
        _camera.MakeCurrent();
        Open(Page.Play);
        GD.Print($"KTM ARCH adapter={RenderingServer.GetVideoAdapterName()} scale={GetViewport().Scaling3DScale}");
        var path = KnownWay("shechen");
        var space = GetWorld3D().DirectSpaceState;
        using var lens = new PhysicsShapeQueryParameters3D { Shape = _closeLens, CollisionMask = 1 | 2 | 4 | 8 };
        static void Forward(bool down)
        {
            using var key = new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = down };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
        async Task Tick() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async Task Draw() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        async Task Rest(int n)
        {
            Forward(false);
            for (int i=0;i<n;i++) await Tick();
        }
        int blocked = 0;
        void Lens()
        {
            lens.Shape = _viewTravel == 0 ? _closeLens : _lens;
            lens.Transform = new(Basis.Identity,_camera.GlobalPosition);
            var hits = space.IntersectShape(lens,1);
            if (hits.Count == 0) return;
            if (++blocked < 4) GD.Print($"KTM ARCH lens overlap eye={_camera.GlobalPosition} player={Player}");
        }

        async Task Photo(string name, float yaw, float pitch)
        {
            (_yaw,_pitch) = (yaw,pitch);
            await Rest(18);
            view.Disable3D = false;
            await Draw();
            await Draw();
            ulong a = Time.GetTicksUsec();
            await Draw();
            ulong b = Time.GetTicksUsec();
            await Draw();
            ulong c = Time.GetTicksUsec();
            Lens();
            using var shot = view.GetTexture().GetImage();
            if (shot.SavePng(Path.Combine(_probe,$"shechen-{name}.png")) != Error.Ok) throw new IOException(name);
            GD.Print($"KTM ARCH Shechen view={name} feet={Player} eye={_camera.GlobalPosition} cover={StreetWeather.CoverAt(_camera.GlobalPosition)} rain={day.Rain:F2} calls={RenderingServer.GetRenderingInfo(Info.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(Info.TotalPrimitivesInFrame)} ms={(b-a)/1000f:F1}/{(c-b)/1000f:F1}");
            view.Disable3D = true;
            _pitch = -.07f;
        }
        float peakGrade = 0;
        async Task Go(Vector3 end, string? sequence = null)
        {
            static Vector3 Flat(Vector3 p) => p with { Y = 0 };
            var start = Flat(Player);
            var delta = end - start;
            _yaw = Mathf.Atan2(-delta.X,-delta.Z);
            if (sequence != null) view.Disable3D = false;
            float exposure = _valley.Sky.Exposure, peak = 0;
            ulong last = Time.GetTicksUsec();
            int frames = 0;
            Forward(true);
            int limit = (int)(delta.Length()*50)+220;
            int i = 0;
            for (; i<limit; i++)
            {
                delta = end - Flat(Player);
                if (delta.Length() < .19f) break;
                _yaw = Mathf.Atan2(-delta.X,-delta.Z);
                await Tick();
                if (i%6 == 0) Lens();
                if (sequence != null && i%6 == 5)
                {
                    await Draw();
                    ulong now = Time.GetTicksUsec();
                    float adapted = _valley.Sky.Exposure;
                    peak = Mathf.Max(peak,Mathf.Abs(adapted-exposure));
                    exposure = adapted;
                    GD.Print($"KTM ARCH crossing={sequence} frame={frames} eye={_camera.GlobalPosition} exposure={adapted:F4} draw_ms={(now-last)/1000f:F2} coverage={StreetWeather.CoverAt(_camera.GlobalPosition)}");
                    if (frames % 3 == 0)
                    {
                        using var image = view.GetTexture().GetImage();
                        if (image.SavePng(Path.Combine(_probe,$"shechen-{sequence}-{frames:D2}.png")) != Error.Ok)
                            throw new IOException(sequence);
                    }
                    last = Time.GetTicksUsec();
                    frames++;
                }
                peakGrade = Mathf.Max(peakGrade,Mathf.Abs(_traveller.StairGrade));
            }
            view.Disable3D = true;
            await Rest(12);
            if (sequence != null && (frames < 4 || peak > .15f))
                throw new InvalidOperationException($"Shechen crossing {sequence} frames={frames} exposure jump={peak:F3}");
            if (Flat(Player).DistanceTo(end) > .38f || !_feet.IsOnFloor())
                throw new InvalidOperationException($"Shechen stopped at {Player}, aiming for {end} from {start}, ticks {i}, support {_feet.IsOnFloor()}");
            GD.Print($"KTM ARCH Shechen walked to {Player} in {i} ticks");
        }
        static float Look(Vector3 a, Vector3 b) => Mathf.Atan2(a.X-b.X,a.Z-b.Z);
        try
        {
            _hud.Visible = false;
            view.Disable3D = true;
            foreach (bool shoulder in new[] { true,false })
            {
                string mode = shoulder ? "third" : "first";
                _outsideView = shoulder;
                ResetOnFootCamera();
                ResetFlight();
                _passage.Press.Reset();
                _traveller.ResetStance();
                _feet.Position = path[0] with { Y = _valley.Grade.Height(path[0]) + .07f };
                _feet.Velocity = Vector3.Zero;
                _feet.ResetPhysicsInterpolation();
                (_yaw,_pitch) = (0,-.06f);
                await Rest(30);
                if (!shoulder)
                {
                    day.Monsoon = true;
                    day.Advance(14);
                }
                for (int i=1;i<path.Length;i++)
                {
                    await Go(path[i], i == path.Length-2 ? mode+"-enter" :
                        i == path.Length-3 && shoulder ? "climb" : null);
                    if (i == 4 || i == 11 || i == path.Length-9 || i == path.Length-8)
                        await Photo($"{mode}-lane-{i}",Look(path[i],path[i+1]),.04f);
                    if (i == path.Length-8 && !shoulder)
                        await Photo("first-metal",Look(Player,Point(6.8f,Plan.StreetGate+1.04f)),.2f);
                    if (i == path.Length-7)
                    {
                        await Photo(mode+"-garden",Yaw,.14f);
                        await Photo(mode+"-street",Look(Player,Point(6.8f,Plan.StreetGate+1.04f)),.05f);
                    }
                    if (i == path.Length-6)
                    {
                        await Photo(mode+"-passage",Yaw,.11f);
                        if (!shoulder)
                        {
                            await Photo("first-kings-left",Yaw+Mathf.Pi/2,.14f);
                            await Photo("first-kings-right",Yaw-Mathf.Pi/2,.14f);
                        }
                        await Photo(mode+"-return",Yaw+Mathf.Pi,-.05f);
                    }
                    if (i == path.Length-5)
                    {
                        await Photo(mode+"-court",Yaw,.29f);
                        if (StreetWeather.CoverAt(Player+Vector3.Up) != 0) throw new InvalidOperationException("Covered open courtyard");
                    }
                    if (i == path.Length-4) await Photo(mode+"-steps",Yaw,.24f);
                    if (i == path.Length-3)
                    {
                        await Photo(mode+"-porch",Yaw,.16f);
                        if (StreetWeather.CoverAt(Player+Vector3.Up) < 1) throw new InvalidOperationException("Wet porch");
                    }
                    if (i == path.Length-2) await Photo(mode+"-hall",Yaw,.11f);
                }
                await Photo(mode+"-altar",Yaw,.43f);
                if (!Protected(Player) || CanJump || TryVault(-Axes.Z, 4, out _) ||
                    StreetWeather.CoverAt(Player + Vector3.Up) < 1 || StreetWeather.WaterAt(Player) > .001f ||
                    !shoulder && day.Rain < .8f)
                    throw new InvalidOperationException("Shechen shrine access or shelter");
                await Go(Point(4.6f,-13.85f));
                await Photo(mode+"-statue",Yaw,.53f);
                await Go(Point(9.5f,-13.85f));
                await Photo(mode+"-side",Look(Player,Point(-2,-18.2f)),.16f);
                await Go(Point(9.5f,-3));
                await Photo(mode+"-aisle",Look(Player,Point(9.5f,-16)),.06f);
                await Go(Point(0,-2));
                await Go(Point(-4.83f,-3.85f));
                await Photo(mode+"-mural",Yaw+Mathf.Pi,.22f);
                await Go(Point(0,-2));
                for (int i=path.Length-3;i>=0;i--)
                {
                    await Go(path[i], i == path.Length-3 ? mode+"-leave" : null);
                    if (i == path.Length-5) await Photo(mode+"-court-back",Yaw+Mathf.Pi,.18f);
                    if (i == path.Length-7) await Photo(mode+"-garden-back",Yaw+Mathf.Pi,.015f);
                }
                GD.Print($"KTM ARCH Shechen complete {mode} lensHits={blocked} grade={peakGrade:F3}");
            }
            if (blocked != 0 || peakGrade < .3f) throw new InvalidOperationException("Shechen camera or stair support");
        }
        finally
        {
            Forward(false);
            view.Disable3D = false;
        }
    }
}
