using Godot;

namespace Everest.Kathmandu;

/// <summary>Steel-blue five-door. The origin is the road midpoint between axles, nose towards -Z.</summary>
internal sealed class TrafficHatchback
{
    private readonly Color _paint;
    private static readonly Color Rubber = new("1c2229"), Glass = new("1e3442"), Alloy = new("acb7bd");
    private readonly Panels _body = new(), _glass = new(), _trim = new();

    private TrafficHatchback(Color paint) => _paint = paint;

    internal static Mesh Build(Color paint)
    {
        var car = new TrafficHatchback(paint);
        car.Flanks();
        car.Canopy();
        car.Fascia(-1);
        car.Fascia(1);
        car.Fittings();
        var mesh = new ArrayMesh();
        car._body.Append(mesh, .32f);
        car._glass.Append(mesh, .14f);
        car._trim.Append(mesh, .63f);
        return mesh;
    }

    // One half in clockwise order. Reverse the other half so both sides light from outside.
    private sealed class Panels
    {
        private readonly SurfaceTool _surface = new();
        public Panels() => _surface.Begin(Mesh.PrimitiveType.Triangles);

        private void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            if (a == b || a == c || b == c) return;
            _surface.SetNormal((c - a).Cross(b - a).Normalized());
            _surface.AddVertex(a);
            _surface.AddVertex(b);
            _surface.AddVertex(c);
        }

        public void Panel(Color color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            _surface.SetColor(color);
            Triangle(a, b, c);
            Triangle(a, c, d);
            var flip = new Vector3(-1, 1, 1);
            Triangle(a * flip, c * flip, b * flip);
            Triangle(a * flip, d * flip, c * flip);
        }

