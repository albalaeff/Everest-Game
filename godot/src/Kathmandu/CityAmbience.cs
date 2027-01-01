using System;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>Arrivals and rain keep their stereo field. Each outdoor source
/// follows a line on the city's own street plan.</summary>
internal sealed class CityAmbience
{
    private readonly AudioStreamPlayer _interior, _rain, _roofWind;
    private readonly Shrine.Precinct _precinct;
    private readonly RainSound _rainSound;
    private readonly AudioStreamPlayer3D _pickup, _street, _market, _river;

    internal CityAmbience(Node root, Shrine.Precinct precinct)
    {
        AudioStreamPlayer Surround(string name, string clip)
        {
            var voice = new AudioStreamPlayer
            {
                Name = name, Stream = CityRecordings.Load(clip), VolumeDb = -80
            };
            root.AddChild(voice);
            voice.Play();
            return voice;
        }

        AudioStreamPlayer3D Source(string name, string clip, float pan)
        {
            var voice = new AudioStreamPlayer3D
            {
                Name = name, Stream = CityRecordings.Load(clip), VolumeDb = -80,
                // The envelopes below already include distance to each extended source.
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled,
                PanningStrength = pan, AttenuationFilterDb = -6
            };
            root.AddChild(voice);
            voice.Play();
            return voice;
        }

        _precinct = precinct;
        _roofWind = new AudioStreamPlayer
        {
            Name = "RoofWind", Stream = GD.Load<AudioStreamOggVorbis>("res://sounds/temple/wind.ogg"), VolumeDb = -80
        };
        root.AddChild(_roofWind);
        _roofWind.Play();
        _interior = Surround("InteriorAmbience", "interior");
        _rain = Surround("RainAmbience", "rain");
        _rainSound = new RainSound(root, _rain);
        _pickup = Source("PickupAmbience", "pickup", .44f);
        _street = Source("StreetAmbience", "street", .32f);
        _market = Source("MarketAmbience", "market", .55f);
        _river = Source("RiverAmbience", "river", .6f);
    }

    internal void Pause(bool paused)
    {
        _roofWind.StreamPaused = _interior.StreamPaused = _rain.StreamPaused = _pickup.StreamPaused = _street.StreamPaused =
            _market.StreamPaused = _river.StreamPaused = paused;
        _rainSound.Pause(paused);
    }

    // Bias the image towards nearby carriageways. At junctions the direction
    // turns continuously between approaches. Overlapping roads never add gain.
    private static (Vector3 At, float Level) Traffic(Vector3 p)
    {
        var centre = Vector3.Zero;
        float sum = 0, loudest = 0;
        foreach (ref readonly var strip in RoadSurface.Strips.AsSpan())
        {
            if (strip.Road.Width < 9 || strip.Road.B == Airport) continue;
            var at = strip.Road.A + strip.Along * Math.Clamp(strip.Local(p).Y, 0, strip.Length);
            float d = p.DistanceTo(at);
            if (d >= 75) continue;
            float level = 1 - Mathf.SmoothStep(strip.Edge, 75, d);
            float weight = level / (25 + d * d);
            loudest = Math.Max(level, loudest);
            centre += at * weight;
            sum += weight;
        }
        return sum > 0 ? (centre / sum, loudest) : (p, 0);
    }

    internal void Update(float dt, bool inside, bool cabin, CityDay day, Vector3 player, ExpeditionCar car)
    {
        var p = player with { Y = 0 };
        bool canopy = RoadContacts.Canopy(p);
        float courtyard = Mathf.SmoothStep(-4, 0, StreetDetail.Inset(StreetDetail.Yard(p)));
        float outside = (inside ? .14f : cabin ? .34f : 1) * (1 - .79f * courtyard);
        outside *= 1 - .86f * Shechen.Site.Inside(p);
        float rain = _rainSound.Step(dt, inside, cabin, day, player, car);

        // The hall spills out of the doors under the canopy. Crossfade between
        // the taxi rank and through traffic at equal power on the airport spur.
        float hall = inside && canopy ? 1 : .45f * (1 - Mathf.SmoothStep(0, 9, p.DistanceTo(P(665, 150))));
        var rank = P(Math.Clamp(p.X, 614.5f, 652.5f), 143);
        float pickup = 1 - Mathf.SmoothStep(8, 44, p.DistanceTo(rank));
        float activity = .28f + .72f * day.Activity(false);
        var (road, traffic) = Traffic(p);
        traffic *= MathF.Sqrt(1 - pickup * pickup);
        var market = Geometry3D.GetClosestPointToSegment(p, Ason, StreetLife.Stall);
        // Let the voices round the textile bend, then fall away into Makhan.
        var cloth = Geometry3D.GetClosestPointToSegment(p, Indra, Indra.Lerp(Makhan,.32f));
        if (p.DistanceSquaredTo(cloth) < p.DistanceSquaredTo(market)) market = cloth;
        float crowd = (1 - Mathf.SmoothStep(5, 34, p.DistanceTo(market))) * day.Activity(true);
        var water = P(477, Math.Clamp(p.Z, -145, 305));
        float river = 1 - Mathf.SmoothStep(10, 48, p.DistanceTo(water));

        // Smooth linear amplitudes. Keep a quiet loop's playhead when leaving
        // its zone so returning through the door won't repeat the opening cue.
        float response = 1 - MathF.Exp(-5 * dt);
        void Bed(AudioStreamPlayer voice, float level)
        {
            if (level == 0 && voice.StreamPaused) return;
            float gain = float.Lerp(voice.VolumeLinear, level, response);
            voice.VolumeLinear = Math.Max(.0001f, gain);
            if (voice.StreamPaused != (gain <= .0001f)) voice.StreamPaused = gain <= .0001f;
        }
        void Place(AudioStreamPlayer3D voice, Vector3 position, float level)
        {
            if (level == 0 && voice.StreamPaused) return;
            float gain = float.Lerp(voice.VolumeLinear, level * outside, response);
            voice.Position = position;
            voice.VolumeLinear = Math.Max(.0001f, gain);
            if (voice.StreamPaused != (gain <= .0001f)) voice.StreamPaused = gain <= .0001f;
        }

        var here = _precinct.InGuru(player);
        float openRoof = Shrine.Precinct.InHouse(here) ? Mathf.SmoothStep(GuruPlan.RoofY - .3f, GuruPlan.RoofY, here.Y)
            * (1 - StreetWeather.CoverAt(player + Vector3.Up)) : 0;
        float wind = new Vector2(day.WindX, day.WindZ).Length();
        Bed(_roofWind, openRoof * (.028f + .06f * Mathf.SmoothStep(0, 9, wind)));
        Bed(_interior, .10f * hall);
        Bed(_rain, .13f * rain);
        Place(_pickup, rank with { Y = .7f }, .10f * pickup * activity);
        Place(_street, road with { Y = player.Y + .6f }, .10f * traffic * activity);
        Place(_market, market with { Y = player.Y + 1.4f }, .11f * crowd);
        Place(_river, water with { Y = ValleyTerrain.Waterline }, .13f * river);
    }
}
