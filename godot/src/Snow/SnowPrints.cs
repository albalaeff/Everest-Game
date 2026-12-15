using Everest.Core;
using Godot;

namespace Everest.Snow;

/// <summary>
/// The prints' map as the graphics card reads it (#393): a texture array, a layer for each
/// <see cref="PrintMap.LayerLength"/> metres of the trail, each sent again only when a boot has
/// pressed into it, with its smaller copies for the snow far off; and off the trail's own map
/// (#338), a second array of the patches pressed anywhere on the glacier, with the index of which
/// patch is where.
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
        var patches = new Godot.Collections.Array<Image>();
        for (var slot = 0; slot < PrintMap.Patches; slot++)
        {
            patches.Add(Picture(map.Patch(slot)));
        }
        PatchTexture = new Texture2DArray();
        PatchTexture.CreateFromImages(patches);
        map.TakeChangedPatches();
        IndexTexture = ImageTexture.CreateFromImage(IndexPicture());
        map.TakeIndexChanged();
    }

    public PrintMap Map { get; }

    public Texture2DArray Texture { get; }

    /// <summary>The patches off the trail's own map, by their slots.</summary>
    public Texture2DArray PatchTexture { get; }

    /// <summary>Which patch is where, as <see cref="PrintMap.Index"/> has it.</summary>
    public ImageTexture IndexTexture { get; }

    /// <summary>Sends the layers and patches pressed since the last call, and where the patches lie
    /// if that changed: how many layers and patches.</summary>
    public int Upload()
    {
        var changed = Map.TakeChanged();
        foreach (var layer in changed)
        {
            Texture.UpdateLayer(Picture(layer), layer);
        }
        var patches = Map.TakeChangedPatches();
        foreach (var slot in patches)
        {
            PatchTexture.UpdateLayer(Picture(Map.Patch(slot)), slot);
        }
        if (Map.TakeIndexChanged())
        {
            IndexTexture.Update(IndexPicture());
        }
        return changed.Count + patches.Count;
    }

    /// <summary>Gives the ground's material what it needs to read the map.</summary>
    public void Lay(ShaderMaterial ground)
    {
        ground.SetShaderParameter("prints", Texture);
        ground.SetShaderParameter("prints_on", Everest.World.Daylight.Look("prints", 1f) > 0);
        ground.SetShaderParameter("prints_from", (float)Map.From);
        ground.SetShaderParameter("prints_layers", (float)Map.Count);
        ground.SetShaderParameter("print_patches", PatchTexture);
        ground.SetShaderParameter("print_index", IndexTexture);
        ground.SetShaderParameter("print_columns", (float)PrintMap.Columns);
        ground.SetShaderParameter("trail_span", (float)Map.Trail.Span);
    }

    private Image Picture(int layer) => Picture(Map.Layer(layer));

    private static Image Picture(byte[] bytes)
    {
        var image = Image.CreateFromData(PrintMap.Size, PrintMap.Size, false, Image.Format.R8, bytes);
        image.GenerateMipmaps();
        return image;
    }

    private Image IndexPicture() =>
        Image.CreateFromData(PrintMap.IndexWidth, Map.Count, false, Image.Format.R8, Map.Index);
}
