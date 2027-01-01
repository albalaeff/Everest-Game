using Godot;

namespace Everest.Kathmandu;

/// <summary>Artwork from tools/wayfinding.py. The meshed names stand proud of the brickwork.
/// A printed face sits just clear of its case and reads only from its own side.</summary>
internal sealed class Wayfinding(Node3D root)
{
    private readonly Texture2D _sheet = GD.Load<Texture2D>("res://textures/wayfinding.svg");
    private const float East = Mathf.Pi / 2;

    private void Print(string name, Vector3 at, float yaw, Vector2 size, Rect2 crop, float light, float range)
    {
        var material = new StandardMaterial3D
        {
            AlbedoTexture = _sheet,
            Uv1Scale = new(crop.Size.X / 2048, crop.Size.Y / 2048, 1),
            Uv1Offset = new(crop.Position.X / 2048, crop.Position.Y / 2048, 0),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            Roughness = .66f,
            EmissionEnabled = light > 0,
            EmissionTexture = _sheet,
            // Add mode sums the swatch and texture. Only the printed ink should glow.
            Emission = Colors.Black,
            EmissionEnergyMultiplier = light
        };
        root.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = new QuadMesh { Size = size, Material = material },
            Position = at,
            Rotation = Vector3.Up * yaw,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = range
        });
    }

    internal void Shechen(Vector3 at, float yaw, int slot)
    {
        // The lane signs are printed to the edge, the wall only where the paint is.
        bool mural = slot == 4;
        var finish = new StandardMaterial3D
        {
            AlbedoTexture = GD.Load<Texture2D>("res://textures/counter_print.svg"),
            Uv1Scale = new(992f/4096, 224f/2048, 1),
            Uv1Offset = new((16 + slot%4*1024)/4096f, (16 + slot/4*256)/2048f, 0),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            Roughness = mural ? .96f : .48f
        };
        if (mural)
        {
            finish.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            finish.AlbedoColor = new Color(1, 1, 1, .89f);
        }
        root.AddChild(new MeshInstance3D
        {
            Name = "ShechenSign" + slot,
            Mesh = new QuadMesh { Size = mural ? new(3.31f, .80f) : new(2.23f, .448f), Material = finish },
            Position = at,
            Rotation = Vector3.Up * yaw,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = mural ? 24 : 29
        });
    }

    internal void Terminal()
    {
        var gold = new StandardMaterial3D
        {
            AlbedoColor = new("ffbe32"), Metallic = .32f, Roughness = .37f,
            EmissionEnabled = true, Emission = new("ffb62b"), EmissionEnergyMultiplier = .36f
        };
        // The whole shaped line determines the fit, including the high vowel marks.
        // Anchor the rear of the 85 mm returns to the wall at x = 656.70.
        void Mount(string language, string family, string line, float y, float height)
        {
            var letters = new TextMesh
            {
                Font = GD.Load<Font>($"res://fonts/{family}.ttf"),
                Language = language, Text = line, FontSize = 96, PixelSize = .01f,
                Depth = .085f, CurveStep = 2f, Material = gold
            };
            var bounds = letters.GetAabb();
            float scale = Mathf.Min(23.45f / bounds.Size.X, height / bounds.Size.Y);
            var basis = new Basis(Vector3.Up, -East) * Basis.FromScale(new(scale, scale, 1));
            var centre = new Vector3(656.6575f, y, 150);
            root.AddChild(new MeshInstance3D
            {
                Name = "Terminal_" + language, Mesh = letters,
                Transform = new(basis, centre - basis * bounds.GetCenter()),
                VisibilityRangeEnd = 145
            });
        }

        Mount("ne", "Mukta", "त्रिभुवन अन्तर्राष्ट्रिय विमानस्थल", 7.19f, 1.03f);
        Mount("en", "ArchivoBlack", "TRIBHUVAN INTERNATIONAL AIRPORT", 6.02f, .91f);
        Print("Arrivals", new(665.716f, 3.83f, 150), -East, new(3.95f, .735f), new(14, 1254, 1240, 230), .49f, 55);
    }

    internal void Gantry()
    {
        Print("ToCity", new(583.208f, 5.65f, 150), East, new(10.1f, 1.8f), new(14, 14, 2020, 360), .19f, 110);
        Print("ToAirport", new(582.792f, 5.65f, 150), -East, new(10.1f, 1.8f), new(14, 398, 2020, 360), .19f, 110);
    }

    internal void PassportControl() =>
        Print("Immigration", new(676.451f, 3.416f, 150.55f), East, new(7.08f, .687f), new(14, 784, 1980, 192), .65f, 48);

    internal void Lane(int lane, float z) =>
        Print($"Counter{lane}", new(676.246f, 2.721f, z), East, new(2.667f, .491f),
            new(1282, 1000 + (lane - 1) * 162, 752, 140), .74f, 48);

    internal void Exit() =>
        Print("TerminalExit", new(666.396f, 3.55f, 150), East, new(3.94f, .728f), new(14, 1000, 1240, 230), .68f, 48);

    internal void Parcels(Vector3 centre)
    {
        var face = new Vector3(0, 0, .051f);
        var size = new Vector2(1.76f, .422f);
        var art = new Rect2(14, 1510, 1240, 300);
        Print("ParcelFront", centre + face, 0, size, art, 0, 45);
        Print("ParcelBack", centre - face, Mathf.Pi, size, art, 0, 45);
    }
}
