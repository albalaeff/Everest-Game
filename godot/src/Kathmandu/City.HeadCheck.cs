using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Crowds;
using PassageMode = Everest.Core.Kathmandu.Crowds.Passing;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // EVEREST_KTM_CROWD=0,heads. Use the stock city first, then hold its daylight
    // and pose the same looks at exactly the same angles on the empty case lawn.
    private async Task<bool> Portraits(Action<string, byte[]> save)
    {
        _faults.Clear();
        CheckFaces();
        _valley.Day.Advance((float)((10 - _valley.Day.LocalHour + 24) % 24 * 300));
        foreach (var fault in CheckPortraits(_troupe.Looks))
        {
            GD.Print("KTM PORTRAIT geometry " + fault);
            _faults.Add(fault);
        }
        bool disabled = GetViewport().Disable3D;
        GetViewport().Disable3D = true;
        _hud.Visible = false;
        var eye = new Camera3D { Near = .04f, Far = _camera.Far, Fov = 33, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        AddChild(eye);
        var heads = new Dictionary<Figure, Transform3D>();
        _troupe.Posed = (f, pose) =>
        {
            var rig = f.Look.Rig;
            var basis = new Basis(Vector3.Up, f.Yaw + (f.Passer?.Swivel ?? 0)).Scaled(Vector3.One * f.Size);
            heads[f] = new Transform3D(basis, f.Here) * pose.Skull * rig.Bind[rig.Crown].AffineInverse();
        };

        static string Id(Look look) => look.Rig.Id + look.Cut;
        void Frame(Figure f, int angle, float distance)
        {
            var r = f.Look.Rig;
            var at = heads[f];
            var middle = at * new Vector3(0, r.Head.Points.Max(p => p.Y) - .115f, r.Bind[r.Crown].Origin.Z + .02f);
            if (!middle.IsFinite()) throw new InvalidOperationException("Non-finite head " + Id(f.Look));
            eye.Position = middle + (at.Basis * Vector3.Back.Rotated(Vector3.Up, Mathf.DegToRad(angle))).Normalized() * distance;
            eye.LookAt(middle);
            eye.MakeCurrent();
        }

        async Task Capture(string name, int pixels)
        {
            GetViewport().Disable3D = false;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            int side = Math.Min(image.GetHeight(), image.GetWidth());
            using var crop = image.GetRegion(new((image.GetWidth() - side) / 2, (image.GetHeight() - side) / 2, side, side));
            crop.Resize(pixels, pixels, Image.Interpolation.Lanczos);
            save(name, crop.SaveJpgToBuffer(.91f));
            GetViewport().Disable3D = true;
        }

        // Follow actual visitors and keepers in the city. No change to their
        // actions, their choice of voice or who they are looking at.
        var door = Streets.Stupa + Streets.P(1, 55.4f);
        foreach (var site in new[] { "boudha", "shop", "lane" })
        {
            var at = site == "lane" ? Streets.P(-472.8f, -296.6f) : door;
            _camera.MakeCurrent();
            for (int i = 0; i < 240; i++) await Wait(at, site == "shop" ? at + Vector3.Back : at + Vector3.Forward);
            IEnumerable<Figure> people = site switch
            {
                "boudha" => _visitors.Sights().Select(v => v.Shape),
                "shop" => _keepers.Sights().Where(k => !k.Till.Front.Glazed).Select(k => k.Shape),
                _ => _life.Sights().Select(v => v.Shape)
            };
            var person = people.Where(f => f.Live is { Drawn: true } && heads.ContainsKey(f))
                .OrderByDescending(f => site == "boudha" ? f.Speed > .2f : f.Speaking)
                .ThenBy(f => f.Here.DistanceSquaredTo(Player)).FirstOrDefault();
            if (person is null)
            {
                GD.Print($"KTM PORTRAIT missed {site}");
                continue;
            }
            GD.Print($"KTM PORTRAIT {site} {Id(person.Look)} {person.Clip} at={person.Here} speed={person.Speed:F2} speaking={person.Speaking}");
            for (int sample = 0; sample < (site == "boudha" ? 6 : 2) && person.Live != null; sample++)
            {
                Frame(person, 23, 1.05f);
                await Capture($"{site}-{Id(person.Look)}-{sample}", 352);
            }
        }

        _camera.MakeCurrent();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        _stage = Lawn();
        foreach (bool dense in new[] { false, true })
        {
            if (dense)
            {
                for (int row = 0; row < 4; row++)
                    for (int i = 0; i < 4; i++) Somebody(-1.05f + i * .7f + (row % 2) * .35f, -row * .72f, 37 + 97 * (row * 4 + i));
            }
            else { Somebody(-.43f, 0, 15); Somebody(.43f, 0, 190); }
            var pass = dense ? PassageMode.Push : PassageMode.Squeeze;
            eye.Position = Spot(1.7f, 1.15f) + Vector3.Up * 1.82f;
            eye.LookAt(_stage + Vector3.Up * 1.42f);
            eye.MakeCurrent();
            var play = Play(pass.ToString(), dense ? Spot(.1f, 4.2f) : Spot(-.07f, 2.6f), 0, dense ? "^W3.4,.4" : "W3.2");
            for (int i = 0; i < 10 && !play.IsCompleted; )
            {
                if (_passage.Press.Passing == pass || i > 0) await Capture($"{pass}-{i++}", 320);
                else await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            var track = await play;
            GD.Print($"KTM PORTRAIT {pass} ticks={track.Count(m => m.Passing == pass)} minimum gap={track.Min(m => m.Gap):F3}");
            Must(pass.ToString(), track.Any(m => m.Passing == pass), "no contact");
            Clear();
        }

        // Keep all four angles on one animation frame. Time advances only in
        // the face exercise, in 1/60 s steps independent of the capture rate.
        var sun = GetNode<DirectionalLight3D>("ValleyLight");
        bool lit = sun.Visible;
        GD.Print($"KTM PORTRAIT daylight={_valley.Day.LocalHour:F3} sun={sun.Basis.Z} energy={sun.LightEnergy:F2}");
        SetProcess(false);
        SetPhysicsProcess(false);
        try
        {
            foreach (string id in new[] { "m008d", "m014t", "m008m", "m010f", "f015t", "m027c", "f016e", "f013e", "m016c", "f007c", "f003k" })
            {
                _troupe.Rest();
                var look = _troupe.Looks.Single(l => Id(l) == id);
                float yaw = Mathf.Atan2(sun.Basis.Z.X, sun.Basis.Z.Z) - .38f;
                var f = new Figure
                {
                    Look = look, At = _stage, Yaw = yaw, Size = look.Size, Passer = new Passer(),
                    Dye = look.Dyes[0], Seed = Troupe.Tone(look, .37f),
                    Props = id is "m016c" or "f007c" ? 1u << ((int)Prop.Helmet - 1) : 0u
                };
                void Pose()
                {
                    _troupe.Begin(1f / 60, eye, Player, _passage.You);
                    _troupe.Show(f);
                    _troupe.End();
                }
                eye.Position = _stage + Vector3.Up * 1.6f + Vector3.Back;
                eye.MakeCurrent();
                for (int i = 0; i < 23; i++) Pose();
                foreach (int angle in new[] { 0, 45, 90, 180 })
                {
                    Frame(f, angle, .79f);
                    await Capture($"{id}-{angle:000}", angle == 0 ? 480 : 320);
                }
                if (id is not ("m008d" or "f016e" or "m008m" or "f003k")) continue;
                Frame(f, 0, .79f);
                sun.Visible = false;
                await Capture(id + "-shade", 448);
                sun.Visible = lit;
                // Isolate the camera from the performance. Neither the gaze
                // nor the lighting should jump when the viewer changes sides.
                if (id == "m008d")
                {
                    foreach (int angle in new[] { -22, -11, 0, 11, 22 })
                    {
                        Frame(f, angle, .53f);
                        await Capture($"eye-turn-{angle}", 512);
                    }
                    foreach (int cm in new[] { 150, 350, 700 })
                    {
                        Frame(f, 0, cm * .01f);
                        await Capture($"eye-range-{cm}", 512);
                    }
                    Frame(f, 0, .79f);
                }
                f.Speaking = true;
                f.Line = "Can I help you?";
                var pass = f.Passer!;
                Mouths.Give(pass, look, .37f);
                float jaw = 0, blink = 0, brow = 0;
                for (int i = 0; i < 252; i++)
                {
                    pass.Voicing = i < 65 ? Meant.Hello : i is >= 130 and < 170 ? Meant.Pressed : Meant.None;
                    pass.Lips = i < 65 ? Viseme.Sample(pass.Voice, 1, i / 60f) : default;
                    Pose();
                    var face = f.Live!;
                    bool open = face.Jaw > .52f && jaw <= .52f, shut = face.Lid > .96f && blink <= .96f;
                    (jaw, blink, brow) = (Math.Max(jaw, face.Jaw), Math.Max(blink, face.Lid), Math.Max(brow, face.Brow));
                    if (id == "f003k" && blink < .96f && face.Lid > .35f && !shut)
                    {
                        Frame(f, 3, .76f);
                        await Capture($"eye-closing-{i}", 416);
                    }
                    if (open || shut || i == 155)
                    {
                        Frame(f, 3, .76f);
                        await Capture(id + (shut ? "-blink" : open ? "-talk" : "-frown"), 416);
                    }
                }
                GD.Print($"KTM PORTRAIT {id} jaw={jaw:F3} blink={blink:F3} brow={brow:F3}");
                Must(id, jaw > .2f && blink > .9f && brow > .1f, "missing expression");
            }
        }
        finally
        {
            sun.Visible = lit;
            _troupe.Posed = null;
            _troupe.Rest();
            _camera.MakeCurrent();
            eye.QueueFree();
            GetViewport().Disable3D = disabled;
            SetProcess(true);
            SetPhysicsProcess(true);
        }
        foreach (var fault in _faults) GD.Print("KTM PORTRAIT FAIL " + fault);
        return _faults.Count == 0;
    }
}
