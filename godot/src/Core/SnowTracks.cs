using System;
using System.Collections.Generic;
using Everest.Core.Level;
using Everest.Core.Sound;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core;

public readonly record struct SnowContact(Footfalls.Footfall Step, bool Own, Footing Footing, double Sink, double Softness)
{
    public StepHeard Heard(double pace, double distance, double pan) =>
        new(Footing, Sink, Softness, pace, Own, distance, pan);
}

/// <summary>One landing drives both the atlas and the footstep mixer. The atlas never feeds
/// back into gameplay. The physics owns sink and pace even when no picture is being drawn.</summary>
public sealed class SnowTracks(PrintMap map, DrawnGround ground, SlopePhysics physics, ITurningSky sky)
{
    private readonly List<SnowContact> _contacts = new(4);
    private (double Distance, bool Off)? _player;
    private (double Distance, bool Off)? _pemba;

    internal PrintMap Map => map;
    public IReadOnlyList<SnowContact> Contacts => _contacts;

    public void Frame(double seconds, SkyTurn weather)
    {
        _contacts.Clear();
        map.Weather(seconds, weather);
    }

    public void Arrive()
    {
        _contacts.Clear();
        _player = _pemba = null;
    }

    public void Move(Route line, double distance, bool own, bool grounded, bool off = false)
    {
        ref var cursor = ref (own ? ref _player : ref _pemba);
        var previous = cursor;
        cursor = (distance, off);
        if (!grounded || previous is not { } last || last.Off != off || last.Distance == distance)
        {
            return;
        }
        var gait = own ? Footfalls.Gait.Player : Footfalls.Gait.Pemba;
        foreach (var step in Footfalls.Crossed(line, last.Distance, distance, gait))
        {
            var contact = Sample(line.At(step.Distance).Along, step, own);
            _contacts.Add(contact);
            if (contact.Sink > 0)
            {
                // A boot sinks farther than the hollow left when it lifts. Keep the floor
                // inside the existing parallax ray's range even in very soft powder.
                var depth = 0.075 * contact.Sink / (0.06 + contact.Sink);
                map.Stamp(step.X, step.Z, step.Heading, step.Left, depth);
            }
        }
    }

    public SnowContact Sample(double along, Footfalls.Footfall step, bool own)
    {
        var skin = ground.SurfaceAt(step.X, step.Z);
        var side = map.Trail.ToMap(step.X, step.Z).U;
        var cover = FreeFooting.Cover(skin, side, sky.Turn);
        var pack = physics.Snowpack;
        var sink = pack.Sink(along, side, cover);
        if (sink > 0)
        {
            return new(step, own, Footing.Snow, sink, pack.Softness * cover);
        }
        foreach (var stretch in physics.Stones)
        {
            if (along >= stretch.From && along <= stretch.To)
            {
                return new(step, own, Footing.Rock, 0, 0);
            }
        }
        return new(step, own, skin.Stones >= 0.5 ? Footing.Rock : Footing.Ice, 0, 0);
    }
}
