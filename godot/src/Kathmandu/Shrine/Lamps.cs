using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>Where the stupa's flags are tied, its butter lamps stand, and the lamps that light it after dark.</summary>
internal sealed partial class Precinct
{
    private readonly List<(SpotLight3D Lamp, float Full)> _floods = [];

    /// <summary>The lines of flags, from under the parasol outwards.</summary>
    internal IReadOnlyList<FlagLines.String> Lines { get; private set; } = [];

    /// <summary>How hard the wind blows at a place in the city just now, nought to one, as the flags show it.</summary>
    internal float Gust(Vector3 at) => Breeze.Gust(at.X, at.Z, _kit.Seconds, _rain);

    // Lines run from under the parasol to the corners of the wall, and to the chortens and poles on the first terrace.
    private void Flags()
    {
        var flags = new FlagLines(_kit, _root);
        float terrace = BoudhaPlan.Plinths[0].Top;
        for (int q = 0; q < 4; q++)
        {
            float mid = Tau / 8 + q * Tau / 4;
            var ends = new List<Vector3>();
            foreach (float off in new[] { -1.5f, -.5f, .5f, 1.5f })
                ends.Add(Kit.Way(mid + off * Tau / BoudhaPlan.Sides) * 47.84f + Vector3.Up * 2.95f);
            var turn = new Basis(Vector3.Up, q * Tau / 4);
            ends.Add(turn * new Vector3(17.4f, terrace + 2.9f, 37.2f));
            ends.Add(turn * new Vector3(37.2f, terrace + 2.9f, 17.4f));
            ends.Add(turn * new Vector3(30.2f, terrace + 8.6f, 30.2f));
            // Every year new strings are tied beside the old ones: two or three hang together, and one here and there alone.
            for (int i = 0; i < ends.Count; i++)
                flags.Line(Kit.Way(mid + (i - 3) * .07f) * 1.98f + Vector3.Up * (32.18f - .03f * i), ends[i], i == 6 ? 1.6f : _kit.Roll(2.1f, 3.1f), 1 + (i * 5 + q * 3) % 3);
            // The tall flags on the terrace's four poles.
            flags.Mast(turn * new Vector3(30.2f, terrace + 8.3f, 30.2f), q, q * .7f);
        }
        flags.Tie();
        Lines = flags.Lines;
    }

    private void Hearth(Vector3 at)
    {
        float turn = Atan2(-at.X, -at.Z);
        Put("Burner", new(new Basis(Vector3.Up, turn), at), 22, 60, 260);
        Pillar(at, .75f, 2.4f);
        _fires.Hearth(at + Vector3.Up * 2.3f);
    }

    private void Lights()
    {
        // Racks of lamps stand with their backs to the houses.
        foreach (float slot in BoudhaSquare.Racks)
        {
            float bearing = slot * BoudhaSquare.House;
            var place = new Transform3D(new Basis(Vector3.Up, bearing + PI), Kit.Way(bearing) * BoudhaSquare.RackOut);
            _fires.Rack(place);
            Solid(place.Origin + Vector3.Up * .5f, new(2.35f, 1, .66f), bearing);
        }
        // A lamp stands in every small niche of the wheel wall, and more round the edge of the first terrace. They burn after
        // dark. How far off a row is still drawn goes by its middle, so the rows are short.
        var row = new List<Transform3D>();
        void Stand(Vector3 at, float size)
        {
            row.Add(new(Basis.Identity, at));
            _fires.Flame(at + Vector3.Up * .093f, size, night: true);
        }
        void Set()
        {
            _kit.Many(_root, "Lamp", row, null, 12, 34);
            row.Clear();
        }
        for (int i = 0; i < BoudhaPlan.Sides; i++)
        {
            for (int j = 1; j < BoudhaPlan.Bays; j++)
                if (i != BoudhaPlan.North || j is 1 or 2 or 7 or 8)
                    Stand(Side(i) * new Vector3((j - BoudhaPlan.Bays / 2f) * BoudhaPlan.Bay, 1, -.06f), 1.5f);
            Set();
        }
        var q = BoudhaPlan.Plinths[0];
        for (int i = 0; i < 4; i++)
        {
            var turn = new Basis(Vector3.Up, i * Tau / 4);
            for (float x = -q.Half + .6f; x < q.Half; x += .9f)
            {
                if (Abs(x) < 2.2f) continue;
                Stand(turn * new Vector3(x, q.Top + .085f, q.Out), 1.15f);
                if (row.Count == 10) Set();
            }
            Set();
        }
        _fires.Light();

        // Floodlights on the first terrace's corners look up at the dome, the eyes and the spire.
        for (int i = 0; i < 4; i++)
            foreach (var (high, energy, wide) in new[] { (13f, 10f, 32f), (25f, 24f, 17f) })
            {
                var at = Kit.Way(Tau / 8 + i * Tau / 4) * 41.5f + Vector3.Up * 2.7f;
                var lamp = new SpotLight3D
                {
                    Name = "Flood" + _floods.Count, SpotRange = 62, SpotAngle = wide, SpotAngleAttenuation = .7f, SpotAttenuation = .9f, LightColor = new("ffd9a0"), LightEnergy = 0, LightSpecular = .6f,
                    Visible = false, DistanceFadeEnabled = true, DistanceFadeBegin = 420, DistanceFadeLength = 80
                };
                _root.AddChild(lamp);
                lamp.LookAtFromPosition(Centre + at, Centre + Vector3.Up * high);
                _floods.Add((lamp, energy));
            }
    }

    private void Glow(float dusk, float away)
    {
        _fires.Step(dusk, away);
        float night = Mathf.SmoothStep(.35f, .9f, dusk);
        foreach (var (lamp, full) in _floods)
        {
            lamp.Visible = night > .01f;
            lamp.LightEnergy = night * full;
        }
    }
}
