using System.Collections.Generic;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>A small, unnamed court in the angle between two existing rows of houses.
/// The two frames follow their rear walls. The passage, slab and walls are all stock.</summary>
internal sealed class NewarCourt(StreetMesh mesh, Vector3 along)
{
    // Spatial and material references only. The relief and lattice are original.
    // https://www.kvptnepal.org/project/buddhist-kathmandu-campaign
    // https://www.kvptnepal.org/project/itumbaha-monastery
    private static readonly Color Slate = new("837870"), Clay = new("a8533b"),
        Sal = new("48291f"), Sandstone = new("c1aa8d"), Bronze = new("b0844b");
    private const float Rear = 3.5f + 2.1f + 8;
    private const float YardCentre = 28.7f, YardWest = YardCentre - 5.9f;
    // The lane and the perimeter courses stay on the original level pad.
    private const float PavingHeight = .004f;
    private readonly float _yaw = Mathf.Atan2(-along.Z, along.X);

    private Vector3 At(float x, float y, float z) =>
        Ason + new Vector3(x, y, Rear + z).Rotated(Vector3.Up, _yaw);

    internal static Lamps? Build(Node3D root, StreetMesh mesh, List<Vector3> plots)
    {
        var court = new NewarCourt(mesh, Ason.DirectionTo(Durbar));
        var lane = new NewarCourt(mesh, Chittadhar.DirectionTo(Ason));
        // Fail closed if a new street layout moves either jamb or the supporting houses.
        if (!court.Matches(plots, 25.612f, 32.028f) ||
            !lane.Matches(plots, -14.350f, -20.624f, -26.862f)) return null;

        // Join the angled lane to the court's west course, without overlapping
        // boxes or raised sides. Both finishes use the same render-only height.
        court.JoinLane(lane);
        lane.Screen(-14.35f, 4.48f);
        lane.Screen(-20.624f, 4.48f);
        lane.Votive(-26.862f);
        court.Yard();
        court.Bay(25.612f);
        court.Bay(32.028f);
        return new Lamps(root, lane.At(-26.862f, mesh.Offset + .676f, .113f), lane._yaw);
    }

    private bool Matches(List<Vector3> plots, params float[] centres)
    {
        foreach (float x in centres)
        {
            var centre = At(x, 0, -4);
            if (!plots.Exists(p => p.DistanceSquaredTo(centre) < .0001f)) return false;
        }
        return true;
    }

    private void Block(float x, float y, float z, float w, float h, float d, Color paint,
        Finish finish = Finish.Paint, int range = 1) =>
        mesh.Box(At(x, y, z), new(w, h, d), paint, _yaw, finish, range);

    private void JoinLane(NewarCourt lane)
    {
        Vector3[] corners =
        [
            lane.At(-28.4f, PavingHeight, .19f), lane.At(-11f, PavingHeight, .19f),
            lane.At(-11f, PavingHeight, 2.29f), lane.At(-28.4f, PavingHeight, 2.29f)
        ];
        var clipped = new List<Vector3>(4);
        Vector3 Local(Vector3 world) => (world - Ason).Rotated(Vector3.Up, -_yaw);

        for (int i = 0; i < corners.Length; i++)
        {
            var a = Local(corners[i]);
            var b = Local(corners[(i + 1) % corners.Length]);
            bool keepA = a.X <= YardWest, keepB = b.X <= YardWest;
            if (keepA) clipped.Add(At(a.X, PavingHeight, a.Z - Rear));
            if (keepA != keepB)
            {
                float z = Mathf.Lerp(a.Z, b.Z, (YardWest - a.X) / (b.X - a.X));
                clipped.Add(At(YardWest, PavingHeight, z - Rear));
            }
        }

        PavingFace(clipped, Slate, Finish.Stone);
    }

