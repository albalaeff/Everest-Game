using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

/// <summary>Khumbu Alpine's three street bays and two lane returns. Coordinates are
/// relative to the existing door with +Z towards the street. The shop owns all walls.</summary>
internal sealed class ThamelBlock(StreetMesh mesh, Shop shop)
{
    private static readonly Color Enamel = new("205254"), Brass = new("bf8750"),
        Canvas = new("ce8b40"), Zinc = new("697876"), Clay = new("b97254");

    private Vector3 At(float x, float y, float z) =>
        shop.Door + new Vector3(x, y, z).Rotated(Vector3.Up, shop.Yaw);

    private void Panel(float x, float y, float z, float w, float h, float d, Color paint,
        Finish finish = Finish.Paint, int range = 1) =>
        mesh.Box(At(x, y, z), new(w, h, d), paint, shop.Yaw, finish, range);

    internal void Build()
    {
        Fascia();
        Awnings();
        Display(-2.95f, true);
        Display(2.95f, false);
        UpperFloors();
        Lane(-1);
        Lane(1);
    }

    private void Fascia()
    {
        // Keep the map name on the high fascia. Put a second, smaller legend on the
        // leading edge of the porch where the high board falls out of view.
        Panel(0, 3.25f, .48f, 5.32f, 1.02f, .11f, Brass);
        Panel(0, 3.25f, .54f, 5.22f, .93f, .05f, Enamel);
        mesh.Sign(At(0, 3.25f, .58f), shop.Yaw, shop.Name.ToUpperInvariant(), .50f, White, 73);
        mesh.Sign(At(3.62f, 3.26f, .462f), shop.Yaw, "खुम्बु अल्पाइन", .28f, White);
        // Two ridges picked out in cream and ochre on the red fascia.
        mesh.Beam(At(-4.39f, 3.05f, .455f), At(-3.9f, 3.55f, .455f), .045f, White, 1, .075f);
        mesh.Beam(At(-3.9f, 3.55f, .455f), At(-3.28f, 2.98f, .455f), .045f, White, 1, .075f);
        mesh.Beam(At(-3.62f, 3.25f, .467f), At(-3.34f, 3.46f, .467f), .061f, Gold, 1, .07f);
        mesh.Beam(At(-3.34f, 3.46f, .467f), At(-2.94f, 3.04f, .467f), .061f, Gold, 1, .07f);

        const float hanger = -4.46f;
        Panel(hanger, 3.96f, .81f, .064f, .065f, 1.36f, Ink);
        Panel(hanger, 3.79f, 1.04f, .045f, .36f, .045f, Ink);
        Panel(hanger, 3.32f, 1.04f, .103f, .70f, .88f, Brass);
        Panel(hanger, 3.32f, 1.04f, .12f, .62f, .81f, Enamel);
        foreach (int side in new[] { -1, 1 })
            mesh.Sign(At(hanger + side * .073f, 3.32f, 1.04f), shop.Yaw + side * Mathf.Pi / 2,
                "ठमेल", .295f, White, 42);
    }

    private void Awnings()
    {
        // A bowed cloth hood over the tools, a shallow metal porch above the door
        // and a shorter sloping awning above the rescue display.
        void Fold(float x, float width, float y, float z, float endY, float endZ, Color cloth) =>
            mesh.Beam(At(x, y, z), At(x, endY, endZ), width, cloth, 1, .048f);

        Fold(-3.02f, 3.10f, 2.68f, .42f, 2.62f, .88f, Enamel);
        Fold(-3.02f, 3.10f, 2.62f, .88f, 2.47f, 1.17f, Enamel);
        Fold(-3.02f, 3.10f, 2.47f, 1.17f, 2.29f, 1.29f, Enamel);
        Panel(-3.02f, 2.26f, 1.29f, 3.10f, .11f, .054f, Enamel);
        Panel(-3.02f, 2.22f, 1.32f, 3.11f, .028f, .023f, White, range: 2);

        Fold(0, 2.82f, 2.72f, .42f, 2.66f, 1.43f, Zinc);
        Panel(0, 2.54f, 1.43f, 2.84f, .29f, .08f, Enamel);
        Panel(0, 2.41f, 1.481f, 2.85f, .036f, .032f, Brass);
        mesh.Sign(At(0, 2.555f, 1.49f), shop.Yaw, "आरोहण सामग्री", .16f, White, 28);

        Fold(2.92f, 2.91f, 2.71f, .43f, 2.48f, 1.03f, Canvas);
        Panel(2.92f, 2.42f, 1.03f, 2.91f, .15f, .05f, Canvas);
        Panel(2.92f, 2.365f, 1.06f, 2.92f, .031f, .025f, Red, range: 2);
        foreach (int side in new[] { -1, 1 })
        {
            float left = -3.02f + side * 1.44f, right = 2.92f + side * 1.35f;
            mesh.Beam(At(left, 2.23f, .08f), At(left, 2.26f, 1.29f), .035f, Zinc);
            mesh.Beam(At(right, 2.19f, .08f), At(right, 2.44f, 1.03f), .035f, Zinc);
            mesh.Beam(At(side * 1.36f, 2.67f, .22f), At(side * 1.36f, 2.45f, 1.43f), .052f, Ink);
        }
    }

