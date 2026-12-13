namespace Everest.Core.Sound;

/// <summary>A take as the mixer plays it: its sprite, where it starts there and how long it is, in
/// the sprite's seconds; how fast, 1 as recorded; how loud; the low-pass's pitch, in Hz, or none;
/// its side, −1 left to 1 right; how much goes into the echo; and how many seconds from now.</summary>
public readonly record struct TakePlay(Sprite Sprite, double Start, double Length, double Rate, double Gain, double? Cutoff, double Pan, double Echo, double After);

/// <summary>
/// Where the game's sounds are played (#404): the <see cref="Mixer"/>, which <see cref="Voices"/>
/// tells what to play from the game's thread while it mixes on its own. Each call only queues; it
/// never waits for the sound.
/// </summary>
public interface ISoundOut
{
    /// <summary>Whether sound is on: off, nothing is played.</summary>
    bool On { get; }

    /// <summary>Whether a sprite is decoded and ready to play.</summary>
    bool Ready(Sprite sprite);

    void Play(TakePlay play);

    /// <summary>Starts a loop round <paramref name="stretch"/>, <paramref name="offset"/> of the way
    /// into it, silent until it's set; wide, twice half a cycle apart, one to each side. Gives the
    /// loop's number, for <see cref="Set"/>.</summary>
    int Loop(LoopStretch stretch, bool wide, double offset);

    /// <summary>Sends a loop towards a level, a low-pass's pitch in Hz and a side, each getting
    /// there as Web Audio's <c>setTargetAtTime</c> does over <paramref name="smoothing"/> seconds.</summary>
    void Set(int loop, double gain, double cutoff, double pan, double smoothing);
}
