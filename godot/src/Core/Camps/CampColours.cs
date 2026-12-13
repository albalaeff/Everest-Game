namespace Everest.Core.Camps;

/// <summary>
/// The camps' colours (#454), today's picture's (<c>src/rendering/palette.ts</c>) as sRGB numbers:
/// the tents' gold fly and its shades, the grey vestibules, the dark valance, the zips and the
/// seams; the guy lines, the rocks, the snow and the stakes; what lies by a tent and what's in it;
/// and the other teams' tents' colours.
/// </summary>
public static class CampColours
{
    public const int Tent = 0xf0b23a;
    public const int TentShade = 0xc98a1f;
    public const int TentSeam = 0x7a4f10;
    public const int TentPorch = 0x565c6b;
    public const int TentPorchShade = 0x3c414d;
    public const int TentZip = 0xe6ebf2;
    public const int TentValance = 0x272a33;
    public const int TentInside = 0x17110c;
    public const int GuyLine = 0xdfe6f0;
    public const int Rock = 0x3a3d48;
    public const int Snow = 0xeef3f9;
    public const int Picket = 0xb5bdca;
    public const int Barrel = 0x2f6cc4;
    public const int BarrelBand = 0x1d4a8e;
    public const int Duffel = 0xc23b30;
    public const int Strap = 0x15171f;
    public const int Bottle = 0xc4652f;
    public const int Valve = 0x3c404a;
    public const int Wand = 0x8f7a52;
    public const int WandFlag = 0xd9402c;
    public const int AxeShaft = 0xb8c2d0;
    public const int ToolShaft = 0x5c84b8;
    public const int ToolGrip = 0x1b1d24;
    public const int ToolSteel = 0xc3ccd9;
    public const int Pack = 0x262e47;
    public const int PackLid = 0x313a59;
    public const int Jumar = 0xb5bdca;
    public const int Grip = 0xc9332c;
    public const int Steel = 0xa3acc0;
    public const int Rand = 0x17171c;

    /// <summary>The other expeditions' tents, a colour a team.</summary>
    public static readonly int[] FarTents = [0xe6ad3f, 0xdf6b32, 0xc9443a, 0x3f9488, 0x4a78c9];
}
