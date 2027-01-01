using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

internal sealed class CitySound
{
    private readonly CityAmbience _ambience;
    private readonly VehicleSound _vehicle;
    private readonly StreetLanding _landing = new();
    private float _impactLeft;
    private readonly AudioStream _open = CityRecordings.Load("bagOpen"), _close = CityRecordings.Load("bagClose");
    private readonly AudioStreamPlayer _zip = new()
    {
        Name = "BagZip", VolumeDb = -15, ProcessMode = Node.ProcessModeEnum.Always
    };
    private readonly AudioStreamPlayer3D _traffic = new()
    {
        Name = "TrafficHorn", Stream = CityRecordings.Load("beep"),
        VolumeDb = -15, MaxDb = -12, MaxDistance = 36, UnitSize = 6
    };

    internal CitySound(Node root, Shrine.Precinct precinct)
    {
        _ambience = new CityAmbience(root, precinct);
        _vehicle = new VehicleSound(root);
        root.AddChild(_traffic);
        root.AddChild(_zip);
    }

    internal void Pause(bool pause)
    {
        _ambience.Pause(pause);
        _vehicle.Pause(pause);
        _traffic.StreamPaused = pause;
    }

    internal void Horn() => _vehicle.Horn();
    internal void Latch(bool inside) => _vehicle.Latch(inside);
    internal void Slam(bool inside) => _vehicle.Slam(inside);
    internal void Impact(float change) => _vehicle.Impact(change);

    internal void Bag(bool opening)
    {
        _zip.Stream = opening ? _open : _close;
        _zip.Play();
    }

    internal void TrafficHorn(Vector3 source)
    {
        _traffic.Position = source + Vector3.Up;
        _traffic.PitchScale = .98f + .07f * MathF.Sin(source.X);
        _traffic.Play();
    }

    // Retain the measured descent until the first supported pose is drawn,
    // even when several physics ticks precede one draw.
    internal void TrackLanding(float dt, float rise, bool supported, bool reset)
    {
        bool landed = _landing.Advance(reset ? 0 : dt, rise, supported);
        _impactLeft = reset || !supported ? 0 : landed ? .20f : MathF.Max(0, _impactLeft - dt);
    }

    // Consume edges once, just after posing. The same point selects the
    // road material, audio source and splash origin.
    internal void Walk(Traveller traveller, float speed, bool inside, float rain, RoadContacts contacts)
    {
        if (speed > 8) return;
        for (int i = 0; i < 2; i++)
        {
            if ((traveller.Footfalls & (1 << i)) == 0) continue;
            contacts.Foot(traveller.Footfall(i), inside, rain, player: true, speed: speed, landing: _impactLeft > 0);
            _impactLeft = 0;
        }
    }

    internal void Update(float dt, ExpeditionCar car, bool cabin, bool inside, Vector3 player,
        CityDay day, StreetLife life)
    {
        life.ListenFrom(inside, cabin);
        _traffic.VolumeDb = inside ? -28 : cabin ? -23 : -15 - 13 * Shechen.Site.Inside(player);
        _ambience.Update(dt, inside, cabin, day, player, car);
        _vehicle.Update(dt, car, cabin, day.Rain);
    }
}
