using System;
using Godot;
using Panels = Everest.Kathmandu.ExpeditionBody.Panels;

namespace Everest.Kathmandu;

/// <summary>One cabin case for the whole journey. The origin is the centre of its
/// footprint, +Z trails the traveller. The hand targets are in case space.</summary>
internal sealed class Suitcase
{
    private const float Radius = .029f, Track = .135f, Offset = .083f;
    internal static readonly Vector3 Carry = new(0, .632f, .023f);
    internal static Vector3 SideGrip(int side) => new(side * .189f, .416f, 0);
    internal static Vector3 Grip(float extension) => new(0, .60f + .36f * extension, -.078f);

    // Pivot about the loaded axle. The forks stay normal to the walking surface.
    internal static float FloorLift(float pitch) =>
        Radius * (1 - Mathf.Cos(pitch)) + Offset * Mathf.Abs(Mathf.Sin(pitch));

    private readonly Node3D _root = new() { Name = "Suitcase" };
    private readonly MeshInstance3D _lower, _upper, _release;
    private readonly Caster[] _casters = new Caster[4];
    internal Transform3D World => _root.GlobalTransform;
    internal float Extension { get; private set; }
    internal float WheelTravel { get; private set; }

    internal Suitcase(Node3D city)
    {
        city.AddChild(_root);
        Model.Part(_root, Shell(), Vector3.Zero).Name = "Clamshell";
        _lower = Model.Part(_root, Rails(false), Grip(0));
        _upper = Model.Part(_root, Rails(true), Grip(0));
        _lower.Name = "Sleeves";
        _upper.Name = "PullHandle";
        var button = new Panels();
        Mould(button, Vector3.Zero, new(42, 15, 5), 7, 1, Orange, Top);
        _release = Model.Part(_upper, button.Finish(.48f), Vector3.Up * .0185f);
        _release.Name = "Release";
        var fork = Fork();
        var wheels = Wheels();
        for (int i = 0; i < _casters.Length; i++)
            _casters[i] = new Caster(_root, fork, wheels,
                new(i % 2 == 0 ? -Track : Track, Radius, i < 2 ? -Offset : Offset));
    }

    // After the latch catches, ride the chassis directly. Copying its pose
    // every physics tick would leave the case a tick behind during steering.
    internal void Secure(Node3D car, Vector3 position)
    {
        if (_root.GetParent() == car) return;
        Pose(car.GlobalTransform.TranslatedLocal(position), 0, 0, false);
        _root.Reparent(car);
        _root.Transform = new(Basis.Identity, position);
        _root.ResetPhysicsInterpolation();
    }

    internal void Pose(Transform3D world, float extension, float dt, bool grounded = true, float pitch = 0)
    {
        var previous = World;
        _root.GlobalTransform = world;
        Extension = Mathf.Clamp(extension, 0, 1);
        _lower.Position = Grip(Extension * .5f);
        _upper.Position = Grip(Extension);
        float press = Mathf.SmoothStep(0, .08f, Mathf.Min(Extension, 1 - Extension));
        _release.Position = Vector3.Up * (.0185f - .0025f * press);
        var level = new Basis(Vector3.Left, pitch);
        float slope = Mathf.Sin(pitch);
        float distance = 0;
        int contacts = 0;
        foreach (var caster in _casters)
        {
            bool loaded = grounded && caster.Axle.Z * slope >= -.0005f;
            distance += caster.Step(previous, world, level, loaded, dt);
            if (loaded) contacts++;
        }
        if (contacts > 0) WheelTravel += distance / contacts;
    }

    // The pair of tyres shares a spindle. Each swivel follows its own arc in a
    // turn. Reversing can roll backwards without flipping the fork through 180°.
    private sealed class Caster
    {
        internal readonly Vector3 Axle;
        private readonly MeshInstance3D _fork, _wheels;
        private bool _contact;
        private float _roll, _steer, _speed;

