using Xunit;

namespace Everest.Tests;

public class SurfaceTextureTests
{
    [Theory]
    [InlineData("textures/kt_asphalt.jpg")]
    [InlineData("textures/kt_brick.jpg")]
    [InlineData("textures/kt_plaster.jpg")]
    [InlineData("textures/kt_shutter.jpg")]
    [InlineData("climbers/city/m001_body_normal.jpg")]
    [InlineData("climbers/city/m001_head_normal.jpg")]
    public void RecedingSurfacesKeepFullDetailAndHaveFilteredLevels(string image)
    {
        var settings = Repository.Text($"godot/{image}.import").Split('\n', StringSplitOptions.TrimEntries);
        Assert.Contains("mipmaps/generate=true", settings);
        Assert.Contains("mipmaps/limit=-1", settings);
        Assert.Contains("process/size_limit=0", settings);
    }

    [Theory]
    [InlineData("ground", "ice")]
    [InlineData("ground", "rubble")]
    [InlineData("ground", "rock")]
    [InlineData("peaks", "cliff")]
    public void MountainScansIncludeLinearRoughness(string shader, string set)
    {
        var program = Repository.Text($"godot/shaders/{shader}.gdshader");
        var settings = Repository.Text($"godot/textures/{set}_rough.jpg.import");
        Assert.Contains("mipmaps/generate=true", settings);
        Assert.Contains($"sampler2D {set}_rough : hint_roughness_r", program);
        Assert.DoesNotContain($"{set}_rough : source_color", program);
        // Mixing linear and colour samplers at one argument compiles in
        // headless builds and fails on the Windows renderer.
        Assert.DoesNotContain($"triplanar_colour({set}_rough,", program);
        if (shader == "ground" && set is "ice" or "rock")
            Assert.Contains($"triplanar_roughness({set}_rough,", program);
    }

    [Fact]
    public void CityAndExpeditionMaterialsShareTheFourLayerFabricArray()
    {
        var settings = Repository.Text("godot/climbers/cloth/cloth.jpg.import");
        Assert.Contains("slices/vertical=4", settings);
        Assert.Contains("mipmaps/generate=true", settings);
        foreach (var source in new[] { "Kathmandu/ArrivalBay.cs", "Kathmandu/ShopKit.gd", "Camps/Camps.cs", "Camps/OwnTent.cs", "Kit/Kit.cs" })
            Assert.Contains("res://climbers/cloth/cloth.jpg", Repository.Text($"godot/src/{source}"));
        Assert.Contains("sampler2DArray fabric_scan", Repository.Text("godot/shaders/cloth_scan.gdshaderinc"));
    }
}
