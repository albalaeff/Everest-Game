using Godot;
using System;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // One surface for the visible hill and its collision. The central 1.7 m of
    // the east approach is a continuous worn stone run between the two stairs.
    private void Swayambhu(ShaderMaterial material)
    {
        float crown = Grade.Height(Hill) + 8.5f;
        const int run = 18, landing = 15, end = landing + run;
        float foot = Grade.Height(Hill + P(end, 0)) - .17f;
        float Rise(float x) => float.Lerp(crown, foot, Math.Clamp((x - landing) / run, 0, 1));
        Vector3 Point(float x, float z)
        {
            var p = Hill + P(x, z);
            float r = Mathf.Sqrt(x * x + z * z);
            float t = Mathf.SmoothStep(15.3f, 27, r);
            float drift = Mathf.Sin(x * .74f + z * .29f) * .58f + Mathf.Cos(z * .6f - x * .25f) * .39f;
            float height = float.Lerp(crown, Grade.Height(p) - .18f, t) + drift * t * (1 - t);
            if (x >= 12)
            {
                float approach = x <= end ? Rise(x) : Grade.Height(p) - .18f;
                height = float.Lerp(approach, height, Mathf.SmoothStep(3, 8, Math.Abs(z)));
            }
            return p + Y(height);
        }

        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new Random(1365);
        // Share every edge of the hill. The flat stone on top runs right up to
        // the drum. Keep the two banks of the stair below its nosings.
        for (int z = -27; z < 27; z++)
            for (int x = -27; x < end; x++)
            {
                bool stone = x >= landing - 2 && Math.Abs(z + .5f) <= 3 || P(x + .5f, z + .5f).LengthSquared() < 15.3f * 15.3f;
                Color c = (stone ? new Color("a48570") : new Color("596641")).Darkened(.081f * rng.NextSingle());
                c.A = (int)(stone ? Finish.Stone : Finish.Soil) / 15f;
                tool.SetColor(c);
                var a = Point(x, z);
                var b = Point(x + 1, z);
                var d = Point(x, z + 1);
                var e = Point(x + 1, z + 1);
                tool.AddVertex(a); tool.AddVertex(b); tool.AddVertex(d);
                tool.AddVertex(b); tool.AddVertex(e); tool.AddVertex(d);
            }
        tool.GenerateNormals();
        tool.Index();
        var hill = tool.Commit();
        _root.AddChild(new MeshInstance3D { Name = "SwayambhuHill", Mesh = hill, MaterialOverride = _m.Surface });
        var body = new StaticBody3D { CollisionLayer = 1 };
        body.AddChild(new CollisionShape3D { Shape = hill.CreateTrimeshShape() });
        _root.AddChild(body);

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 54; i++)
            {
                float x = landing + i / 3f;
                _m.Box(Hill + new Vector3(x + 1f / 6, Rise(x) - .125f, side * 1.8f),
                    new(1f / 3, .25f, 1.8f), new("b8a593"), kind: Finish.Stone, range: 0);
            }
            Vector3 Rail(float x, float y) => Hill + new Vector3(x, Rise(x) + y, side * 2.71f);
            for (int i = landing; i <= end; i += 2)
                _m.Box(Rail(i, .46f), new(.15f, 1.06f, .15f), new("895941"), solid: true);
            var a = Rail(landing, .49f);
            var b = Rail(end, .49f);
            body.AddChild(new CollisionShape3D
            {
                Position = (a + b) * .5f,
                Rotation = Vector3.Back * Mathf.Atan2(b.Y - a.Y, b.X - a.X),
                Shape = new BoxShape3D { Size = new(a.DistanceTo(b), 1.03f, .13f) }
            });
            _m.Beam(Rail(landing, 1), Rail(end, 1), .092f, Wood, 1);
            _m.Beam(Rail(landing, .55f), Rail(end, .55f), .076f, Wood, 1);
        }

        // Separate seed keeps the street and daily routines independent of
        // crown planting. Root every bole in the slope, leaving the view east.
        for (int i = 0; i < 31; i++)
        {
            float a = .45f + i * .178f;
            float r = 17 + 7 * rng.NextSingle();
            var point = Point(r * Mathf.Cos(a), r * Mathf.Sin(a));
            float height = 3.8f + rng.NextSingle() * 4.2f;
            _m.Drum(point + Y(height * .45f), .39f, height + 1, Wood);
            _m.Wall(point + Y(height * .42f), new(.39f, height + 1, .39f));
            for (int j = 0; j < 3; j++)
            {
                var branch = point + Y(height - j * .43f) + Vector3.Back.Rotated(Vector3.Up, j * 2.1f + a) * 1.09f;
                _m.Beam(point + Y(height * .62f), branch, .18f, Wood, 1);
                _m.Ball(branch, new(3.9f, 4.31f, 3.54f), j == 0 ? new("506d39") : new("394e29"), 0, Finish.Leaves);
                _root.AddChild(new MeshInstance3D
                {
                    Position = branch, Mesh = _canopy, Scale = new(3.45f, 3.89f, 3.18f),
                    Rotation = Vector3.Up * (a + j * 2.39f), VisibilityRangeEnd = 106
                });
            }
        }

        _m.Level(crown);
        DurbarShrine.Stupa(_root, Hill + Y(crown), material, true);
        _m.Wall(Hill + Y(4), new(10, 8, 10));
        WheelGallery(Hill, 8.23f, true);
        foreach (int side in new[] { -1, 1 })
        {
            // Leave a continuous 9.15 m radius path inside both tower plinths.
            var tower = Hill + P(11.25f, side * 5.34f);
            DurbarShrine.HillTower(_root, tower + Y(crown), material);
            _m.Wall(tower + Y(3), new(3.84f, 6, 3.84f));
        }
        PrayerFlags(Hill, 8, 11.35f, 2.78f, 14.24f, .93f, .46f);
    }
}
