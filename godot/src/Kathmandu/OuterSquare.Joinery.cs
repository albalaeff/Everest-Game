using Godot;

namespace Everest.Kathmandu;

internal sealed partial class OuterSquare
{
    // Build the masonry around each light. The screen sits partway down the
    // reveal, with a second layer of shade behind its actual openings.
    private void Course(float face, float radius, float bottom, float top, float sill, float lintel,
        Opening[] bays, bool gildedCentre = false)
    {
        void Pier(float from, float to, float low, float high)
        {
            if (to > from && high > low)
                Block((from + to) / 2, (low + high) / 2, face - .14f, to - from, high - low, .28f,
                    Brick, 0, Finish.Brick);
        }

        // A single owner for each masonry corner avoids coplanar brick faces.
        float end = face > 0 && Mathf.Abs(Mathf.Sin(yaw)) > .5f ? radius - .28f : radius;
        float start = -end;
        foreach (var bay in bays)
        {
            float a = bay.Centre - bay.Width / 2, b = a + bay.Width;
            Pier(start, a, bottom, top);
            if (bay.Lights > 0) Pier(a, b, bottom, sill);
            Pier(a, b, lintel, top);
            Frame(bay, face, bay.Lights == 0 ? 0 : sill, lintel, gildedCentre && bay.Centre == 0);
            start = b;
        }
        Pier(start, end, bottom, top);
        if (top > 7) return;
        Block(0, top, face + .039f, 2 * end, .156f, .156f, Ebony, 0);
        Block(0, top + .088f, face + .076f, 2 * end, .051f, .132f, Cut);
    }

    private void Frame(Opening bay, float face, float sill, float lintel, bool gilded)
    {
        float x = bay.Centre, w = bay.Width, h = lintel - sill, y = (sill + lintel) / 2;
        bool gate = bay.Lights == 0;
        bool projecting = bay.Lights == 3;
        float z = face + (projecting ? .29f : .042f);
        Color wood = gilded || gate && face > 0 ? Vermilion : Ebony;
        float depth = projecting ? .68f : .32f;
        if (!gate)
        {
            Block(x, y, face - .242f, w, h, .052f, Shadow, 0);
            Block(x, sill, face + .066f, w + .26f, .177f, depth + .14f, wood, 0);
            Block(x, sill + .084f, z + .119f, w + .31f, .049f, .174f, Cut);
        }
        Block(x, lintel, face + .063f, w + .32f, .151f, depth + .12f, wood, 0);
        Block(x, lintel + .085f, z + .115f, w + .47f, .058f, .206f, Cut);
        foreach (int side in Both)
        {
            float jamb = x + side * (w / 2 - .035f);
            Block(jamb, y, face + .04f, .156f, h, depth, wood, 0);
            Block(jamb, y, z + .158f, .066f, h, .09f, Cut);
            Block(jamb, lintel - .13f, z + .144f, .224f, .174f, .143f, wood);
            if (gate)
            {
                Block(jamb + side * .14f, y, z + .067f, .12f, h, .176f, wood);
                continue;
            }
            if (projecting)
                mesh.Beam(At(jamb, sill - .34f, face), At(jamb, sill - .05f, z + .076f), .121f, Sal, 1);
        }

        if (gate)
        {
            Crest(x, lintel + .11f, z + .188f, 1.62f, .51f, wood);
            return;
        }

        float spacing = (w - .07f) / bay.Lights;
        for (int j = 0; j < bay.Lights; j++)
        {
            float u = x + (j - (bay.Lights - 1) / 2f) * spacing;
            bool gold = gilded && j == 1;
            if (j > 0)
                Block(u - spacing / 2, y, face + .053f, .128f, h, depth, gold ? Brass : wood, 0);
            if (projecting)
            {
                var outline = gold ? Brass : Cut;
                foreach (int side in Both)
                {
                    Block(u + side * (spacing / 2 - .09f), y - .057f, z + .114f, .077f, h - .11f, .123f, outline);
                    mesh.Beam(At(u + side * (spacing / 2 - .093f), lintel - .36f, z + .114f),
                        At(u + side * .18f, lintel - .056f, z + .114f), .096f, outline, 1);
                }
                Block(u, sill - .174f, z, .24f, .21f, .228f, wood);
            }
            if (sill < 1)
            {
                // Closed leaves below the screened transom. No usable inner door.
                foreach (int side in Both)
                    Block(u + side * spacing * .25f, sill + h * .33f, face - .091f,
                        spacing * .49f, h * .66f, .132f, Dark);
                Block(u, sill + h * .64f, face - .036f, spacing, .085f, .21f, Cut);
                Screen(u, sill + h * .82f, face - .077f, spacing - .095f, h * .36f);
            }
            else Screen(u, y, projecting ? z - .133f : face - .077f, spacing - .095f, h - .062f);
        }
        if (!projecting && w > 1)
            Crest(x, lintel + .093f, z + .129f, w * .82f, .286f, wood);
    }

    // Simplify the relief to the photographed outline of the carved head.
    private void Crest(float x, float y, float z, float w, float h, Color paint)
    {
        for (int i = -4; i < 4; i++)
        {
            float u = i * .25f, v = u + .25f;
            float a = (1 - u * u) * h, b = (1 - v * v) * h;
            Block(x + (u + v) * w / 4, y + (a + b) / 4, z, w / 8, (a + b) / 2, .089f, paint);
            mesh.Beam(At(x + u * w / 2, y + a, z + .06f), At(x + v * w / 2, y + b, z + .06f),
                .065f, Cut, 1);
        }
        Block(x, y + h, z + .066f, .094f, .158f, .104f, Dark);
    }

    // Intersect both sets of diagonals with the aperture before instancing.
    private void Screen(float x, float y, float z, float w, float h)
    {
        float extent = (w + h) / 2;
        int n = Mathf.CeilToInt(extent / .195f);
        for (int i = 1 - n; i < n; i++)
        {
            float offset = extent * i / n;
            float a = Mathf.Max(-w / 2, -h / 2 - offset);
            float b = Mathf.Min(w / 2, h / 2 - offset);
            foreach (int s in Both)
                mesh.Beam(At(x + a, y + s * (a + offset), z + s * .017f),
                    At(x + b, y + s * (b + offset), z + s * .017f), .035f, Cut, 1);
        }
    }
}
