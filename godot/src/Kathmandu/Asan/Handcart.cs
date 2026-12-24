using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>A thelagada, the handcart that brings Asan its goods: planks over two long poles that run on
/// forward as shafts, on an axle with motorcycle wheels. Its origin is on the ground under the axle, its shafts
/// towards +z, its left at +x, and it stands level on its props.</summary>
internal static class Handcart
{
    internal const float Radius = .31f, Track = .4f;
    /// <summary>Ends of the deck and of the shafts, and half the deck's width.</summary>
    internal const float Tail = -.93f, Nose = .93f, Tip = 1.96f, Half = .42f;

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    internal static List<Node3D> Build(Node3D body, Material surface, int seed)
    {
        void Part(Node3D to, ArrayMesh mesh, float reach) => to.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = surface, VisibilityRangeEnd = reach });
        Part(body, Craft.Piece(400 + seed, c => Frame(c, seed)), 90);
        var wheel = Craft.Piece(410, Wheel);
        var wheels = new List<Node3D>();
        foreach (int s in new[] { 1, -1 })
        {
            var hub = new Node3D { Position = V(s * Track, Radius, 0) };
            body.AddChild(hub);
            Part(hub, wheel, 90);
            wheels.Add(hub);
        }
        return wheels;
    }

    private static void Frame(Craft c, int seed)
    {
        Color old = new("6e4f31"), pole = new("8a6a43"), iron = new("3a3733"), rust = new("5c3a26"), jute = new("b09363");
        Color paint = new(seed % 2 == 0 ? "1f5d74" : "8a2f24"), trim = new("d3a531"), rag = new(seed % 2 == 0 ? "8c2f3a" : "2f4f7a");
        const float bed = Station.Bed, x = Station.Apart;
        // The planks, none quite like its neighbour, worn pale down the middle.
        for (int i = 0; i < 7; i++)
        {
            float w = Half * 2 / 7, at = (i - 3) * w, off = c.R(-.012f, .012f);
            var wood = old.Lerp(new("a08660"), c.R(.1f, .55f));
            c.Beam(V(at, bed - .013f - c.R(0, .003f), Tail + off), V(at, bed - .013f, Nose + off), w - .007f, .026f, wood);
            foreach (float z in new[] { -.8f, 0, .8f }) c.Turn(V(at, bed - .001f, z + .012f), 6, iron, Stuff.Metal, (.006f, 0), (.004f, .002f), (0, .0025f));
        }
        foreach (float z in new[] { -.8f, -.36f, .36f, .8f }) c.Box(0, bed - .051f, z, Half * 2 - .02f, .05f, .07f, old);
        foreach (int s in new[] { -1, 1 })
        {
            // Painted edges with a yellow line, as every cart and truck in the valley has them.
            c.Box(s * (Half + .008f), bed - .032f, 0, .018f, .075f, Nose - Tail + .02f, paint, Stuff.Paint);
            c.Box(s * (Half + .0175f), bed - .012f, 0, .003f, .012f, Nose - Tail, trim, Stuff.Paint);
            // A pole each side, from the tail to the shaft's end.
            Vector3[] line = [V(s * x, .59f, Tail + .03f), V(s * x, .588f, 0), V(s * x, .59f, .7f), V(s * x, .603f, .98f), V(s * x, .64f, 1.26f), V(s * x, Station.Shaft - .008f, 1.5f), V(s * x, Station.Shaft, Station.Tow - Station.Trail), V(s * x, .7f, 1.8f), V(s * x, .706f, Tip)];
            float[] thick = [.033f, .034f, .034f, .033f, .029f, .025f, .0235f, .023f, .021f];
            c.Horn(line, thick, 12, (_, t) => pole.Lerp(new("4b3524"), .5f * Max(0, 1 - Abs(t - .82f) * 9)), Stuff.Timber);
            c.Blob(new(Basis.Identity, line[^1]), V(.021f, .021f, .008f), 10, 5, 0, pole, Stuff.Timber);
            // Rag wound round where the hands are.
            Vector3[] grip = [V(s * x, Station.Shaft - .003f, 1.525f), V(s * x, Station.Shaft - .001f, 1.56f), V(s * x, Station.Shaft, 1.61f), V(s * x, Station.Shaft + .003f, 1.67f), V(s * x, Station.Shaft + .006f, 1.705f)];
            c.Horn(grip, [.0245f, .0295f, .0285f, .0295f, .0245f], 12, (_, t) => rag.Darkened(.25f * Max(0, Sin(t * 60))), Stuff.Cloth);
            // Angle iron from the poles down to the axle, a clamp on it, and the props.
            foreach (int e in new[] { -1, 1 }) c.Beam(V(s * x, .575f, e * .3f), V(s * x, Radius + .01f, e * .025f), .026f, .007f, iron, Stuff.Metal);
            c.Box(s * x, Radius, 0, .05f, .07f, .075f, rust, Stuff.Metal);
            c.Beam(V(s * x, .57f, .8f), V(s * x, 0, .84f), .034f, .034f, rust, Stuff.Metal);
            c.Box(s * x, .007f, .842f, .07f, .014f, .07f, iron, Stuff.Metal);
            c.Beam(V(s * x, .57f, -.82f), V(s * x, .085f, -.86f), .034f, .034f, rust, Stuff.Metal);
            c.Beam(V(s * x, .3f, .82f), V(s * x, .565f, .5f), .02f, .007f, iron, Stuff.Metal);
        }
        c.Turn(new Transform3D(new Basis(Vector3.Back, PI / 2), V(0, Radius, 0)), 12, iron, Stuff.Metal, 0, (.017f, -Track), (.017f, Track));
        c.Beam(V(-x, .59f, 1.03f), V(x, .59f, 1.03f), .034f, .034f, pole);
        c.Beam(V(-x, .25f, .823f), V(x, .25f, .823f), .02f, .02f, rust, Stuff.Metal);
        // A headboard keeps the load off the man in front of it.
        foreach (int s in new[] { -1, 1 }) c.Beam(V(s * .36f, bed - .06f, Nose - .02f), V(s * .37f, bed + .33f, Nose + .015f), .04f, .032f, old);
        for (int i = 0; i < 3; i++) c.Box(new Transform3D(new Basis(Vector3.Right, .09f), V(0, bed + .07f + i * .105f, Nose + .012f + i * .0095f)), V(.8f, .07f, .016f), i == 1 ? paint : old.Lightened(.1f), i == 1 ? Stuff.Paint : Stuff.Timber);
        c.Box(new Transform3D(new Basis(Vector3.Right, .09f), V(0, bed + .175f, Nose + .031f)), V(.66f, .01f, .002f), trim, Stuff.Paint);
        // A coil of rope over one end of it, and a folded sack over the bar.
        for (int k = 0; k < 4; k++)
        {
            var loop = new Vector3[25];
            for (int i = 0; i < 25; i++)
            {
                float a = Tau * i / 24;
                loop[i] = V(.3f + .055f * Sin(a) + .004f * k, bed + .2f + .12f * Cos(a) - .006f * k, Nose + .035f + .012f * k + .012f * Cos(a));
            }
            c.Tube(loop, .0065f, 6, jute.Darkened(.06f * k), Stuff.Jute);
        }
        c.Sheet((u, v) =>
        {
            float a = (v - .5f) * 2, over = .024f + .004f * Sin(u * 19);
            float y = Abs(a) < .18f ? .59f + over * Cos(a / .18f * PI / 2) : .59f - (Abs(a) - .18f) * .27f;
            return V(-.2f + u * .27f, y, 1.03f - Sign(a) * Min(1, Abs(a) / .18f) * over);
        }, 10, 14, new(.27f, .5f), jute, Stuff.Jute);
    }

    // On the axle's line, x across: a worn road tyre, a steel rim, laced spokes and a drum hub.
    private static void Wheel(Craft c)
    {
        Color rubber = new("23211f"), steel = new("8d8b85"), iron = new("3a3733");
        const float tube = .036f, tread = Radius - tube;
        c.Form(44, 12, (a, t) =>
        {
            float b = Tau * t, block = .0025f * (Max(0, -Cos(b)) > .5f && Sin(a * 44) > .2f ? 1 : 0), r = tube + block;
            float out2 = tread - Cos(b) * r * 1.02f;
            return V(Sin(b) * r, Cos(a) * out2, -Sin(a) * out2);
        }, new(1.9f, .23f), (_, t) => rubber.Lerp(new("5f564a"), .35f * Max(0, 1 - Abs(Abs(t - .5f) - .27f) * 9)), Stuff.Paint);
        foreach (int s in new[] { -1, 1 })
        {
            var rim = new Vector3[41];
            for (int i = 0; i < rim.Length; i++) rim[i] = V(s * .015f, Cos(Tau * i / 40), Sin(Tau * i / 40)) * new Vector3(1, tread - tube + .004f, tread - tube + .004f);
            c.Tube(rim, .0085f, 6, steel, Stuff.Metal);
            for (int i = 0; i < 18; i++)
            {
                // Each spoke leaves the flange at a slant and crosses its neighbours.
                float a = Tau * (i + (s > 0 ? .5f : 0)) / 18, b = a + (i % 2 == 0 ? .5f : -.5f);
                Span<Vector3> spoke = [V(s * .032f, Cos(a) * .04f, Sin(a) * .04f), V(s * .006f, Cos(b) * (tread - tube), Sin(b) * (tread - tube))];
                c.Tube(spoke, .0017f, 4, steel, Stuff.Metal);
            }
        }
        c.Turn(new Transform3D(new Basis(Vector3.Back, PI / 2), Vector3.Zero), 16, iron, Stuff.Metal, 0, (0, -.056f), (.017f, -.056f), (.02f, -.04f), (.046f, -.036f), (.046f, -.028f), (.028f, -.024f), (.028f, .024f), (.046f, .028f), (.046f, .036f), (.02f, .04f), (.017f, .056f), (0, .056f));
    }

    // Three short, decaying knocks from an axle and two loose slats.
    // Generated once, pitched on distance travelled. No idle sound loop.
    internal static AudioStreamWav Rattle()
    {
        const int rate = 22050;
        var bytes = new byte[rate / 4];
        var random = new Random(56);
        for (int i = 0; i < bytes.Length / 2; i++)
        {
            float t = (float)i / rate;
            float Knock(float delay, float frequency)
            {
                float age = t - delay;
                if (age < 0) return 0;
                return Mathf.Exp(-age * 76) * (Mathf.Sin(Mathf.Tau * frequency * age) +
                    .33f * Mathf.Sin(Mathf.Tau * frequency * 2.47f * age) + .62f * (random.NextSingle() - .5f));
            }
            short pcm = (short)(11200 * (Knock(0, 256) + .61f * Knock(.019f, 674) + .48f * Knock(.048f, 389)));
            bytes[i * 2] = (byte)pcm;
            bytes[i * 2 + 1] = (byte)(pcm >> 8);
        }
        return new AudioStreamWav { MixRate = rate, Format = AudioStreamWav.FormatEnum.Format16Bits, Data = bytes };
    }
}
