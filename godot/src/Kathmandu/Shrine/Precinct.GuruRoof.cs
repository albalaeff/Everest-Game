using System.Collections.Generic;
using Godot;
using static System.MathF;
using static Everest.Core.Kathmandu.GuruPlan;
using static Everest.Kathmandu.Shrine.GuruJoinery.Finish;

namespace Everest.Kathmandu.Shrine;

internal sealed partial class Precinct
{
    // Fit the existing double-sided casting to the view from the terrace.
    // Keep the lotus feet, eight spokes and chased hub. The outside of the
    // rim rises to a point, unlike the perfectly circular hub. Work on private
    // arrays at load time, never on the shared shrine mesh or its material.
    private static ArrayMesh GiltProfile(Mesh source)
    {
        static Vector2 Profile(float x, float y)
        {
            if (Abs(x) < .56f)
            {
                float rim = Mathf.SmoothStep(1.36f, 1.683f, y);
                float peak = .14f * rim * Exp(-Abs(x) * 6.2f);
                return new(x, y - .129f * Mathf.SmoothStep(.10f, .59f, y) + peak);
            }
            // Narrow, low mouldings under the folded legs. Retain the detail
            // of the muzzle and ears and widen the gap beside the wheel.
            float neck = Mathf.SmoothStep(.5f, .845f, y);
            float baseDrop = .109f * Mathf.Clamp((y - .06f) / .193f, 0, 1);
            return new(x + Sign(x) * .093f * neck, y - baseDrop - .063f * neck);
        }

        var mesh = new ArrayMesh();
        using var wear = new FastNoiseLite { Seed = 898, Frequency = 18 };
        for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
        {
            using var data = source.SurfaceGetArrays(surface);
            var points = data[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = data[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var colours = data[(int)Mesh.ArrayType.Color].AsColorArray();
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var q = Profile(p.X, p.Y);
                points[i] = new(q.X, q.Y, p.Z);
                // Transform the normals with the inverse transpose of the local fit.
                const float h = .001f;
                var a = (Profile(p.X + h, p.Y) - Profile(p.X - h, p.Y)) / (2 * h);
                var b = (Profile(p.X, p.Y + h) - Profile(p.X, p.Y - h)) / (2 * h);
                var n = normals[i];
                normals[i] = new Vector3(b.Y * n.X - a.Y * n.Y, a.X * n.Y - b.X * n.X, a.Cross(b) * n.Z).Normalized();
                // Tarnish pools along creases and on the lower flanks. Keep
                // the polished shoulders and the projecting edges of the scrolls.
                float hollow = Abs(p.X) > .56f ? 1 - Mathf.SmoothStep(-.45f, .58f, n.Y) :
                    1 - Mathf.SmoothStep(.035f, .075f, Abs(p.Z));
                float worn = Mathf.SmoothStep(.06f, .53f, wear.GetNoise3D(p.X, p.Y, p.Z)) * hollow;
                colours[i] *= new Color(.98f - .42f * worn, .95f - .47f * worn, .90f - .46f * worn, 1);
            }
            data[(int)Mesh.ArrayType.Vertex] = points;
            data[(int)Mesh.ArrayType.Normal] = normals;
            data[(int)Mesh.ArrayType.Color] = colours;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            mesh.SurfaceSetMaterial(surface, source.SurfaceGetMaterial(surface));
        }
        return mesh;
    }

    private void LampCourt()
    {
        // A separate finish for exposed paving. The roof map keeps the steps and rooms dry.
        _roofStone = new StandardMaterial3D { AlbedoColor = new Color("94816e"), Roughness = .79f };
        _terrace.AddChild(new MeshInstance3D
        {
            Name = "ExposedStone", Mesh = new BoxMesh { Size = new(10.24f, .018f, 4.08f), Material = _roofStone },
            Position = new(-.92f, -.005f, -2.04f), VisibilityRangeEnd = 90
        });
        Wall(new(0, RoofY + .445f, -.12f), new(16.4f, .89f, .34f), "75302f");
        _j.Box(new(0, RoofY + .882f, -.12f), new(16.43f, .086f, .41f), Umber, Timber);
        foreach (int s in new[] { -1, 1 })
        {
            Wall(new(s * 8.08f, RoofY + .51f, -3.95f), new(.24f, 1.02f, 7.68f), Saffron);
            _j.Box(new(s * 8.08f, RoofY + 1.05f, -3.95f), new(.29f, .09f, 7.68f), Slate, Stone);
            _j.Box(new(s * 5.01f, RoofY + .975f, -.12f), new(6.42f, .13f, .51f), "604333", Stone);
            foreach (float x in new[] { 2.6f, 3.75f, 4.9f, 6.05f, 7.2f }) Jewel(new(x * s, RoofY + .43f, .076f), .35f, 2);
            _j.Box(new(s * 7.71f, RoofY + 1.045f, .12f), new(.57f, .13f, .48f), Umber);
            Finial(new(s * 7.71f, RoofY + 1.11f, .145f), 1.04f);
            Hit(new(s * 1.15f, RoofY + 1.62f, -.12f), new(.98f, .78f, .36f));
        }
        Hit(new(0, RoofY + 1.16f, -.12f), new(3.6f, .50f, .62f));
        Hit(new(0, RoofY + 2.15f, -.12f), new(1.24f, 1.70f, .30f));
        // Modest stair headhouse. Open onto the court through a side doorway.
        Wall(new(6.19f, RoofY + 1.81f, -.17f), new(4.01f, 1.84f, .22f), Saffron);
        Wall(new(8.09f, RoofY + 1.88f, -3.96f), new(.22f, 1.72f, 7.36f), Saffron);
        Wall(new(6.18f, RoofY + 1.37f, -7.69f), new(4.04f, 2.74f, .22f), Saffron);
        Wall(new(4.24f, RoofY + 1.37f, -4.866f), new(.19f, 2.74f, 5.83f), "c9874f");
        Wall(new(4.24f, RoofY + 1.37f, -.356f), new(.19f, 2.74f, .20f), Oxblood);
        Wall(new(4.24f, RoofY + 2.51f, -1.18f), new(.21f, .45f, 1.61f), Oxblood);
        Wall(new(6.18f, RoofY + 2.79f, -3.95f), new(4.16f, .16f, 7.76f), Slate);
        // Rear chamber with grouped casements and low golden hipped roof.
        Wall(new(-1, RoofY + 1.29f, -7.69f), new(10.35f, 2.58f, .22f), Saffron);
        Wall(new(-6.03f, RoofY + 1.29f, -6.14f), new(.18f, 2.58f, 2.88f), Saffron);
        foreach (float x in new[] { -3.84f, 1.87f })
        {
            Wall(new(x, RoofY + .38f, -4.7f), new(2.64f, .76f, .2f), Saffron);
            Window(x, RoofY + .76f, -4.7f, 2.64f, 1.42f, 3, true);
            Wall(new(x, RoofY + 2.38f, -4.7f), new(2.64f, .4f, .2f), Saffron);
            Cornice(x, RoofY + 2.21f, -4.61f, 2.92f, .31f);
        }
        Wall(new(-5.59f, RoofY + 1.29f, -4.7f), new(.86f, 2.58f, .20f), Saffron);
        Wall(new(3.68f, RoofY + 1.29f, -4.7f), new(.98f, 2.58f, .20f), Saffron);
        Wall(new(-2.30f, RoofY + 1.29f, -4.7f), new(.44f, 2.58f, .20f), Saffron);
        Window(-1.79f, RoofY + .74f, -4.7f, .58f, 1.41f, 1, true);
        Wall(new(-1.79f, RoofY + .37f, -4.7f), new(.58f, .74f, .2f), Saffron);
        Wall(new(.245f, RoofY + 1.29f, -4.7f), new(.61f, 2.58f, .20f), Saffron);
        Wall(new(-1.07f, RoofY + 2.365f, -4.7f), new(2.03f, .43f, .22f), Oxblood);
        foreach (float x in new[] { -1.5f, -.06f })
        {
            _j.Box(new(x, RoofY + 1.08f, -4.7f), new(.12f, 2.16f, .31f), Umber, Timber);
            Hit(new(x, RoofY + 1.08f, -4.7f), new(.12f, 2.16f, .31f));
        }
        Wall(new(-.8f, RoofY + .28f, -7.02f), new(2.15f, .56f, 1.01f), Oxblood);
        Hit(new(-.8f, RoofY + 1.34f, -7.02f), new(1.03f, 1.56f, .97f));
        _figures.Put(_terrace, Figures.Gilt, new Figure(new(-.8f, .56f, -7.02f), 0, 1.46f, Coat.Gilt, .28f, .12f));
        _terrace.AddChild(new OmniLight3D { Position = new(-.8f, 2.14f, -5.66f), OmniRange = 3.1f, LightEnergy = .48f,
            LightColor = new Color("ffe0ae"), DistanceFadeEnabled = true, DistanceFadeBegin = 13, DistanceFadeLength = 5 });
        Wall(new(-.96f, RoofY + 2.6f, -6.06f), new(10.51f, .1f, 3.96f), Umber);
        for (int row = 0; row < 17; row++)
        {
            float t = row / 16f;
            _j.Box(new(-.96f, RoofY + 2.66f + .46f * t + .39f * t * t, -6.06f),
                new(10.68f - 3.58f * t, .094f, 4.07f - 3.87f * t), "e9b650", Gold);
        }
        for (int i = -13; i <= 13; i++)
        {
            float x = -.96f + i * .38f;
            float end = -.96f + i * .26f;
            var mid = new Vector3((x + end) / 2, RoofY + 3.057f, -5.03f);
            _j.Rod(new(x, RoofY + 2.7f, -4.014f), mid, .086f, Leaf, Gold);
            _j.Rod(mid, new(end, RoofY + 3.57f, -6), .086f, Leaf, Gold);
        }
        foreach (int i in new[] { -1, 0, 1 }) Finial(new(-.96f + i * 3.25f, RoofY + 3.54f, -6.06f), i == 0 ? 1.27f : .93f);
        // Low lamp kiosk seen to the left of the shrine in the October 2023 view.
        Wall(new(-7.06f, RoofY + 1.1f, -7.68f), new(1.9f, 2.2f, .2f), Saffron);
        Wall(new(-7.97f, RoofY + 1.57f, -4.98f), new(.13f, 1.1f, 5.12f), Oxblood);
        Wall(new(-7.04f, RoofY + .57f, -4.98f), new(1.8f, 1.14f, 4.96f), "df913c");
        Wall(new(-7.04f, RoofY + 2.21f, -4.98f), new(2.12f, .12f, 5.14f), Slate);
        foreach (float z in new[] { -2.57f, -4.67f, -7.39f })
            _j.Box(new(-6.16f, RoofY + 1.65f, z), new(.075f, 1.08f, .075f), Umber, Timber);
        _j.Mount(_guru, "Court", 270);
        var lamps = new List<Transform3D>();
        foreach (float x in new[] { -4.89f, -3.14f, 1.47f })
        {
            var table = new Vector3(x, RoofY + .69f, -3.61f);
            _j.Box(table, new(1.31f, .075f, 1.08f), "393433", Steel);
            Hit(table - Vector3.Up * .31f, new(1.31f, .77f, 1.08f));
            foreach (int i in new[] { -1, 1 })
                foreach (int k in new[] { -1, 1 })
                    _j.Box(table + new Vector3(.575f * i, -.35f, .46f * k), new(.04f, .69f, .04f), "453b34", Steel);
            for (int i = -4; i <= 4; i++)
                for (int k = -3; k <= 3; k++)
                {
                    var p = table + new Vector3(.136f * i, .038f, .135f * k);
                    lamps.Add(new(Basis.Identity, p));
                    if ((i + k) % 4 == 0) _fires.Flame(_guru.Transform * (p + Vector3.Up * .093f), .82f);
                }
        }
        _kit.Many(_guru, "Lamp", lamps, null, 7, 29);
        _j.Mount(_guru, "Trays", 46);
    }

    private void Finial(Vector3 foot, float h)
    {
        foreach (var (at, d, high) in new[] { (.07f, .45f, .14f), (.31f, .40f, .34f), (.52f, .48f, .08f), (.64f, .28f, .18f), (.82f, .11f, .2f) })
            _j.Turned(foot + Vector3.Up * (at * h), d * h, high * h, Leaf, Gold, true);
        _j.Oval(foot + Vector3.Up * (.93f * h), new Vector3(.16f, .19f, .16f) * h, Leaf);
    }
}
