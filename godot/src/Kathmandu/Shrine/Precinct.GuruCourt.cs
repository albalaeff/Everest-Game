using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;
using static Everest.Core.Kathmandu.GuruPlan;
using static Everest.Kathmandu.Shrine.GuruJoinery.Finish;

namespace Everest.Kathmandu.Shrine;

internal sealed partial class Precinct
{
    // The October 2023 Blue Lapis Road view (DSC_3606) shows curved standing
    // seams, three tiered finials and a fringe of little arched gilt plates.
    // The court keeps the original outside dimensions and the paired window bays.
    private sealed class CourtMetal
    {
        private readonly List<Vector3> _points = [], _normals = [];
        private readonly List<Vector2> _atlas = [], _wear = [];
        private readonly List<Color> _tints = [];
        private readonly List<int> _faces = [];

        // U follows a sheet or the circumference of a turning. V runs uphill.
        // Use the undecorated gilt strip. UV2.x must remain zero (no wheel spin).
        internal void Patch(int columns, int rows, float repeat, Func<float, float, Vector3> point,
            Func<float, float, float> polish, bool wrap = false)
        {
            float step = 1f / columns, rise = 1f / rows;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= columns; i++)
                {
                    float u = i * step, v = j * rise;
                    var across = point(wrap ? u + step : Min(1, u + step), v) -
                        point(wrap ? u - step : Max(0, u - step), v);
                    var along = point(u, Min(1, v + rise)) - point(u, Max(0, v - rise));
                    int a = _points.Count, b = a + columns + 1;
                    _points.Add(point(u, v));
                    _normals.Add(across.Cross(along).Normalized());
                    _atlas.Add(new(u * repeat, .853f + v * .045f));
                    float p = Mathf.Clamp(polish(u, v), 0, 1);
                    _wear.Add(new(0, 1 - p));
                    _tints.Add(new(.73f + p * .27f, .64f + p * .35f, .53f + p * .39f, .62f + p * .38f));
                    if (i == columns || j == rows) continue;
                    _faces.Add(a); _faces.Add(b); _faces.Add(a + 1);
                    _faces.Add(a + 1); _faces.Add(b); _faces.Add(b + 1);
                }
        }

        internal void Turn(Vector3 centre, float scale, int sides, (float radius, float y, float polish)[] rings)
        {
            int last = rings.Length - 1;
            (float radius, float y, float polish) Row(float v) => rings[(int)Round(v * last)];
            Vector3 Point(float u, float v)
            {
                var (r, h, _) = Row(v);
                return centre + new Vector3(r * Sin(Tau * u), h, r * Cos(Tau * u)) * scale;
            }
            Patch(sides, last, sides > 32 ? .42f : .09f, Point, (u, v) => Row(v).polish, true);
        }

