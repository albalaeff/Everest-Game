using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class DurbarShrine
{
    // Seated stone lions flank the stair on the northeast temple only. Their
    // feet and plinths stay inside the stepped footprint. Shape the cheek,
    // crown, forelegs, bead collar and open jaw in the same stone as the base.
    internal static void Guardians(Node3D root, Vector3 p, ShaderMaterial material, float scale)
    {
        var art = new DurbarShrine();
        foreach (int side in new[] { -1, 1 }) art.Lion(new Vector3(side * 1.94f, 1.32f, 6.43f));
        art._body.Place(root, p, material, "PlinthGuardians", 104, scale, copies: 1);
        art._trim.Place(root, p, material, "LionDetails", 39, scale, copies: 1);
    }

    private void Lion(Vector3 foot)
    {
        Color grey = new("918a80"), worn = new("c0b199");
        _body.Box(foot + Up(-.32f), .98f, .52f, 1.38f, Basalt, Surface.Stone);
        _body.Box(foot + Up(-.045f), 1.06f, .15f, 1.41f, grey, Surface.Stone);
        void Form(float x, float y, float z, float w, float h, float d, Color c, bool fine = false)
        {
            Vector3 Point(int i, int j)
            {
                float a = i * Tau / 10, t = PI * (.33f * j - .99f) * .5f;
                return foot + new Vector3(x + w * Cos(t) * Sin(a), y + h * Sin(t), z + d * Cos(t) * Cos(a));
            }
            var batch = fine ? _trim : _body;
            for (int j = 0; j < 6; j++)
                for (int i = 0; i < 10; i++)
                    batch.Face(Point(i, j), Point(i + 1, j), Point(i + 1, j + 1), Point(i, j + 1), c, Surface.Stone);
        }

        Form(0, .56f, -.15f, .37f, .59f, .52f, grey);
        Form(0, .88f, .13f, .385f, .57f, .335f, grey);
        Form(0, 1.29f, -.06f, .41f, .56f, .41f, Basalt);
        Form(0, 1.49f, .19f, .365f, .39f, .35f, grey);
        Form(0, 1.33f, .49f, .265f, .13f, .214f, Basalt);
        Form(0, 1.25f, .47f, .238f, .073f, .251f, grey);
        Form(0, 1.43f, .5f, .27f, .084f, .258f, grey);
        Form(0, 1.52f, .59f, .088f, .075f, .102f, worn, true);
        for (int s = -1; s <= 1; s += 2)
        {
            Form(s * .274f, .48f, .27f, .118f, .528f, .126f, grey);
            Form(s * .274f, .122f, .385f, .15f, .127f, .22f, worn);
            Form(s * .268f, .314f, -.31f, .19f, .3f, .32f, grey);
            Form(s * .14f, 1.59f, .51f, .086f, .062f, .045f, Basalt, true);
            Form(s * .14f, 1.59f, .55f, .047f, .035f, .02f, worn, true);
            Form(s * .318f, 1.69f, .13f, .091f, .17f, .093f, grey);
            for (int i = 0; i < 5; i++)
                Form(s * .336f, 1.53f - .15f * i, .075f - .052f * i, .086f, .145f, .09f, grey, true);
        }
        for (int i = -6; i <= 6; i++)
            Form(.367f * Sin(i * .21f), 1.034f + .0038f * i * i, .337f * Cos(i * .21f) + .13f,
                .043f, i == 0 ? .114f : .042f, .047f, worn, true);
        _body.Turn(foot + new Vector3(0, 1.76f, .155f), grey, .8f, false,
            (.34f, 0), (.355f, .051f), (.25f, .124f), (.14f, .212f), (.074f, .233f), (.004f, .33f));
    }
}
