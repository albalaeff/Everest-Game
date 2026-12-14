using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Agents;
using Everest.Content;
using Everest.Core.Coach;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Voice;

/// <summary>
/// The climb as Pemba's voice reads it (#212, today's `SherpaClimb`): his agent's view, his climber and
/// the player's from the physics, the part of the route and the serac zones the player is in, the hour
/// by the mountain's clock against first light (<c>time.first-light</c>), the coach's tip on the
/// screen, and the weather the sky is turning to. It only reads.
/// </summary>
public sealed class SherpaClimb(
    Sherpa sherpa,
    SlopePhysics physics,
    MountainClock clock,
    IReadOnlyList<PartData> parts,
    IReadOnlyList<HazardZone> zones,
    string player,
    double firstLightAt,
    Func<CoachTip?> tip,
    Func<HazardWeather> sky) : ISherpaWorld
{
    public SherpaView Sherpa => sherpa.View;

    public VoiceClimber Pemba => VoiceClimber.Of(physics.Climber(sherpa.View.Climber));

    public VoiceClimber Player => VoiceClimber.Of(physics.Climber(player));

    public double Along => physics.Along(player);

    public double PembaAlong => physics.Along(sherpa.View.Climber);

    public string? Part
    {
        get
        {
            var along = Along;
            return parts.FirstOrDefault(part => along >= part.From && along < part.To)?.Id;
        }
    }

    public bool UnderSeracs
    {
        get
        {
            var along = Along;
            return zones.Any(zone => zone.Kind == HazardKind.Serac && along >= zone.From && along <= zone.To);
        }
    }

    public bool FirstLight => clock.TimeOfDay >= firstLightAt;

    public string Clock => Readouts.Clock(clock.TimeOfDay / 3600);

    public CoachTip? Tip => tip();

    public HazardWeather Sky => sky();

    public AidKind? AidDue(string climber) => physics.AidDue(climber)?.What;
}
