using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Climbers;
using Everest.Climbing;
using Everest.Content;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Core.Devices;
using Everest.Interface;
using Everest.Simulation;
using Godot;

namespace Everest.Devices;

/// <summary>
/// The devices in the player's hand (#486, today's <c>HeldDevices</c>, #326), as the core's
/// <c>Devices</c> rule has them: each one a real thing, modelled to the millimetre
/// (<see cref="DeviceModel"/>), taken out from where it's carried, the radio from the chest harness,
/// the weather meter from the chest pocket, the tracker from the pack's shoulder strap, and held up
/// in front of the eyes in the liner-gloved right hand (<see cref="DeviceHand"/>), the thumb going to
/// a button as it's pressed; the GPS watch read on the raised left forearm; the radio brought to the
/// mouth to talk into. The figure's own hand on that side is hidden while a device is in it
/// (<see cref="IFigureHook"/>). Each one's screen is live on its glass (<see cref="DeviceFace"/>), read
/// off the climb (<see cref="DeviceReadings"/>), and what the radio and the meter say beyond it shows
/// at the side of the climb's screen (<see cref="DeviceCaptions"/>).
/// <para>Keys: G takes out the last device used, or the next while one is out; Q the radio, or puts
/// it away; Esc puts away what's in the hand. With a device out its own buttons: the arrows, Enter,
/// Backspace, L and Delete press the caps they stand for, which go in under the thumb; with the radio,
/// ▲ and ▼ pick a phrase and Enter says it.</para>
/// <para><c>EVEREST_DEVICE=wind</c> (radio, gps, wind, tracker) takes one out as the climb starts,
/// and <c>EVEREST_DEVICE=tracker:ok</c> holds a cap down too: for pictures.</para>
/// </summary>
public sealed partial class HeldDevices : Node3D, IFigureHook
{
    /// <summary>How far out a device has to be for its buttons to work; how fast it goes to the mouth
    /// and back, and the thumb to a cap, a second.</summary>
    private const double TalkPace = 6;
    private const double ThumbPace = 16;

    /// <summary>Which caps each device's keys press.</summary>
    private static readonly Dictionary<HandDevice, (Key Key, string Cap)[]> Buttons = new()
    {
        [HandDevice.Radio] = [(Key.Enter, "ptt"), (Key.KpEnter, "ptt"), (Key.Up, "up"), (Key.Down, "down")],
        [HandDevice.Gps] = [(Key.Up, "up"), (Key.Down, "down"), (Key.Enter, "start"), (Key.KpEnter, "start"), (Key.Backspace, "back"), (Key.L, "light")],
        [HandDevice.Wind] = [(Key.Left, "left"), (Key.Right, "right"), (Key.L, "power")],
        [HandDevice.Tracker] = [(Key.Up, "up"), (Key.Down, "down"), (Key.Enter, "ok"), (Key.KpEnter, "ok"), (Key.Backspace, "back"), (Key.Delete, "sos")],
    };

    private readonly Dictionary<HandDevice, Held> _held = [];
    private readonly Dictionary<HandDevice, DeviceFace> _faces = [];
    private readonly Dictionary<Language, Texts> _texts = [];
    private DeviceCaptions _captions = null!;
    private DeviceReadings? _readings;
    private Expedition? _readOn;
    private HandDevice? _outBefore;
    private readonly HashSet<string> _down = [];
    private Task<Hands>? _making;
    private Climb? _climb;
    private InHand? _shown;
    private HandDevice _last = HandDevice.Radio;
    private double _talking;
    private double _spun;
    /// <summary>The device the look switch takes out as the climb starts, and the cap it holds down.</summary>
    private HandDevice? _asked;
    private (HandDevice Kind, string Cap)? _holdAsked;

    /// <summary>When a device goes out or away.</summary>
    public event Action? Changed;

    /// <summary>Whether a device is out of its pocket, on its way or in the hand.</summary>
    public bool Out => _shown is not null;

