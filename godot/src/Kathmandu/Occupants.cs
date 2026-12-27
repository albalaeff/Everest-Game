using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Drivers, passengers and riders in everything that moves. They are the bazaar's own people, with the
/// same faces and clothes (<see cref="Looks"/>), posed for the seat and drawn as instances in the same way.</summary>
internal sealed class Occupants
{
    private readonly record struct Sitter(int Look, Clip Clip, Transform3D At, Color Dye, float Seed, float Phase, uint Props);
    private readonly record struct Party(FleetCar Car, Sitter[] People);

    private const int Stride = 20;
    // Three levels of detail, and the shadows of those out in the open.
    private const int Cast = 3, Buckets = 4;

    private readonly Look[] _looks;
    private readonly Party[] _parties;
    private readonly MultiMesh?[][] _shown;
    private readonly float[][][] _rows;
    private readonly int[][] _filled;
    private readonly Random _random = new(77);
    private readonly int[] _worn;
    private readonly Dictionary<(Rig, Clip), float> _tops = [];
    private readonly Dictionary<FleetKind, TriangleMesh> _roofs = [];
    private float _time;

    /// <summary>Everyone in the streets' vehicles, and how many were drawn last.</summary>
    internal int Count => _parties.Sum(p => p.People.Length);
    internal int Seen { get; private set; }

