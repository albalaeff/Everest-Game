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
    private sealed record Swimmer(Node3D Root, Node3D Body, Node3D Head, Node3D Left, Node3D Right,
        Node3D Wake, Node3D Drops, float Reach, int Id);
    private readonly List<Swimmer> _ducks = [];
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
        var web = new Plumage();
        web.Shell("47291a", new(0, -.044f, 0), new(.009f, .059f, .009f), rings: 3);
        web.Quad(new("6a3621"), new(-.01f, -.082f, 0), new(-.033f, -.095f, -.06f),
            new(.033f, -.095f, -.06f), new(.01f, -.082f, 0));
        var foot = web.Done();
        var spray = new Plumage();
        for (int i = -1; i <= 1; i++)
            spray.Shell("b7d6e0", new(.017f * i, .023f * i, -.01f * i), new(.004f, .008f, .004f), rings: 3);
        var drops = spray.Done();
        foreach (float reach in new[] { -92f, 9f, 74f, 211f })
        {
            // Reserve the entire swim loop plus a metre of trailing wake on each side.
            if (Roads.Exists(r => r.Distance(P(477, reach)) < r.Width / 2 + 11)) continue;
            for (int i = 0; i < 2; i++)
            {
                var bird = new Node3D { Name = $"Shelduck{_ducks.Count}", Visible = false };
                wildlife.AddChild(bird);
                var trunk = Model.Part(bird, body, Vector3.Zero);
                var neck = Model.Part(trunk, head, new(0, .132f, -.155f));
                var left = Model.Part(trunk, foot, new(-.055f, .029f, .086f));
                var right = Model.Part(trunk, foot, new(.055f, .029f, .086f));
                var ripple = Model.Part(bird, wake, new(0, .009f, 0));
                ripple.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                var splash = Model.Part(bird, drops, Vector3.Zero);
                splash.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                _ducks.Add(new(bird, trunk, neck, left, right, ripple, splash, reach, _ducks.Count));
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
        foreach (var duck in _ducks)
        {
            var centre = new Vector3(477, ValleyTerrain.Waterline, duck.Reach);
            bool near = camera.DistanceSquaredTo(centre) < 110 * 110;
            if (duck.Root.Visible != near) duck.Root.Visible = near;
            if (near) Paddle(duck, centre, _time);
        }
    }

    private static void Paddle(Swimmer bird, Vector3 centre, float time)
    {
        // Each pair follows a common course. Slow at the two shallows, never
        // closer than a body length to the reed shelves, even when upending.
        float seed = bird.Id * 2.37f;
        float lap = time * .103f + bird.Reach * .29f + (bird.Id % 2) * .88f;
        float a = lap - .475f * MathF.Sin(2 * lap);
        var position = centre + P(5.85f * MathF.Cos(a), 6.8f * MathF.Sin(a));
        var tangent = P(-5.85f * MathF.Sin(a), 6.8f * MathF.Cos(a));
        var through = tangent * (.103f * (1 - .95f * MathF.Cos(2 * lap))) - Vector3.Back * .05f;
        // Follow, steer with one deeper stroke, then tread against the current.
        float hold = Mathf.SmoothStep(.7f, .99f, -MathF.Cos(lap));
        float turn = .31f * MathF.Sin(a * 2) + .19f * hold;
        float beat = time * (6.6f + .54f * MathF.Sin(seed)) + seed;
        float coast = Mathf.SmoothStep(.35f, .86f, MathF.Sin(time * 1.82f + seed));
        float drive = float.Lerp(1 - .91f * coast, .53f, hold);
        bird.Root.Transform = new(Basis.LookingAt(tangent, Vector3.Up), position);
        bird.Left.Rotation = Vector3.Right * ((.84f + turn) * drive * MathF.Sin(beat) - .42f);
        bird.Right.Rotation = Vector3.Right * ((turn - .84f) * drive * MathF.Sin(beat) - .42f);
        float speed = through.Length();
        bird.Wake.Visible = speed > .08f;
        bird.Wake.Scale = new(.48f + .41f * speed, 1, .16f + .83f * speed);

        // One feeding action per approach, with an independent offset from the mate.
        int pass = Mathf.FloorToInt(lap / Mathf.Pi + .5f);
        int take = ((pass + bird.Id) % 3 + 3) % 3;
        float duration = take == 0 ? 1f : take == 1 ? 1.4f : 1.8f;
        float local = (lap - pass * Mathf.Pi) / .103f + .5f * duration;
        float dip = Mathf.SmoothStep(0, .34f * duration, local) *
            (1 - Mathf.SmoothStep(.6f * duration, duration, local));
        float tip = take == 0 ? .13f : take == 1 ? .35f : 1.04f;
        float reach = take == 0 ? 1.08f : take == 1 ? 1.24f : .65f;
        bird.Body.Rotation = new(-tip * dip, 0, .031f * drive * MathF.Cos(beat));
        bird.Head.Rotation = new(.042f * MathF.Sin(beat) - reach * dip,
            .44f * MathF.Sin(time * 1.24f + seed) * (1 - dip), 0);
        float fall = local - duration;
        bird.Drops.Visible = fall >= 0 && fall < .22f;
        if (bird.Drops.Visible)
            bird.Drops.Position = bird.Body.Transform * (bird.Head.Transform * new Vector3(0, .09f, -.2f))
                + Vector3.Down * (4.9f * fall * fall);
    }

    // One instanced draw each for torsos, tails, upper wings and primaries. The second
    // joint lags the shoulder on the recovery stroke and levels out in a glide.
    private sealed class Flight
    {
        private readonly MultiMesh _bodies, _tails, _shoulders, _tips;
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
            _tails = Batch("Tail", TailFan(kite), 1);
            _shoulders = Batch("Wings", Wing(kite, false), 2);
            _tips = Batch("Primaries", Wing(kite, true), 2);
        }

        // Absolute-time paths preserve the same take, heading and wing phase
        // after leaving view. Each manoeuvre blends back onto its shared course.
        private Vector3 Course(float time, int group, int member, float seed, float radius, float rate,
            out int take, out float local)
        {
            float interval = _kite ? 11 : 4;
            float clock = time + (_kite ? 3.17f * group : 1.37f * group - .13f * member) + 2;
            int leg = Mathf.FloorToInt(clock / interval);
            take = leg % 3;
            local = clock - leg * interval;
            float u = local / interval;
            float weight = MathF.Sin(Mathf.Pi * u);
            weight *= weight;
            float a = group * 2.4f + rate * time;
            float r = radius;
            Vector3 offset = Vector3.Zero;
            if (_kite)
            {
                if (take == 0) // rise and tighten into lift
                {
                    r -= 10 * weight;
                    offset.Y = 6 * weight;
                }
                else if (take == 1) // turn with the drifting thermal
                    offset = new Vector3(12, 4, 6) * weight;
                else
                {
                    // Project the middle of the arc onto the slope's tangent.
                    float straight = Mathf.SmoothStep(0, .28f, u) * (1 - Mathf.SmoothStep(.72f, 1, u));
                    r = float.Lerp(r, r / MathF.Cos(rate * (local - 5.5f)), straight);
                    offset.Y = (u - .25f) * weight * 11;
                }
                // Bleed speed and height as lift falls away. The next 1.6 s
                // of powered strokes then carry the bird back to its course.
                float sink = Mathf.SmoothStep(7.7f, 9.4f, local) * (1 - Mathf.SmoothStep(9.4f, 11, local));
                a -= rate * .26f * sink;
                offset.Y -= (take == 0 ? 2.8f : take == 1 ? .65f : 1.55f) * sink;
            }
            else
            {
                // Follow the neighbour ahead, coast, then part into two lanes
                // above the roofline. Keep a longitudinal gap through the split.
                a -= rate * member * (.24f - (take == 0 ? .058f * weight : 0));
                r += 1.38f * MathF.Sin(seed + time * .57f);
                if (take == 2) r += (member % 2 == 0 ? 5 : -5) * weight;
                offset.Y = 2.7f * MathF.Sin(2 * a + seed) - (take == 1 ? weight : 0);
            }
            return offset + P(r * MathF.Cos(a), r * MathF.Sin(a));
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
                for (int j = 0; j < _count; j++)
                {
                    int slot = i * _count + j;
                    float seed = slot * 1.83f;
                    var here = Course(t, i, j, seed, radius, rate, out int take, out float local);
                    var before = Course(t - .24f, i, j, seed, radius, rate, out _, out _);
                    var after = Course(t + .24f, i, j, seed, radius, rate, out _, out _);
                    var heading = Basis.LookingAt(after - before, Vector3.Up);
                    var acceleration = (after + before - 2 * here) / (.24f * .24f);
                    float bank = -MathF.Atan(acceleration.Dot(heading.X) / 9.81f);
                    var basis = heading * new Basis(Vector3.Back, bank);
                    float size = (_kite ? 1 : .47f) * (1 + .07f * MathF.Cos(seed));
                    var pose = new Transform3D(basis * Basis.FromScale(Vector3.One * size), centre + here);
                    _bodies.SetInstanceTransform(n, pose);
                    float phase = t * (34 + .8f * MathF.Sin(seed)) + seed;
                    float effort = take == 1 ? 1 - Mathf.SmoothStep(.8f, 1.34f, local) *
                        (1 - Mathf.SmoothStep(2, 2.55f, local)) : 1;
                    if (_kite)
                    {
                        // Leave lift with a climbing burst, shallow correction
                        // or banked turn exit. Ease wrists back to full span.
                        int beats = take == 0 ? 4 : take == 1 ? 2 : 3;
                        float recovery = Mathf.Clamp((local - 9.4f) / 1.6f, 0, 1);
                        phase = Mathf.Tau * beats * recovery;
                        effort = Mathf.SmoothStep(0, .11f, recovery) * (1 - Mathf.SmoothStep(.89f, 1, recovery))
                            * (take == 1 ? .55f : 1);
                    }
                    var trim = Basis.FromEuler(new(-heading.Z.Y * .52f, bank * .46f, -bank * .28f));
                    _tails.SetInstanceTransform(n, pose * new Transform3D(trim, Vector3.Back * .104f));
                    float stroke = .1f + (_kite ? .55f : .89f) * effort * MathF.Sin(phase);
                    float wrist = -.1f - .5f * effort * MathF.Cos(phase);
                    for (int side = 0; side < 2; side++)
                    {
                        float sign = side == 0 ? -1 : 1;
                        float steering = _kite && take == 2 ? bank * .51f * effort : 0;
                        var wing = pose * new Transform3D(new Basis(Vector3.Back, sign * stroke + steering)
                            * Basis.FromScale(new(sign, 1, 1)), new(sign * .032f, .018f, 0));
                        _shoulders.SetInstanceTransform(2 * n + side, wing);
                        _tips.SetInstanceTransform(2 * n + side, wing * new Transform3D(
                            new Basis(Vector3.Back, wrist), new(.38f, 0, 0)));
                    }
                    n++;
                }
            }
            if (_bodies.VisibleInstanceCount == n) return;
            _bodies.VisibleInstanceCount = _tails.VisibleInstanceCount = n;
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
        return m.Done();
    }

    private static ArrayMesh TailFan(bool kite)
    {
        var m = new Plumage();
        Vector3 Tail(float x) => new(x * .112f, -.012f, kite ? .167f + .068f * MathF.Abs(x) : .178f - .029f * x * x);
        for (int i = -5; i < 5; i++)
        {
            float x = i / 5f;
            m.Quad(new Color(kite ? "463629" : "384452").Lightened(.015f * (i & 1)),
                P(x * .038f, 0), P((x + .2f) * .038f, 0), Tail(x + .2f), Tail(x));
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
