using System;
using System.Collections.Generic;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>Local wildlife in metres. Forward is -Z. Independent of the seeded city
/// and its collision layers. Flight paths continue when their birds are out of range.</summary>
internal sealed class ValleyBirds
{
    private readonly Flight _kites, _pigeons;
    private readonly List<(Node3D Root, Node3D Head, MeshInstance3D Wake, float Reach, float Phase)> _ducks = [];
    private float _time, _storm;

    internal ValleyBirds(Node3D root)
    {
        var wildlife = new Node3D { Name = "ValleyBirds" };
        root.AddChild(wildlife);
        _kites = new Flight(wildlife, true,
        [
            new(505, 55, 87), new(420, 73, -143), new(614, 62, -398),
            new(-359, 54, 6), new(-591, 79, 45), new(176, 63, 225),
            new(-95, 98, -525), new(760, 102, 458), new(-710, 108, -490),
            new(297, 141, 935), new(-998, 163, 280), new(940, 149, -651)
        ]);
        _pigeons = new Flight(wildlife, false,
        [
            new(623, 35, 162), new(-583, 34, 41), new(-367, 36, -21),
            new(617, 47, -392), new(477, 34, -72), new(-446, 34, -295)
        ]);

        var body = Shelduck(false);
        var head = Shelduck(true);
        var wake = Wake();
        foreach (float reach in new[] { -92f, 9f, 74f, 211f })
        {
            // Reserve the entire swim loop plus a metre of trailing wake on each side.
            if (Roads.Exists(r => r.Distance(P(477, reach)) < r.Width / 2 + 11)) continue;
            for (int i = 0; i < 2; i++)
            {
                var bird = new Node3D { Name = $"Shelduck{_ducks.Count}", Visible = false };
                wildlife.AddChild(bird);
                Model.Part(bird, body, Vector3.Zero);
                var neck = Model.Part(bird, head, new(0, .132f, -.155f));
                var ripple = Model.Part(bird, wake, new(0, .009f, 0));
                ripple.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                _ducks.Add((bird, neck, ripple, reach, reach * .29f + i * .55f));
            }
        }
    }

    internal void Step(float dt, Vector3 camera, bool monsoon, float hour)
    {
        _time += dt;
        _storm = Mathf.MoveToward(_storm, monsoon ? 1 : 0, dt * .16f);
        float daylight = Mathf.SmoothStep(5.8f, 6.7f, hour) * (1 - Mathf.SmoothStep(17, 18.4f, hour));
        _kites.Step(_time, camera, daylight * (1 - _storm * .88f));
        _pigeons.Step(_time, camera, daylight * (1 - _storm * .65f));
        foreach (var (bird, neck, ripple, reach, phase) in _ducks)
        {
            var centre = new Vector3(477, -.026f, reach);
            bool near = camera.DistanceSquaredTo(centre) < 110 * 110;
            if (bird.Visible != near) bird.Visible = near;
            if (!near) continue;
            float paddle = _time * .24f + phase;
            float a = phase + _time * .098f + .16f * MathF.Sin(paddle);
            var position = centre + P(3.1f * MathF.Cos(a), 7 * MathF.Sin(a));
            var velocity = P(-3.1f * MathF.Sin(a), 7 * MathF.Cos(a)) * (.098f + .0384f * MathF.Cos(paddle));
            bird.Transform = new(Basis.LookingAt(velocity, Vector3.Up), position);
            float bob = MathF.Sin(phase + _time * 3);
            neck.Rotation = new(.05f * bob - 1.21f * Mathf.SmoothStep(.84f, 1, MathF.Sin(.71f * _time + phase)),
                .46f * MathF.Sin(_time * 1.24f + phase), 0);
            ripple.Scale = new(1 + .045f * bob, 1, .55f + .74f * velocity.Length());
        }
    }

    // One instanced draw each for torsos, upper wings and primaries. The second
    // joint lags the shoulder on the recovery stroke and levels out in a glide.
    private sealed class Flight
    {
        private readonly MultiMesh _bodies, _shoulders, _tips;
        private readonly Vector3[] _centres;
        private readonly bool _kite;
        private readonly int _count;

