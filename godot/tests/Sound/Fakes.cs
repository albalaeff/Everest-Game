using Everest.Core.Sound;

namespace Everest.Tests.Sound;

/// <summary>A loop that keeps how it was last set.</summary>
public sealed class FakeLoop : ILoop
{
    public double Gain { get; private set; }
    public double Cutoff { get; private set; }
    public double Pan { get; private set; }
    public double Smoothing { get; private set; }
    public int Sets { get; private set; }

    public void Set(double gain, double cutoff, double pan, double smoothing)
    {
        (Gain, Cutoff, Pan, Smoothing) = (gain, cutoff, pan, smoothing);
        Sets++;
    }
}

/// <summary>Plays nothing, and keeps what it was asked to play, as the sounds would hear it: sound
/// on, or not yet.</summary>
public sealed class FakePlayer(bool on = true) : IPlayer
{
    public List<(TakeKind Kind, Mix Mix)> Plays { get; } = [];
    public Dictionary<LoopKind, FakeLoop> Loops { get; } = [];
    public Dictionary<LoopKind, bool> Wide { get; } = [];

    public bool Play(TakeKind kind, Mix mix)
    {
        if (!on)
        {
            return false;
        }
        Plays.Add((kind, mix));
        return true;
    }

    public ILoop? Loop(LoopKind kind, bool wide)
    {
        if (!on)
        {
            return null;
        }
        if (!Loops.TryGetValue(kind, out var playing))
        {
            playing = new FakeLoop();
            Loops[kind] = playing;
        }
        Wide[kind] = wide;
        return playing;
    }

    public IReadOnlyList<TakeKind> Kinds => Plays.Select(play => play.Kind).ToList();

    public IReadOnlyList<Mix> Of(TakeKind kind) => Plays.Where(play => play.Kind == kind).Select(play => play.Mix).ToList();
}

/// <summary>A sound out that plays nothing and keeps what it was asked: sound on or not, the
/// sprites ready or not.</summary>
public sealed class FakeSoundOut(bool on = true, bool ready = true) : ISoundOut
{
    public List<TakePlay> Plays { get; } = [];
    public List<(LoopStretch Stretch, bool Wide, double Offset)> Loops { get; } = [];
    public List<(int Loop, double Gain, double Cutoff, double Pan, double Smoothing)> Sets { get; } = [];

    public bool On => on;

    public bool Ready(Sprite sprite) => ready;

    public void Play(TakePlay play) => Plays.Add(play);

    public int Loop(LoopStretch stretch, bool wide, double offset)
    {
        Loops.Add((stretch, wide, offset));
        return Loops.Count - 1;
    }

    public void Set(int loop, double gain, double cutoff, double pan, double smoothing) =>
        Sets.Add((loop, gain, cutoff, pan, smoothing));
}

/// <summary>Hears the climb and keeps what it was told.</summary>
public sealed class FakeListener : ISceneListener
{
    public List<StepHeard> Steps { get; } = [];
    public List<BreathHeard> Breaths { get; } = [];
    public List<(double Seconds, AirHeard Air)> Airs { get; } = [];

    public void Stepped(StepHeard step) => Steps.Add(step);

    public void Struck(StrikeHeard strike)
    {
    }

    public void Roped(RopeHeard rope)
    {
    }

    public void Hazard(HazardHeard hazard)
    {
    }

    public void Breathed(BreathHeard breath) => Breaths.Add(breath);

    public void Heard(double seconds, AirHeard air) => Airs.Add((seconds, air));
}
