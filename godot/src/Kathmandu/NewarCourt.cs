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
    private readonly float _yaw = Mathf.Atan2(-along.Z, along.X);

    private Vector3 At(float x, float y, float z) =>
        Ason + new Vector3(x, y, Rear + z).Rotated(Vector3.Up, _yaw);

    internal static void Build(StreetMesh mesh, List<Vector3> plots)
    {
        var court = new NewarCourt(mesh, Ason.DirectionTo(Durbar));
        var lane = new NewarCourt(mesh, P(-582, -122).DirectionTo(Ason));
        // Fail closed if a new street layout moves either jamb or the supporting houses.
        if (!court.Matches(plots, 25.612f, 32.028f) ||
            !lane.Matches(plots, -14.350f, -20.624f, -26.862f)) return;

        // The darker strip follows the oblique wall and meets the higher brick field
        // beneath its edge. Both surfaces stay at or below the existing floor.
        lane.Paving(-19.7f, 1.24f, 17.4f, 2.1f, Slate, Finish.Stone, -.012f);
        lane.Screen(-14.35f, 4.48f);
        lane.Screen(-20.624f, 4.48f);
        lane.Votive(-26.862f);
        court.Yard();
        court.Bay(25.612f);
        court.Bay(32.028f);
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

    private void Paving(float x, float z, float w, float d, Color color, Finish finish, float top = 0) =>
        Block(x, top - .04f, z, w, .08f, d, color, finish);

    private void Yard()
    {
        // The perimeter courses meet edge to edge around a level brick field.
        const float x = 28.7f;
        Paving(x, 4.2f, 10.96f, 7.56f, Clay, Finish.Brick);
        foreach (int side in new[] { -1, 1 })
        {
            Paving(x + side * 5.69f, 4.2f, .42f, 7.56f, Slate, Finish.Stone);
            Paving(x, 4.2f + side * 3.99f, 11.8f, .42f, Sandstone, Finish.Stone);
        }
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
        foreach (int s in new[] { -1, 1 })
        {
            Block(x + s * .89f, 1.35f, .074f, .136f, 2.05f, .15f, Wood);
            mesh.Drum(At(x + s * .65f, .6325f, .113f), .115f, .07f, Bronze, 2);
            mesh.Ball(At(x + s * .65f, .693f, .113f), new(.038f, .078f, .038f), Gold, 2, Finish.Lamp);
        }
    }
}
