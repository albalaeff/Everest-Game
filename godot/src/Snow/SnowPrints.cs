using Everest.Core;
using Godot;

namespace Everest.Snow;

/// <summary>
/// The prints' map as the graphics card reads it (#393): a texture array, a layer for each
/// <see cref="PrintMap.LayerLength"/> metres of the trail, each sent again only when a boot has
/// pressed into it, with its smaller copies for the snow far off.
/// </summary>
public sealed class SnowPrints
{
    public SnowPrints(PrintMap map)
    {
        Map = map;
        var images = new Godot.Collections.Array<Image>();
        for (var layer = 0; layer < map.Count; layer++)
        {
            images.Add(Picture(layer));
        }
        Texture = new Texture2DArray();
        Texture.CreateFromImages(images);
        map.TakeChanged();
    }

    public PrintMap Map { get; }

    public Texture2DArray Texture { get; }

    /// <summary>Sends the layers pressed since the last call: how many.</summary>
    public int Upload()
    {
        var changed = Map.TakeChanged();
        foreach (var layer in changed)
        {
            Texture.UpdateLayer(Picture(layer), layer);
        }
        return changed.Count;
    }

    /// <summary>Gives the ground's material what it needs to read the map.</summary>
    public void Lay(ShaderMaterial ground)
    {
        ground.SetShaderParameter("prints", Texture);
        ground.SetShaderParameter("prints_on", Everest.World.Daylight.Look("prints", 1f) > 0);
        ground.SetShaderParameter("prints_from", (float)Map.From);
        ground.SetShaderParameter("prints_layers", (float)Map.Count);
        ground.SetShaderParameter("trail_span", (float)Map.Trail.Span);
    }

    private Image Picture(int layer)
    {
        var image = Image.CreateFromData(PrintMap.Size, PrintMap.Size, false, Image.Format.R8, Map.Layer(layer));
        image.GenerateMipmaps();
        return image;
    }
}