        public Flight(Node3D root, bool kite, Vector3[] centres)
        {
            _centres = centres;
            _kite = kite;
            _count = kite ? 1 : 8;
            MultiMesh Batch(string name, Mesh mesh, int parts)
            {
                var batch = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    Mesh = mesh, InstanceCount = centres.Length * _count * parts, VisibleInstanceCount = 0
                };
                root.AddChild(new MultiMeshInstance3D
                {
                    Name = (kite ? "BlackKite" : "RockPigeon") + name,
                    Multimesh = batch, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
                return batch;
            }
            _bodies = Batch("Body", Body(kite), 1);
            _shoulders = Batch("Wings", Wing(kite, false), 2);
            _tips = Batch("Primaries", Wing(kite, true), 2);
        }

        public void Step(float t, Vector3 eye, float activity)
        {
            int n = 0;
            float distance = (_kite ? 680 : 350) * activity;
            for (int i = 0; i < _centres.Length; i++)
            {
                var centre = _centres[i];
                if (centre.DistanceSquaredTo(eye) >= distance * distance) continue;
                float radius = _kite ? 55 + i * 4 : 42 + i * 3;
                float speed = _kite ? 9 : 12;
                float rate = (i % 2 == 0 ? 1 : -1) * speed / radius;
                float turn = i * 2.4f + rate * t;
                for (int j = 0; j < _count; j++)
                {
                    int slot = i * _count + j;
                    float seed = slot * 1.83f;
                    float drift = .9f * t + seed, spread = seed + t * .57f;
                    float a = turn - rate * j * .21f + .026f * MathF.Sin(drift);
                    float r = radius + 3.2f * MathF.Sin(spread);
                    float climb = a * 2 + seed;
                    var radial = P(MathF.Cos(a), MathF.Sin(a));
                    var p = centre + radial * r + Vector3.Up * (4 * MathF.Sin(climb));
                    // Track the tangent of the drifting orbit, including the climb.
                    float angular = rate + .0234f * MathF.Cos(drift);
                    var forward = radial * (1.824f * MathF.Cos(spread))
                        + new Vector3(-r * radial.Z, 8 * MathF.Cos(climb), r * radial.X) * angular;
                    float bank = -MathF.Atan(r * angular * MathF.Abs(angular) / 9.81f);
                    var basis = Basis.LookingAt(forward, Vector3.Up) * new Basis(Vector3.Back, bank);
                    float size = (_kite ? 1 : .47f) * (1 + .07f * MathF.Cos(seed));
                    var pose = new Transform3D(basis * Basis.FromScale(Vector3.One * size), p);
                    _bodies.SetInstanceTransform(n, pose);
                    float phase = t * (_kite ? 16 : 34 + .8f * MathF.Sin(seed)) + seed;
                    float effort = Mathf.SmoothStep(_kite ? .62f : -.65f, _kite ? .92f : -.24f,
                        MathF.Sin(t * (_kite ? .68f : 1.6f) + seed));
                    float stroke = .1f + (_kite ? .55f : .89f) * effort * MathF.Sin(phase);
                    float wrist = -.1f - .5f * effort * MathF.Cos(phase);
                    for (int side = 0; side < 2; side++)
                    {
                        float sign = side == 0 ? -1 : 1;
                        var wing = pose * new Transform3D(new Basis(Vector3.Back, sign * stroke)
                            * Basis.FromScale(new(sign, 1, 1)), new(sign * .032f, .018f, 0));
                        _shoulders.SetInstanceTransform(2 * n + side, wing);
                        _tips.SetInstanceTransform(2 * n + side, wing * new Transform3D(
                            new Basis(Vector3.Back, wrist), new(.38f, 0, 0)));
                    }
                    n++;
                }
            }
            if (_bodies.VisibleInstanceCount == n) return;
            _bodies.VisibleInstanceCount = n;
            _shoulders.VisibleInstanceCount = _tips.VisibleInstanceCount = n * 2;
        }
    }

    // Small curved shells for bodies and heads. Thin, double-sided vanes for
    // flight feathers, including the split tail on the torso, not the wing joints.
    private sealed class Plumage
    {
        private readonly SurfaceTool _mesh = new();
        public Plumage() => _mesh.Begin(Mesh.PrimitiveType.Triangles);

        public void Shell(string hex, Vector3 centre, Vector3 radius, float pitch = 0, int rings = 5)
        {
            var basis = new Basis(Vector3.Right, pitch);
            _mesh.SetColor(new Color(hex));
            void Vertex(int i, int j)
            {
                float lon = i * Mathf.Pi / rings, lat = j * Mathf.Pi / rings - Mathf.Pi / 2;
                var dir = new Vector3(MathF.Cos(lat) * MathF.Cos(lon), MathF.Sin(lat), MathF.Cos(lat) * MathF.Sin(lon));
                _mesh.SetNormal(basis * (dir / radius).Normalized());
                _mesh.AddVertex(centre + basis * (dir * radius));
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < rings * 2; i++)
                {
                    if (j > 0) { Vertex(i, j); Vertex(i + 1, j); Vertex(i, j + 1); }
                    if (j < rings - 1) { Vertex(i + 1, j); Vertex(i + 1, j + 1); Vertex(i, j + 1); }
                }
        }

        public void Quad(Color color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            _mesh.SetColor(color);
            _mesh.SetNormal(Vector3.Up);
            _mesh.AddVertex(a);
            _mesh.AddVertex(b);
            _mesh.AddVertex(c);
            _mesh.AddVertex(a);
            _mesh.AddVertex(c);
            _mesh.AddVertex(d);
        }

        public ArrayMesh Done(bool water = false)
        {
            _mesh.SetMaterial(new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = .86f,
                Transparency = water ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled
            });
            var mesh = _mesh.Commit();
            _mesh.Dispose();
            return mesh;
        }
    }

