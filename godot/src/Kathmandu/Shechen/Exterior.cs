using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

/// <summary>The red assembly hall seen from the Four Kings passage. Local zero
/// is at the middle of the inner face of the main doorway, on the floor.</summary>
internal sealed class Exterior : ExteriorCraft
{
    internal Exterior(Node3D root, Texture2D grain, Texture2D repousse) : base(root, grain, repousse)
    {
        Envelope();
        Porch();
        Parapets();
        Finish();
        // Shechen has its own gilded group above the three central lights.
        // Use the shipped casting, keeping the group on Guru Lhakhang untouched.
        var source = GD.Load<PackedScene>("res://boudha/Stupa.glb").Instantiate();
        var gilding = new StandardMaterial3D { AlbedoColor = Sun, Metallic = .73f, Roughness = .31f };
        for (int lod = 0; lod < 3; lod++)
        {
            var cast = source.GetNode<MeshInstance3D>($"Dharma_{lod}");
            var group = new MeshInstance3D { Name = $"ShechenGilding{lod}", Mesh = cast.Mesh,
                MaterialOverride = gilding, Position = new(0, 13.2f, 1.4f), Scale = Vector3.One * 1.18f };
            root.AddChild(Shrine.Kit.Ranged(group, [29, 72, 190], lod));
        }
        source.Free();
    }

    private void Envelope()
    {
        // The upper openings borrow daylight across the ledges over the side aisles.
        // Their centre lines meet the outer lights. No wall runs behind a glazed bay.
        foreach (int s in new[] { -1, 1 })
        {
            Frame = new(new Basis(Vector3.Up, s * PI / 2), new(13 * s, 0, -11));
            float[] centres = s > 0 ? [-8, -3, 2, 7] : [-7, -2, 3, 8];
            Range(11, 0, 5, 1.25f, 3.9f, 2.7f, centres, false);
            Range(11, 5, 12, 6, 8.4f, 2.7f, centres, false);
            Solid(new(0, 6, .275f), new(22, 12, .55f));
            Frame = new(Frame.Basis, new(7 * s, 0, -11));
            Range(8.5f, 5, 9.62f, 6, 8.4f, 2.7f, s > 0 ? centres[1..] : centres[..3], true, s * 2.5f);
        }
        Frame = new(Basis.Identity, new(0, 0, -5));
        Range(7.55f, 5, 9.62f, 6, 8.4f, 3.3f, [-4.5f, 0, 4.5f], true);
        Frame = Transform3D.Identity;
        Range(13.55f, 0, 5, 1.25f, 3.9f, 2.7f, [-9.3f, 9.3f], false, door: true);
        Range(13.55f, 5, 12, 7.52f, 9.92f, 2.7f, [-9.3f, 9.3f], false, bay: true);
        foreach (int s in new[] { -1, 1 }) Solid(new(s * 7.575f, 6, .275f), new(11.95f, 12, .55f));
        Solid(new(0, 4.3f, .275f), new(3.2f, 1.4f, .55f));
        Box(new(0, 6, -22.275f), new(27.1f, 12, .55f), Red, Skin.Lime);
        Solid(new(0, 6, -22.275f), new(27.1f, 12, .55f));
        Box(new(0, 11.09f, -11), new(26, 1.82f, 22), Ox);
        Box(new(0, 9.902f, -13.5f), new(15.1f, .564f, 17), Ox);
        foreach (int s in new[] { -1, 1 })
            Box(new(10 * s, 5.162f, -13.5f), new(6, .084f, 17), Beam);
        Box(new(0, 5.162f, -2.5f), new(26, .084f, 5), Beam);
        Box(new(0, 12.1f, -11), new(27.4f, .21f, 23.5f), Beam);

        // The central row projects ahead of the main wall over the portico.
        Frame = new(Basis.Identity, new(0, 0, 2.86f));
        Range(5.7f, 6.8f, 11.6f, 7.82f, 10.1f, 3.3f, [-3.7f, 0, 3.7f], false);
        Frame = Transform3D.Identity;
        foreach (int s in new[] { -1, 1 })
            Box(new(5.56f * s, 9.19f, 1.49f), new(.28f, 4.83f, 2.746f), Ox);
        Box(new(0, 6.693f, 1.936f), new(11.4f, .29f, 3.1f), Beam);
        Box(new(0, 10.85f, 1.936f), new(11.4f, 1.34f, 3.14f), Beam);
        Box(new(0, 11.875f, 1.85f), new(11.4f, .65f, 3.24f), Ox);
        Box(new(0, 5.955f, .86f), new(11.4f, 1.91f, .64f), Red);
        // Close the underside of the projecting gallery and the returns behind its eaves.
        Box(new(0, 7.293f, 1.942f), new(11.28f, .465f, 2.12f), Beam);
    }

