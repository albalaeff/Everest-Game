using System;
using Godot;
using Everest.Core.Kathmandu;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu;

// Values are the material indices in street_ground.gdshader.
internal enum GroundKind { Asphalt, Stone, Brick, Dirt, Gravel, Concrete, Soil, Kerb }

internal readonly record struct RoadSurface(GroundKind Kind, float Depression = 0, float Dust = 0)
{
    internal float Grip(float rain)
    {
        float wet = Math.Clamp(rain, 0, 1);
        return Kind switch
        {
            GroundKind.Asphalt => ExpeditionHandling.PavedGrip(wet),
            GroundKind.Stone => .86f - .32f * wet,
            GroundKind.Brick => .82f - .25f * wet,
            GroundKind.Concrete or GroundKind.Kerb => .9f - .2f * wet,
            GroundKind.Gravel => .64f - .12f * wet,
            _ => ExpeditionHandling.OffRoadGrip - .20f * wet
        };
    }

    // Only the minor links take unsealed surfaces. The bus and traffic circuits keep
    // continuous asphalt. Geographical evidence is district-scale, not a lane survey.
    internal static GroundKind Finish(Street r)
    {
        if (r.Width >= 9) return GroundKind.Asphalt;
        var mid = (r.A + r.B) * .5f;
        if (r.A == Indra || r.A == Makhan) return GroundKind.Brick;
        if (r.A == Ason || r.B == Durbar || r.A == Boudha || r.B == Boudha) return GroundKind.Stone;
        if (r.B == Ason || mid.X < -540 && mid.Z < 0) return GroundKind.Brick;
        if (mid.Z > 355) return GroundKind.Dirt;
        if (mid.Z > 277 && mid.X > -150 || mid.X > 500 && mid.Z < -430) return GroundKind.Gravel;
        if (mid.Z < -320 || r.A == P(113,81) || r.B == P(113,81)) return GroundKind.Concrete;
        return GroundKind.Asphalt;
    }

    // The corresponding pads and stair are built by SacredSites and SacredHill.
    internal static bool Precinct(Vector3 p) =>
        p.DistanceSquaredTo(P(-703,-154)) < 15.3f * 15.3f ||
        p.X is >= -690 and <= -670 && Abs(p.Z + 154) <= 3 ||
        Abs(p.X + 55) < 10 && Abs(p.Z - 412) < 10 ||
        Abs(p.Z + 113) < 10 && (Abs(p.X - 453) < 10 || Abs(p.X - 497) < 10);

    private static float PadDistance(Vector3 p)
    {
        float terminal = Max(Abs(p.X - 635) - 33, Abs(p.Z - 150) - 33);
        // Same 24 m square as the level Thamel pad in CityRelief. The old
        // diagonal street crosses the small shrine. Keep its threshold unbroken.
        float pagoda = Max(Abs(p.X - (Thamel.X - 13)), Abs(p.Z - (Thamel.Z + 15))) - 12;
        float square = Max(Abs(p.X - Durbar.X) - 41, Abs(p.Z - Durbar.Z) - 38);
        float stupa = Max(Abs(p.X - Stupa.X) - 69, Abs(p.Z - Stupa.Z) - 66);
        float bank = Max(Abs(p.X - 477) - 13, Abs(p.Z - 80) - 230);
        return Min(pagoda,Min(Min(terminal,square),Min(stupa,bank)));
    }

    internal static bool Protected(Vector3 p) => PadDistance(p) <= 0;
    internal static bool LevelCell(Vector3 centre) => PadDistance(centre) <= -CityRelief.Step * .5f;

    // One deterministic strip per link, in the same order used to cut junctions.
    internal readonly record struct Strip(Street Road)
    {
        internal readonly Vector3 Along = Road.Dir;
        internal readonly Vector3 Side = Road.Dir.Cross(Vector3.Up);
        internal readonly float Length = Road.Length;
        internal readonly GroundKind Kind = Finish(Road);
        internal readonly int Seed = Math.Abs((int)(Road.A.X * 7 + Road.B.Z * 13 + Road.A.Z * 3)) % 127;
        internal float Edge => Road.Width * .5f;
        internal Vector2 Local(Vector3 p) => new((p - Road.A).Dot(Side), (p - Road.A).Dot(Along));
        internal bool Covers(Vector2 uv) => Abs(uv.X) < Edge && Min(uv.Y, Length - uv.Y) > -Edge * .72f;

        // Dates and dimensions of individual repairs are art direction. A sparse
        // series of road-space stamps keeps the contact mesh and shader in register.
        internal float Pitch => 41 + Seed % 17;
        internal int Bay(float y) => (int)Floor(y / Pitch);
        internal Vector2 HollowRadius(int bay)
        {
            int id = Seed + bay * 7;
            return new(.39f + .043f * (id % 7), .56f + .061f * (id % 7));
        }
        internal (Vector2 Centre, int Type) Stamp(int bay)
        {
            int id = Seed + bay * 7;
            int type = id % 4;
            float across = (id % 2 == 0 ? 1 : -1) * (Edge * .5f + (id % 3 - 1) * .83f);
            float along = bay * Pitch + 19 + (id * 3 % 13);
            if (along < 16 || along > Length - 16 || Kind is GroundKind.Brick or GroundKind.Stone
                || Road.A == Gate && Road.B == Bridge) type = -1;
            if (Kind is GroundKind.Dirt or GroundKind.Gravel && type >= 0) type = 0;
            return (new(across, along), type);
        }

        internal (float Rise, float Depth, float Mask) Shape(Vector3 p, Vector2 uv)
        {
            float end = Min(uv.Y, Length - uv.Y);
            if (end < 10 || Protected(p)) return default;
            float mask = Mathf.SmoothStep(10, 17, end) * Mathf.SmoothStep(0, 4, PadDistance(p)) * (1 - Asan.Plan.Level(p));
            float x = Abs(uv.X);
            float edge = Math.Clamp(1 - x / Edge, 0, 1);
            float wheel = Abs(Abs(x - Edge * .5f) - .82f);
            bool loose = Kind is GroundKind.Dirt or GroundKind.Gravel;
            float rut = (loose ? .027f : .009f) * (1 - Mathf.SmoothStep(0, .48f, wheel));
            float crown = edge * (loose ? .057f : .036f);
            float ripple = edge * (loose ? .019f : .006f) * Sin(uv.Y * .43f + Seed + x * 1.24f);
            var (centre, type) = Stamp(Bay(uv.Y));
            var d = uv - centre;
            float hollow = 0;
            if (type == 0)
                hollow = (loose ? .041f : .032f) * (1 - Mathf.SmoothStep(.12f, 1, (d / HollowRadius(Bay(uv.Y))).Length()));
            if (Kind is GroundKind.Concrete or GroundKind.Brick or GroundKind.Dirt)
                hollow += .022f * (1 - Mathf.SmoothStep(.04f, .15f, Abs(Edge - x - .15f)));
            if (type == 1) crown += .014f * (1 - Mathf.SmoothStep(.25f, .41f, d.Length()));
            if (type == 2 && Kind == GroundKind.Asphalt) crown += .012f * (1 - Mathf.SmoothStep(.6f, 1, Max(Abs(d.X), Abs(d.Y) * .49f)));
            return (mask * (crown + ripple - hollow - rut), mask * (hollow + rut * .55f),
                Road.A == Gate && Road.B == Bridge ? 0 : mask);
        }
    }

    internal static readonly Strip[] Strips = Roads.ConvertAll(r => new Strip(r)).ToArray();

    internal static RoadSurface At(Vector3 p)
    {
        p.Y = 0;
        if (Precinct(p) || Abs(p.X - Durbar.X) < 38 && Abs(p.Z - Durbar.Z) < 35) return new(GroundKind.Stone);
        var (east, south) = (p.X - Stupa.X, p.Z - Stupa.Z);
        if (east * east + south * south < BoudhaPlan.Paved * BoudhaPlan.Paved)
            return new(BoudhaPlan.OnStone(east, south) ? GroundKind.Stone : GroundKind.Brick);
        if (Abs(p.X - 635) < 31.5f && Abs(p.Z - 150) < 31) return new(GroundKind.Asphalt);
        if (StreetDetail.Inset(StreetDetail.Yard(p)) >= 0) return new(GroundKind.Brick);
        if (Asan.Plan.Paving(p) < 0) return new(GroundKind.Stone);
        GroundKind fallback = GroundKind.Soil;
        foreach (ref readonly var r in Strips.AsSpan())
        {
            var uv = r.Local(p);
            float margin = r.Edge - Abs(uv.X);
            if (margin < -2.05f) continue;
            if (r.Covers(uv))
            {
                float dust = r.Kind is GroundKind.Dirt or GroundKind.Gravel ? .88f :
                    .48f * (1 - Mathf.SmoothStep(.12f, 1.15f, margin));
                return new(r.Kind, r.Shape(p, uv).Depth, dust);
            }
            if (Min(uv.Y, r.Length - uv.Y) > 9.5f)
                fallback = margin > -.32f ? GroundKind.Kerb : GroundKind.Concrete;
        }
        if (fallback == GroundKind.Soil)
        {
            if (BoudhaPlan.OnLane(east, south)) return new(GroundKind.Brick);
            // Same footprint as the Patan Soil inlay in street_ground.gdshader.
            var local = new Vector2(p.X + 55, p.Z - 412);
            if (local.LengthSquared() < 52 * 52)
            {
                var approach = new Vector2(22, -42);
                float t = Math.Clamp(local.Dot(approach) / approach.LengthSquared(), 0, 1);
                float aisle = (local - approach * t).Length();
                float square = Max(Abs(local.X), Abs(local.Y));
                if (square < 22 || aisle < 3.2f)
                    return new(square > 19.8f && aisle > 3.2f || square < 10 ? GroundKind.Stone : GroundKind.Brick);
            }
        }
        return new(fallback, 0, fallback == GroundKind.Soil ? .72f : 0);
    }
}
