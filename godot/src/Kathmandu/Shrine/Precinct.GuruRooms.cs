using Godot;
using static System.MathF;
using static Everest.Core.Kathmandu.GuruPlan;
using static Everest.Kathmandu.Shrine.GuruJoinery.Finish;

namespace Everest.Kathmandu.Shrine;

internal sealed partial class Precinct
{
    private void Room(Node3D room, float y, bool upper)
    {
        // Leave the open doors folded against the deep reveals.
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * 2.77f;
            Wall(new(x, y + .5f, -2.15f), new(2.74f, 1, .22f), Oxblood);
            Window(x, y + 1, -2.15f, 2.74f, 1.86f);
            Wall(new(x, y + 3.85f, -2.15f), new(2.74f, 1.98f, .22f), Indigo);
            Wall(new(s * 1.30f, y + 1.55f, -2.15f), new(.20f, 3.10f, .34f), Teal);
            _j.Box(new(s * 1.19f, y + 1.46f, -2.87f), new(.105f, 2.92f, 1.23f), Oxblood);
            Hit(new(s * 1.19f, y + 1.46f, -2.87f), new(.15f, 2.92f, 1.23f));
            foreach (float z in new[] { -2.39f, -3.35f })
                _j.Box(new(s * 1.12f, y + 1.46f, z), new(.035f, 2.9f, .07f), Vermilion);
            foreach (float h in new[] { .14f, .91f, 1.61f, 2.79f })
                _j.Box(new(s * 1.12f, y + h, -2.87f), new(.048f, .09f, 1.02f), Umber, Timber);
            var boss = new Vector3(s * 1.09f, y + 1.23f, -3.16f);
            _j.Rod(new(s * 1.16f, y + 1.23f, -3.16f), new(s * 1.016f, y + 1.23f, -3.16f), .042f, Leaf, Gold);
            _j.Oval(boss, new(.073f, .255f, .255f), "b98940");
            _j.Rim(boss + new Vector3(-s * .068f, -.083f, 0), .17f, Leaf, Gold, new Basis(Vector3.Back, PI / 2));
            for (int i = 0; i < 9; i++)
                Jewel(new(s * 1.30f, y + .26f + i * .32f, -1.965f), .153f, i);
            Post(s * 2.10f, y, -4.36f, 4.53f, .33f);
            var (count, step) = DeskRun(upper);
            Hit(new(s * 2.72f, y + .27f, DeskEnd + count * step / 2), new(.56f, .54f, count * step));
            if (upper) Hit(new(s * 2.72f, y + 1.042f, -3.12f), new(.73f, 2.084f, 1.53f));
        }
        Wall(new(0, y + 3.97f, -2.15f), new(2.8f, 1.74f, .27f), Indigo);
        _j.Box(new(0, y + 3.16f, -1.99f), new(3.13f, .16f, .31f), Vermilion);
        Cornice(0, y + 3.65f, -1.96f, 3.25f, .3f);
        if (upper)
        {
            for (int i = -2; i <= 2; i++) Guardian(new(i * .57f, y + 3.97f, -1.98f));
            Wall(new(3.61f, y + .485f, -1.84f), new(1.12f, .97f, .36f), "b25527");
            for (int i = -1; i <= 1; i++)
            {
                _j.Box(new(3.61f + i * .36f, y + .48f, -1.644f), new(.32f, .81f, .032f), "c96e30");
                _j.Oval(new(3.69f + i * .36f, y + .54f, -1.604f), Vector3.One * .046f, Leaf);
            }
        }
        _j.Box(new(0, y + 4.63f, -4.36f), new(8.27f, .4f, .48f), Oxblood);
        _j.Box(new(0, y + 4.426f, -4.36f), new(8.24f, .055f, .35f), Teal);
        _j.Mount(_guru, upper ? "UpperDoor" : "Entry", 57);
        RoomLinings(upper);
        float height = upper ? 4.25f : 3.6f;
        Hit(new(0, y + height / 2, -6.77f), new(upper ? 7.90f : 5.6f, height, 1.54f));
        // Furniture and fittings belong to the room's visibility group. The doorway
        // stays in the shell so hiding an interior cannot leave a hole in the facade.
        for (int i = 0; i < 32; i++)
        {
            string tint = upper ? (i % 3 == 0 ? "ca8154" : "d78e5d") : (i % 2 == 0 ? "805037" : "89563c");
            _j.Box(new(0, .003f, -2.24f - (i + .5f) * .166f), new(8.26f, .009f, .164f), tint, Timber);
        }
        if (upper)
        {
            PaintedCeiling();
            for (int i = 0; i < 4; i++)
                _j.Box(new(0, .009f + .001f * i, -4.23f), new(2.35f - .125f * i, .003f, 2.35f - .125f * i),
                    i % 2 == 0 ? Umber : "dd9c6e", Stone, new Basis(Vector3.Up, PI / 4));
        }
        foreach (int s in new[] { -1, 1 })
        {
            _j.Box(new(s * 2.89f, .014f, -4.32f), new(1.72f, .014f, 3.51f), "7d2229", Brocade);
            foreach (float line in new[] { 2.09f, 2.16f, 3.58f, 3.65f })
                _j.Box(new(s * line, .022f, -4.32f), new(.028f, .003f, 3.41f), Saffron, Brocade);
        }
        foreach (float z in new[] { -3.12f, -4.36f, -5.57f })
        {
            _j.Turned(new(0, 4.42f, z), .028f, .86f, Umber, Steel);
            _j.Turned(new(0, 4, z), .285f, .10f, Leaf, Gold, true);
            _j.Oval(new(0, 3.89f, z), new(.16f, .17f, .16f), Ivory, Lamp);
            if (upper)
                for (int i = 0; i < 8; i++)
                    _j.Oval(new(.15f * Cos(i * PI / 4), 3.94f, z + .15f * Sin(i * PI / 4)), Vector3.One * .067f, Ivory, Lamp);
        }
        room.AddChild(new OmniLight3D
        {
            Position = new(0, 3.68f, -4.63f), OmniRange = 5.28f, LightEnergy = upper ? .78f : .96f,
            LightColor = new Color("ffe6c6"), DistanceFadeEnabled = true, DistanceFadeBegin = 16, DistanceFadeLength = 8
        });
        _j.Mount(room, "Room", 27);
    }

    private void RoomLinings(bool upper)
    {
        // Recessed red wall panels sit below the painted frieze. These
        // surrounds continue behind the side desks, inside the wall faces.
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * 4.118f;
            _j.Box(new(x, .503f, -4.902f), new(.035f, 1, 5.226f), "60212b", Timber);
            foreach (float h in new[] { .118f, .885f, 1.01f, 3.824f, 4.32f, 4.425f })
            {
                _j.Box(new(s * 4.076f, h, -4.914f), new(.072f, .082f, 5.204f), h < 1 ? Umber : "902822", Timber);
                _j.Box(new(s * 4.037f, h + .023f, -4.914f), new(.019f, .018f, 5.204f), "c89438", Gold);
            }
            _j.Box(new(x, 4.074f, -4.91f), new(.068f, .48f, 5.216f), "fff0d5", Floral);
            for (int i = 0; i < 6; i++)
            {
                float z = -2.734f - i * .868f;
                _j.Box(new(s * 4.092f, .496f, z), new(.042f, .616f, .741f), "a5332a", Timber);
                _j.Box(new(s * 4.067f, .496f, z), new(.023f, .494f, .60f), "f3d3a2", Lacquer);
                _j.Box(new(s * 4.069f, 2.415f, z - .411f), new(.06f, 2.744f, .101f), "693324", Timber);
                _j.Box(new(s * 4.032f, 2.415f, z - .411f), new(.017f, 2.716f, .029f), Saffron, Gold);
                if (!upper) continue;
                _j.Box(new(x, 2.412f, z), new(.039f, 2.741f, .805f), "2d3233", Paint);
                _j.Box(new(s * 4.092f, 2.412f, z), new(.039f, 2.602f, .715f), "b79876", Floral);
                _j.Box(new(s * 4.062f, 2.411f, z), new(.026f, 2.602f, .715f), "bbb8ac", Glass);
            }
            // Recesses, beading, hinge leaves and pins on the two folded doors.
            float door = s * 1.125f;
            foreach (float h in new[] { .52f, 1.248f, 1.945f, 2.458f })
            {
                var panel = new Vector3(door, h, -2.87f);
                _j.Box(panel, new(.043f, .498f, .83f), "56221e", Timber);
                _j.Box(panel - s * Vector3.Right * .024f, new(.019f, .433f, .758f), "b43e2a", Timber);
                _j.Box(panel - s * Vector3.Right * .038f, new(.018f, .369f, .692f), "f0cfa7", Lacquer);
            }
            foreach (float h in new[] { .27f, 1.53f, 2.63f })
            {
                _j.Turned(new(s * 1.21f, h, -2.265f), .056f, .247f, "7b5838", Gold);
                _j.Box(new(s * 1.121f, h, -2.397f), new(.042f, .149f, .238f), "925e34", Gold);
                foreach (float d in new[] { -.07f, .07f })
                    _j.Oval(new(s * 1.095f, h, -2.397f + d), Vector3.One * .033f, Leaf);
            }
        }
        _j.Box(new(0, 4.624f, -4.108f), new(8.154f, .357f, .023f), "eeeeee", Floral);
        _j.Box(new(0, 4.617f, -4.613f), new(8.154f, .331f, .022f), "eeeeee", Floral);
    }

    private void PaintedCeiling()
    {
        // Dark painted coffers, with scalloped edges on the front of the
        // cross beam. Keep the row of suspended lights in the central bay.
        _j.Box(new(0, 4.813f, -4.92f), new(8.26f, .04f, 5.31f), "264044");
        foreach (float x in new[] { -3.92f, -2.10f, -.94f, .94f, 2.10f, 3.92f })
        {
            _j.Box(new(x, 4.711f, -4.92f), new(.168f, .172f, 5.30f), "602a26");
            _j.Box(new(x, 4.618f, -4.92f), new(.19f, .022f, 5.29f), "1b7771");
            _j.Box(new(x, 4.603f, -4.92f), new(.059f, .014f, 5.30f), "c69758");
        }
        foreach (float h in new[] { 4.49f, 4.76f })
            _j.Box(new(0, h, -4.107f), new(8.18f, .039f, .049f), "cf9a44");
        for (int i = -14; i <= 14; i++)
        {
            float x = i * .275f;
            _j.Oval(new(x, 4.626f, -4.106f), new(.238f, .21f, .049f), Indigo, Paint);
            _j.Oval(new(x, 4.626f, -4.084f), new(.158f, .162f, .036f), Teal, Paint);
            _j.Box(new(x, 4.624f, -4.06f), new(.074f, .074f, .029f), Saffron, Paint, new Basis(Vector3.Back, PI / 4));
            _j.Oval(new(x, 4.623f, -4.041f), Vector3.One * .043f, Leaf);
        }
    }

    private void Guardian(Vector3 foot)
    {
        // Little white sentinels under a dark teal mane along the painted lintel.
        _j.Box(foot, new(.42f, .074f, .34f), Leaf, Gold);
        _j.Oval(foot + new Vector3(0, .22f, 0), new(.24f, .35f, .23f), Ivory, Paint);
        foreach (int side in new[] { -1, 1 })
        {
            _j.Oval(foot + new Vector3(side * .095f, .126f, .08f), new(.095f, .20f, .139f), Ivory, Paint);
            _j.Oval(foot + new Vector3(side * .12f, .454f, .04f), new(.105f, .108f, .063f), Teal, Paint);
            _j.Oval(foot + new Vector3(side * .052f, .386f, .205f), Vector3.One * .031f, Umber, Paint);
        }
        _j.Oval(foot + new Vector3(0, .37f, .026f), new(.321f, .328f, .208f), Teal, Paint);
        _j.Oval(foot + new Vector3(0, .37f, .123f), new(.248f, .209f, .166f), Ivory, Paint);
        _j.Oval(foot + new Vector3(0, .335f, .212f), new(.097f, .057f, .049f), Umber, Paint);
    }
}
