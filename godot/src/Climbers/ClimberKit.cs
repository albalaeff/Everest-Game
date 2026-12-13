using System;
using System.Threading.Tasks;
using Everest.Core.Climbers;
using Godot;

namespace Everest.Climbers;

/// <summary>
/// What every climber's figure is made from (#403), loaded once: the real gear (the helmets, the
/// goggles, the crampons, the boots, the axe and the pack), the real jacket and trousers, the real
/// heads and the scanned hand in its liner glove, all from today's game's files (<c>climbers/</c>);
/// the cloth's scanned fabrics and its baked pattern of creases and wear; and the garments', the
/// faces' and the glove's maps. The figures' own meshes are sculpted from these off the main thread
/// (<see cref="Sculpted"/>): a second or so; the player's own hands too (<see cref="OwnHands"/>).
/// </summary>
internal sealed class ClimberKit
{
    private ClimberKit(GearModels gear, Geometry garments)
    {
        Gear = gear;
        GarmentGeometry = garments;
    }

    public GearModels Gear { get; }

    public Geometry GarmentGeometry { get; }

    public ArrayMesh Garments { get; private set; } = null!;

    public Texture2D Fabric { get; private set; } = null!;

    public TextureLayered Cloth { get; private set; } = null!;

    public Texture2D JacketRelief { get; private set; } = null!;

    public Texture2D TrouserColour { get; private set; } = null!;

    public Texture2D TrouserRelief { get; private set; } = null!;

    /// <summary>The scanned hand in its liner glove, and its glove's colour and relief.</summary>
    public HandScan Hand { get; private set; } = null!;

    public Texture2D GloveColour { get; private set; } = null!;

    public Texture2D GloveRelief { get; private set; } = null!;

    /// <summary>The files read and the textures loaded, on the main thread.</summary>
    public static ClimberKit Load()
    {
        var gear = GearModels.Together([
            GearModels.Parse(FileAccess.GetFileAsBytes("res://climbers/gear/gear.bin")),
            GearModels.Parse(FileAccess.GetFileAsBytes("res://climbers/gear/pack.bin")),
        ]);
        var kit = new ClimberKit(gear, GarmentModels.Parse(FileAccess.GetFileAsBytes("res://climbers/garments/garments.bin")));
        kit.Garments = FigureMeshes.Garments(kit.GarmentGeometry);
        var fabric = Image.CreateFromData(512, 512, false, Image.Format.Rgba8, Core.Climbers.Fabric.Bake(512));
        fabric.GenerateMipmaps();
        kit.Fabric = ImageTexture.CreateFromImage(fabric);
        kit.Cloth = GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg");
        kit.JacketRelief = GD.Load<Texture2D>("res://climbers/garments/jacket-normal.jpg");
        kit.TrouserColour = GD.Load<Texture2D>("res://climbers/garments/trousers-colour.jpg");
        kit.TrouserRelief = GD.Load<Texture2D>("res://climbers/garments/trousers-normal.jpg");
        kit.Hand = HandScan.Read(FileAccess.GetFileAsBytes("res://climbers/hands/hand.glb"));
        kit.GloveColour = GD.Load<Texture2D>("res://climbers/hands/glove-colour.jpg");
        kit.GloveRelief = GD.Load<Texture2D>("res://climbers/hands/glove-normal.jpg");
        return kit;
    }

    /// <summary>A real head's mesh and its maps.</summary>
    public static (Geometry Geometry, HeadFit Fit, Texture2D Skin, Texture2D Relief, Texture2D Oil) Head(string name) => (
        HeadModel.Parse(FileAccess.GetFileAsBytes($"res://climbers/heads/{name}.bin")),
        HeadModel.Fits[name],
        GD.Load<Texture2D>($"res://climbers/heads/{name}-color.jpg"),
        GD.Load<Texture2D>($"res://climbers/heads/{name}-normal.jpg"),
        GD.Load<Texture2D>($"res://climbers/heads/{name}-specular.jpg"));

    /// <summary>A figure's meshes sculpted off the main thread: near, and far off unless it's the
    /// player's own body, seen from its own eyes.</summary>
    public Task<(Built Near, Built? Far)> Sculpted(Outfit outfit, HeadFit? fit, bool own) => Task.Run(() =>
    {
        var body = new ClimberBody(outfit, fit, Gear, dressed: true);
        var near = body.Build(Detail.Near, own);
        return (near, own ? null : body.Build(Detail.Far));
    });

    /// <summary>The player's own hands, open and closed round a rung, made off the main thread:
    /// each finger closed bone by bone against what it holds, a few tenths of a second.</summary>
    public Task<OwnHands> OwnHands() => Task.Run(() => new OwnHands(Hand));
}
