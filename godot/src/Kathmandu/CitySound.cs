using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

internal sealed class CitySound
{
    private readonly CityAmbience _ambience;
    private readonly VehicleSound _vehicle;
    private readonly StreetStride _stride = new();
    private readonly StreetLanding _landing = new();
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

    // Sample the capsule's horizontal movement at the physics tick, after sliding.
    // Pushing into a wall, falling or recovering cannot create a burst of steps.
    internal void Walk(float dt, Vector3 travel, bool supported, Vector3 position,
        bool inside, float rain, RoadContacts contacts)
    {
        float metres = new Vector2(travel.X, travel.Z).Length();
        bool step = _stride.Advance(metres, dt, supported);
        bool landing = _landing.Advance(dt, travel.Y, supported);
        if ((step || landing) && dt > 0 && metres <= dt * 8)
            contacts.Foot(position, inside, rain, player: true, speed: metres / dt, landing: landing);
    }

    internal void Update(float dt, ExpeditionCar car, bool cabin, bool inside, Vector3 player,
        CityDay day, StreetLife life)
    {
        life.ListenFrom(inside, cabin);
        _traffic.VolumeDb = inside ? -28 : cabin ? -23 : -15;
        _ambience.Update(dt, inside, cabin, day, player, car);
        _vehicle.Update(dt, car, cabin, day.Rain);
    }
}