    private void Range(float half, float bottom, float top, float sill, float head, float opening,
        float[] centres, bool inner, float shift = 0, bool door = false, bool bay = false)
    {
        void Infill(float a, float b, float low, float high)
        {
            if (b - a < .001f || high - low < .001f) return;
            Box(new((a + b) / 2, (low + high) / 2, .275f), new(b - a, high - low, .55f),
                inner ? Ox : Red, Skin.Lime);
        }
        float edge = shift - half;
        foreach (float centre in centres)
        {
            float a = centre - opening * .5f, b = centre + opening * .5f;
            if (door && centre > 0)
            {
                Infill(edge, -1.6f, bottom, top);
                Infill(1.6f, a, bottom, top);
                Infill(-1.6f, 1.6f, 3.6f, top);
            }
            else if (bay && centre > 0)
            {
                Infill(edge, -5.7f, bottom, top);
                Infill(5.7f, a, bottom, top);
                Infill(-5.7f, 5.7f, bottom, 6.8f);
            }
            else Infill(edge, a, bottom, top);
            Infill(a, b, bottom, sill);
            Infill(a, b, head, top);
            Window(centre, (head + sill) / 2, opening, head - sill, inner);
            edge = b;
        }
        Infill(edge, shift + half, bottom, top);
    }

    private void Window(float x, float y, float w, float h, bool inner)
    {
        const float depth = .315f;
        Box(new(x, y, depth), new(w, h, .018f), new("6997ac"), Skin.Glass, 72);
        for (int col = 0; col <= 3; col++)
        {
            float mid = x + w * (col / 3f - .5f);
            Box(new(mid, y, depth), new(.123f, h, .16f), Pine);
            Box(new(mid, y, depth + .094f), new(.078f, h, .03f), Sun, Skin.Incised, 72);
            if (col == 3 || inner) continue;
            for (int row = -1; row <= 1; row += 2)
            {
                float u = mid + w / 6, v = y + row * h / 4;
                foreach (int s in new[] { -1, 1 })
                {
                    Box(new(u + s * (w / 6 - .097f), v, .412f), new(.077f, h / 2 - .09f, .103f), Red, Skin.Wood, 72);
                    Box(new(u, v + s * (h / 4 - .112f), .412f), new(w / 3 - .14f, .06f, .116f), Cream, Skin.Wood, 72);
                    Box(new(u + s * (w / 6 - .15f), v, .42f), new(.035f, h / 2 - .264f, .05f), Blue, Skin.Wood, 40);
                    Box(new(u, v + s * (h / 4 - .152f), .421f), new(w / 3 - .25f, .03f, .059f), Jade, Skin.Wood, 40);
                }
            }
        }
        for (int i = -1; i <= 1; i++)
        {
            Box(new(x, y + i * h / 2, depth), new(w, .105f, .171f), Ox);
            Box(new(x, y + i * h / 2, depth + .11f), new(w, .05f, .06f), Sun, Skin.Incised, 72);
        }
        if (inner) return;
        bool group = w > 3;
        float surround = group ? .175f : .3f;
        foreach (int s in new[] { -1, 1 })
        {
            Box(new(x + s * (w + surround) * .5f, y, .56f), new(surround, h + .6f, .13f), Ink);
            Box(new(x + s * (w / 2 + .046f), y, .625f), new(.075f, h + .35f, .117f), Milk);
            Box(new(x + s * (w / 2 + .134f), y, .627f), new(.06f, h + .35f, .089f), Jade);
        }
        Box(new(x, y - h / 2 - .14f, .581f), new(w + 2 * surround, .3f, .17f), Ink);
        Box(new(x, y - h / 2 - .036f, .65f), new(w + .24f, .087f, .14f), Cream);
        Box(new(x, y + h / 2 + .249f, .627f), new(w + (group ? .35f : .51f), .47f, .42f), Blue);
        if (!group || x == 0)
        {
            Cornice(x, y + h / 2 + .61f, .781f, group ? 11.28f : w + .81f, group ? 45 : 15);
            Cornice(x, y + h / 2 + .94f, .89f, group ? 11.56f : w + 1.13f, group ? 54 : 18);
        }
        for (int i = -4; i <= 4; i++)
            Flower(new(x + i * w / 9, y + h / 2 + .21f, .843f), .144f, i % 2 == 0 ? Red : Jade);
    }