        internal Caster(Node3D root, Mesh fork, Mesh wheels, Vector3 axle)
        {
            Axle = axle;
            _fork = Model.Part(root, fork, axle);
            _wheels = Model.Part(_fork, wheels, Vector3.Zero);
        }

        internal float Step(Transform3D previous, Transform3D world, Basis level, bool loaded, float dt)
        {
            float travel = 0;
            if (dt <= 0) _speed = 0;
            else if (loaded && _contact)
            {
                // Subtract the translations separately to keep sub-millimetre
                // differences when the player turns far from the world origin.
                var plane = world.Basis * level;
                var delta = (world.Origin - previous.Origin) + (world.Basis * Axle - previous.Basis * Axle);
                var local = plane.Transposed() * delta;
                var before = plane.Transposed() * previous.Basis * _fork.Basis.Z;
                _steer = Mathf.Atan2(before.X, before.Z);
                var move = new Vector2(-local.Z, -local.X);
                float length = move.Length();
                if (length > .00001f)
                {
                    float angle = Mathf.Wrap(move.Angle() - _steer + Mathf.Pi / 2, 0f, Mathf.Pi) - Mathf.Pi / 2;
                    float turn = Mathf.Clamp(angle * (1 - Mathf.Exp(-length / .019f)), -18 * dt, 18 * dt);
                    travel = move.Dot(Vector2.FromAngle(_steer + turn * .5f));
                    _steer += turn;
                }
                _speed = travel / dt;
            }
            else
            {
                // An unloaded axle coasts to rest. Lifting the case or moving it
                // with the car never drives its wheels.
                _speed *= Mathf.Exp(-16 * dt);
                if (Mathf.Abs(_speed) < .001f || loaded) _speed = 0;
            }
            _contact = loaded;
            _roll = (_roll + _speed * Mathf.Max(0, dt) / Radius) % Mathf.Tau;
            _fork.Basis = level * new Basis(Vector3.Up, _steer);
            _wheels.Basis = new Basis(Vector3.Left, _roll);
            return Mathf.Abs(travel);
        }
    }

    private static readonly Color Ink = new("151c22"), Rubber = new("2b3338"), Alloy = new("bec9c9"),
        Steel = new("7c898c"), Teal = new("176575"), Flute = new("227786"), Orange = new("f3a332");
    private static readonly Basis Side = new(Vector3.Up, Mathf.Pi / 2);
    private static readonly Basis Top = new(Vector3.Left, Vector3.Back, Vector3.Up);

    // Tooling dimensions below are millimetres. Sweep a rounded rectangle between
    // two bevels. All the fixed detail goes into the same coloured surface.
    private static void Mould(Panels mesh, Vector3 centre, Vector3 size, float corner, float bevel,
        Color tint, Basis? orientation = null)
    {
        var basis = orientation ?? Basis.Identity;
        var half = size * .5f;
        int steps = corner > 16 ? 6 : 2;
        int count = 4 * (steps + 1);
        Span<Vector3> first = stackalloc Vector3[count], next = stackalloc Vector3[count];
        void Ring(Span<Vector3> ring, float depth, float inset)
        {
            for (int i = 0; i < count; ++i)
            {
                int quadrant = i / (steps + 1);
                float angle = (quadrant + i % (steps + 1) / (float)steps) * Mathf.Pi / 2;
                float x = (quadrant is 0 or 3 ? 1 : -1) * (half.X - corner);
                float y = (quadrant < 2 ? 1 : -1) * (half.Y - corner);
                var point = new Vector3(x + Mathf.Cos(angle) * (corner - inset),
                    y + Mathf.Sin(angle) * (corner - inset), depth);
                ring[i] = (centre + basis * point) * .001f;
            }
        }
        Ring(first, -half.Z, bevel);
        for (int i = 2; i < count; ++i) mesh.Triangle(first[0], first[i - 1], first[i], tint);
        int n = bevel > 8 ? 3 : 1;
        for (int j = 0; j <= 2 * n; ++j)
        {
            bool front = j < n;
            float arc = (front ? n - j - 1 : j - n) * Mathf.Pi / (2 * n);
            float depth = half.Z - bevel + Mathf.Sin(arc) * bevel;
            Ring(next, front ? -depth : depth, bevel * (1 - Mathf.Cos(arc)));
            for (int i = 0; i < count; ++i)
            {
                int k = (i + 1) % count;
                mesh.Quad(first[i], next[i], next[k], first[k], tint);
            }
            next.CopyTo(first);
        }
        for (int i = 2; i < count; ++i) mesh.Triangle(first[0], first[i], first[i - 1], tint);
    }

