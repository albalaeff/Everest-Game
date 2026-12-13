using Everest.Core.Camps;
using Xunit;
using static Everest.Tests.Camps.Recorded;

namespace Everest.Tests.Camps;

/// <summary>What's in a camp's tent (#454, today's <c>TentKit</c>), and the stove's steam
/// (today's <c>Steam</c>): the same as today's, and placed as today's tests ask.</summary>
public class TentKitTests
{
    public static TheoryData<int> Kits => [0, 1];

    [Theory]
    [MemberData(nameof(Kits))]
    public void Is_made_as_todays(int at)
    {
        var recorded = Json.GetProperty("kits")[at];
        var kit = new TentKit(Form, recorded.GetProperty("guitar").GetBoolean(), recorded.GetProperty("modelled").GetBoolean());
        Assert.Equal(recorded.GetProperty("triangles").GetInt32(), kit.Triangles);
        Same(recorded.GetProperty("cloth"), kit.Cloth, "cloth");
        Same(recorded.GetProperty("metal"), kit.Metal, "metal");
        Same(recorded.GetProperty("flame"), kit.Flame, "flame");
        Same(recorded.GetProperty("globe"), kit.Globe, "globe");
        Same(recorded.GetProperty("boots"), kit.Boots, "boots");
        var pouches = recorded.GetProperty("pouches");
        Assert.Equal(pouches.GetArrayLength(), kit.Pouches.Count);
        for (var index = 0; index < kit.Pouches.Count; index++)
        {
            Same(pouches[index], kit.Pouches[index], $"pouch {index}");
        }
        var canisters = recorded.GetProperty("canisters");
        Assert.Equal(canisters.GetArrayLength(), kit.Canisters.Count);
        for (var index = 0; index < kit.Canisters.Count; index++)
        {
            Same(canisters[index], kit.Canisters[index], $"canister {index}");
        }
    }

    [Fact]
    public void Stands_the_pack_where_todays_stands_it()
    {
        Near(Json.GetProperty("packStanding"), TentKit.PackStanding(), 1e-8, "the pack's place");
    }

    [Fact]
    public void Puffs_the_steam_from_where_todays_puffs_it()
    {
        var steam = new Steam(TentKit.Stove.Across, 0.275, -TentKit.Stove.Along, 0.065);
        var puffs = Json.GetProperty("puffs");
        var starts = puffs.GetProperty("starts");
        Assert.Equal(starts.GetArrayLength(), steam.Starts.Length * 3);
        for (var index = 0; index < steam.Starts.Length; index++)
        {
            Near(starts[3 * index].GetDouble(), steam.Starts[index].X, 1e-8, $"puff {index} x");
            Near(starts[3 * index + 1].GetDouble(), steam.Starts[index].Y, 1e-8, $"puff {index} y");
            Near(starts[3 * index + 2].GetDouble(), steam.Starts[index].Z, 1e-8, $"puff {index} z");
        }
        var seeds = puffs.GetProperty("seeds");
        Assert.Equal(seeds.GetArrayLength(), steam.Seeds.Length);
        for (var index = 0; index < steam.Seeds.Length; index++)
        {
            Near(seeds[index].GetDouble(), steam.Seeds[index], 1e-8, $"puff {index}'s seed");
        }
    }

    [Fact]
    public void Stands_the_pack_on_the_floor_against_the_wall_behind_the_seat()
    {
        var standing = TentKit.PackStanding();
        Near(TentKit.Pack.Across, standing.Origin.X, 0.005, "the pack's place across");
        Assert.True(standing.Origin.Y >= 0);
        Near(-TentKit.Pack.Along, standing.Origin.Z, 0.005, "the pack's place along");
        // Behind the seat, on the wall's side of it.
        Assert.True(TentKit.Pack.Along > TentKit.Seat.Along);
        Assert.True(TentKit.Pack.Across < TentKit.Seat.Across);
        // Its top leant onto the wall, not away from it, and its foot on the floor by the wall.
        var top = standing.Point(new Everest.Core.Climbers.V3(0, 0.78, 0.075));
        Assert.True(top.X < TentKit.Pack.Across);
        var foot = standing.Point(new Everest.Core.Climbers.V3(-TentKit.Pack.Foot, 0, 0.075));
        Near(0, foot.Y, 5e-4, "the pack's foot on the floor");
    }

    [Fact]
    public void Leaves_out_the_boxes_drawn_for_the_pack_where_its_model_stands()
    {
        Assert.True(new TentKit(Form, false, true).Triangles < new TentKit(Form, false, false).Triangles);
    }

    [Fact]
    public void Flickers_its_flame_about_its_full_light()
    {
        for (var seconds = 0.0; seconds < 3; seconds += 0.01)
        {
            Assert.InRange(TentKit.Flicker(seconds), 0.7, 1.0);
        }
    }
}
