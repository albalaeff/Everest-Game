using Everest.Core;
using Godot;

namespace Everest.World;

/// <summary>
/// The picture drawn as the settings say (<see cref="Graphics"/>): the share of the screen's pixels
/// the 3D is drawn at, the edges' smoothing, the ground's sharpness at a slant, how soon far meshes
/// turn simpler, the ground's finest detail, and the sun's shadows and the glow (<see
/// cref="Daylight.Draw"/>). At the start, and at once whenever the player changes them.
/// </summary>
public static class Picture
{
    public static void Draw(Viewport viewport, Daylight daylight, Graphics graphics)
    {
        DrawViewport(viewport, graphics);
        RenderingServer.GlobalShaderParameterSet("ground_far", (float)graphics.Far);
        daylight.Draw(graphics);
    }

    internal static void DrawViewport(Viewport viewport, Graphics graphics)
    {
        // FSR needs Forward+; the Mobile renderer scales the 3D up as it is. At the screen's own
        // size there's nothing to scale: each pixel drawn is one on the screen.
        viewport.Scaling3DMode = RenderingServer.GetCurrentRenderingMethod() == "forward_plus" ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        viewport.Scaling3DScale = (float)graphics.Scale;
        viewport.Msaa3D = graphics.Msaa switch
        {
            0 => Viewport.Msaa.Disabled,
            4 => Viewport.Msaa.Msaa4X,
            8 => Viewport.Msaa.Msaa8X,
            _ => Viewport.Msaa.Msaa2X,
        };
        viewport.ScreenSpaceAA = graphics.Smaa ? Viewport.ScreenSpaceAAEnum.Smaa : graphics.Fxaa ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        viewport.MeshLodThreshold = (float)graphics.Lod;
        viewport.AnisotropicFilteringLevel = graphics.Aniso switch
        {
            0 => Viewport.AnisotropicFiltering.Disabled,
            2 => Viewport.AnisotropicFiltering.Anisotropy2X,
            4 => Viewport.AnisotropicFiltering.Anisotropy4X,
            16 => Viewport.AnisotropicFiltering.Anisotropy16X,
            _ => Viewport.AnisotropicFiltering.Anisotropy8X,
        };
    }
}
