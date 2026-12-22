using System;
using System.Linq;
using System.Threading;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Sound;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest.Sound;

/// <summary>
/// The climb's sound in the Godot test (#404): today's recordings (`sounds/`, credited in
/// `sounds/CREDITS.md`) mixed as today's game mixes them (<see cref="Mixer"/>), on a thread of its
/// own, and played through one <see cref="AudioStreamGenerator"/>. What the player hears is today's
/// (<see cref="ClimbSounds"/>), told by the walk (<see cref="WalkEars"/>): the player's boots and
/// Pemba's, their breath, the wind and the glacier, by the hour. The sprites are decoded on a thread
/// as the test starts, the steps first; each kind of sound is heard once its sprite is ready. The
/// benchmark is timed in silence. M mutes it.
/// </summary>
public sealed partial class ClimbSound : Node
{
    /// <summary>The seed the sounds draw their chances from: the same plays every run.</summary>
    private const long Seed = 404;
    /// <summary>How far ahead of the speakers the mix keeps, in samples, at first and at the most:
    /// more after each time the speakers ran dry.</summary>
    private const int Ahead = 2048;
    private const int MostAhead = 8192;
    private const int MoreAhead = 512;
    /// <summary>How many samples of a sprite are decoded at a time.</summary>
    private const int DecodeChunk = 16384;

    private WalkEars? _ears;
    private ClimbSounds? _sounds;
    private Climb? _climb;
    private Camps.Camps? _camps;
    private double _gustSpeed;
    private double _nextFatigueRead;
    private int _lastStep = -1;
    private BreathState _body;
    private bool _sheltered, _gust;
    private Walker? _walker;
    private Climbers.Climbers? _climbers;
    private Daylight? _daylight;
    private AudioStreamPlayer? _speakers;
    private AudioStreamGenerator? _generator;
    private AudioStreamGeneratorPlayback? _output;
    private Thread? _decoding;
    private Thread? _mixing;
    private volatile bool _running;

    public override void _Ready()
    {
        if (Options.Parse(OS.GetCmdlineUserArgs()).Benchmark)
        {
            return;
        }
        // After the walker has moved, so each frame hears where the eyes are now.
        ProcessPriority = 20;
        var rate = (int)AudioServer.GetMixRate();
        var mixer = new Mixer(rate);
        _generator = new AudioStreamGenerator
        {
            MixRateMode = AudioStreamGenerator.AudioStreamGeneratorMixRate.Output,
            BufferLength = 0.25f,
        };
        _speakers = new AudioStreamPlayer { Name = "Speakers", Stream = _generator };
        AddChild(_speakers);
        _speakers.Play();
        var output = _output = (AudioStreamGeneratorPlayback)_speakers.GetStreamPlayback();
        var sprites = Takes.Order.Select(sprite => (sprite, GD.Load<AudioStreamMP3>($"res://sounds/{Takes.Name(sprite)}.mp3"))).ToArray();
        _running = true;
        _decoding = new Thread(() => Guarded(() => Decode(sprites, mixer))) { IsBackground = true, Name = "Everest sound sprites" };
        _mixing = new Thread(() => Guarded(() => Mix(mixer, output))) { IsBackground = true, Name = "Everest sound mix" };
        _decoding.Start();
        _mixing.Start();
        var route = Route.Parse(FileAccess.GetFileAsString("res://level/route.json"));
        _sounds = new ClimbSounds(mixer, Seed);
        _ears = new WalkEars(route, _sounds, Walker.PembaAhead);
        GD.Print($"Everest Godot test: sound at {rate} Hz, M mutes it");
    }

    public override void _Process(double delta)
    {
        if (_ears is null)
        {
            return;
        }
        // The climb and its camera are built after this node.
        _climb ??= GetParent()?.GetNodeOrNull<Climb>("Climb");
        _camps ??= GetParent()?.GetNodeOrNull<Camps.Camps>("Camps");
        _walker ??= GetParent()?.GetNodeOrNull<Walker>("Walker");
        _climbers ??= GetParent()?.GetNodeOrNull<Climbers.Climbers>("Climbers");
        _daylight ??= GetParent()?.GetNodeOrNull<Daylight>("Daylight");
        if (_walker is null || _daylight is null || _climb is not { Running: true })
        {
            return;
        }
        var camera = _walker.Camera;
        static Spot At(Vector3 v) => new(v.X, v.Y, v.Z);
        var eye = At(camera.GlobalPosition);
        var right = At(camera.GlobalBasis.X.Normalized());
        ReadClimber(_climb, _ears.Elapsed);
        var air = AirHeard.Outside(_daylight.Wind, _daylight.Turn, _daylight.Hour, _ears.Elapsed + delta, _gustSpeed, _gust) with
        {
            Inside = _camps?.Inside ?? (_sheltered ? 1 : 0),
            Stove = _camps?.Burning == true,
            Asleep = _camps?.Shut > 0.5,
            Tent = CampSounds.Nearest(_camps?.Site, eye, right),
        };
        _ears.Hear(delta, _walker.Distance, _daylight.Hour, eye, right,
            _walker.Tracks.Contacts, _climbers?.PembaStep, air, _body);
    }