    private static ArrayMesh Body(bool kite)
    {
        var m = new Plumage();
        m.Shell(kite ? "5e4836" : "70849a", Vector3.Zero, new(.069f, .067f, .182f), rings: 4);
        m.Shell(kite ? "826951" : "43575b", new(0, .026f, -.164f), new(.043f, .047f, .068f), rings: 3);
        m.Shell("322d27", new(0, .01f, -.22f), new(.018f, .016f, .041f), rings: 3);
        Vector3 Tail(float x) => new(x * .112f, -.012f, kite ? .271f + .068f * MathF.Abs(x) : .282f - .029f * x * x);
        for (int i = -5; i < 5; i++)
        {
            float x = i / 5f;
            m.Quad(new Color(kite ? "463629" : "384452").Lightened(.015f * (i & 1)),
                P(x * .038f, .104f), P((x + .2f) * .038f, .104f), Tail(x + .2f), Tail(x));
        }
        return m.Done();
    }

    private static ArrayMesh Wing(bool kite, bool outer)
    {
        var m = new Plumage();
        var dark = new Color(kite ? "332d29" : "354052");
        var mantle = new Color(kite ? "594537" : "8393a8");
        if (!outer)
        {
            Vector3 Front(float t) => new(.38f * t, 0, -.087f - .047f * t);
            Vector3 Ridge(float t) => new(.38f * t, .018f * (1 - t), -.008f - .04f * t);
            Vector3 Back(float t) => new(.38f * t, -.008f * (1 - t), .17f - .04f * t);
            for (int i = 0; i < 10; i++)
            {
                float a = i * .1f, b = a + .1f;
                m.Quad(mantle, Front(a), Front(b), Ridge(b), Ridge(a));
                m.Quad(!kite && i is 5 or 8 ? dark : mantle.Darkened(.16f + .045f * (i & 1)),
                    Ridge(a), Ridge(b), Back(b), Back(a));
            }
        }
        else
        {
            // Fan the kite's outermost primaries. Pigeons keep a tighter pointed tip.
            Vector3 Pin(float t) => new(0, 0, -.134f + .264f * t);
            Vector3 Tip(float t) => new(.39f - (kite ? .23f : .31f) * t * t,
                .016f * MathF.Sin(t * Mathf.Tau), -.097f + (kite ? .259f : .201f) * t);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f, b = (i + 1) / 9f;
                var midA = Pin(a).Lerp(Tip(a), .52f);
                var midB = Pin(b).Lerp(Tip(b), .52f);
                m.Quad(mantle, Pin(a), midA, midB, Pin(b));
                float slit = kite ? .019f : .004f;
                m.Quad(dark.Lightened(.021f * (i % 3)), midA, Tip(a + slit), Tip(b - slit), midB);
            }
        }
        return m.Done();
    }

    private static ArrayMesh Shelduck(bool head)
    {
        var m = new Plumage();
        if (head)
        {
            m.Shell("cd782d", new(0, .038f, -.013f), new(.055f, .104f, .052f), -.29f);
            m.Shell("37291d", new(0, .072f, -.023f), new(.054f, .016f, .052f));
            m.Shell("efbd74", new(0, .127f, -.046f), new(.064f, .068f, .078f), .12f, 7);
            m.Shell("f0cf95", new(0, .12f, -.087f), new(.052f, .047f, .056f));
            m.Shell("262226", new(0, .105f, -.151f), new(.03f, .014f, .061f), -.12f);
            foreach (int side in new[] { -1, 1 })
                m.Shell("1b1512", new(.056f * side, .14f, -.078f), Vector3.One * .008f, rings: 4);
        }
        else
        {
            m.Shell("ba5c1f", new(0, .05f, 0), new(.109f, .105f, .251f), -.04f, 9);
            m.Shell("d48036", new(0, .089f, -.117f), new(.098f, .095f, .115f), rings: 7);
            m.Shell("27252b", new(0, .102f, .204f), new(.064f, .024f, .117f), -.25f);
            foreach (int side in new[] { -1, 1 })
            {
                m.Shell("8e4523", new(.067f * side, .101f, .047f), new(.048f, .061f, .161f), -.075f, 7);
                m.Shell("e0b988", new(.088f * side, .107f, .068f), new(.03f, .043f, .093f));
                m.Shell("285347", new(.086f * side, .101f, .123f), new(.031f, .036f, .057f));
                m.Shell("32272a", new(.071f * side, .112f, .174f), new(.029f, .026f, .065f), -.1f);
            }
        }
        return m.Done();
    }

    private static ArrayMesh Wake()
    {
        var m = new Plumage();
        foreach (int side in new[] { -1, 1 })
            for (int band = 0; band < 2; band++)
            {
                Vector3 Edge(float t, float width) =>
                    P(side * (.086f + .4f * t + width), -.122f + 1.16f * t + band * .15f);
                for (int i = 0; i < 12; i++)
                {
                    float a = i / 12f, b = (i + 1) / 12f;
                    var foam = new Color(.8f, .92f, .9f, (.56f - .22f * band) * (1 - a));
                    m.Quad(foam, Edge(a, 0), Edge(a, .016f), Edge(b, .016f), Edge(b, 0));
                }
            }
        return m.Done(true);
    }
}
