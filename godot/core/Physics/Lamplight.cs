using System.Globalization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>When a headlamp without fresh batteries dies, and when the dark ends (#196), in the
/// mountain's seconds; and how sure-footed a climber is in the dark without one.</summary>
/// <param name="Lasts">The mountain's seconds after setting off that a lamp the climber didn't
/// check lasts.</param>
/// <param name="FirstLight">First light, in seconds since midnight: from then on, the ice shows
/// without a lamp.</param>
/// <param name="Dark">How sure-footed a climber is in the dark without a lamp, as a share of what
/// they'd be by its light.</param>
public sealed record LampSettings(double Lasts, double FirstLight, double Dark);

/// <summary>Whose headlamps are lit, as the rendering and the coach read it.</summary>
public interface ILamps
{
    /// <summary>Whether the climber's lamp is lit: checked before setting off, or not dead
    /// yet.</summary>
    bool Lit(string id);

    /// <summary>Whether they're in the dark: their lamp dead before first light.</summary>
    bool InTheDark(string id);
}

/// <summary>
/// The light the climbers see their feet by (#196): the slope physics as the body moves it, with a
/// climber's sure-footedness cut while they're in the dark. A headlamp the climber checked before
/// setting off lasts the night; one they didn't dies <see cref="LampSettings.Lasts"/> after setting
/// off, and until first light they can't see where they put their feet. A camp's night puts fresh
/// batteries in. It keeps no state: the lamp's death and first light come from the mountain's
/// clock, which the saves keep, and the kit from the physics.
/// </summary>
public sealed class Lamplight : ILegs, ILamps
{
    private readonly IKittedLegs _physics;
    private readonly MountainClock _clock;
    private readonly LampSettings _settings;

    public Lamplight(IKittedLegs physics, MountainClock clock, LampSettings settings)
    {
        if (!(settings.Dark > 0 && settings.Dark <= 1))
        {
            throw new ArgumentException(string.Create(
                CultureInfo.InvariantCulture, $"The dark leaves a share of the footing, not {settings.Dark}"));
        }
        _physics = physics;
        _clock = clock;
        _settings = settings;
    }

    public Whereabouts Climber(string id) => _physics.Climber(id);

    /// <summary>One the cold kills falls where they are, as the hazards' dead do (#272).</summary>
    public void Perish(string id, int step) => _physics.Kill(id, step);

    public void Stride(string id, double share) => _physics.Stride(id, share);

    /// <summary>Their sure-footedness as the body makes it, and less in the dark.</summary>
    public void Sureness(string id, double share) =>
        _physics.Sureness(id, share * (InTheDark(id) ? _settings.Dark : 1));

    /// <summary>Lit: checked, not dead yet, or after the day they set off, by when a camp has given
    /// them fresh batteries.</summary>
    public bool Lit(string id) =>
        _physics.KitOf(id).Lamp || _clock.Elapsed < _settings.Lasts || _clock.Day > 0;

    public bool InTheDark(string id) => !Lit(id) && _clock.TimeOfDay < _settings.FirstLight;
}
