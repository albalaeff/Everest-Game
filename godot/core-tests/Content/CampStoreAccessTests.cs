using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

public class CampStoreAccessTests
{
    [Fact]
    public void AClimberDownAtBaseCampCannotExchangeItemsWithTheStore()
    {
        const string player = Packed.Player;
        var (expedition, rules) = Packed.Climb();
        var before = rules.Packs.Pack(player);
        Assert.Equal("base-camp", before.Camp);
        Assert.Equal(0, before.Items[PackItem.IceTool]);
        Assert.Equal(1, before.Items[PackItem.Jumar]);
        rules.Physics.Injure(player, InjuryPart.Leg, InjuryKind.Fracture, expedition.Step);
        Assert.True(rules.Physics.Climber(player).Down);

        expedition.Advance([
            Packed.Take(PackItem.IceTool),
            new PackChange(player, PackItem.Jumar, PackMove.Leave),
        ]);

        var after = rules.Packs.Pack(player);
        Assert.Equal(0, after.Items[PackItem.IceTool]);
        Assert.Equal(1, after.Items[PackItem.Jumar]);
        Assert.Null(after.Camp);
        Assert.Null(after.Stock);

        expedition.Advance([new UseItem(player, Provision.Water)]);
        Assert.True(rules.Packs.Pack(player).Items[PackItem.Water] < before.Items[PackItem.Water]);
    }
}
