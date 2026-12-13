using Godot;

namespace Everest.Interface;

/// <summary>
/// A soft dark round a corner or an edge of the screen (#406), under the climb's instruments, keys
/// and subtitles, so their light words read over sunlit snow without a box round them: darkest at
/// the corner, gone by the shade's own size, an ellipse, never an edge.
/// </summary>
public sealed partial class EdgeShade : TextureRect
{
    /// <summary>A shade whose darkest point is <paramref name="from"/> (0 to 1 across and down it).</summary>
    public EdgeShade(Vector2 from, Color dark)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        var gradient = new Gradient();
        gradient.SetColor(0, dark);
        gradient.SetColor(1, dark with { A = 0 });
        gradient.AddPoint(0.45f, dark with { A = dark.A * 0.55f });
        // The far edge of the ellipse: from the darkest point across to the far side.
        var to = new Vector2(from.X < 0.5f ? 1 : from.X > 0.5f ? 0 : 1, from.Y);
        Texture = new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = from,
            FillTo = to,
            Width = 256,
            Height = 128,
        };
    }
}