    private void Porch()
    {
        foreach (int s in new[] { -1, 1 })
        {
            Column(s * 1.7f, 4.3f, 6.25f, false);
            Column(s * 5.1f, 4.3f, 6.25f, false);
            // Open leaves turn back against the front wall, outside the passage.
            Box(new(2.4f * s, 1.795f, .75f), new(1.6f, 3.59f, .14f), Beam);
            Solid(new(2.4f * s, 1.8f, .72f), new(1.6f, 3.6f, .34f));
            for (int i = 0; i < 3; i++)
            {
                float y = .61f + i * 1.164f;
                Box(new(2.4f * s, y, .834f), new(1.33f, 1.025f, .052f), Ox);
                Box(new(2.4f * s, y, .86f), new(1.12f, .841f, .06f), Red);
                Flower(new(2.4f * s, y, .918f), .196f, Sun);
            }
            for (int k = 0; k < 2; k++)
            {
                float x = (k == 0 ? 1.72f : 3.3f) * s;
                Box(new(x, 1.82f, .62f), new(.24f, 3.64f, .22f), Jade);
                Box(new(x, 1.82f, .747f), new(.158f, 3.64f, .045f), Sun, Skin.Incised);
            }
            // The divided maroon hangings stay gathered above the clear head height.
            // Back the hem with three stepped strips for the shoulder camera.
            for (int j = 0; j < 3; j++)
            {
                float low = 3.076f + .278f * j * j / 9;
                Solid(new(s * (.45f + j * .48f), (3.78f + low) * .5f, .917f),
                    new(.48f, 3.78f - low, .185f));
            }
            for (int j = 0; j < 112; j++)
            {
                float f = (j + .5f) / 112, z = .917f + .041f * Sin(j * .35f), x = s * (.21f + f * 1.44f);
                float h = .665f - .278f * f * f;
                Box(new(x, 3.78f - h * .5f, z), new(.0136f, h, .057f), new("823145"));
                Box(new(x, 3.78f - h, z), new(.0136f, .077f, .061f), Cream);
                Box(new(x, 3.95f - h, z), new(.0136f, .164f, .061f), Sun);
            }
        }
        Box(new(0, 3.827f, .773f), new(6.96f, .45f, .49f), Ink);
        Solid(new(0, 4.408f, .827f), new(6.96f, 1.61f, .55f));
        for (int k = -6; k <= 6; k++)
        {
            float x = k * .48f;
            Box(new(x, 4.27f, .742f), new(.47f, .51f, .465f), k % 2 == 0 ? Jade : Ox);
            Flower(new(x, 4.27f, .98f), .192f, Sun);
        }
        Cornice(0, 4.7f, .956f, 7.3f, 32);
        Cornice(0, 5.06f, 1.06f, 7.8f, 39);
        Box(new(0, 6.39f, 2.55f), new(13.42f, .36f, 4.41f), Beam);
        Solid(new(0, 6.39f, 2.55f), new(13.42f, .36f, 4.41f));
        for (int i = -13; i <= 13; i++)
            Box(new(i * .48f, 6.14f, 2.48f), new(.18f, .146f, 3.94f), Ox);
        for (int i = 0; i < 3; i++) Cornice(0, 6.25f + .307f * i, 4.68f + i * .21f, 13.6f + i * .86f, 58);
        Eave(6.91f, 5.255f, 15.6f, 4.8f, .88f);
        for (int i = -5; i <= 5; i++)
        {
            Rod(new(i * 1.105f, 7.1f, 4.13f), new(i * 1.105f, 7.91f, 4.13f), .051f, Sun, Skin.Leaf, 72);
            Bud(new(i * 1.105f, 7.946f, 4.13f), new(.16f, .26f, .16f), Sun, Skin.Leaf, 72);
        }
        foreach (float y in new[] { 7.42f, 7.8f }) Box(new(0, y, 4.13f), new(11.1f, .081f, .09f), Sun, Skin.Leaf);
    }