        internal ArrayMesh Build(Material surface)
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _tints.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _atlas.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = _wear.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _faces.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, surface);
            return mesh;
        }
    }

    private void CopperRoof(CourtMetal metal, bool near)
    {
        var centre = new Vector3(-.96f, RoofY, -6.06f);
        if (!near)
        {
            _j.Box(centre + Vector3.Up * 3.511f, new(7.22f, .101f, .29f), "b88941", Gold);
            foreach (int i in new[] { -1, 0, 1 })
                _j.Turned(centre + new Vector3(i * 3.25f, 3.488f, 0), i == 0 ? .516f : .393f, .137f, "b48943", Gold);
        }
        foreach (int s in new[] { -1, 1 })
        {
            // The end hips and long faces share a raised seam along each corner.
            foreach (bool hip in new[] { false, true })
            {
                int courses = hip ? 10 : 26;
                float Rib(float u) => Pow(.5f + .5f * Cos(u * courses * Tau), 9);
                Vector3 Sheet(float u, float v)
                {
                    float x = 5.34f - 1.79f * v, z = 2.035f - 1.935f * v;
                    float a = s * (2 * u - 1);
                    float y = 2.657f + v * (.35f + v * .492f) + .055f * Rib(u);
                    y += .058f * Pow(Abs(a), 12) * (1 - v);
                    return centre + (hip ? new Vector3(s * x, y, -a * z) : new Vector3(a * x, y, s * z));
                }
                float Tint(float u, float v) => .79f + .16f * Rib(u) - .22f * (1 - Mathf.SmoothStep(0, .18f, v))
                    + .11f * Sin(Floor(u * courses) * 8.79f + .62f * v);
                int samples = courses * (near ? 16 : 6);
                metal.Patch(samples, near ? 26 : 7, hip ? 1.3f : 3.6f, Sheet, Tint);
                // Vertical return under the last sheet closes the upturned corners.
                metal.Patch(samples, 1, hip ? 1.3f : 3.6f, (u, v) =>
                {
                    var p = Sheet(u, 0);
                    return p with { Y = Mathf.Lerp(RoofY + 2.568f, p.Y, v) };
                }, (u, v) => .43f + .36f * v);
            }
            if (near) continue;
            _j.Box(centre + new Vector3(0, 2.572f, s * 1.995f), new(10.67f, .115f, .106f), "75502a", Gold);
            _j.Box(centre + new Vector3(s * 5.29f, 2.572f, 0), new(.104f, .115f, 4), "75502a", Gold);
            foreach (float h in new[] { 2.627f, 2.656f })
                _j.Rod(centre + new Vector3(-5.34f, h, s * 2.047f), centre + new Vector3(5.34f, h, s * 2.047f), .027f, Leaf, Gold);
        }
        // The stamped valance faces the courtyard. Roll the lower end of
        // each leaf into a round lobe, with a darker recessed centre.
        for (int i = -32; i <= 32; i++)
        {
            var at = centre + new Vector3(i * .164f, 2.61f, 2.054f);
            Vector3 LeafPoint(float u, float v)
            {
                float t = 2 * u - 1;
                float h = .114f + .064f * Sqrt(Max(0, 1 - t * t));
                float lip = .015f * Exp(-75 * Pow(Abs(t) - .82f, 2)) + .012f * Exp(-100 * Pow(v - .125f, 2));
                return at + new Vector3(.082f * t, (v - 1) * h, lip + .009f * Cos(t * PI));
            }
            metal.Patch(near ? 20 : 6, near ? 8 : 2, .047f, LeafPoint,
                (u, v) => .55f + .23f * Cos(u * Tau) + .18f * Cos(v * Tau));
            if (!near) continue;
            // A visitor under the eaves sees the folded-under edge and back.
            Vector3 Back(float u, float v) => LeafPoint(u, v) with { Z = at.Z - .019f };
            metal.Patch(20, 1, .047f, (u, v) => Back(1 - u, v), (u, v) => .26f);
            metal.Patch(20, 1, .047f, (u, v) => Back(u, 0).Lerp(LeafPoint(u, 0), v), (u, v) => .66f);
            _j.Oval(at + new Vector3(0, .047f, .008f), new(.147f, .105f, .052f), "9f6c32");
            _j.Oval(at + new Vector3(0, .046f, .033f), new(.073f, .069f, .023f), Leaf);
            _j.Oval(at + new Vector3(0, -.061f, .011f), new(.056f, .084f, .021f), "e4bc67");
        }
    }

    private void Finial(CourtMetal metal, Vector3 foot, float h, bool near)
    {
        // A broad foot, lotus collar, tapering bell, second collar and spindle.
        metal.Turn(foot, h, near ? 56 : 16,
        [
            (.19f,0,.22f), (.19f,.032f,.8f), (.168f,.043f,1), (.14f,.052f,.53f),
            (.11f,.087f,.8f), (.092f,.132f,.6f), (.091f,.161f,.35f), (.147f,.182f,.66f),
            (.184f,.222f,.52f), (.19f,.254f,.84f), (.188f,.289f,.7f), (.159f,.306f,.35f),
            (.139f,.31f,.38f), (.14f,.338f,.71f), (.161f,.347f,.82f), (.158f,.36f,.93f),
            (.122f,.378f,.62f), (.104f,.424f,.85f), (.082f,.554f,.99f), (.079f,.58f,.57f),
            (.095f,.599f,.56f), (.09f,.635f,.81f), (.052f,.653f,.42f), (.05f,.676f,.68f),
            (.071f,.7f,.9f), (.074f,.729f,.96f), (.064f,.759f,.55f), (.043f,.777f,.24f),
            (.048f,.79f,.82f), (.05f,.809f,.28f), (.038f,.83f,.48f), (.051f,.844f,.94f),
            (.044f,.86f,.24f), (.024f,.882f,.47f), (.034f,.9f,.99f), (.027f,.928f,.87f),
            (.003f,.998f,.9f)
        ]);
        if (!near) return;
        foreach (var (level, radius, size, count) in new[] { (.243f,.173f,.077f,16), (.619f,.084f,.041f,14) })
            for (int i = 0; i < count; i++)
            {
                var angle = new Basis(Vector3.Up, Tau * i / count);
                var centre = foot + angle * new Vector3(0, level * h, radius * h);
                _j.Oval(centre, new Vector3(.97f, 1.52f, .71f) * (h * size), "dab057", Gold, angle);
                _j.Oval(centre + angle.Z * (.32f * h * size), new Vector3(.34f, .98f, .17f) * (h * size), Leaf, Gold, angle);
            }
    }

    private static CourtMetal LampBowl()
    {
        // Still a 90 mm lamp, interchangeable with the two Boudha kit LODs.
        // Follow the foot, knops and bowl right over the rolled lip to the oil.
        var metal = new CourtMetal();
        metal.Turn(Vector3.Zero, 1, 32,
        [
            (.030f,0,.23f), (.032f,.001f,.62f), (.032f,.004f,.88f), (.031f,.006f,.58f),
            (.027f,.007f,.37f), (.026f,.008f,.83f), (.017f,.012f,.78f), (.012f,.017f,.68f),
            (.009f,.022f,.51f), (.011f,.024f,.76f), (.012f,.026f,.94f), (.011f,.028f,.74f),
            (.009f,.03f,.41f), (.009f,.034f,.48f), (.012f,.038f,.57f), (.022f,.044f,.76f),
            (.031f,.051f,.83f), (.038f,.060f,.91f), (.041f,.069f,.79f), (.044f,.081f,.43f),
            (.0435f,.083f,.39f), (.0455f,.085f,.87f), (.0455f,.087f,1), (.044f,.0885f,1),
            (.041f,.088f,.74f), (.040f,.084f,.46f), (.039f,.079f,.33f)
        ]);
        return metal;
    }

    private void Tray(Vector3 table, Mesh close)
    {
        // Raised stainless lips, riveted corners, square socket legs, angle
        // braces and cross rails. Stay inside the original tabletop bounds.
        const string iron = "493f3c", polished = "a29078";
        Vector3 At(float x, float y, float z) => table + new Vector3(x, y, z);
        foreach (int s in new[] { -1, 1 })
        {
            _j.Box(At(0, .045f, s * .531f), new(1.31f, .049f, .016f), iron, Steel);
            _j.Box(At(s * .647f, .045f, 0), new(.016f, .049f, 1.046f), iron, Steel);
            _j.Rod(At(-.647f,.069f,s * .53f), At(.647f,.069f,s * .53f), .014f, polished);
            _j.Rod(At(s * .647f,.069f,-.53f), At(s * .647f,.069f,.53f), .014f, polished);
            _j.Box(At(s * .575f, -.50f, 0), new(.023f, .034f, .92f), iron, Steel);
            _j.Box(At(0, -.05f, s * .46f), new(1.15f, .049f, .038f), "56443a", Steel);
            for (int i = -3; i <= 3; i++)
            {
                _j.Oval(At(i * .195f, .002f, s * .54f), new(.016f, .016f, .008f), polished, Steel);
                _j.Oval(At(s * .655f, .002f, i * .158f), new(.008f, .016f, .016f), polished, Steel);
            }
            foreach (int k in new[] { -1, 1 })
            {
                float x = .575f * s, z = .46f * k;
                _j.Box(At(x, -.35f, z), new(.034f, .654f, .034f), iron, Steel);
                _j.Box(At(x, -.078f, z), new(.05f, .089f, .05f), "6c5544", Steel);
                _j.Turned(At(x, -.681f, z), .064f, .018f, "2e2724", Steel);
                _j.Rod(At(x, -.208f, z), At(x - s * .167f, -.062f, z), .016f, iron);
                _j.Rod(At(x, -.208f, z), At(x, -.04f, z - k * .164f), .016f, iron);
                _j.Rod(At(x, -.085f, z - .03f), At(x, -.085f, z + .03f), .016f, polished);
            }
        }

        // The photograph shows closely packed rows. Each tray resolves
        // separately so only the cups in reach need the turned brass mesh.
        var lamps = new Transform3D[120];
        for (int i = 0; i < lamps.Length; i++)
        {
            var p = At((i % 12 - 5.5f) * .104f, .0375f, (i / 12 - 4.5f) * .103f);
            lamps[i] = new(new Basis(Vector3.Up, i * 1.41f), p);
            if (i % 8 == 0) _fires.Flame(_guru.Transform * (p + Vector3.Up * .093f), .82f);
        }
        void Row(Mesh mesh, float near, float far, float lift = 0)
        {
            var row = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = lamps.Length,
                CustomAabb = new Aabb(At(-.64f, .034f, -.52f), new Vector3(1.28f, .11f, 1.04f))
            };
            for (int i = 0; i < lamps.Length; i++)
                row.SetInstanceTransform(i, lamps[i].Translated(Vector3.Up * lift));
            _guru.AddChild(new MultiMeshInstance3D
            {
                Name = "ButterLamps" + _guru.GetChildCount(), Multimesh = row, VisibilityRangeBegin = near, VisibilityRangeEnd = far
            });
        }
        Row(close, 0, 2.8f);
        Row(new CylinderMesh
        {
            TopRadius = .0405f, BottomRadius = .039f, Height = .004f, RadialSegments = 24, Rings = 0,
            Material = new StandardMaterial3D { AlbedoColor = new Color("e6bc69"), Roughness = .23f }
        }, 0, 2.8f, .081f);
        Row(new CylinderMesh
        {
            TopRadius = .0016f, BottomRadius = .0024f, Height = .015f, RadialSegments = 8, Rings = 0,
            Material = new StandardMaterial3D { AlbedoColor = new Color("422615"), Roughness = .92f }
        }, 0, 2.8f, .090f);
        Row(_kit.Part("Lamp", 0), 2.8f, 7);
        Row(_kit.Part("Lamp", 1), 7, 29);
    }

    private void ShrinePanels()
    {
        // A protected image is documented, its interior backdrop is not.
        // Continue the same red joinery as the casements, leaving the
        // Buddha, the sightline through the door and the floor area intact.
        var seat = new Vector3(-.8f, RoofY, -7.02f);
        Vector3 At(float x, float h, float z) => seat + new Vector3(x, h, z);
        _j.Box(new(-.90f, RoofY + .001f, -6.193f), new(10.07f, .01f, 2.77f), "78513a", Timber);
        _j.Box(new(-.90f, RoofY + .417f, -7.562f), new(10.03f, .835f, .05f), "623225", Timber);
        for (int i = -7; i <= 7; i++)
        {
            float x = i * .657f;
            _j.Box(At(x, .425f, -.502f), new(.616f, .644f, .033f), "924331", Timber);
            _j.Box(At(x, .426f, -.481f), new(.536f, .562f, .016f), "713124", Timber);
        }
        foreach (float h in new[] { .082f, .816f, 2.425f })
            _j.Box(At(-.095f, h, -.477f), new(10, .076f, .108f), "421f19", Timber);
        _j.Box(At(0, 1.51f, -.462f), new(2.306f, 1.898f, .052f), "4b211a", Timber);
        _j.Box(At(0, 1.502f, -.426f), new(2.016f, 1.681f, .023f), "205054", Paint);
        foreach (int s in new[] { -1, 1 })
        {
            _j.Box(At(s * 1.077f, 1.477f, -.404f), new(.129f, 1.836f, .093f), "8e3429", Timber);
            _j.Box(At(s * 1.077f, 1.49f, -.351f), new(.081f, 1.743f, .025f), "e6ccb1", Lacquer);
            _j.Rod(At(s * .99f, .6f, -.411f), At(s * .99f, 2.317f, -.411f), .019f, "daa853", Gold);
            _j.Box(At(0, 1.50f + s * .839f, -.403f), new(2.04f, .028f, .031f), "d7a257", Gold);
            _j.Box(At(s * 1.064f, .266f, 0), new(.056f, .493f, 1.003f), "51271a", Timber);
            _j.Box(At(s * 1.06f, .485f, 0), new(.069f, .049f, 1.01f), "bd8341", Gold);
        }
        _j.Box(At(0, 2.352f, -.362f), new(2.31f, .098f, .164f), "7f2c23", Timber);
        _j.Box(At(0, 2.414f, -.344f), new(2.38f, .038f, .197f), "b5813c", Gold);
        _j.Box(At(0, .531f, .508f), new(2.15f, .057f, .051f), "472018", Timber);
        _j.Box(At(0, .472f, .527f), new(2.14f, .028f, .053f), "dab165", Gold);
        _j.Box(At(0, .061f, .512f), new(2.15f, .117f, .039f), "59281e", Timber);
        for (int i = -2; i <= 2; i++)
        {
            float x = i * .416f;
            _j.Box(At(x, .281f, .514f), new(.389f, .298f, .03f), "502719", Timber);
            _j.Box(At(x, .281f, .536f), new(.342f, .25f, .023f), "ecd4a3", Lacquer);
            _j.Oval(At(x, .279f, .56f), new(.081f, .081f, .033f), Leaf);
            _j.Rim(At(x, .235f, .578f), .105f, "be9049");
        }
        for (int i = -4; i <= 4; i++)
            _j.Box(At(i * 1.108f, 2.512f, .823f), new(.087f, .094f, 2.756f), "693222", Timber);
    }

    private void LampKiosk()
    {
        // The ochre stall has a dark corrugated canopy over its counter,
        // a low kick plate and vertical joins between its painted panels.
        const string iron = "423933";
        var centre = new Vector3(-7.04f, RoofY, -4.98f);
        Vector3 At(float x, float y, float z) => centre + new Vector3(x, y, z);
        _j.Box(At(0, 1.138f, 0), new(1.84f, .039f, 4.99f), "50362a", Timber);
        _j.Box(At(.892f, 1.157f, 0), new(.072f, .028f, 4.99f), "765744", Steel);
        _j.Box(At(.904f, .067f, 0), new(.029f, .134f, 4.97f), iron, Steel);
        _j.Box(At(0, .067f, 2.49f), new(1.81f, .134f, .031f), iron, Steel);
        for (int i = 0; i < 6; i++)
        {
            float z = (i - 2.5f) * .82f;
            _j.Box(At(.903f, .628f, z), new(.018f, .98f, .812f), i % 2 == 0 ? "df993c" : "e09d3f");
            foreach (float y in new[] { .19f, 1.06f })
                _j.Oval(At(.917f, y, z + .331f), new(.014f, .02f, .02f), "977147", Steel);
        }
        foreach (float z in new[] { -2.41f, .31f, 2.41f })
        {
            _j.Box(At(.88f, 1.178f, z), new(.101f, .052f, .123f), "87613b", Steel);
            _j.Rod(At(.88f, 1.90f, z), At(.88f, 2.14f, z - .241f), .025f, iron);
        }
        _j.Box(At(.924f, 2.114f, 0), new(.158f, .103f, 5.10f), iron, Timber);
        _j.Box(At(0, 2.125f, 2.54f), new(2.09f, .081f, .075f), iron, Timber);
        for (int i = -9; i <= 9; i++)
        {
            float x = i * .112f;
            _j.Rod(At(x, 2.265f, -2.55f), At(x, 2.265f, 2.57f), .065f, "564e45");
            _j.Rod(At(x, 2.264f, 2.56f), At(x, 2.264f, 2.59f), .064f, "382e2a");
        }
    }
}
