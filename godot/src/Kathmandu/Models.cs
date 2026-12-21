using System;
using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

/// <summary>Combine the hard surfaces of each moving part. Coordinates use -Z for the nose.</summary>
internal sealed class Model
{
    private readonly SurfaceTool _tool = new();
    public Model() => _tool.Begin(Mesh.PrimitiveType.Triangles);

    private void Triangle(Vector3 a, Vector3 b, Vector3 c, Color col)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        _tool.SetColor(col);
        _tool.SetNormal(normal);
        _tool.AddVertex(a);
        _tool.AddVertex(b);
        _tool.AddVertex(c);
    }

    private void Strip(Vector3[] from, Vector3[] to, Color col)
    {
        for (int i = 0; i < from.Length; i++)
        {
            int n = (i + 1) % from.Length;
            Triangle(from[i], from[n], to[i], col);
            Triangle(to[i], from[n], to[n], col);
        }
    }

    public void Loft(Color color, params (float Y, float Width, float Front, float Back)[] rows)
    {
        Vector3[]? last = null;
        foreach (var (y, w, f, b) in rows)
        {
            float x = w / 2, k = Math.Min(w * .078f, (b - f) * .18f);
            Vector3[] ring = [new(-x+k,y,f),new(x-k,y,f),new(x,y,f+k),new(x,y,b-k),
                new(x-k,y,b),new(-x+k,y,b),new(-x,y,b-k),new(-x,y,f+k)];
            if (last != null) Strip(last, ring, color);
            else for (int i = 2; i < ring.Length; i++) Triangle(ring[0], ring[i], ring[i - 1], color);
            last = ring;
        }
        if (last != null) for (int i = 2; i < last.Length; i++) Triangle(last[0], last[i - 1], last[i], color);
    }

    public void Box(float x, float y, float z, float w, float h, float d, Color c, float roll = 0, float pitch = 0)
    {
        var frame = Basis.FromEuler(new(pitch, 0, roll));
        Vector3 Point(float a, float b, float t) => new Vector3(x, y, z) + frame * new Vector3(w * a, h * b, d * t) * .5f;
        Vector3[] Ring(float b) => [Point(-1, b, -1), Point(1, b, -1), Point(1, b, 1), Point(-1, b, 1)];
        var bottom = Ring(-1); var top = Ring(1);
        Strip(bottom, top, c);
        Triangle(top[0], top[1], top[2], c); Triangle(top[0], top[2], top[3], c);
        Triangle(bottom[0], bottom[2], bottom[1], c); Triangle(bottom[0], bottom[3], bottom[2], c);
    }

    public ArrayMesh Done(float sheen = .61f)
    {
        _tool.SetMaterial(new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Roughness = sheen
        });
        return _tool.Commit();
    }

    public static MeshInstance3D Part(Node3D root, Mesh mesh, Vector3 p)
    {
        var node = new MeshInstance3D { Position = p, Mesh = mesh };
        root.AddChild(node);
        return node;
    }

    public static Mesh Coachwork(Color c, bool expedition, bool van)
    {
        if (!expedition && !van && c == new Color("556776")) return TrafficHatchback.Build(c);
        var m = new Model();
        var trim = new Color("171d23"); var silver = new Color("afb2ae");
        float roof = van ? 2.16f : expedition ? 1.83f : 1.55f;
        float screen = van ? -1.64f : -1.22f;
        float nose = van ? -1.29f : -.62f;
        float end = expedition || van ? 2 : 1.35f;
        m.Loft(trim, (.24f, 1.56f, -2.16f, 2.1f), (.44f, 1.96f, -2.25f, 2.21f), (.525f, 1.98f, -2.24f, 2.21f));
        m.Loft(c, (.51f, 1.97f, -2.21f, 2.19f), (.9f, 2, -2.22f, 2.16f), (1.04f, 1.87f, -2.12f, 2.11f), (1.12f, 1.88f, screen, 2.08f));
        m.Loft(new("283842"), (1.115f, 1.91f, screen, 2.105f), (roof, 1.68f, nose, end));
        m.Loft(c, (roof - .025f, 1.75f, nose - .06f, end + .05f), (roof + .045f, 1.72f, nose, end), (roof + .097f, 1.5f, nose + .16f, end - .13f));
        m.Box(0, .78f, -2.225f, 1.2f, .37f, .052f, trim);
        for (int i = -5; i <= 5; i++) m.Box(i * .093f, .77f, -2.26f, .025f, .32f, .017f, silver);
        foreach (int s in new[] { -1, 1 })
        {
            m.Box(.768f * s, .826f, -2.196f, .37f, .205f, .113f, new("fcf6cf"));
            m.Box(.79f * s, .69f, -2.212f, .25f, .061f, .09f, Gold);
            m.Box(.78f * s, .765f, 2.167f, .24f, .56f, .076f, new("a51116"));
            m.Box(.78f * s, .83f, 2.215f, .25f, .126f, .03f, new("f4432b"));
            m.Box(.78f * s, .629f, 2.212f, .25f, .075f, .037f, White);
            m.Box(.972f * s, .54f, 0, .085f, .097f, 4.1f, trim);
            m.Box(.963f * s, .31f, 0, .19f, .095f, 1.92f, silver);
            m.Box(1.072f * s, 1.19f, screen + .31f, .29f, .19f, .2f, trim);
            m.Box(1.08f * s, 1.19f, screen + .42f, .23f, .135f, .018f, silver);
            foreach (float z in new[] { .22f, 1.24f })
            {
                m.Box(.903f * s, (roof + 1.11f) / 2, z, .06f, roof - 1.11f, .126f, trim, s * .138f);
                m.Box(.991f * s, .945f, z - .21f, .051f, .059f, .25f, trim);
                m.Box(1.002f * s, .798f, z, .012f, .51f, .017f, trim);
            }
            float dz = screen - nose, dy = roof - 1.12f;
            m.Box(.891f * s, (roof + 1.12f) / 2, (screen + nose) / 2, .135f, Mathf.Sqrt(dz * dz + dy * dy), .133f, c, s * .16f, Mathf.Atan2(-dz, dy));
            if (van || expedition)
                m.Box(.89f * s, (roof + 1.12f) / 2, 2.01f, .14f, dy, .21f, c, s * .13f, -.1f);
            for (int axle = -1; axle <= 1; axle += 2)
                for (int i = -5; i <= 5; i++)
                {
                    float a = i * .305f;
                    m.Box(s * 1.005f, .39f + .456f * Mathf.Cos(a), 1.39f * axle + .456f * Mathf.Sin(a),
                        .117f, .084f, .166f, trim, 0, a);
                }
        }
        m.Box(0, .415f, 2.232f, 1.87f, .11f, .076f, silver);
        m.Box(0, .84f, 2.184f, 1.23f, .068f, .047f, silver);
        m.Box(0, .633f, 2.221f, .48f, .172f, .036f, new("ab1b21"));
        m.Box(0, roof - .097f, end + .071f, .44f, .055f, .036f, new("e8231b"));
        if (expedition)
        {
            foreach (var s in new[] { -1, 1 })
            {
                m.Box(.684f * s, roof + .176f, .65f, .058f, .12f, 2.29f, trim);
                m.Box(.745f * s, roof + .316f, .65f, .048f, .047f, 2.33f, trim);
                m.Box(.742f * s, roof + .245f, -.43f, .049f, .17f, .051f, trim);
                m.Box(.742f * s, roof + .245f, 1.77f, .049f, .17f, .051f, trim);
            }
            for (int i = 0; i < 9; i++) m.Box(0, roof + .189f, -.47f + i * .284f, 1.55f, .054f, .09f, trim);
            m.Box(-.364f, roof + .39f, .79f, .59f, .36f, 1.52f, new("384446"));
            for (int j = 0; j < 4; j++) m.Box(-.36f, roof + .58f, .27f + j * .33f, .54f, .03f, .05f, Ink);
            m.Box(.34f, roof + .37f, .8f, .59f, .31f, 1.44f, new("bd612a"));
            foreach (float z in new[] { .26f, 1.35f }) m.Box(.34f, roof + .373f, z, .612f, .337f, .086f, trim);
        }
        return m.Done(.32f);
    }

    public static Mesh Wheel()
    {
        var m = new Model();
        Vector3[] Ring(float x, float r)
        {
            var points = new Vector3[24];
            for (int j = 0; j < 24; j++)
            {
                float a = j * Mathf.Tau / 24;
                points[j] = new(x, Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            return points;
        }
        var tyre = new Color("15161a");
        m.Strip(Ring(-.109f, .38f), Ring(.109f, .38f), tyre);
        foreach (int s in new[] { -1, 1 })
        {
            m.Strip(Ring(.109f * s, .38f), Ring(.145f * s, .34f), tyre);
            m.Strip(Ring(.145f * s, .34f), Ring(.146f * s, .223f), tyre);
            m.Strip(Ring(.146f * s, .223f), Ring(.149f * s, .19f), new("c1bba8"));
            m.Strip(Ring(.114f * s, .2f), Ring(.114f * s, .001f), Ink);
        }
        for (int i = 0; i < 6; i++) m.Box(0, 0, 0, .3f, .044f, .39f, new("8b8b85"), 0, i * Mathf.Pi / 6);
        return m.Done();
    }
}