    // Physics changes once per simulation step. Fatigue changes over hours, so avoid
    // rebuilding a full symptom report every frame, as in the reference climb.
    private void ReadClimber(Climb climb, double seconds)
    {
        var step = climb.Solo.Step;
        if (step == _lastStep) return;
        var player = climb.Player;
        var rules = climb.Rules;
        var view = climb.Physics.Climber(player);
        var tired = _body.Tiredness;
        if (seconds >= _nextFatigueRead || step < _lastStep)
        {
            tired = rules.Body.Climber(player).Tiredness;
            _nextFatigueRead = seconds + 1;
        }
        _body = new BreathState(view.Altitude, tired, view.Moving, rules.Oxygen.Flow(player) > 0, view.Dead || !climb.Underway);
        _sheltered = view.Sheltered;
        _gust = rules.Jolts.ComingTo(player) == Simulation.JoltKind.Gust;
        if (_lastStep < 0) _gustSpeed = climb.Mountain.WindSpeeds().Gust;
        _lastStep = step;
    }

    /// <summary>A hazard of the route heard going (#315), where the hazards' picture has it: a serac's
    /// crack and its fall, an avalanche's slab and its roar, a bridge giving way. Nothing in the
    /// benchmark's silence.</summary>
    public void Hazard(HazardHeard hazard) => _sounds?.Hazard(hazard);

    /// <summary>The rope work's steel (#455): a device racked, unracked, clipped or slid, the
    /// player's own or another's, at <paramref name="at"/> in the world, heard from the eyes as the
    /// steps are.</summary>
    public void Roped(RopeKind kind, bool own, Vector3 at)
    {
        if (_sounds is null || _walker is null)
        {
            return;
        }
        var camera = _walker.Camera;
        var to = at - camera.GlobalPosition;
        var far = (double)to.Length();
        var pan = far < 1e-3 ? 0 : to.Dot(camera.GlobalBasis.X.Normalized()) / far;
        _sounds.Roped(new RopeHeard(kind, own, far, pan));
    }

    /// <summary>A pick heard (#456): struck into the ice, biting poorly, or worked out of it, at
    /// <paramref name="at"/> in the world, the player's own if <paramref name="own"/>; panned by where it
    /// is from the eyes.</summary>
    public void Struck(StrikeKind kind, bool own, Vector3 at)
    {
        if (_sounds is null || _walker is null)
        {
            return;
        }
        var camera = _walker.Camera;
        var off = at - camera.GlobalPosition;
        var far = off.Length();
        var pan = far < 1e-3 ? 0 : off.Dot(camera.GlobalBasis.X.Normalized()) / far;
        _sounds.Struck(new StrikeHeard(kind, own, far, pan));
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (_ears is not null && input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.M })
        {
            AudioServer.SetBusMute(0, !AudioServer.IsBusMute(0));
        }
    }

    public override void _ExitTree()
    {
        _running = false;
        _decoding?.Join();
        _mixing?.Join();
        // Let go of the speakers' stream and leave it playing: the player, freed with the scene,
        // takes it along. Stopped here, it would wait for an audio frame that doesn't come at the
        // end, and Godot count it as leaked.
        _output?.Dispose();
        _generator?.Dispose();
    }

    /// <summary>Runs a thread's work, and if it fails, says so and lets the test go on in silence:
    /// an exception left on a thread of its own would end the whole game.</summary>
    private static void Guarded(Action work)
    {
        try
        {
            work();
        }
        catch (Exception failure)
        {
            GD.PushError($"Everest Godot test: the sound stopped: {failure}");
        }
    }

    /// <summary>Decodes each sprite to mono samples at the mixer's rate and gives it to the mixer.</summary>
    private void Decode((Sprite Sprite, AudioStreamMP3 Stream)[] sprites, Mixer mixer)
    {
        foreach (var (sprite, stream) in sprites)
        {
            using var playback = stream.InstantiatePlayback();
            playback.Start(0);
            var samples = new float[(int)(stream.GetLength() * mixer.Rate) + DecodeChunk];
            var count = 0;
            while (_running)
            {
                var frames = playback.MixAudio(1, DecodeChunk);
                if (count + frames.Length > samples.Length)
                {
                    Array.Resize(ref samples, (count + frames.Length) * 2);
                }
                for (var index = 0; index < frames.Length; index++)
                {
                    // The recordings are mono: both sides alike.
                    samples[count + index] = frames[index].X;
                }
                count += frames.Length;
                if (frames.Length < DecodeChunk)
                {
                    break;
                }
            }
            playback.Stop();
            if (!_running)
            {
                return;
            }
            Array.Resize(ref samples, count);
            mixer.Add(sprite, samples);
        }
    }

    /// <summary>Keeps the speakers' buffer filled a little ahead with the mix, block by block, until
    /// the test ends.</summary>
    private void Mix(Mixer mixer, AudioStreamGeneratorPlayback output)
    {
        var left = new float[MostAhead];
        var right = new float[MostAhead];
        var frames = new Vector2[MostAhead];
        var room = output.GetFramesAvailable();
        var ahead = Ahead;
        long? skips = null;
        while (_running)
        {
            var queued = room - output.GetFramesAvailable();
            var wanted = Math.Max(ahead - queued, 0) / Mixer.Quantum * Mixer.Quantum;
            if (wanted > 0)
            {
                mixer.Render(left.AsSpan(0, wanted), right.AsSpan(0, wanted));
                for (var index = 0; index < wanted; index++)
                {
                    frames[index] = new Vector2(left[index], right[index]);
                }
                output.PushBuffer(frames.AsSpan(0, wanted));
            }
            // Ran dry since: keep further ahead.
            var skipped = output.GetSkips();
            if (skips is { } before && skipped > before)
            {
                ahead = Math.Min(ahead + MoreAhead, MostAhead);
            }
            skips = skipped;
            Thread.Sleep(2);
        }
    }
}