    private void Display(float x, bool tools)
    {
        // The existing wood face ends at Z .11 and the glazing at .18. Keep the
        // lower fittings inside the jambs and within .29 of the door plane.
        Panel(x, .30f, .15f, 3.05f, .55f, .12f, Clay, Finish.Brick);
        Panel(x, .58f, .19f, 3.08f, .082f, .18f, Zinc);
        Panel(x, 2.01f, .202f, 2.86f, .052f, .064f, Brass);
        Panel(x + (tools ? -.63f : .45f), 1.31f, .205f, .058f, 1.40f, .074f, Wood);
        for (int i = -2; i <= 2; i++)
            Panel(x + i * .48f, 2.245f, .199f, .033f, .42f, .053f, Zinc, range: 2);

        float centre = x + (tools ? .36f : -.39f);
        Panel(centre, .89f, .216f, 1.49f, .35f, .08f, tools ? Enamel : Red);
        mesh.Sign(At(centre, .89f, .275f), shop.Yaw, tools ? "ICE TOOLS" : "RESCUE KIT", .18f, White, 24);
        if (tools)
        {
            for (int i = -1; i <= 1; i++)
            {
                float shaft = centre + i * .39f;
                mesh.Beam(At(shaft - .12f, 1.17f, .205f), At(shaft + .06f, 1.81f, .205f), .052f, Gold);
                mesh.Beam(At(shaft - .11f, 1.86f, .217f), At(shaft + .21f, 1.74f, .217f), .056f, White);
            }
        }
        else
        {
            Panel(centre, 1.51f, .208f, .84f, .52f, .07f, Red, Finish.Fabric, 2);
            Panel(centre, 1.51f, .249f, .85f, .068f, .026f, Ink, range: 2);
            foreach (int side in new[] { -1, 1 })
                Panel(centre + side * .24f, 1.51f, .265f, .064f, .54f, .032f, Brass, range: 2);
        }
    }

    private void UpperFloors()
    {
        // Tall central timber bay above the porch. The top storey has a band
        // of timber windows and a small setback above the north end.
        Window(-3.21f, 5.32f, 1.77f, 1.56f, 2);
        Window(0, 5.41f, 3.78f, 2.15f, 3);
        Window(3.19f, 5.32f, 1.71f, 1.56f, 2);
        Panel(0, 6.79f, .34f, 9.40f, .17f, .54f, Wood);
        Panel(0, 6.90f, .29f, 9.32f, .09f, .36f, Brass);
        Window(-1.72f, 8.29f, 4.86f, 1.33f, 5);
        Window(2.84f, 8.27f, 2.20f, 1.98f, 2);
        Panel(1.07f, 8.52f, .21f, .51f, 3.13f, .135f, Clay, Finish.Brick);
        Panel(0, 10.11f, .34f, 9.48f, .16f, .68f, Wood);
        Panel(-2.01f, 10.34f, -.06f, 5.16f, .42f, .32f, Clay, Finish.Brick);
        Panel(-2.01f, 10.57f, -.06f, 5.27f, .08f, .41f, Zinc);
        Panel(2.20f, 10.96f, -2.45f, 3.68f, 1.69f, 3.34f, new("c8ac89"), Finish.Stucco);
        Panel(2.20f, 11.16f, -.75f, 2.63f, .62f, .12f, Enamel, Finish.Shutter);
        Panel(2.20f, 11.83f, -2.45f, 4.07f, .14f, 3.94f, Zinc);
    }

    private void Window(float x, float y, float w, float h, int lights)
    {
        Panel(x, y, .23f, w, h, .16f, Wood);
        Panel(x, y, .314f, w - .20f, h - .18f, .048f, Glass, Finish.Glass);
        Panel(x, y - h / 2, .34f, w + .26f, .12f, .39f, Wood);
        Panel(x, y + h / 2, .33f, w + .37f, .14f, .35f, Wood);
        Panel(x, y + h * .26f, .35f, w - .11f, .071f, .074f, Brass, range: 2);
        for (int i = 1; i < lights; i++)
            Panel(x - w / 2 + w * i / lights, y, .37f, .087f, h, .092f, Wood, range: 2);
    }

    private void Lane(int side)
    {
        // Wrap the side elevations only. The ground-floor side walls end at
        // |X| = 4.605, the brick storeys above at 4.65.
        float z = side < 0 ? -2.42f : -4.87f;
        Panel(side * 4.62f, 1.54f, z, .074f, 1.65f, 3.28f, Wood);
        Panel(side * 4.67f, 1.54f, z, .048f, 1.42f, 3.06f, side < 0 ? Zinc : Enamel, Finish.Shutter);
        Panel(side * 4.66f, .70f, z, .16f, .11f, 3.49f, Clay, Finish.Brick);
        Panel(side * 4.66f, 2.38f, z, .16f, .095f, 3.53f, Zinc);
        for (int level = 0; level < 2; level++)
        {
            float y = 5.37f + 2.99f * level;
            for (int i = 0; i < 2; i++)
            {
                float centre = -1.98f - i * 3.76f;
                Panel(side * 4.68f, y, centre, .11f, 1.65f, 2.37f, Wood);
                Panel(side * 4.75f, y, centre, .066f, 1.44f, 2.15f, Glass, Finish.Glass);
                Panel(side * 4.79f, y, centre, .072f, 1.56f, .083f, Wood, range: 2);
                Panel(side * 4.77f, y - .83f, centre, .32f, .11f, 2.51f, Wood);
            }
        }
        Panel(side * 4.70f, 6.79f, -4.04f, .30f, .16f, 8.24f, Wood);
        Panel(side * 4.70f, 10.11f, -4.08f, .35f, .15f, 8.16f, Wood);
        mesh.Drum(At(side * 4.71f, 5.16f, -.42f), .091f, 9.82f, Zinc);
        for (int i = 0; i < 4; i++)
            Panel(side * 4.677f, .52f + 3.02f * i, -.42f, .17f, .052f, .149f, Ink, range: 2);
    }
}