    private void PavingFace(List<Vector3> corners, Color color, Finish finish)
    {
        if (corners.Count < 3) return;
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 1; i < corners.Count - 1; i++)
        {
            foreach (int index in new[] { 0, i, i + 1 })
            {
                surface.SetNormal(Vector3.Up);
                surface.AddVertex(corners[index] - Ason);
            }
        }
        mesh.Add(surface.Commit(), Ason, Vector3.One, color, Basis.Identity, finish, 1);
    }

    private void Paving(float left, float right, float near, float far, Color color, Finish finish) =>
        PavingFace(
        [
            At(left, PavingHeight, near), At(right, PavingHeight, near),
            At(right, PavingHeight, far), At(left, PavingHeight, far)
        ], color, finish);

    private void Yard()
    {
        const float westInner = YardWest + .42f, eastInner = YardCentre + 5.48f, east = YardCentre + 5.9f;
        // RoadGrade now cuts the brick floor, steps and access ramp into the shared mesh.
        Paving(YardWest, westInner, .42f, 7.98f, Slate, Finish.Stone);
        Paving(eastInner, east, .42f, 7.98f, Slate, Finish.Stone);
        Paving(YardWest, east, 0, .42f, Sandstone, Finish.Stone);
        Paving(YardWest, east, 7.98f, 8.4f, Sandstone, Finish.Stone);
    }

    private void Bay(float x)
    {
        Block(x, .155f, .04f, 5.42f, .31f, .09f, Slate, Finish.Stone);
        Block(x, .34f, .06f, 5.46f, .06f, .13f, Sandstone);
        Screen(x, 1.51f);
        Screen(x, 4.5f);
        Eaves(x, 4.58f);
    }

    // Three recessed panels share a diamond lattice and a raised central lintel.
    private void Screen(float x, float y)
    {
        Block(x, y, .018f, 3.12f, 1.28f, .04f, Sal);
        for (int i = -1; i <= 1; i++)
        {
            float u = x + i * .98f;
            Block(u, y, .046f, .86f, 1.06f, .026f, Ink.Darkened(.7f));
            for (int j = -1; j <= 1; j++)
            {
                float v = y + j * .34f;
                foreach (int s in new[] { -1, 1 })
                {
                    var tip = At(u, v + s * .17f, .077f);
                    mesh.Beam(At(u - .43f, v, .077f), tip, .031f, Wood);
                    mesh.Beam(At(u + .43f, v, .077f), tip, .031f, Wood);
                }
            }
        }
        for (int i = -3; i <= 3; i += 2)
            Block(x + i * .49f, y, .064f, .14f, 1.18f, .104f, Sal);
        Block(x, y - .64f, .076f, 3.34f, .115f, .158f, Wood);
        Block(x, y + .64f, .067f, 3.26f, .09f, .14f, Sal);
        Block(x, y + .73f, .075f, 1.18f, .1f, .16f, Wood);
    }

    private void Eaves(float x, float width)
    {
        foreach (int s in new[] { -1, 1 })
        {
            float u = x + s * (width / 2 - .33f);
            mesh.Beam(At(u, 2.18f, 0), At(u, 2.76f, .72f), .106f, Sal, 1);
        }
        Block(x, 2.765f, .69f, width, .13f, .16f, Wood);
        mesh.Beam(At(x, 3.17f, -.02f), At(x, 2.81f, .91f), width + .12f, Clay, 1, .092f);
        for (float u = .12f; u < width; u += .24f)
        {
            float rib = x - width / 2 + u;
            mesh.Beam(At(rib, 3.22f, 0), At(rib, 2.86f, .91f), .054f, Red, 2, .044f);
        }
    }

    private void Votive(float x)
    {
        // Shallow stone chaitya relief against the supported brick wall. The dome is
        // bedded into the masonry so even the lip of the shelf stays within 18 cm.
        Eaves(x, 2.72f);
        Block(x, 1.23f, .02f, 1.94f, 2.32f, .05f, Sal);
        Block(x, 1.32f, .048f, 1.63f, 1.91f, .024f, Slate, Finish.Stone);
        for (int i = 0; i < 3; i++)
            Block(x, .54f + .115f * i, .085f, 1.5f - .39f * i, .115f, .19f - .03f * i, Sandstone, Finish.Stone);
        mesh.Ball(At(x, .84f, -.25f), new(.84f, 1.16f, .84f), Sandstone);
        Block(x, 1.295f, .09f, .34f, .22f, .089f, Wood);
        for (int i = 0; i < 9; i++)
            Block(x, 1.435f + i * .061f, .092f, .5f - i * .046f, .054f, .09f, Bronze);
        mesh.Drum(At(x, 2.01f, .095f), .056f, .17f, Bronze);
        mesh.Ball(At(x, 2.12f, .095f), new(.11f, .15f, .11f), Gold);
        // Small marigold loops hung from the lintel, clear of the relief.
        for (int i = -12; i <= 12; i++)
        {
            var drop = .18f * Mathf.Abs(Mathf.Sin(i * Mathf.Pi / 12));
            mesh.Ball(At(x + i*.072f, 2.26f-drop, .138f), new(.082f,.094f,.082f),
                new Color(i%4 == 0 ? "ca4818" : "ec951d"), 2);
        }
        foreach (int s in new[] { -1, 1 })
        {
            Block(x + s * .89f, 1.35f, .074f, .136f, 2.05f, .15f, Wood);
            float bowl = x + s * .65f;
            mesh.Drum(At(bowl, .605f, .113f), .082f, .015f, Bronze, 2);
            mesh.Drum(At(bowl, .633f, .113f), .048f, .041f, Bronze, 2);
            mesh.Drum(At(bowl, .66f, .113f), .115f, .02f, Bronze, 2);
            mesh.Drum(At(bowl, .671f, .113f), .096f, .004f, Sal, 2);
            mesh.Drum(At(bowl, .674f, .113f), .009f, .009f, Ink, 2);
        }
    }

    // Two sheltered wicks light only this recess. Both keep burning during
    // a power cut. The flame mesh starts at its wick so the base never slides.
    internal sealed class Lamps
    {
        private readonly OmniLight3D _glow = new()
        {
            Name = "CourtVotive", OmniRange = 1.9f, OmniAttenuation = 1.1f,
            LightEnergy = .72f, LightColor = new("ffac54"), LightSpecular = .25f,
            DistanceFadeEnabled = true, DistanceFadeBegin = 14, DistanceFadeLength = 5
        };
        private readonly MeshInstance3D[] _flames = [new(), new()];
        private float _time;

        internal Lamps(Node3D root, Vector3 centre, float yaw)
        {
            _glow.Position = centre + new Vector3(0,.12f,.28f).Rotated(Vector3.Up,yaw);
            root.AddChild(_glow);
            var flame = new SurfaceTool();
            flame.Begin(Mesh.PrimitiveType.TriangleStrip);
            // Short amber skirt, pale core, taper to a fine orange tip.
            (float Y, float Radius, Color Tint)[] rings =
            [
                (0, .003f, new("ff7518")), (.016f, .016f, new("fffad1")),
                (.032f, .012f, new("ffdb62")), (.077f, 0, new("ff740b"))
            ];
            for (int row = 0; row < rings.Length - 1; row++)
                for (int i = 0; i <= 10; i++)
                    for (int j = row; j <= row+1; j++)
                    {
                        var (y,r,tint) = rings[j];
                        flame.SetColor(tint);
                        flame.AddVertex(new Vector3(r,y,0).Rotated(Vector3.Up, i*Mathf.Tau/10));
                    }
            flame.SetMaterial(new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled
            });
            var mesh = flame.Commit();
            for (int i = 0; i < _flames.Length; i++)
            {
                var wick = _flames[i];
                wick.Position = centre + Vector3.Right.Rotated(Vector3.Up,yaw) * (i == 0 ? -.65f : .65f);
                wick.Mesh = mesh;
                wick.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                wick.VisibilityRangeEnd = 20;
                root.AddChild(wick);
            }
        }

        internal void Step(float dt, Vector3 eye)
        {
            if (_glow.Position.DistanceSquaredTo(eye) > 22*22) return;
            _time = (_time + dt) % (Mathf.Tau * 10);
            float light = 0;
            for (int i = 0; i < _flames.Length; i++)
            {
                float t = _time + i * 1.7f;
                float height = 1 + .09f * Mathf.Sin(9*t) + .045f * Mathf.Sin(17*t);
                _flames[i].Scale = new(1,height,1);
                _flames[i].Rotation = new(.05f * Mathf.Sin(6*t),0,.11f * Mathf.Sin(8*t));
                light += height;
            }
            _glow.LightEnergy = .36f * light;
        }
    }
}