    private void Eave(float height, float front, float width, float depth, float rise)
    {
        // A rising sweep only at the tips. Each segment carries a standing seam.
        int n = (int)(width * 5);
        float Step(float t) => .47f * Pow(Abs(t * 2 - 1), 10);
        for (int i = 0; i < n; i++)
        {
            float f = (i + .5f) / n, x = (f - .5f) * width, y = height + Step(f);
            float pitch = Atan2(rise, depth);
            Box(new(x, y + rise / 2, front - depth / 2), new(width / n + .006f, .14f, Sqrt(depth * depth + rise * rise)),
                i % 2 == 0 ? Sun : new("eab048"), Skin.Leaf, 155, 0, pitch);
            Rod(new(x, y + .089f, front), new(x, y + .089f + rise, front - depth), .043f, Sun, Skin.Leaf, 72);
            Bud(new(x, y, front), new(width / n, .193f, .17f), Sun, Skin.Leaf, 72);
        }
    }

    private void Parapets()
    {
        Cornice(0, 11.38f, 3.952f, 12.86f, 53);
        Eave(11.36f, 4.02f, 13.72f, 3.54f, .98f);
        Box(new(0, 12.43f, 1.4f), new(11.38f, 1.4f, .45f), Blue);
        Box(new(0, 13.12f, 1.4f), new(11.52f, .165f, .58f), Sun, Skin.Leaf);
        for (int i = -3; i <= 3; i++) Flower(new(i * 1.53f, 12.729f, 1.66f), .345f, Sun);
        foreach (int s in new[] { -1, 1 })
        {
            Cornice(s * 9.58f, 11.82f, .7f, 8.2f, 25);
            Rod(new(s * 12.94f, 12.1f, .03f), new(s * 12.94f, 14.46f, .03f), .263f, Sun, Skin.Leaf, 155);
            for (int i = 0; i < 5; i++)
                Bud(new(s * 12.94f, 12.22f + i * .536f, .03f), new(.67f, .16f, .67f), Sun, Skin.Leaf, 72);
            Frame = new(new Basis(Vector3.Up, s * PI / 2), new(13.721f * s, 0, -11));
            Cornice(0, 11.82f, 0, 23.5f, 72);
            Frame = Transform3D.Identity;
        }
        // Only the outer shell of the upper storeys is known.
        Box(new(0, 13.52f, -8.02f), new(14.44f, 2.78f, 16.11f), Cream, Skin.Lime);
        foreach (int s in new[] { -1, 1 })
        {
            Frame = new(Basis.Identity, new(0, 0, -.108f));
            Box(new(s * 4.16f, 13.289f, .177f), new(3.23f, 1.912f, .24f), Ink);
            foreach (int edge in new[] { -1, 1 })
                Box(new(s * 4.16f + 1.427f * edge, 13.289f, .391f), new(.213f, 1.912f, .34f), Ink);
            Window(s * 4.16f, 13.3f, 2.59f, 1.36f, false);
            Frame = Transform3D.Identity;
        }
        Box(new(0, 14.95f, -8.03f), new(16.28f, .26f, 17.63f), Beam);
        Cornice(0, 14.85f, .916f, 16.56f, 59);
        Box(new(0, 15.426f, -.045f), new(13.55f, .78f, .39f), Blue);
        for (int i = -3; i <= 3; i++)
            Box(new(i * 1.94f, 15.435f, .157f), new(.48f, .48f, .07f), Sun, Skin.Incised, 72, PI / 4);
        Box(new(0, 15.86f, -.046f), new(13.67f, .13f, .47f), Sun, Skin.Leaf);
        Box(new(0, 15.97f, -7.536f), new(7.7f, 1.83f, 7.91f), Ox);
        Box(new(0, 16.942f, -7.73f), new(9.12f, .16f, 9.22f), Beam);
        Box(new(0, 17.189f, -7.73f), new(8.76f, .46f, 7.83f), Ox);
        Box(new(0, 17.64f, -7.73f), new(8.52f, .444f, 4.01f), Ox);
        Cornice(0, 16.717f, -3.5f, 8.7f, 32);
        Eave(16.96f, -2.73f, 9.8f, 5, 1.11f);
        Frame = new(new Basis(Vector3.Up, PI), new(0, 0, -15.46f));
        Eave(16.96f, -2.73f, 9.8f, 5, 1.11f);
        Frame = Transform3D.Identity;
        Rod(new(0, 17.91f, -7.73f), new(0, 20.55f, -7.73f), .108f, Sun, Skin.Leaf, 155);
        for (int i = 0; i < 9; i++)
        {
            float w = i < 3 ? 1.16f - i * .146f : .98f - i * .088f;
            Bud(new(0, 18.13f + i * .252f, -7.73f), new(w, .45f, w), Sun, Skin.Leaf, 155);
        }
    }
}
