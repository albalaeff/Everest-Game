using System.Collections.Generic;
using Everest.Climbing;
using Everest.Core.Coach;
using Everest.Core.Voice;
using Everest.Interface;

namespace Everest.Walking;

/// <summary>
/// Pemba's voice on the climb's subtitles (#212, docs/design/godot-interface.md → The climb's
/// screen): his name in small orange capitals over his words, bottom middle, as long as they take to
/// read (<see cref="SherpaVoice"/>, today's lines and moments). A new climb, begun or started over,
/// gets a new voice on its own seed; a climb with no Sherpa says nothing.
/// </summary>
internal sealed class PembaSubtitles(ClimbHud hud, IReadOnlyDictionary<string, object> fills, double firstLightAt)
{
    private Climb? _climb;
    private SherpaVoice? _voice;
    private SherpaClimb? _world;
    private SherpaLine? _said;
    private bool _assistedIceCrack;

    /// <summary>The coach's tip on the screen now, whose warnings are his cues too; none until the
    /// coach is drawn.</summary>
    public System.Func<CoachTip?> Tip { get; set; } = () => null;

    /// <summary>Lets <paramref name="seconds"/> of <paramref name="climb"/> go by, and shows what he says.</summary>
    public void Hear(Climb climb, double seconds)
    {
        if (!ReferenceEquals(climb, _climb))
        {
            if (_climb is not null)
            {
                _climb.Began -= Forget;
            }
            _climb = climb;
            climb.Began += Forget;
            Forget();
        }
        if (climb.Sherpa is null)
        {
            Show(null);
            return;
        }
        if (_voice is null || _world is null)
        {
            _voice = new SherpaVoice(hud.Words.Sherpa, fills, climb.Expedition.Scenario.Seed);
            _world = new SherpaClimb(
                climb.Rules.Sherpa,
                climb.Physics,
                climb.Rules.Clock,
                climb.Mountain.Route.Parts,
                climb.Rules.Hazards.Zones,
                climb.Player,
                firstLightAt,
                () => Tip(),
                () => climb.Rules.Weather.Turn.To);
        }
        Show(_voice.Line(_world, seconds));
    }

    /// <summary>His words in the screen's language from now on, the line up said again in it.</summary>
    public void Speak()
    {
        if (_voice is not null && _world is not null)
        {
            _said = null;
            Show(_voice.Speak(hud.Words.Sherpa, _world.Clock));
        }
    }

    /// <summary>Nothing said, as the climb isn't heard (a screen over it, none running).</summary>
    public void Hush() => Show(null);

    private void Show(SherpaLine? line)
    {
        // Footwork defers turns on ice. A line can stay up as the player leaves the ice.
        var assistedIceCrack = line?.Cue == "crack" && _climb is { ByHand: false } climb
            && climb.Physics.Climber(climb.Player) is { OnIce: true, Hanging: false };
        if (ReferenceEquals(line, _said) && assistedIceCrack == _assistedIceCrack)
        {
            return;
        }
        _said = line;
        _assistedIceCrack = assistedIceCrack;
        var words = assistedIceCrack ? hud.Words.Sherpa.Say("crack-assisted-ice") : line?.Words;
        hud.Say(line is null ? null : _voice?.Name, words);
    }

    /// <summary>A new climb: his voice begun again on its seed, nothing up.</summary>
    private void Forget()
    {
        _voice = null;
        _world = null;
        Show(null);
    }
}
