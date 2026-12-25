using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Up and down a flight of steps. The clips go with the steps, not with time: one cycle is two of them, the figure's
/// point on the ground runs along the ramp through the steps' lower edges, and each sole stands still on its own tread.</summary>
internal sealed partial class Acting
{
    internal const int StairFrames = 40;
    /// <summary>How much of a cycle each foot stands.</summary>
    private const float Stance = .62f;

    /// <summary>How deep and how high the steps are that a clip is made for. Nothing for all other clips.</summary>
    internal static (float Tread, float Rise)? Flight(Clip clip) => clip switch
    {
        Clip.Climb or Clip.Descend => (.41f, .15f), Clip.ClimbSteep or Clip.DescendSteep => (.286f, .187f), _ => null
    };

    /// <summary>Where in the cycle the left foot has just come down, in the walk and on the stairs, so that one goes over into the other.</summary>
    internal static float Lands(bool up, float tread) => Mathf.PosMod(Ankle(up, tread) - Ahead(up, tread), 2 * tread) / (2 * tread);

    // The ankle's place on a tread from its lower edge going up, from its upper edge going down.
    private static float Ankle(bool up, float tread) => up ? Min(.17f, tread * .35f) : .09f;
    // How far before the body a foot comes down.
    private static float Ahead(bool up, float tread) => tread * (up ? .95f : .62f);

    // One foot at a place in the cycle, from the figure's point on the ramp: where, and how its heel is raised.
    private static (Vector3 At, float Heel, bool Stands) Foot(bool up, float tread, float rise, int side, float body)
    {
        float ahead = Ahead(up, tread), behind = 2 * tread * Stance - ahead, slope = (up ? rise : -rise) / tread;
        for (int i = side - 4; ; i += 2)
        {
            float at = i * tread + Ankle(up, tread), level = up ? (i + 1) * rise : -i * rise, off = at + behind, next = at + 2 * tread - ahead;
            if (body >= next) continue;
            float ground = body * slope;
            if (body < off)
            {
                // Rolling off the ball of the foot at the end of its stance.
                float roll = Mathf.SmoothStep(off - tread * .4f, off, body);
                return (new(0, level - ground, at - body), (up ? .30f : .42f) * roll, true);
            }
            float u = (body - off) / (next - off), arc = Sin(PI * u);
            float along = up ? Mathf.SmoothStep(.10f, 1, u) : Mathf.SmoothStep(0, .82f, u);
            float over = up ? Mathf.SmoothStep(0, .58f, u) : Mathf.SmoothStep(.44f, 1, u);
            float heel = up ? .30f * (1 - Mathf.SmoothStep(0, .5f, u)) : Mathf.Lerp(.42f, .20f, u);
            return (new(0, level - ground + 2 * tread * slope * over + .05f * arc, at - body + 2 * tread * along), heel, false);
        }
    }

    private Staged Steps(bool up, float tread, float rise)
    {
        const int n = StairFrames;
        float upper = _r.Stand[_r.Legs[0].Upper].Origin.DistanceTo(_r.Stand[_r.Legs[0].Lower].Origin), lower = _r.Stand[_r.Legs[0].Lower].Origin.DistanceTo(_r.Stand[_r.Legs[0].End].Origin);
        float ankle = _r.Stand[_r.Legs[0].End].Origin.Y, stand = _r.Stand[_r.Legs[0].Upper].Origin.Y, lean = up ? .035f : -.01f;
        // The hips go as high as both standing legs let them, evened out so that they rise and sink instead of bumping.
        var high = new float[n];
        for (int f = 0; f < n; f++)
        {
            high[f] = stand + rise;
            for (int s = 0; s < 2; s++)
            {
                var (at, heel, stands) = Foot(up, tread, rise, s, 2 * tread * f / n);
                if (!stands) continue;
                float reach = (upper + lower) * .982f, out_ = at.Z - lean;
                high[f] = Min(high[f], at.Y + ankle + .11f * Sin(heel) + Sqrt(Max(0, reach * reach - out_ * out_)));
            }
        }
        var even = new float[n];
        const int wide = 5;
        for (int f = 0; f < n; f++)
        {
            float sum = 0;
            for (int k = -wide; k <= wide; k++)
            {
                float least = 9;
                for (int j = -wide; j <= wide; j++) least = Min(least, high[(f + k + j + n) % n]);
                sum += least;
            }
            even[f] = sum / (2 * wide + 1);
        }
        // Arms swing as they do in the walk, against the legs.
        int first = 0;
        for (int f = 0; f < _r.Walk.Length; f++) if (_r.Walk[f][_r.Legs[0].End].Origin.Z > _r.Walk[first][_r.Legs[0].End].Origin.Z) first = f;
        var frames = new Transform3D[n + 1][];
        for (int f = 0; f < n; f++)
        {
            float phase = Mathf.PosMod((float)f / n - Lands(up, tread) + (float)first / _r.Walk.Length, 1) * _r.Walk.Length, t = (float)f / n;
            int a = (int)phase % _r.Walk.Length, b = (a + 1) % _r.Walk.Length;
            for (int i = 0; i < _g.Length; i++) _g[i] = _r.Walk[a][i].InterpolateWith(_r.Walk[b][i], phase - Floor(phase));
            var hips = (_g[_r.Legs[0].Upper].Origin + _g[_r.Legs[1].Upper].Origin) / 2;
            Shift(V(0, even[f] - hips.Y, lean - hips.Z));
            if (up) { Turn(_r.Pelvis, .06f, 0, 0); Torso(tread < .3f ? .17f : .10f, 0, 0, tread < .3f ? .02f : .05f); }
            else Torso(.05f, 0, 0, .24f);
            for (int s = 0; s < 2; s++)
            {
                var (at, heel, _) = Foot(up, tread, rise, s, 2 * tread * t);
                Leg(s, at with { X = _r.Stand[_r.Legs[s].End].Origin.X * .85f }, .1f, .12f, heel);
            }
            frames[f] = (Transform3D[])_g.Clone();
        }
        frames[n] = frames[0];
        return new(frames, []);
    }
}