    internal Occupants(Node3D root, Look[] looks, IEnumerable<FleetCar> vehicles)
    {
        _looks = looks;
        _worn = new int[looks.Length];
        _parties = [.. vehicles.Select(car => new Party(car, [.. Board(car)])).Where(p => p.People.Length > 0)];
        _shown = new MultiMesh?[looks.Length][];
        _rows = new float[looks.Length][][];
        _filled = new int[looks.Length][];
        for (int i = 0; i < looks.Length; i++)
        {
            _shown[i] = new MultiMesh?[Buckets];
            _rows[i] = new float[Buckets][];
            _filled[i] = new int[Buckets];
            if (_worn[i] == 0) continue;
            for (int level = 0; level < Buckets; level++)
            {
                var many = _shown[i][level] = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
                    Mesh = looks[i].Meshes[level], InstanceCount = _worn[i], VisibleInstanceCount = 0,
                    CustomAabb = new(new(-900, -40, -700), new(1800, 120, 1400))
                };
                _rows[i][level] = new float[_worn[i] * Stride];
                root.AddChild(new MultiMeshInstance3D
                {
                    Name = $"Occupants{i}_{level}", Multimesh = many, MaterialOverride = looks[i].Material,
                    CastShadow = level == Cast ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.Off,
                    PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off
                });
            }
        }
        GD.Print($"Kathmandu's vehicles carry {Count} people");
    }

    private static readonly Basis Ahead = new(Vector3.Up, Mathf.Pi);

    // Who gets into a vehicle, and how each of them sits.
    private IEnumerable<Sitter> Board(FleetCar car)
    {
        var kind = car.Kind;
        var aboard = new HashSet<int>();
        bool Chance(float p) => _random.NextSingle() < p;
        // Some drivers wait at the airport's rank in their cars. The taxi that sets off from it always has one.
        if (car.Parked && car.Serial != 8 && (kind.Name != "Rank" || !Chance(.7f))) yield break;
        static bool Grown(Look l) => (l.Role & Role.Pupil) == 0 && l.Load == Prop.Always;
        static bool Driver(Look l) => Grown(l) && (l.Role & Role.Visitor) == 0 && l.Cut is 'c' or 'j' or 'w' or 'v' or 'k' or 'u' or 'o';
        static bool Man(Look l) => Driver(l) && !l.Rig.Woman;
        // The straps of a daypack don't sit on somebody bent forward, and the hood of a rickshaw has no room for one.
        static bool Light(Look l) => Grown(l) && l.Cut is not ('t' or 'x');
        // Nobody straddles a seat in a monk's robe.
        static bool Pillion(Look l) => Light(l) && l.Cut != 'm';
        // No room for a hat under the roof of the smallest cars, nor for a pack between a back and a seat.
        bool Fits(Look l) => l.Cut is not ('t' or 'x') && (kind.Name is not ("Rank" or "Kite") || l.Cut is not ('d' or 'w' or 'v' or 'o' or 'f'));
        if (kind.Pedalled)
        {
            yield return Dress(Pick(l => kind.Bike ? Driver(l) : Man(l), aboard), Clip.Cycle, Seat(kind.Places["SeatR"], Clip.Cycle), 0);
            // A fare or two under the hood, or on the way to the next.
            if (kind.Bike || !Chance(.6f)) yield break;
            yield return Take(Light, Clip.Sit, Seat(kind.Places["SeatBL"], Clip.Sit));
            if (Chance(.55f)) yield return Take(Light, Clip.Sit, Seat(kind.Places["SeatBR"], Clip.Sit));
            yield break;
        }
        if (kind.Bike)
        {
            bool scooter = kind.Name == "Scooter";
            var clip = scooter ? Clip.Scoot : Clip.Ride;
            yield return Take(l => (l.Role & Role.Rider) != 0 && (!l.Rig.Woman || scooter), clip, Seat(kind.Places["SeatR"], clip), Crowd.Bit(Prop.Helmet));
            if (!Chance(.36f)) yield break;
            // Whoever wears a sari sits sideways.
            var look = Pick(Pillion, aboard);
            bool aside = _looks[look].Cut is 's' or 'e' or 'h' || _looks[look].Cut == 'k' && _looks[look].Rig.Woman && Chance(.5f);
            var way = aside ? Clip.Aside : Clip.Astride;
            uint helmet = !aside && (_looks[look].Role & Role.Rider) != 0 && Chance(.6f) ? Crowd.Bit(Prop.Helmet) : 0;
            yield return Dress(look, way, Seat(kind.Places["SeatP"], way, aside ? Mathf.Pi / 2 : 0), helmet);
            yield break;
        }
        // At the wheel. Safa tempos are driven by women more than anything else on Kathmandu's roads.
        bool high = kind.Name is "Bus" or "Freight" or "Local" or "Tempo";
        var steer = high ? Clip.Haul : Clip.Drive;
        yield return Take(kind.Name == "Tempo" ? l => Driver(l) && l.Rig.Woman : l => (kind.Name == "Rank" || high ? Man(l) : Driver(l)) && Fits(l), steer,
            new(Ahead.Scaled(Vector3.One * Size(steer)), kind.Places["Helm"] - Ahead * Acting.Helm(steer) * Size(steer)));
        if (car.Parked) yield break;
        if (kind.Name == "Freight")
        {
            yield return Take(Man, Clip.Sit, Seat(kind.Places["SeatFL"], Clip.Sit));
            yield break;
        }
        foreach (var (name, at) in kind.Places)
        {
            bool bench = name.StartsWith("Side"), row = name.StartsWith("Row");
            if (!bench && !row && !name.StartsWith("Seat") || name == "SeatFR") continue;
            float full = kind.Name switch { "Bus" => .74f, "Local" => .72f, "Tempo" => .78f, "Rank" => name == "SeatFL" ? .08f : .34f, _ => name == "SeatFL" ? .42f : .16f };
            if (!Chance(full)) continue;
            var clip = high ? Clip.Sit : Clip.Lounge;
            // Two benches along a tempo's sides look at each other.
            float turn = bench ? at.X < 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2 : 0;
            // A microbus is a low one: its people sit deep.
            yield return Take(l => Grown(l) && Fits(l), clip, Seat(kind.Name == "Local" ? at + Vector3.Down * .07f : at, clip, turn));
        }

        Sitter Take(Func<Look, bool> fits, Clip clip, Transform3D at, uint props = 0)
        {
            if (kind.Bike) return Dress(Pick(fits, aboard), clip, at, props);
            // Whoever is too tall for the car takes the next one, or sinks a little into the cushion. A driver's hands
            // are on the wheel and leave less to give, but in the low taxis every man has to.
            float room = Room(kind, at, clip), give = clip is Clip.Drive or Clip.Haul && kind.Name != "Rank" ? .015f : .05f;
            float Over(Look l) => Top(l, clip) * at.Basis.Scale.Y - room;
            int look = Pick(l => fits(l) && Over(l) < give, aboard);
            if (look < 0) look = Enumerable.Range(0, _looks.Length).Where(i => fits(_looks[i])).MinBy(i => Over(_looks[i]));
            return Dress(look, clip, at.Translated(Vector3.Down * Math.Clamp(Over(_looks[look]), 0, .06f)), props);
        }

        Sitter Dress(int look, Clip clip, Transform3D at, uint props)
        {
            aboard.Add(look);
            _worn[look]++;
            var who = _looks[look];
            var dye = who.Dyes[_random.Next(who.Dyes.Length)];
            dye.ToHsv(out float h, out float s, out float v);
            dye = Color.FromHsv(Mathf.PosMod(h + (_random.NextSingle() - .5f) * .1f, 1), s * (.72f + .28f * _random.NextSingle()), v * (.72f + .36f * _random.NextSingle()));
            float seed = ((who.Role & Role.Visitor) != 0 ? 2 : 0) + _random.NextSingle() * .98f;
            // Nobody quite fills or empties a seat of the same height: a little shorter or taller each.
            return new(look, clip, at, dye, seed, _random.NextSingle() * 8, props);
        }
    }

    // How high the hair of a seated figure reaches over its pose's origin.
    private float Top(Look look, Clip clip)
    {
        if (_tops.TryGetValue((look.Rig, clip), out float top)) return top;
        var (from, count) = look.Rows[clip];
        var skull = look.Moves.Skulls[from + count / 2] * look.Rig.Bind[look.Rig.Crown].AffineInverse();
        return _tops[(look.Rig, clip)] = look.Rig.Hair.Points.Concat(look.Rig.Head.Points).Max(p => (skull * p).Y);
    }

    // From the same origin up to the lining of the roof.
    private float Room(FleetKind kind, Transform3D at, Clip clip)
    {
        if (!_roofs.TryGetValue(kind, out var roof)) _roofs[kind] = roof = kind.Parts["Distance"].Mesh.GenerateTriangleMesh();
        var look = _looks[0];
        var head = at * look.Moves.Skulls[look.Rows[clip].From].Origin;
        var hit = roof.IntersectRay(head, Vector3.Up);
        return hit.Count == 0 ? 9 : hit["position"].AsVector3().Y - .025f - at.Origin.Y;
    }

    // On a seat facing ahead, or turned to the left by an angle. Riders' hips are behind the middle of their pose.
    private static Transform3D Seat(Vector3 at, Clip clip, float turn = 0) =>
        new(new Basis(Vector3.Up, Mathf.Pi + turn).Scaled(Vector3.One * Size(clip)), at - new Vector3(0, Acting.Cushion(clip) * Size(clip), clip is Clip.Ride or Clip.Scoot or Clip.Cycle ? .2f : 0));

    // The figures are a head taller than most people in the valley, and cars show it.
    private static float Size(Clip clip) => clip is Clip.Drive or Clip.Lounge ? .95f : clip is Clip.Haul or Clip.Sit ? .97f : 1;

    private int Pick(Func<Look, bool> fits, HashSet<int> aboard)
    {
        int best = -1;
        float least = 1e9f;
        for (int i = 0; i < _looks.Length; i++)
        {
            if (!fits(_looks[i])) continue;
            float seen = _worn[i] + 2.5f * _random.NextSingle() + (aboard.Contains(i) ? 100 : aboard.Any(a => _looks[a].Rig == _looks[i].Rig) ? 20 : 0);
            if (seen < least) (least, best) = (seen, i);
        }
        return best;
    }

    internal void Step(float dt, Camera3D eye)
    {
        _time += dt;
        foreach (var filled in _filled) Array.Clear(filled);
        var view = eye.GlobalTransform.AffineInverse();
        float tan = MathF.Tan(Mathf.DegToRad(eye.Fov) / 2) * 1.9f, scale = 60 / eye.Fov;
        Seen = 0;
        foreach (var (car, people) in _parties)
        {
            bool bike = car.Kind.Open;
            // Behind the panes there is nobody to make out once the car itself is a simple one.
            if (!car.Body.Visible || car.Level > 0 && !bike) continue;
            var seen = view * (car.Body.Position + Vector3.Up);
            float d = seen.Length();
            if (d > 170 || d > 14 && (seen.Z > 1 || MathF.Abs(seen.X) > -seen.Z * tan * 1.25f + 5)) continue;
            float far = d / scale;
            var pose = car.Shell.GlobalTransform;
            foreach (var s in people)
            {
                var at = pose * s.At;
                if (!bike) far = (view * at.Origin).Length() / scale;
                int level = far < 8.5f ? 0 : far < 24 ? 1 : 2;
                var row = _rows[s.Look][level];
                int o = _filled[s.Look][level]++ * Stride;
                var b = at.Basis;
                (row[o], row[o + 1], row[o + 2], row[o + 3]) = (b.X.X, b.Y.X, b.Z.X, at.Origin.X);
                (row[o + 4], row[o + 5], row[o + 6], row[o + 7]) = (b.X.Y, b.Y.Y, b.Z.Y, at.Origin.Y);
                (row[o + 8], row[o + 9], row[o + 10], row[o + 11]) = (b.X.Z, b.Y.Z, b.Z.Z, at.Origin.Z);
                (row[o + 12], row[o + 13], row[o + 14], row[o + 15]) = (s.Dye.R, s.Dye.G, s.Dye.B, s.Props);
                var rows = _looks[s.Look].Rows;
                if (car.Legs != null && s.Clip is Clip.Ride or Clip.Scoot or Clip.Cycle)
                    (row[o + 16], row[o + 17], row[o + 18]) = car.Legs!.Shown(rows);
                else
                {
                    var (from, count) = rows[s.Clip];
                    float frame = (_time * (.9f + .2f * (s.Seed % 1)) + s.Phase) * Acting.Rate % count;
                    (row[o + 16], row[o + 17], row[o + 18]) = (from + (int)frame, from + (int)frame + 1, frame % 1);
                }
                row[o + 19] = s.Seed;
                if (bike && d < 45) Array.Copy(row, o, _rows[s.Look][Cast], _filled[s.Look][Cast]++ * Stride, Stride);
                Seen++;
            }
        }
        for (int i = 0; i < _looks.Length; i++)
            for (int level = 0; level < Buckets; level++)
            {
                if (_shown[i][level] is not { } mesh) continue;
                int n = _filled[i][level];
                if (n > 0) mesh.Buffer = _rows[i][level];
                if (mesh.VisibleInstanceCount != n) mesh.VisibleInstanceCount = n;
            }
    }
}
