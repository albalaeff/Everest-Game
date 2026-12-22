using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

/// <summary>Closed timber screen on the north face of the southeast Durbar pagoda.
/// Original joinery for the game's square building, with no new entrance or stair.</summary>
internal sealed class DurbarScreen(StreetMesh mesh, Vector3 centre, float scale)
{
    // Newar brick, timber lattice and carved strut references only, no image data.
    // https://ntb.gov.np/kathmandu-durbar-square
    // https://whc.unesco.org/en/list/121/
    // Jeena Maharjan, CC BY-SA 4.0, https://commons.wikimedia.org/wiki/File:Kathmandu_Durbar_Square_-_2026.jpg
    // Drdonnayates, CC BY-SA 4.0, https://commons.wikimedia.org/wiki/File:2014.12.09_Kathmandu_16_Durbar_Sq_Shiva-Parvati_temple.jpg
    private static readonly Color Cut = new("a3633e"), Heartwood = new("773d29"),
        Shade = new("301b18"), Stone = new("ac9983"), Brass = new("be8645");

    // Pagoda's first storey starts at y=1.7. Its fifth post is 0.1 off centre.
    // Work in that post's frame, positive depth towards the square (-Z).
    private const float Pitch = 1.17f;
    private Vector3 At(float x, float y, float depth) =>
        centre + new Vector3(-.1f - x, 1.7f + y, -5 - depth) * scale;

    private void Part(float x, float y, float depth, float w, float h, float d, Color tint,
        int range = 1, Finish finish = Finish.Paint) =>
        mesh.Box(At(x, y, depth), new Vector3(w, h, d) * scale, tint, kind: finish, range: range);

    internal void Build()
    {
        // The coping sits entirely on the innermost step. Keep the existing brick
        // behind the outer lights and the dark central panel behind the middle four.
        Part(0, .13f, .22f, 7.72f, .26f, .51f, Stone, 1, Finish.Stone);
        Part(0, .29f, .25f, 7.61f, .105f, .38f, Shade);
        Part(0, .39f, .24f, 7.44f, .12f, .33f, Heartwood);
        Part(0, 1.68f, .24f, 7.48f, .175f, .34f, Wood);
        Part(0, 1.79f, .26f, 7.62f, .068f, .37f, Cut);
        Part(0, 2.09f, .125f, 7.32f, .56f, .28f, Shade);
        Part(0, 2.37f, .14f, 7.46f, .09f, .32f, Heartwood);

        for (int i = -3; i <= 3; i++)
            Post(i * Pitch);
        for (int i = -3; i < 3; i++)
            LatticeBay((i + .5f) * Pitch, i == -1 || i == 0);
        Rosette();
    }

    private void Post(float x)
    {
        Part(x, 1.01f, .23f, .25f, 1.28f, .26f, Wood);
        Part(x, 1.02f, .36f, .096f, 1.1f, .055f, Cut, 2);
        Part(x, .51f, .275f, .3f, .14f, .29f, Heartwood, 2);
        Part(x, 1.506f, .268f, .32f, .18f, .285f, Heartwood, 2);
        Part(x, 1.593f, .263f, .48f, .062f, .31f, Cut, 2);

        // A pair of collars follows the actual incline of the existing roof strut.
        var foot = At(x, 1.87f, .11f);
        var head = At(x, 3.16f, 1.84f);
        for (int i = 0; i < 2; i++)
        {
            float t = .33f + i * .29f;
            mesh.Beam(foot.Lerp(head, t), foot.Lerp(head, t + .065f), .31f * scale, Cut, 2);
        }
    }

    private void LatticeBay(float x, bool middle)
    {
        Part(x, 1.025f, .14f, 1.01f, 1.23f, .16f, Shade);
        Part(x, 2.07f, .27f, .86f, .34f, .073f, Heartwood, 2);
        for (int i = -2; i <= 2; i++)
            Part(x + i * .16f, 2.07f, .31f, .074f, .24f, .044f, Cut, 3);

        // Clip crossing strips at the jambs and rails. The two layers sit at
        // different depths so their intersections stay legible from the side.
        for (int i = -4; i <= 4; i++)
        {
            float offset = .217f * i;
            float a = Mathf.Max(-.48f, -.61f - offset);
            float b = Mathf.Min(.48f, .61f - offset);
            for (int side = -1; side <= 1; side += 2)
            {
                float z = .26f + side * .021f;
                var start = At(x + a, 1.02f + side * (a + offset), z);
                var end = At(x + b, 1.02f + side * (b + offset), z);
                mesh.Beam(start, end, .044f * scale, middle ? Heartwood : Cut, 2);
            }
        }
    }

    private void Rosette()
    {
        // Alternating long and short petals centred on the middle stile.
        Part(0, 1.02f, .395f, .34f, .34f, .09f, Shade, 2);
        Part(0, 1.02f, .45f, .16f, .16f, .056f, Brass, 2);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.Tau / 12;
            float length = i % 2 == 0 ? .548f : .413f;
            Vector3 Point(float radius, float a, float z) =>
                At(Mathf.Cos(a) * radius, 1.02f + Mathf.Sin(a) * radius, z);
            var tip = Point(length, angle, .399f);
            for (int side = -1; side <= 1; side += 2)
            {
                var joint = Point(length * .69f, angle + side * .183f, .423f + side * .012f);
                mesh.Beam(Point(.127f, angle, .413f), joint, .057f * scale, Cut, 2);
                mesh.Beam(joint, tip, .052f * scale, i % 2 == 0 ? Brass : Heartwood, 2);
            }
        }
    }
}
