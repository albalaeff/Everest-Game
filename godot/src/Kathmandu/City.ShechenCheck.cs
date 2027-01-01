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
        foreach (var part in FindChildren("*Carving*", nameof(MeshInstance3D), true, false))
            if (part is MeshInstance3D { Mesh: ArrayMesh mesh })
            {
                int faces = 0;
                for (int surface=0;surface<mesh.GetSurfaceCount();surface++)
                    faces += mesh.SurfaceGetArrayIndexLen(surface)/3;
                GD.Print($"KTM ARCH sculpture={part.Name} triangles={faces}");
            }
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

        // Hold still for a few seconds of real mixer time. Software draw
        // intervals can greatly exceed the fixed simulation interval.
        async Task Listen(string where)
        {
            var take = Recorder("Master");
            take.SetRecordingActive(true);
            ulong end = Time.GetTicksMsec()+3200;
            while (Time.GetTicksMsec()<end) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            take.SetRecordingActive(false);
            using var heard = take.GetRecording();
            GD.Print($"KTM ARCH audio={where} seconds={heard?.GetLength():F2} rain={day.Rain:F2} cover={StreetWeather.CoverAt(Player+Vector3.Up)} inside={Inside(Player):F2}");
            if (heard != null && heard.GetLength() > .5f)
                heard.SaveToWav(Path.Combine(_probe,$"shechen-{where}.wav"));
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
            GD.Print($"KTM ARCH Shechen view={name} shoulder={_showShoulder} feet={Player} eye={_camera.GlobalPosition} cover={StreetWeather.CoverAt(_camera.GlobalPosition)} rain={day.Rain:F2} calls={RenderingServer.GetRenderingInfo(Info.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(Info.TotalPrimitivesInFrame)} ms={(b-a)/1000f:F1}/{(c-b)/1000f:F1}");
            view.Disable3D = true;
            _pitch = -.07f;
        }
        float upper = 0, lower = 0;
        int nearFrames = 0, shoulderFrames = 0;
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
                if (i%6 == 0)
                {
                    Lens();
                    if (_showShoulder) shoulderFrames++;
                    else nearFrames++;
                    float along = (Player - Point(0,0)).Dot(Axes.Z);
                    float grade = Mathf.Abs(_traveller.StairGrade);
                    if (along >= Plan.Porch && along <= Plan.Foot) upper = Mathf.Max(upper,grade);
                    if (along >= Plan.Landing && along <= Plan.LowerFoot) lower = Mathf.Max(lower,grade);
                }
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
                upper = lower = 0;
                nearFrames = shoulderFrames = 0;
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
                if (OS.GetEnvironment("EVEREST_KTM_STREET_STUDY") == "1")
                {
                    if (shoulder) continue;
                    for (int i = 1; i <= 18; i++)
                    {
                        var start = path[i-1];
                        var end = path[i];
                        var side = start.DirectionTo(end).Cross(Vector3.Up);
                        if (i is 5 or 6 or 8 or 9 or 11 or 12 or 13 or 14 or 15 or 17)
                        {
                            await Go(start.Lerp(end,.24f));
                            await Photo($"along-{i}",Look(start,end),.12f);
                            if (i is 9 or 11 or 12 or 13 or 17)
                            {
                                await Photo($"left-{i}",Look(Player,start.Lerp(end,.48f)-side*3.2f),.19f);
                                await Photo($"right-{i}",Look(Player,start.Lerp(end,.48f)+side*3.2f),i == 17 ? .02f : .16f);
                            }
                            if (i==17)
                            {
                                await Photo("bend",Look(Player,start),.29f);
                                await Go(start.Lerp(end,.46f));
                                await Photo("gate",Look(start,end),.16f);
                                await Photo("eco",Look(Player,Player+side*3),-.09f);
                            }
                        }
                        await Go(end);
                        if (i>=3) await Photo($"turn-{i}",Look(end,path[i+1]),i==18 ? .245f : .055f);
                        if (i==17)
                        {
                            await Photo("west",Look(Player,Point(-20.5f,54)),.29f);
                            await Photo("front",Yaw,.265f);
                            await Photo("back",Look(end,start),.19f);
                        }
                        if (i==18) await Photo("south",Yaw+Mathf.Pi,.26f);
                    }
                    GD.Print($"KTM ARCH STUDY lensHits={blocked} frames={nearFrames}");
                    if (blocked > 0 || nearFrames == 0) throw new InvalidOperationException("Failed approach");
                    continue;
                }
                if (!shoulder)
                {
                    day.Monsoon = true;
                    day.Advance(14);
                }
                for (int i=1;i<path.Length;i++)
                {
                    if (!shoulder && i == path.Length-6)
                    {
                        // Both panels face out over the lower stair.
                        // Step across the broad tread to see both figures
                        // in each bay without the middle posts in the way.
                        await Go(Point(0,46.5f));
                        await Go(Point(-3.55f,46.5f));
                        await Photo("first-kings-left",Look(Player,Point(-3.725f,42.7f)),.343f);
                        await Go(Point(3.55f,46.5f));
                        await Photo("first-kings-right",Look(Player,Point(3.725f,42.7f)),.343f);
                        await Go(Point(0,46.5f));
                    }
                    if (shoulder && i == path.Length-1)
                    {
                        // Looking down here would lift an unrestrained boom
                        // right through the crossbeam between the first posts.
                        await Go(Point(0,-7.46f));
                        await Photo("third-crossbeam",Yaw,-.76f);
                    }
                    if (i == 9)
                    {
                        await Go(path[i-1].Lerp(path[i],.29f));
                        await Photo(mode+"-shops",Look(Player,path[i]),.21f);
                    }
                    if (i == path.Length-8)
                    {
                        await Go(path[i-1].Lerp(path[i],.29f));
                        await Photo(mode+"-bend",Look(Player,path[i-1]),.29f);
                        if (!shoulder)
                        {
                            var side = path[i-1].DirectionTo(path[i]).Cross(Vector3.Up);
                            await Photo("first-eco-wall",Look(Player,path[i-1].Lerp(path[i],.46f)+side*2),-.03f);
                        }
                    }
                    await Go(path[i], i == path.Length-2 ? mode+"-enter" :
                        i == path.Length-3 ? mode+"-climb" : null);
                    if (i is 4 or 6 or 10 or 11 or 14 || i == path.Length-9 || i == path.Length-8)
                        await Photo($"{mode}-lane-{i}",Look(path[i],path[i+1]),.04f);
                    if (i == path.Length-8 && !shoulder)
                        await Photo("first-metal",Look(Player,Point(6.8f,Plan.StreetGate+1.04f)),.2f);
                    if (i == path.Length-7)
                    {
                        await Photo(mode+"-garden",Yaw,.14f);
                        await Photo(mode+"-west",Look(Player,Point(-20.5f,54)),.29f);
                        await Photo(mode+"-street",Look(Player,Point(6.8f,Plan.StreetGate+1.04f)),.05f);
                    }
                    if (i == path.Length-6)
                    {
                        await Photo(mode+"-passage",Yaw,.11f);
                        await Photo(mode+"-return",Yaw+Mathf.Pi,-.05f);
                        if (shoulder) await Photo("third-lintel",Yaw+Mathf.Pi,-.39f);
                    }
                    if (i == path.Length-5)
                    {
                        await Photo(mode+"-court",Yaw,.29f);
                        if (!shoulder) await Listen("courtyard");
                        if (StreetWeather.CoverAt(Player+Vector3.Up) != 0) throw new InvalidOperationException("Covered open courtyard");
                    }
                    if (i == path.Length-4) await Photo(mode+"-steps",Yaw,.24f);
                    if (i == path.Length-3)
                    {
                        await Photo(mode+"-porch",Yaw,.16f);
                        if (!shoulder) await Listen("veranda");
                        if (StreetWeather.CoverAt(Player+Vector3.Up) < 1) throw new InvalidOperationException("Wet porch");
                    }
                    if (i == path.Length-2) await Photo(mode+"-hall",Yaw,.11f);
                }
                await Photo(mode+"-altar",Yaw,.43f);
                if (!shoulder)
                {
                    await Photo("first-seat",Yaw,.037f);
                    await Listen("inside");
                }
                if (_rudi.Root.Visible && (_rudiAt - Point(0,0)).Dot(Axes.Z) < 1.35f)
                    throw new InvalidOperationException("Companion followed through the hall door");
                if (!Protected(Player) || CanJump || TryVault(-Axes.Z, 4, out _) ||
                    StreetWeather.CoverAt(Player + Vector3.Up) < 1 || StreetWeather.WaterAt(Player) > .001f ||
                    !shoulder && day.Rain < .8f)
                    throw new InvalidOperationException("Shechen shrine access or shelter");
                await Go(Point(4.6f,-13.85f));
                await Photo(mode+"-statue",Yaw,.53f);
                await Go(Point(5.9f,-13.85f));
                await Photo(mode+"-side",Look(Player,Point(-2,-18.2f)),.255f);
                await Go(Point(9.5f,-13.85f));
                if (!shoulder)
                {
                    await Photo("first-windows",Look(Player,Point(13,-10.5f)),.294f);
                    await Photo("first-textile",Look(Player,Point(7,-10)),.431f);
                }
                if (shoulder)
                {
                    await Go(Point(9.5f,-7.45f));
                    await Photo("third-sidebeam",Yaw-Mathf.Pi/2,-.76f);
                    await Photo("third-coffers",Yaw,-1.1f);
                }
                await Go(Point(9.5f,-3));
                await Photo(mode+"-aisle",Look(Player,Point(9.5f,-16)),.06f);
                await Go(Point(0,-2));
                if (!shoulder)
                {
                    await Photo("first-capital",Look(Player,Point(2.45f,-5)),.446f);
                    await Photo("first-ceiling",Yaw,.76f);
                }
                await Go(Point(-4.83f,-3.85f));
                await Photo(mode+"-mural",Yaw+Mathf.Pi,.22f);
                await Go(Point(0,-2));
                for (int i=path.Length-3;i>=0;i--)
                {
                    await Go(path[i], i == path.Length-3 ? mode+"-leave" :
                        !shoulder && i == path.Length-4 ? mode+"-descend" : null);
                    if (i == path.Length-5) await Photo(mode+"-court-back",Yaw+Mathf.Pi,.18f);
                    if (i == path.Length-7) await Photo(mode+"-garden-back",Yaw+Mathf.Pi,.015f);
                }
                GD.Print($"KTM ARCH Shechen complete {mode} lensHits={blocked} lower={lower:F3} upper={upper:F3} shoulder={shoulderFrames} near={nearFrames}");
                if (lower < .3f || upper < .3f || (shoulder ? shoulderFrames == 0 : shoulderFrames != 0))
                    throw new InvalidOperationException($"Shechen {mode} camera or stair support");
            }
            if (blocked != 0) throw new InvalidOperationException("Shechen camera overlap");
        }
        finally
        {
            Forward(false);
            view.Disable3D = false;
        }
    }
}
