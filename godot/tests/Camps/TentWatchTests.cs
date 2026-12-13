using Everest.Core.Camps;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Camps;

/// <summary>The tent the player is at, frame to frame (#454, today's <c>lightTents</c>), and the
/// light of the camps' tents (today's <c>DayLight</c> and <c>SceneLight.shelter</c>).</summary>
public class TentWatchTests
{
    private static readonly TentStand Tent = new("base-camp", 0, new V3(-1.9, 0, -8.1), 1.675, true);

    private static Passing Through(double inside) => new(null, null, 0, inside, Tent, inside >= 1 ? Passage.Inside : Passage.GoingIn, 0);

    [Fact]
    public void Lights_the_lantern_once_it_is_dark_enough_and_they_are_awake()
    {
        var watch = new TentWatch();
        Assert.Equal(KitState.Before, watch.Kit);
        Assert.False(watch.Watch(0.016, null, null, TentWatch.LanternFrom - 0.01).Lit);
        Assert.True(watch.Watch(0.016, null, null, TentWatch.LanternFrom).Lit);
        // Asleep, the eyes shut over a second or two and the lantern goes out with them.
        var sleeping = new InTent("base-camp", 0, "sleep", null, null, 0.2);
        var kit = watch.Watch(0.1, sleeping, Through(1), 1);
        Assert.True(kit.Lit);
        for (var frame = 0; frame < 120; frame++)
        {
            kit = watch.Watch(1 / 60.0, sleeping, Through(1), 1);
        }
        Assert.True(watch.Shut > 0.5);
        Assert.False(kit.Lit);
        // Awake again, they open as quickly.
        for (var frame = 0; frame < 120; frame++)
        {
            kit = watch.Watch(1 / 60.0, sleeping with { Chore = null }, Through(1), 1);
        }
        Assert.True(watch.Shut < 0.1);
        Assert.True(kit.Lit);
    }

    [Fact]
    public void Burns_the_stove_while_they_melt_or_cook_its_steam_rising_as_the_chore_goes_on()
    {
        var watch = new TentWatch();
        var early = watch.Watch(0.016, new InTent("camp-1", 0, "melt", 400, 3, 0.1), Through(1), 0);
        Assert.True(early.Burning);
        Assert.Equal(0.55, early.Steam, 12);
        var late = watch.Watch(0.016, new InTent("camp-1", 0, "cook", 400, 3, 0.9), Through(1), 0);
        Assert.True(late.Burning);
        Assert.Equal(0.95, late.Steam, 12);
        var resting = watch.Watch(0.016, new InTent("camp-1", 0, "nap", 400, 3, 0.5), Through(1), 0);
        Assert.False(resting.Burning);
        Assert.Equal(0, resting.Steam);
        // Out of the tent the stove goes out with them.
        Assert.False(watch.Watch(0.016, null, null, 0).Burning);
    }

    [Fact]
    public void Leaves_the_boots_in_the_vestibule_once_they_are_more_than_half_way_in()
    {
        var watch = new TentWatch();
        var tent = new InTent("base-camp", 0, null, null, null, 0);
        Assert.False(watch.Watch(0.016, tent, Through(0.4), 0).Home);
        Assert.True(watch.Watch(0.016, tent, Through(0.6), 0).Home);
        Assert.False(watch.Watch(0.016, null, null, 0).Home);
    }

    [Fact]
    public void Shows_the_camps_meals_and_two_canisters_then_one_past_half_the_gas_then_none()
    {
        var watch = new TentWatch();
        Assert.Equal((TentWatch.MealsUncounted, 2), Counted(watch.Watch(0.016, new InTent("camp-1", 0, null, null, null, 0), Through(1), 0)));
        Assert.Equal((5, 2), Counted(watch.Watch(0.016, new InTent("camp-1", 0, null, 800, 5, 0), Through(1), 0)));
        Assert.Equal((5, 2), Counted(watch.Watch(0.016, new InTent("camp-1", 0, null, 401, 5, 0), Through(1), 0)));
        Assert.Equal((4, 1), Counted(watch.Watch(0.016, new InTent("camp-1", 0, null, 400, 4, 0), Through(1), 0)));
        Assert.Equal((0, 0), Counted(watch.Watch(0.016, new InTent("camp-1", 0, null, 0, 0, 0), Through(1), 0)));
        // Out and in again: the gas they come in to is counted afresh.
        watch.Watch(0.016, null, null, 0);
        Assert.Equal((2, 2), Counted(watch.Watch(0.016, new InTent("camp-1", 0, null, 300, 2, 0), Through(1), 0)));
    }

    [Fact]
    public void Turns_the_lamps_on_and_the_daylight_off_round_sunset_as_todays()
    {
        Assert.Equal(1, TentLight.Lamps(-0.2));
        Assert.Equal(1, TentLight.Lamps(-0.05));
        Assert.Equal(0.5, TentLight.Lamps(0.025), 12);
        Assert.Equal(0, TentLight.Lamps(0.1));
        Assert.Equal(0, TentLight.Daylight(-0.12));
        Assert.Equal(0.5, TentLight.Daylight(0), 12);
        Assert.Equal(1, TentLight.Daylight(0.3));
    }

    [Fact]
    public void Lets_the_sun_and_the_sky_through_the_gold_fly_and_opens_the_eyes_inside_by_day()
    {
        var shelter = TentLight.Shelter(new V3(2, 2, 2), new V3(0.2, 0.3, 0.5), 1);
        // The sun at 0.45 of itself overhead, half the sky, through the fly's gold.
        Assert.Equal((2 * 0.45 + 0.1) * 1, shelter.X, 12);
        Assert.Equal((2 * 0.45 + 0.15) * 0.76, shelter.Y, 12);
        Assert.Equal((2 * 0.45 + 0.25) * 0.36, shelter.Z, 12);
        // Under the horizon the sun counts only its 0.2.
        Assert.Equal(2 * 0.2 + 0.1, TentLight.Shelter(new V3(2, 2, 2), new V3(0.2, 0.3, 0.5), -0.3).X, 12);
        Assert.Equal(1, TentLight.Adapted(0, 1, 0));
        Assert.Equal(2.9, TentLight.Adapted(1, 1, 0), 12);
        Assert.Equal(1, TentLight.Adapted(1, 0, 0));
        Assert.Equal(0, TentLight.Adapted(1, 1, 1));
    }

    private static (int Meals, int Canisters) Counted(KitState kit) => (kit.Meals, kit.Canisters);
}