    private static ArrayMesh Shell()
    {
        var mesh = new Panels();
        // Keep 24 mm of clear space behind the two lift straps for the fingers.
        Mould(mesh, new(0, 324, 0), new(303, 492, 36), 38, 6, Ink);
        Mould(mesh, new(0, 324, 0), new(305, 494, 4), 38, 1, Orange);
        foreach (int s in new[] { -1, 1 })
        {
            Mould(mesh, new(0, 324, 58 * s), new(308, 496, 102), 40, 22, Teal);
            Mould(mesh, new(0, 324, 10 * s), new(309, 497, 6), 40, 2, Rubber);
            // Pressed ribs and an enamel mountain badge on each lid.
            for (int j = -3; j <= 3; j++)
            {
                int h = j == 0 ? 280 : 414 - Math.Abs(j) * 11;
                Mould(mesh, new(39 * j, j == 0 ? 261 : 324, 112 * s),
                    new(21, h, 14), 10, 5, Flute);
            }
            Mould(mesh, new(0, 460, 110 * s), new(56, 49, 5), 10, 2, Alloy);
            Mould(mesh, new(0, 460, 112 * s), new(51, 44, 3), 8, 1, Ink);
            Vector3 Pin(float x, float y) => new Vector3(x * s, 460 + y, 114 * s) * .001f;
            mesh.Triangle(Pin(-20, -11), Pin(-4, 12), Pin(11, -11), Alloy);
            mesh.Triangle(Pin(3, 5), Pin(9, 10), Pin(20, -11), Orange);

            Mould(mesh, SideGrip(s) * 1000, new(142, 22, 21), 10, 7, Rubber, Side);
            foreach (int end in new[] { -1, 1 })
            {
                Mould(mesh, new(173 * s, 416, 65 * end), new(26, 34, 49), 10, 6, Ink, Side);
                Mould(mesh, new(197 * s, 416, 65 * end), new(11, 11, 3), 5, 1, Steel, Side);
                Mould(mesh, new(135 * s, 74, 83 * end), new(54, 53, 26), 22, 7, Ink, Top);
            }
            Mould(mesh, new(74 * s, 598, 23), new(27, 74, 27), 10, 6, Ink);
            Mould(mesh, new(74 * s, 630, 23), new(28, 27, 7), 7, 2, Steel, Top);
        }
        Mould(mesh, Carry * 1000, new(150, 25, 30), 12, 9, Rubber);
        Mould(mesh, new(0, 571, -78), new(181, 48, 14), 15, 5, Ink, Top);
        // Two metal zip sliders meet at the side lock below the recessed grip.
        Mould(mesh, new(155, 298, 0), new(40, 73, 10), 8, 3, Rubber, Side);
        foreach (int sign in new[] { -1, 1 })
        {
            Mould(mesh, new(155, 298 + 51 * sign, 0), new(16, 20, 12), 5, 3, Steel, Side);
            Mould(mesh, new(161, 298 + 32 * sign, 0), new(11, 32, 4), 4, 1, Alloy, Side);
        }
        Ticket(mesh);
        return mesh.Finish(.42f);
    }

