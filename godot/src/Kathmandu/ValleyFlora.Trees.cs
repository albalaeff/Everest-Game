using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class ValleyFlora
{
    // A unit crown radius and unit tree height. Keep the foot on the collider's
    // centreline, then let the leader wander above the first forks.
    private static ArrayMesh Grow(TreeSpecies species, int model, Profiles profiles)
    {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new Random(1807 + model * 991);
        float R(float a, float b) => float.Lerp(a, b, rng.NextSingle());
        bool pine = species == TreeSpecies.Chir, bloom = species == TreeSpecies.Rhododendron;
        var (limbs, fork, spread, timber, leaf) = species switch
        {
            TreeSpecies.Pipal => (17, .36f, .73f, "a69c86", "708935"),
            TreeSpecies.Alder => (16, .31f, .54f, "928477", "77934a"),
            TreeSpecies.Schima => (17, .39f, .61f, "86715c", "567335"),
            TreeSpecies.Chir => (18, .49f, .65f, "81533c", "607837"),
            TreeSpecies.Oak => (18, .29f, .71f, "725f50", "617338"),
            _ => (14, .26f, .58f, "805e4b", "3d6043")
        };
        var wood = new Color(timber);
        var green = new Color(leaf);
        float lean = pine ? .035f : R(.08f,.17f);
        float bend = R(0,Mathf.Tau);
        var axis = Radial(bend);
        var leader = new Vector3[9];
        leader[0] = -Up * .085f;
        leader[1] = Up * .036f;
        leader[2] = Up * fork;
        for (int j = 3; j <= 8; j++)
        {
            float t = (j - 2) / 6f;
            leader[j] = Up * float.Lerp(fork, .88f, t) + axis * (lean * t) +
                Radial(j * 2.36f + bend) * (lean * .28f);
        }
        Tube(mesh, profiles, model, leader, [.104f,.073f,.053f,.045f,.036f,.03f,.023f,.017f,.007f], 10, wood);
        // Buttress flutes end below grade, even on a bank. No free-floating roots.
        for (int i = 0; i < 6; i++)
        {
            var dir = Radial(i * 1.0472f + R(-.29f,.29f));
            Tube(mesh, profiles, model, [Up * R(.043f,.092f) + dir * .032f,
                dir * .10f, dir * R(.13f,.20f) - Up * .094f], [.03f,.032f,.009f], 5, wood);
        }

        for (int i = 0; i < limbs; i++)
        {
            float t = i / (limbs - 1f);
            // Pine boughs occupy whorls at discrete heights. Broadleaves alternate.
            float station = pine ? i / 3 : t * 5.85f;
            int knot = 2 + (int)station;
            var start = leader[knot].Lerp(leader[knot + 1], station % 1);
            float angle = (pine ? i * 2.0944f + (i / 3) * 1.24f : i * 2.39996f) + R(-.27f,.27f);
            var outwards = Radial(angle);
            var side = outwards.Cross(Up);
            float reach = spread * R(.77f,1.06f) * (1 - (pine ? t * .78f : t * t * .81f));
            float rise = pine ? R(.012f,.064f) : R(.105f,.209f) * (1 - t * .79f);
            var tip = start + outwards * reach + Up * rise;
            var elbow = start.Lerp(tip,.47f) + side * R(-.09f,.09f) + Up * (pine ? -.036f : R(-.04f,.065f));
            var wrist = elbow.Lerp(tip,.62f) + side * R(-.056f,.056f) - Up * R(0,.031f);
            float thick = (pine ? .023f : .035f) * (1 - t * .71f);
            Tube(mesh, profiles, model, [start, elbow, wrist, tip],
                [thick,thick * .72f,thick * .45f,.005f], 5, wood);
            for (int j = -2; j <= 2; j++)
            {
                int pair = Math.Abs(j);
                var bud = tip;
                if (j != 0)
                {
                    var crotch = pair == 1 ? wrist : elbow;
                    bud = crotch + side * (Sign(j) * R(.12f,.246f)) + outwards * R(.025f,.173f) +
                        Up * (pine ? R(.018f,.055f) : R(-.035f,.117f));
                    var knuckle = crotch.Lerp(bud,.52f) + outwards * R(-.043f,.043f) - Up * .015f;
                    Tube(mesh, profiles, model, [crotch,knuckle,bud], [.011f,.007f,.002f], 3, wood);
                }
                float light = .71f + .29f * t + R(-.10f,.13f);
                // Fan three shoots from each woody tip. Their bases are sewn to
                // the fork and the end of each spray flexes independently.
                for (int k = 0; k < 3; k++)
                {
                    var aim = outwards.Rotated(Up, j * .83f + k * 2.094f + R(-.54f,.54f));
                    float reachOut = k == 0 ? R(.115f,.222f) : R(.225f,.364f);
                    float climb = k == 0 ? R(.116f,.184f) : R(-.042f,.086f);
                    var ray = aim * reachOut + Up * (climb * (pine ? .67f : 1));
                    var span = aim.Cross(Up).Rotated(ray.Normalized(), R(-.62f,.62f)) * R(.171f,.244f);
                    var mid = bud + ray * .53f + Up * R(.009f,.039f);
                    var end = bud + ray;
                    var normal = (outwards * .64f + aim * .63f + Up * R(.64f,1.45f)).Normalized();
                    float value = light * R(.88f,1.16f);
                    profiles.Spray(model, bud, end, span, green * value);
                    void V(Vector3 centre, float u, float v)
                    {
                        float c = Min(1, value * (.78f + .30f * v));
                        Vertex(mesh, centre + span * (2*u - 1), normal, new Color(c,c,c), 1, v, u, v);
                    }
                    void Strip(Vector3 a, Vector3 b, float u, float v)
                    {
                        V(a,0,u); V(b,0,v); V(b,1,v);
                        V(a,0,u); V(b,1,v); V(a,1,u);
                    }
                    if (k == 0) { Strip(bud,mid,0,.5f); Strip(mid,end,.5f,1); }
                    else Strip(bud,end,0,1);
                }
                if (bloom && rng.Next(3) == 0)
                {
                    var red = new Color(rng.Next(2) == 0 ? "be2532" : "d94350");
                    for (int f = 0; f < 5; f++)
                    {
                        var way = Radial(f * 2.4f);
                        Rosette(mesh, bud + way * .022f + Up * .009f, .027f, red);
                    }
                }
            }
        }
        mesh.Index();
        return mesh.Commit();
    }

    // Share a ring at each bend. Transport its frame to prevent twists and
    // run the bark lengthwise around the entire curve, including steep forks.
    private static void Tube(SurfaceTool mesh, Profiles profiles, int model, Vector3[] points,
        float[] radii, int sides, Color wood)
    {
        var tangent = points[0].DirectionTo(points[1]);
        var right = tangent.Cross(Abs(tangent.X) < .9f ? Vector3.Right : Vector3.Back).Normalized();
        float v = 0;
        var ring = new Vector3[sides + 1];
        for (int j = 0; j < points.Length; j++)
        {
            var previous = ring;
            ring = new Vector3[sides + 1];
            var direction = points[Math.Max(0,j-1)].DirectionTo(points[Math.Min(points.Length-1,j+1)]);
            right = (right - direction * direction.Dot(right)).Normalized();
            for (int i = 0; i <= sides; i++) ring[i] = right.Rotated(direction, Mathf.Tau * i / sides);
            if (j == 0) continue;
            var from = points[j-1];
            var to = points[j];
            float next = v + ((to-from) * new Vector3(3,9,3)).Length() * .55f;
            profiles.Wood(model,from,to,radii[j-1],radii[j],wood);
            void V(int k, bool end)
            {
                var n = end ? ring[k] : previous[k];
                int index = end ? j : j-1;
                var colour = wood.Darkened(.09f * (k % sides % 2) + (index == 0 && sides == 10 ? .25f : 0));
                Vertex(mesh, points[index] + n * radii[index], n, colour, 0, 0, k / (float)sides, end ? next : v);
            }
            for (int i = 0; i < sides; i++)
            {
                V(i,false); V(i,true); V(i+1,false);
                V(i+1,false); V(i,true); V(i+1,true);
            }
            v = next;
        }
    }
}