    /// <summary>The device the picture shows in the hand, if any.</summary>
    public HandDevice? Shown => _shown?.Kind;

    /// <summary>The figure's hands come last of the hooks: the rope work 0, the ice tools 10.</summary>
    public int Order => 20;

    public override void _Ready()
    {
        // After the walker and the climbers have put the eyes where they are this frame.
        ProcessPriority = 30;
        AddToGroup(IFigureHook.Group);
        var plastic = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.62f };
        var metal = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Metallic = 0.85f, Roughness = 0.32f };
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.012f, 0.014f, 0.016f), Roughness = 0.06f, MetallicSpecular = 0.9f };
        var watch = new WatchModel();
        DeviceModel[] models = [new RadioModel(), watch, new MeterModel(), new MessengerModel()];
        // The screens a few pixels to the millimetre, about as many as the glass has on the screen in
        // the hand, a little more: sharp, and not so fine that it shimmers as it's drawn smaller.
        var density = Math.Clamp(Math.Round(5 * GetViewport().GetVisibleRect().Size.Y / 1080), 4, 10);
        _captions = new DeviceCaptions(this);
        foreach (var model in models)
        {
            var root = new Node3D { Name = model.Kind.ToString(), Visible = false };
            AddChild(root);
            Part(root, DeviceMeshes.Solid(model.Fixed), plastic);
            Part(root, DeviceMeshes.Solid(model.Pane), glass);
            var caps = new Dictionary<string, MeshInstance3D>();
            foreach (var (name, cap) in model.Caps)
            {
                var part = Part(root, DeviceMeshes.Solid(cap.Shape), cap.Metal ? metal : plastic);
                part.Position = DeviceMeshes.Vector(cap.Rest);
                caps[name] = part;
            }
            Node3D? vanes = null;
            if (model is MeterModel meter)
            {
                vanes = Part(root, DeviceMeshes.Solid(meter.Vanes), plastic);
                vanes.Position = DeviceMeshes.Vector(meter.Hub);
            }
            _held[model.Kind] = new Held(model, root, caps, vanes);
            _faces[model.Kind] = model.Kind switch
            {
                HandDevice.Radio => new RadioFace(model, root, density, Send),
                HandDevice.Gps => new WatchFace(model, root, density),
                HandDevice.Wind => new MeterFace(model, root, density),
                _ => new TrackerFace(model, root, density, Send),
            };
        }
        // The hands that hold them, from the scanned glove, worked out off the main thread: each
        // thumb's pose on each cap is reached for joint by joint, a few tenths of a second a device.
        var scan = FileAccess.GetFileAsBytes("res://climbers/hands/hand.glb");
        _making = Task.Run(() =>
        {
            var hand = HandScan.Read(scan);
            var holding = models.Where(model => model.Grip is not null).ToDictionary(model => model.Kind, model => new DeviceHand(hand, model));
            return new Hands(hand, holding, DeviceHand.Wrist(hand, watch.Depth / 1000), Core.Climbers.Fabric.Bake(512));
        });
        Ask(System.Environment.GetEnvironmentVariable("EVEREST_DEVICE"));
    }

    /// <summary>Takes <paramref name="device"/> out, or the last one used.</summary>
    public void TakeOut(HandDevice? device = null)
    {
        if (_climb is { Running: true } climb)
        {
            climb.Send(new DeviceInHand(climb.Player, device ?? _last));
        }
    }

    /// <summary>Puts away what's in the hand.</summary>
    public void PutAway()
    {
        if (_climb is { Running: true } climb)
        {
            climb.Send(new DeviceInHand(climb.Player, HandDevice.None));
        }
    }

    public override void _Process(double delta)
    {
        _climb ??= GetNodeOrNull<Climb>("../Climb");
        if (_making is { IsCompleted: true } making)
        {
            _making = null;
            Dress(making.Result);
        }
        var climb = _climb is { Running: true } running ? running : null;
        if (climb is not null && _asked is { } asked)
        {
            _asked = null;
            TakeOut(asked);
        }
        var hand = climb?.Rules.Devices.Hand(climb.Player);
        // A release after stowing or swapping goes to no device or to a different cap.
        // Never carry a held button (notably push-to-talk) into the next use.
        if (_down.Count > 0 && hand?.Device != _last)
        {
            _down.Clear();
        }
        var shown = hand is null ? null : DeviceHold.Shown(hand, DeviceHold.Pace);
        ReadScreens(climb, hand?.Device, shown, delta);
        if (hand?.Device is { } device)
        {
            _last = device;
        }
        if ((shown is null) != (_shown is null))
        {
            _shown = shown;
            Changed?.Invoke();
        }
        _shown = shown;
        var talking = shown is { Talking: true } ? 1 : 0;
        _talking += (talking - _talking) * Math.Min(delta * TalkPace, 1);
        foreach (var (kind, held) in _held)
        {
            held.Root.Visible = shown is { } each && each.Kind == kind && each.Out > 0;
        }
        var camera = GetViewport().GetCamera3D();
        if (shown is not { Out: > 0 } now || camera is null)
        {
            return;
        }
        var it = _held[now.Kind];
        var ahead = -camera.GlobalBasis.Z;
        var yaw = Math.Atan2(-ahead.X, -ahead.Z);
        var pitch = Math.Asin(Math.Clamp(ahead.Y, -1, 1));
        var eyes = camera.GlobalPosition;
        var place = DeviceHolding.Pose(now.Kind, new V3(eyes.X, eyes.Y, eyes.Z), yaw, pitch, DeviceHolding.Eased(now.Out), _talking);
        it.Root.GlobalTransform = new Transform3D(new Basis(DeviceMeshes.Turn(place.Turn)), DeviceMeshes.Vector(place.At));
        var ready = DeviceHold.CanPress(now.Kind, hand?.Device, shown);
        var pressed = ready ? Pressed(now.Kind) : [];
        pressed.UnionWith(_faces[now.Kind].HeldCaps);
        foreach (var (name, cap) in it.Caps)
        {
            var rest = it.Model.Caps[name];
            cap.Position = DeviceMeshes.Vector(pressed.Contains(name) ? rest.Rest + rest.Push : rest.Rest);
        }
        if (it.Vanes is { } vanes && climb is not null)
        {
            // The impeller turns with the wind: a turn in a quarter of a second in a gale, still in
            // none (today's meter face).
            var speed = climb.Rules.Weather.WindNow();
            var turns = speed < 1 ? 0 : 1 / Math.Clamp(14 / speed, 0.12, 3);
            _spun = (_spun + turns * delta * Math.PI * 2) % (Math.PI * 2);
            vanes.Rotation = new Vector3(0, 0, (float)_spun);
        }
        if (it.Glove is { } glove)
        {
            // The thumb to the cap it presses, or back to rest beside the screen.
            var on = pressed.FirstOrDefault(it.Model.Thumbed.Contains);
            for (var shape = 0; shape < it.Thumbed.Count; shape++)
            {
                var want = it.Thumbed[shape] == on ? 1f : 0f;
                var was = glove.GetBlendShapeValue(shape);
                glove.SetBlendShapeValue(shape, was + (want - was) * (float)Math.Min(delta * ThumbPace, 1));
            }
        }
    }

    public override void _Notification(int what)
    {
        if ((long)what is NotificationApplicationFocusOut or NotificationPaused)
        {
            // A key released away from the climb may never reach our input handler.
            _down.Clear();
            foreach (var face in _faces.Values)
            {
                face.CancelPresses();
            }
        }
    }

    public override void _Input(InputEvent input)
    {
        // Esc puts away what's in the hand before it pauses the climb.
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } && _climb is { Running: true } climb
            && climb.Rules.Devices.Hand(climb.Player).Device is not null)
        {
            PutAway();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Echo: false } key || _climb is not { Running: true } climb)
        {
            return;
        }
        var inHand = climb.Rules.Devices.Hand(climb.Player).Device;
        if (key.Pressed && key.PhysicalKeycode == Key.G)
        {
            var kinds = Everest.Simulation.Devices.DeviceKinds;
            TakeOut(inHand is { } device ? kinds[(kinds.ToList().IndexOf(device) + 1) % kinds.Count] : _last);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Pressed && key.PhysicalKeycode == Key.Q)
        {
            if (inHand == HandDevice.Radio)
            {
                PutAway();
            }
            else
            {
                TakeOut(HandDevice.Radio);
            }
            GetViewport().SetInputAsHandled();
        }
        else if (inHand is { } held && Buttons[held].FirstOrDefault(button => button.Key == key.Keycode) is { Cap: not null } button)
        {
            if (key.Pressed)
            {
                _down.Add(button.Cap);
            }
            else
            {
                _down.Remove(button.Cap);
            }
            GetViewport().SetInputAsHandled();
        }
    }

    public void Posing(FigureFrame frame)
    {
    }

    /// <summary>The player's own glove on the side a device is in hidden: ours is drawn there.</summary>
    public void Posed(FigureFrame frame)
    {
        if (frame.Who == FigureOf.Own && _shown is { Out: > 0 } shown)
        {
            frame.Pose.HideHand(shown.Kind == HandDevice.Gps ? 0 : 1, true);
        }
    }

    /// <summary>Each device's screen this frame, read off the climb: the one in the hand drawn, and its
    /// caps worked; the words beyond it beside.</summary>
    private void ReadScreens(Climb? climb, HandDevice? selected, InHand? shown, double delta)
    {
        if (climb is null)
        {
            _captions.Show(null, null, null);
            return;
        }
        // A new climb, begun or started over: fresh readings, and the screens start afresh.
        if (_readOn != climb.Expedition || _readings is null)
        {
            _readOn = climb.Expedition;
            _readings = new DeviceReadings(climb.Mountain, climb.Rules, climb.Player, climb.Expedition.Scenario.Seed);
            ((RadioFace)_faces[HandDevice.Radio]).Forget();
            ((WatchFace)_faces[HandDevice.Gps]).Forget();
            ((MeterFace)_faces[HandDevice.Wind]).Forget(_readings.Wind.Gusts);
            ((TrackerFace)_faces[HandDevice.Tracker]).Forget();
        }
        var texts = Words();
        var outNow = shown is { Out: > 0 } visible ? visible.Kind : (HandDevice?)null;
        foreach (var (kind, face) in _faces)
        {
            var frame = new DeviceFrame(_readings, texts, delta, outNow == kind);
            if (outNow == kind && _outBefore != kind)
            {
                face.TakenOut(frame);
            }
            face.Step(frame);
            var ready = DeviceHold.CanPress(kind, selected, shown);
            face.Work(ready ? Down(kind) : [], frame, ready);
        }
        _outBefore = outNow;
        _captions.Show(
            texts,
            outNow == HandDevice.Radio ? ((RadioFace)_faces[HandDevice.Radio]).Talk : null,
            outNow == HandDevice.Wind ? ((MeterFace)_faces[HandDevice.Wind]).Caption : null);
    }

    /// <summary>The keys held down for device <paramref name="kind"/>'s caps, and the look switch's.</summary>
    private HashSet<string> Down(HandDevice kind)
    {
        var down = Buttons[kind].Select(button => button.Cap).Where(_down.Contains).ToHashSet();
        if (_holdAsked is { } asked && asked.Kind == kind)
        {
            down.Add(asked.Cap);
        }
        return down;
    }

    /// <summary>The devices' words in the player's language.</summary>
    private Texts Words()
    {
        var language = GetNodeOrNull<Screens>("../Screens")?.Words?.Language ?? Language.English;
        if (!_texts.TryGetValue(language, out var texts))
        {
            texts = TextFile.Parse(ContentFiles.Text("devices.json")).In(language);
            _texts[language] = texts;
        }
        return texts;
    }

    /// <summary>A screen's action, sent to the climb.</summary>
    private void Send(GameAction action) => _climb?.Send(action);

    /// <summary>The caps held down now: by their keys, and the one asked for by the look switch.</summary>
    private HashSet<string> Pressed(HandDevice kind)
    {
        var caps = _held[kind].Model.Caps;
        var pressed = _down.Where(caps.ContainsKey).ToHashSet();
        if (_holdAsked is { } asked && asked.Kind == kind && caps.ContainsKey(asked.Cap))
        {
            pressed.Add(asked.Cap);
        }
        return pressed;
    }

    /// <summary>The hands, once they're made: the gloves round each held device and the sleeves on
    /// them, and the forearm the watch is worn on.</summary>
    private void Dress(Hands hands)
    {
        var glove = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/glove.gdshader") };
        glove.SetShaderParameter("colour", GD.Load<Texture2D>("res://climbers/hands/glove-colour.jpg"));
        glove.SetShaderParameter("relief", GD.Load<Texture2D>("res://climbers/hands/glove-normal.jpg"));
        glove.SetShaderParameter("roughness", (float)hands.Scan.Roughness);
        var fabric = Image.CreateFromData(512, 512, false, Image.Format.Rgba8, hands.Fabric);
        fabric.GenerateMipmaps();
        // The sleeves in the figure's own cloth, its first bone left still: drawn where they are.
        var cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/figure.gdshader") };
        cloth.SetShaderParameter("fabric", ImageTexture.CreateFromImage(fabric));
        cloth.SetShaderParameter("cloth", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        var still = new Vector4[ClimberRig.Count * 3];
        still[0] = new Vector4(1, 0, 0, 0);
        still[1] = new Vector4(0, 1, 0, 0);
        still[2] = new Vector4(0, 0, 1, 0);
        cloth.SetShaderParameter("bones", still);
        foreach (var (kind, hand) in hands.Holding)
        {
            var held = _held[kind];
            var thumbed = hand.Pressing.Keys.ToList();
            var mesh = Part(held.Root, DeviceMeshes.Glove(hand.Rest, thumbed.Select(name => hand.Pressing[name]).ToList()), glove);
            mesh.Transform = DeviceMeshes.Placed(hand.Place);
            Part(held.Root, FigureMeshes.Unbent(hand.Sleeve), cloth);
            _held[kind] = held with { Glove = mesh, Thumbed = thumbed };
        }
        var watch = _held[HandDevice.Gps];
        Part(watch.Root, FigureMeshes.Unbent(hands.Wrist.Sleeve), cloth);
        if (hands.Wrist.Glove is { } left)
        {
            Part(watch.Root, DeviceMeshes.Glove(left, []), glove).Transform = DeviceMeshes.Placed(hands.Wrist.GlovePlace);
        }
    }

    /// <summary>The look switch's device, and the cap it holds down.</summary>
    private void Ask(string? asked)
    {
        if (string.IsNullOrWhiteSpace(asked))
        {
            return;
        }
        var parts = asked.Split(':');
        if (!Enum.TryParse<HandDevice>(parts[0], ignoreCase: true, out var kind) || kind == HandDevice.None)
        {
            GD.PushWarning($"EVEREST_DEVICE: no device called {parts[0]}");
            return;
        }
        _asked = kind;
        if (parts.Length > 1)
        {
            _holdAsked = (kind, parts[1]);
        }
    }

    private static MeshInstance3D Part(Node3D parent, Mesh mesh, Material material)
    {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(part);
        return part;
    }

    /// <summary>A device's parts as drawn: its model, its node, its caps, the meter's vanes, and the
    /// glove holding it with the caps its thumb has a pose for.</summary>
    private sealed record Held(DeviceModel Model, Node3D Root, Dictionary<string, MeshInstance3D> Caps, Node3D? Vanes)
    {
        public MeshInstance3D? Glove { get; init; }

        public IReadOnlyList<string> Thumbed { get; init; } = [];
    }

    private sealed record Hands(HandScan Scan, Dictionary<HandDevice, DeviceHand> Holding, Forearm Wrist, byte[] Fabric);
}