    private static void Ticket(Panels mesh)
    {
        // Adhesive routing label on the shoulder, readable from the towing side.
        Mould(mesh, new(64, 572, 73), new(95, 31, 1.6f), 3, .5f, new("ece5d1"), Top);
        Vector3 Point(float x, float y) => new Vector3(107 - x, 573.2f, 73 + y) * .001f;
        void Stroke(float x, float y, float u, float v, Color ink)
        {
            var offset = new Vector2(y - v, u - x).Normalized() * 1.2f;
            mesh.Quad(Point(x + offset.X, y + offset.Y), Point(u + offset.X, v + offset.Y),
                Point(u - offset.X, v - offset.Y), Point(x - offset.X, y - offset.Y), ink);
        }
        Stroke(1, -8, 1, 8, Ink);
        Stroke(1, -1, 10, 8, Ink);
        Stroke(4, 2, 10, -8, Ink);
        Stroke(14, 7, 26, 7, Ink);
        Stroke(20, -8, 20, 7, Ink);
        Stroke(31, -8, 31, 8, Ink);
        Stroke(31, 8, 37, 0, Ink);
        Stroke(37, 0, 43, 8, Ink);
        Stroke(43, 8, 43, -8, Ink);
        Stroke(49, 13, 49, -13, Orange);
        foreach (int x in new[] { 55, 59, 62, 67, 70, 76, 80, 83, 86 })
            Stroke(x, -10, x, 10, Ink);
    }

    private static ArrayMesh Rails(bool upper)
    {
        var mesh = new Panels();
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * 66;
            Mould(mesh, new(x, -112, 0), upper ? new(14, 12, 210) : new(19, 17, 214), 5, 2,
                upper ? Alloy : Steel, Top);
            if (upper) Mould(mesh, new(x, -4, 0), new(31, 43, 36), 12, 8, Ink, Top);
            else Mould(mesh, new(x, -8, 0), new(22, 21, 8), 6, 2, Rubber, Top);
        }
        if (upper)
        {
            Mould(mesh, Vector3.Zero, new(139, 34, 36), 16, 11, Rubber);
            Mould(mesh, new(0, 16, 0), new(51, 21, 4), 9, 1, Ink, Top);
        }
        return mesh.Finish(upper ? .44f : .28f);
    }

    private static ArrayMesh Fork()
    {
        var mesh = new Panels();
        Mould(mesh, Vector3.Zero, new(12, 12, 13), 6, 1, Steel, Side);
        Mould(mesh, new(0, 17, 0), new(23, 53, 8), 11, 3, Rubber, Side);
        Mould(mesh, new(0, 38, 0), new(39, 39, 10), 19, 4, Rubber, Top);
        return mesh.Finish(.6f);
    }

    private static ArrayMesh Wheels()
    {
        var mesh = new Panels();
        // Turn the tyre, shoulder, six spokes and inset hub about a common axle.
        (float X, float Radius, Color Tint)[] profile =
        [
            (5, 0, Ink), (5, 27, Ink), (7, 29, Rubber), (15, 29, Rubber),
            (17, 27, Rubber), (17, 21, Ink), (18, 20, Steel), (18, 18, Alloy),
            (17, 8, Steel), (19, 7, Alloy), (19, 0, Ink)
        ];
        const int steps = 24;
        Vector3 Edge(int j, int i)
        {
            float a = i * Mathf.Tau / steps;
            var (x, r, _) = profile[j];
            return new Vector3(x, r * Mathf.Cos(a), r * Mathf.Sin(a)) * .001f;
        }
        for (int j = 1; j < profile.Length; ++j)
        for (int i = 0; i < steps; ++i)
        {
            var c = j == 8 ? (i % 4 == 0 ? Alloy : Ink) : profile[j].Tint;
            if (j == 7 && i < 3) c = Orange;
            mesh.Pair(Edge(j - 1, i), Edge(j, i), Edge(j, i + 1), Edge(j - 1, i + 1), c);
        }
        return mesh.Finish(.52f);
    }
}
