using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Climbing;
using Everest.Core;
using Everest.Physics;
using Everest.Simulation;
using CoreBody = Everest.Simulation.BodyView;
using CorePack = Everest.Simulation.PackView;

namespace Everest.Interface;

/// <summary>
/// The climb's sheets filled from the C# core as it stands (#406): the player's pack, with the camp's
/// store when they're at one, and their body as they feel it, as today's game's inventory card and
/// self-check show them. The pack's actions go back the other way, by an item's name in
/// content/pack.json.
/// </summary>
public static class ClimbViews
{
    /// <summary>What every climber wears and carries anyway, outside the pack (content/pack.json's
    /// <c>worn.*</c>).</summary>
    public static readonly IReadOnlyList<string> Worn = ["ice-axe", "crampons", "harness", "helmet", "headlamp"];

    /// <summary>The player's pack: where they stand, each item with what the camp holds of it and
    /// whether one can be left there or taken, and the pack's weight with the load besides it.</summary>
    public static PackView Pack(Climb climb, Words words)
    {
        var packs = climb.Rules.Packs;
        var pack = packs.Pack(climb.Player);
        var where = pack.Camp is { } camp
            ? words.Pack.Say("where.camp", ("camp", words.Pack.Say($"camp.{camp}")))
            : words.Pack.Say("where.route");
        var carried = climb.Mountain.Route.Packs.FirstOrDefault(of => of.Id == climb.Player)?.Base ?? 0;
        return new PackView(
            where,
            [.. Packs.PackItems.Select(item => Row(item, pack, packs.Most(item), words))],
            Worn,
            Rounded(pack.Weight),
            Rounded(carried + pack.Weight));
    }

    /// <summary>The player's self-check reads both their condition and the injuries from their falls.</summary>
    public static BodyView Body(Climb climb, Words words) =>
        Body(climb.Rules.Body.Climber(climb.Player), climb.Physics.Climber(climb.Player).Injuries);

    public static BodyView Body(CoreBody body, IReadOnlyList<Injury> injuries) => new(
        Readouts.Word(body.Tiredness),
        Readouts.SelfCheck(body.Symptoms, injuries),
        (int)Math.Round(body.Oximeter),
        Readouts.Word(body.Pace));

    /// <summary>The pack's item called <paramref name="name"/> in content/pack.json.</summary>
    public static PackItem Item(string name) => Packs.PackItems.First(item => Readouts.Word(item) == name);

    /// <summary>The player uses the water or the food called <paramref name="name"/>.</summary>
    public static void Use(Climb climb, string name)
    {
        var item = Item(name);
        if (item is PackItem.Water or PackItem.Food)
        {
            climb.Send(new UseItem(climb.Player, item == PackItem.Water ? Provision.Water : Provision.Food));
        }
    }

    /// <summary>The player takes one of <paramref name="name"/> from the camp's store, or leaves one there.</summary>
    public static void Move(Climb climb, string name, bool take) =>
        climb.Send(new PackChange(climb.Player, Item(name), take ? PackMove.Take : PackMove.Leave));

    /// <summary>An item's row as today's inventory card has it.</summary>
    private static PackRow Row(PackItem item, CorePack pack, double most, Words words)
    {
        var count = pack.Items[item];
        var atCamp = pack.Stock is not null;
        double? held = null;
        string? store = null;
        if (pack.Stock is { } stock)
        {
            held = stock[item];
            store = held is { } left ? words.Pack.Say("store", ("count", Rounded(left))) : words.Pack.Say("store-endless");
        }
        var (less, more) = Readouts.LeaveTake(count, most, atCamp, held);
        return new PackRow(Readouts.Word(item), Rounded(count), item is PackItem.Water or PackItem.Food && count > 0, store, less, more);
    }

    private static double Rounded(double value) => Math.Round(value * 10) / 10;
}