        public void Append(ArrayMesh mesh, float roughness)
        {
            _surface.SetMaterial(new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = roughness
            });
            _surface.Index();
            _surface.Commit(mesh);
        }
    }

    private Panels Surface(Color color)
    {
        if (color == _paint) return _body;
        if (color == Glass) return _glass;
        return _trim;
    }

    private static Color Lamp(bool front) => front ? new Color("dae5e7") : new Color("ae242a");

    // Each arch returns to a dark wheel well inside the tyre's inboard face (x = .75).
    private static float ArchHeight(float dz) => .38f + Mathf.Sqrt(.438f * .438f - dz * dz);

    private void Flanks()
    {
        Vector3[]? last = null;
        void Section(float z, float w, float sill = .24f, bool seam = false)
        {
            float belt = 1.02f - .09f * Mathf.Max(0, -z - 1.24f);
            float flare = .045f * Mathf.Clamp((sill - .24f) / .14f, 0, 1);
            Vector3[] row = [
                new(0, .24f, z), new(.70f, .24f, z), new(.70f, sill, z),
                new(w - .03f + flare, sill, z), new(w + flare, sill + .042f, z),
                new(w - .016f, .875f, z), new(w, .923f, z), new(w - .04f, belt, z),
                new(.70f, belt + .04f, z), new(0, belt + .062f, z)
            ];
            if (last != null) JoinFlanks(last, row, seam);
            last = row;
        }

        Section(-2.22f, .80f);
        Section(-2.12f, .923f);
        foreach (float hub in new[] { -1.39f, 1.39f })
        {
            if (hub > 0)
            {
                Section(-.916f, .97f, seam: true);
                Section(.14f, .97f);
                Section(.154f, .97f, seam: true);
            }
            Section(hub - .46f, .97f);
            for (int i = -6; i <= 6; i++)
            {
                // Put a full cross-section exactly on the bottom edge of the windscreen.
                if (hub < 0 && i == 2) Section(-1.24f, .97f, ArchHeight(-1.24f - hub));
                float angle = i * Mathf.Pi / 12;
                float z = hub + .438f * Mathf.Sin(angle);
                Section(z, .97f, .38f + .438f * Mathf.Cos(angle));
                if (hub > 0 && i == -2)
                    Section(z + .014f, .97f, ArchHeight(z + .014f - hub), seam: true);
            }
            Section(hub + .46f, .97f);
        }
        Section(1.92f, .97f);
        Section(2.12f, .923f);
        Section(2.22f, .80f);
    }

    private void JoinFlanks(Vector3[] a, Vector3[] b, bool seam)
    {
        // Floor, liner and sill. The crease above them carries the corner of each lamp.
        for (int i = 0; i < 4; i++)
            _trim.Panel(Rubber, a[i], b[i], b[i + 1], a[i + 1]);
        var door = seam ? new Color("303e47") : _paint;
        var wrap = b[0].Z <= -2.12f || a[0].Z >= 2.12f ? Lamp(b[0].Z < 0) : door;
        _body.Panel(door, a[4], b[4], b[5], a[5]);
        Surface(wrap).Panel(wrap, a[5], b[5], b[6], a[6]);
        _body.Panel(door, a[6], b[6], b[7], a[7]);

        // Leave the opening between the bonnet and hatch for the canopy.
        if (b[0].Z <= -1.24f || a[0].Z >= 1.92f)
            for (int i = 7; i < 9; i++)
                _body.Panel(_paint, a[i], b[i], b[i + 1], a[i + 1]);
    }

    private void Canopy()
    {
        Vector3[]? last = null;
        void Section(float z, float height, float halfWidth, bool pane = false, bool screen = false)
        {
            var edge = new Vector3(.93f, 1.02f, z);
            var rail = new Vector3(halfWidth, height, z);
            float rise = (height - 1.02f) / .52f;
            Vector3[] row = [edge, edge.Lerp(rail, .075f), edge.Lerp(rail, .94f), rail,
                new(.70f, height + .04f + .042f * rise, z), new(0, height + .062f + .045f * rise, z)];
            if (last != null)
            {
                _trim.Panel(Rubber, last[0], row[0], row[1], last[1]);
                Color side = pane ? Glass : (z > 1.39f ? _paint : Rubber);
                Surface(side).Panel(side, last[1], row[1], row[2], last[2]);
                _trim.Panel(Rubber, last[2], row[2], row[3], last[3]);
                _body.Panel(_paint, last[3], row[3], row[4], last[4]);
                Color top = screen ? Glass : _paint;
                Surface(top).Panel(top, last[4], row[4], row[5], last[5]);
            }
            last = row;
        }

        Section(-1.24f, 1.02f, .93f);
        Section(-1.09f, 1.116f, .90f, screen: true);
        Section(-.55f, 1.48f, .79f, pane: true, screen: true);
        Section(-.435f, 1.518f, .78f, pane: true);
        Section(.095f, 1.54f, .777f, pane: true);
        Section(.195f, 1.54f, .777f);
        Section(1.09f, 1.526f, .78f, pane: true);
        Section(1.16f, 1.52f, .78f);
        Section(1.39f, 1.485f, .79f, pane: true);
        Section(1.48f, 1.45f, .8f);
        Section(1.72f, 1.245f, .865f, screen: true);
        Section(1.92f, 1.02f, .93f, screen: true);
    }

    // Match the flank at each bumper seam.
    private static float HalfWidth(float y)
    {
        if (y < .282f) return .77f;
        if (y > .923f) return .76f;
        if (y > .875f) return .80f;
        return Mathf.Lerp(.80f, .784f, (y - .282f) / (.875f - .282f));
    }

    // The inserts share edges with the painted panels. Nothing floats over a bumper.
    private void Fascia(int end)
    {
        bool front = end < 0;
        var lens = Lamp(front);
        float belt = front ? .9318f : 1.02f;
        float reach = front ? 2.2685f : 2.27f;
        Vector3[]? last = null;
        void Band(float y, float split, float z, Color centre, Color corner, float lift = 0)
        {
            float outer = HalfWidth(y);
            float inner = Mathf.Lerp(z, 2.22f, split * .5f);
            Vector3[] row = [new(0, y, end * z), new(split, y + lift, end * inner), new(outer, y, end * 2.22f)];
            if (last != null)
            {
                var a = front ? last : row;
                var b = front ? row : last;
                Surface(centre).Panel(centre, a[0], a[1], b[1], b[0]);
                Surface(corner).Panel(corner, a[1], a[2], b[2], b[1]);
            }
            last = row;
        }
        Band(.24f, .5f, 2.22f, Rubber, Rubber);
        Band(.282f, .55f, 2.245f, Rubber, Rubber);
        Band(.392f, .55f, reach, _paint, _paint);
        Band(.525f, .49f, 2.247f, front ? Rubber : _paint, _paint);
        Band(.608f, .235f, reach, _paint, _paint);
        Band(.735f, .235f, 2.244f, new Color("952431"), _paint);
        Band(.777f, .445f, 2.24f, _paint, _paint, -.014f);
        Band(.875f, .475f, 2.236f, front ? Rubber : _paint, lens, -.046f);
        Band(.923f, .5f, 2.23f, front ? Alloy : _paint, front ? lens : new Color("ec5541"));
        Band(belt, .52f, 2.22f, _paint, _paint);

        var edge = new Vector3(.76f, belt, end * 2.22f);
        var ridge = new Vector3(.70f, belt + .04f, end * 2.22f);
        var crown = new Vector3(0, belt + .062f, end * 2.22f);
        var middle = new Vector3(0, belt, end * 2.22f);
        if (front) _body.Panel(_paint, middle, edge, ridge, crown);
        else _body.Panel(_paint, middle, crown, ridge, edge);
    }

    private void Fittings()
    {
        // Short stems and tapering, body-colour mirror caps.
        var a = new Vector3(.88f, 1.089f, -.94f);
        var b = new Vector3(1.02f, 1.119f, -.932f);
        var c = new Vector3(1.217f, 1.15f, -.89f);
        var d = new Vector3(1.19f, 1.25f, -.91f);
        var e = new Vector3(1.01f, 1.255f, -.96f);
        var f = new Vector3(.857f, 1.185f, -.94f);
        var tip = new Vector3(1.088f, 1.18f, -1.01f);
        _trim.Panel(Rubber, a, f, e, b);
        _glass.Panel(Alloy, b, e, d, c);
        _body.Panel(_paint, c, d, tip, tip);
        _body.Panel(_paint, d, e, tip, tip);
        _trim.Panel(Rubber, e, f, tip, tip);
        _trim.Panel(Rubber, f, a, tip, tip);
        _trim.Panel(Rubber, a, b, tip, tip);
        _trim.Panel(Rubber, b, c, tip, tip);

        foreach (float z in new[] { -.06f, 1.015f })
        {
            var low = new Vector3(.97f, .952f, z - .09f);
            var high = new Vector3(.958f, .975f, z - .07f);
            var span = new Vector3(0, 0, .17f);
            var baseEdge = new Vector3(.936f, .982f, z - .075f);
            _trim.Panel(Alloy, low, low + span, high + span, high);
            _trim.Panel(Alloy, high, high + span, baseEdge + span, baseEdge);
        }
    }
}
