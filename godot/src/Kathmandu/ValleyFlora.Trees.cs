using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class ValleyFlora
{
    // A unit crown radius and unit tree height. Keep the foot on the collider's
    // centreline, then let the leader wander above the first forks.
    private static ArrayMesh Grow(TreeSpecies species, int model, Profiles profiles, out ArrayMesh close)
    {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        using var sprays = new SurfaceTool();
        sprays.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new Random(1807 + model * 991);
        float R(float a, float b) => float.Lerp(a, b, rng.NextSingle());
        bool pine = species == TreeSpecies.Chir, bloom = species == TreeSpecies.Rhododendron;
        var (limbs, fork, spread, timber, leaf) = species switch
        {
            TreeSpecies.Pipal => (16, .32f, .74f, "867b6a", "648341"),
            TreeSpecies.Alder => (15, .31f, .54f, "827467", "6c914e"),
            TreeSpecies.Schima => (16, .35f, .61f, "796654", "507439"),
            TreeSpecies.Chir => (18, .49f, .65f, "81533c", "52753d"),
            TreeSpecies.Oak => (17, .27f, .72f, "725f50", "59733c"),
            _ => (14, .26f, .58f, "805e4b", "416542")
        };
        bool spreading = species is TreeSpecies.Pipal or TreeSpecies.Oak;
        bool open = model % 2 == 0;
        float aspect = species switch
        {
            TreeSpecies.Chir => 4.3f, TreeSpecies.Alder => 3.55f, TreeSpecies.Schima => 2.87f, _ => 2.24f
        };
        var wood = new Color(timber);
        var green = new Color(leaf);
        var leaves = new Leaves(model,species,aspect);
        float lean = pine ? .045f : R(.11f,.22f);
        float bend = R(0,Mathf.Tau);
        var axis = Radial(bend);
        fork += open ? -.035f : .029f;
        float spire = spreading ? (open ? .73f : .79f) : pine ? .91f : .82f;
        var leader = new Vector3[11];
        leader[0] = -Up * .085f;
        leader[1] = Up * .026f;
        leader[2] = Up * .09f - axis * .006f;
        leader[3] = Up * (.61f * fork) + axis * .012f;
        leader[4] = Up * fork + axis.Rotated(Up, .81f) * (pine ? .013f : .035f);
        for (int j = 5; j <= 10; j++)
        {
            float t = (j - 4) / 6f;
            leader[j] = Up * float.Lerp(fork, spire, t) + axis * (lean * t) +
                Radial(j * 1.49f + bend) * (lean * .29f);
        }
        Tube(mesh, profiles, model, leader, [.102f,.071f,.058f,.054f,.049f,.043f,.035f,.028f,.021f,.014f,.004f], 10, wood);
        // Buttress flutes end below grade, even on a bank. No free-floating roots.
        for (int i = 0; i < 6; i++)
        {
            var dir = Radial(i * 1.0472f + R(-.29f,.29f));
            Tube(mesh, profiles, model, [Up * R(.027f,.066f) + dir * .036f,
                dir * R(.086f,.115f), dir * R(.16f,.23f) - Up * .078f], [.024f,.027f,.006f], 4, wood);
        }

        // Several unequal secondary leaders carry the lower boughs of broadleaf
        // trees. The oldest ones fork low, turn upwards and divide again.
        int forks = pine ? 0 : spreading ? 4 : 3;
        var shoulders = new (Vector3 Joint, Vector3 End, float Angle)[forks];
        for (int i = 0; i < forks; i++)
        {
            var start = leader[4+i];
            float angle = bend + i * 2.39996f + R(-.37f,.37f);
            var dir = Radial(angle);
            var joint = start + dir * R(.135f,.25f) + Up * R(.043f,.105f);
            var lift = dir.Rotated(Up,R(-.65f,.65f)) * R(.08f,.22f) + Up * R(.06f,.18f);
            var end = joint + lift;
            shoulders[i] = (joint,end,angle);
            float baseRadius = (spreading ? .039f : .03f) * (1-.13f*i);
            Tube(mesh,profiles,model,[start,start.Lerp(joint,.48f) - Up * .014f,joint,
                joint + lift * .53f + dir * .044f,end],
                [baseRadius,baseRadius*.87f,baseRadius*.69f,baseRadius*.54f,baseRadius*.41f],7,wood);
        }
        for (int i = 0; i < limbs; i++)
        {
            float t = i / (limbs - 1f);
            bool lateral = i < forks * 3;
            // Pine boughs occupy whorls at discrete heights. Broadleaves alternate.
            float station = pine ? i / 3 + R(0,.33f) : t * 5.85f;
            int knot = 4 + (int)station;
            var start = leader[knot].Lerp(leader[knot + 1], station % 1);
            float angle = (pine ? i * 2.0944f + (i / 3) * 1.24f : i * 2.39996f) + R(-.27f,.27f);
            if (lateral)
            {
                var shoulder = shoulders[i % forks];
                int order = i / forks;
                start = order == 0 ? shoulder.Joint : shoulder.End;
                angle = shoulder.Angle + (order == 0 ? R(-1.34f,-.64f) :
                    order == 1 ? R(.53f,1.13f) : R(-.46f,.29f));
            }
            var outwards = Radial(angle);
            var side = outwards.Cross(Up);
            // Pipal and oak develop wide shoulders with several competing leaders.
            // Young chir keeps a spire, older chir carries irregular tiers high up.
            float profile = spreading ? .85f + .18f * Sin(t * PI) - .54f * t * t * t :
                pine ? 1 - (open ? .48f : .82f) * t : .77f + .27f * Sin(t * PI) - .65f * t * t;
            float reach = spread * R(.72f,1.16f) * profile;
            float rise = pine ? R(-.023f,.062f) : spreading ? R(.118f,.268f) * (1 - t * .54f) :
                R(.087f,.178f) * (1 - t * .67f);
            if (lateral)
            {
                reach *= i < forks ? .81f : .57f;
                rise = i < forks ? R(-.02f,.12f) : R(.025f,.14f);
            }
            var tip = start + outwards * reach + Up * rise;
            var elbow = start.Lerp(tip,.47f) + side * R(-.09f,.09f) + Up * (pine ? -.036f : R(-.04f,.065f));
            var wrist = elbow.Lerp(tip,.62f) + side * R(-.056f,.056f) - Up * R(0,.031f);
            float thick = (pine ? .017f : .019f) * (1 - t * .68f);
            Tube(mesh, profiles, model, [start, elbow, wrist, tip],
                [thick,thick * .66f,thick * .37f,.002f], 5, wood);
            for (int j = -2; j <= 2; j++)
            {
                int pair = Math.Abs(j);
                var bud = tip;
                if (j != 0)
                {
                    var crotch = pair == 1 ? wrist : elbow;
                    bud = crotch + side * (Sign(j) * R(.12f,.28f)) + outwards * R(.041f,.188f) +
                        Up * (pine ? R(-.009f,.04f) : R(-.021f,.098f));
                    var knuckle = crotch.Lerp(bud,.52f) + outwards * R(-.043f,.043f) - Up * .015f;
                    Tube(mesh, profiles, model, [crotch,knuckle,bud], [.008f,.0045f,.0017f], 3, wood);
                }
                float light = .88f + .12f * t + R(-.09f,.13f);
                // Fold the two wings of each spray around the woody rachis.
                // Work in approximate metres so tall trees keep slender leaves.
                for (int k = 0; k < 3; k++)
                {
                    var aim = outwards.Rotated(Up, j * .63f + k * 2.094f + R(-.65f,.65f));
                    float pitch = k == 0 ? R(.71f,1.27f) : R(-.52f,.67f);
                    float length = R(.32f,.45f) * (bloom ? 1.18f : 1);
                    var direction = aim * Cos(pitch) + Up * Sin(pitch);
                    var width = aim.Cross(Up).Rotated(direction, R(-.86f,.86f));
                    var local = new Vector3(1, 1 / aspect, 1);
                    var ray = length * direction * local;
                    var span = width * (length * R(.39f,.54f)) * local;
                    var droop = direction.Cross(width) * (length * R(.09f,.24f)) * local;
                    var end = bud + ray;
                    var normal = (outwards * .65f + aim * .53f + Up * R(1.12f,2.26f)).Normalized();
                    float value = light * R(.87f,1.13f);
                    profiles.Spray(model, bud, end, span, green * value);
                    leaves.Shoot(bud,direction,width,length,green * value,normal);
                    bool flip = rng.Next(2) == 0;
                    void V(int wing, float v)
                    {
                        var offset = span * wing + droop * Abs(wing);
                        var n = (normal + width * (.29f * wing)).Normalized();
                        float c = Min(1, value * (.82f + .24f * v));
                        float u = .5f + (flip ? -.5f : .5f) * wing;
                        Vertex(sprays, bud + ray * v + offset, n, new Color(c,c,c), 1, v, u, v);
                    }
                    for (int w = -1; w < 1; w++)
                    {
                        V(w,0); V(w,1); V(w+1,1);
                        V(w,0); V(w+1,1); V(w+1,0);
                    }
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
        close = mesh.Commit();
        leaves.AddTo(close);
        sprays.Index();
        sprays.AppendFrom(close,0,Transform3D.Identity);
        return sprays.Commit();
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
                var colour = wood.Darkened(.05f * (k % sides % 2) + (index == 0 && sides == 10 ? .29f : 0));
                var radial = n with { Y = n.Y * .39f };
                Vertex(mesh, points[index] + radial * radii[index], n, colour, 0, 0, k / (float)sides, end ? next : v);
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
