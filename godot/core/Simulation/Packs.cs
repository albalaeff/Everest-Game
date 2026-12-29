using System.Globalization;
using System.Text.Json;

namespace Everest.Simulation;

/// <summary>
/// The packs: what each climber chose to carry, and what the camps hold. A climber packs at Base
/// Camp before they set off, and again at every camp: standing in a camp's stretch, on their feet,
/// they take an item from its store or leave one there, one at a time. Anywhere, they drink their
/// water and eat their food. Each step the rule tells the body the load on its shoulders and the
/// slope physics what's on the harness, so a litre drunk is a kilogram less to carry, a jumar left
/// in the tent climbs no rope, and a second ice tool is a second pick in the ice. It runs before
/// the oxygen, the body and the physics, which read this step what it set. The bottles of oxygen
/// are the oxygen system's to count: the pack weighs what it shows. A kit a rescue has used up,
/// the first-aid kit on a casualty or the rescue kit left on the ice as a rescue line, is out of
/// the pack: the physics says how many each climber has used, and the pack takes them out (#241).
/// </summary>
public sealed class Packs : IRule, IFlasks
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "packs";

    /// <summary>What a climber chooses to carry or leave, in this order: the jumar, a second ice
    /// tool, litres of water, bars of food and bottles of oxygen; and the kits a rescue takes
    /// (#241), a first-aid kit, with a tourniquet, a splint and dressings for one casualty, and a
    /// rescue kit, a rope with its pulleys and two ice screws for one rescue line. What every
    /// climber wears and carries anyway, the ice axe among it, is their body's own load.</summary>
    public static readonly IReadOnlyList<PackItem> PackItems =
    [
        PackItem.Jumar,
        PackItem.IceTool,
        PackItem.Water,
        PackItem.Food,
        PackItem.Oxygen,
        PackItem.FirstAid,
        PackItem.RescueKit,
    ];

    /// <summary>Whether the carried count supports using one provision now.</summary>
    public static bool CanUse(PackItem item, double count) => item switch
    {
        PackItem.Water => count > 0,
        PackItem.Food => count >= 1,
        _ => false,
    };

    private static readonly KitsUsed NoneUsed = new(0, 0);

    private readonly PackNumbers _numbers;
    private readonly IShoulders _shoulders;
    private readonly IHarness _harness;
    private readonly IBottles _bottles;
    private readonly OrderedDictionary<string, PackState> _packs = new(StringComparer.Ordinal);
    private List<CampState> _camps = [];

    public Packs(PackNumbers numbers, IShoulders shoulders, IHarness harness, IBottles bottles)
    {
        _numbers = numbers;
        _shoulders = shoulders;
        _harness = harness;
        _bottles = bottles;
    }

    public string Name => RuleName;

    /// <summary>The state a scenario starts the packs in: each climber's within what one carries.</summary>
    public static JsonElement StartState(PackStart start, PackNumbers numbers)
    {
        foreach (var (id, @base, items) in start.Climbers)
        {
            if (!(@base >= 0))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{id} can't carry {@base} kg besides their pack"));
            }
            foreach (var item in PackItems)
            {
                var named = items.TryGetValue(item, out var count);
                if (!(named && count >= 0 && count <= numbers.Most[item]))
                {
                    // An item the pack doesn't name is JavaScript's undefined, as today's message says.
                    var what = named ? count.ToString(CultureInfo.InvariantCulture) : "undefined";
                    throw new ArgumentException($"{id} can't pack {what} of {Word(item)}");
                }
            }
        }
        return JsonState.From(new PacksSave([.. start.Climbers.Select(pack => new PackSave(pack.Id, pack.Base, pack.Items))], start.Camps));
    }

    /// <summary>What <paramref name="items"/> weigh, in kilograms.</summary>
    public static double Weight(IReadOnlyDictionary<PackItem, double> items, PackNumbers numbers) =>
        PackItems.Aggregate(0.0, (sum, item) => sum + items[item] * numbers.Weights[item]);

    public void Load(JsonElement state)
    {
        var save = JsonState.To<PacksSave>(state);
        _packs.Clear();
        foreach (var (id, @base, saved, used) in save.Climbers)
        {
            // What a pack saved before an item existed holds of it: nothing.
            var items = new OrderedDictionary<PackItem, double>();
            foreach (var item in PackItems)
            {
                items[item] = saved.GetValueOrDefault(item);
            }
            _packs[id] = new PackState(@base, items, used ?? NoneUsed);
        }
        _camps = [.. save.Camps.Select(store =>
        {
            var stock = new OrderedDictionary<PackItem, double>(store.Stock);
            foreach (var item in PackItems)
            {
                stock.TryAdd(item, 0);
            }
            return new CampState(store, stock);
        })];
    }

    public JsonElement Save() =>
        JsonState.From(new PacksSave(
            [
                .. _packs.Select(pair => new PackSave(
                    pair.Key,
                    pair.Value.Base,
                    pair.Value.Items,
                    pair.Value.Used.FirstAid + pair.Value.Used.RescueKit == 0 ? null : pair.Value.Used)),
            ],
            [.. _camps.Select(camp => camp.Store with { Stock = camp.Stock })]));

    public void Advance(Moment moment)
    {
        // Physics records kit use after Packs runs. Reconcile it before handling camp transfers.
        foreach (var (id, pack) in _packs)
        {
            Spend(id, pack);
        }
        foreach (var action in moment.Actions)
        {
            if (action is PackChange change)
            {
                Change(change);
            }
            else if (action is UseItem use)
            {
                Use(use);
            }
        }
        foreach (var (id, pack) in _packs)
        {
            var items = Counted(id, pack.Items);
            _shoulders.Carry(id, pack.Base + Weight(items, _numbers));
            _harness.Equip(id, new HarnessGear(
                Jumar: items[PackItem.Jumar] > 0,
                Tools: 1 + items[PackItem.IceTool],
                FirstAid: items[PackItem.FirstAid] > 0,
                RescueKit: items[PackItem.RescueKit] > 0));
        }
    }

    /// <summary>A climber's pack: what's in it and what it weighs, and the camp they stand in.</summary>
    public PackView Pack(string id)
    {
        var items = Counted(id, PackOf(id).Items);
        var camp = CampOf(id);
        return new PackView(
            items,
            Weight(items, _numbers),
            camp?.Store.Id,
            camp is null
                ? null
                : PackItems.ToDictionary(item => item, item => camp.Store.Endless.Contains(item) ? null : (double?)camp.Stock[item]));
    }

    /// <summary>The most of an item one climber carries.</summary>
    public double Most(PackItem item) => _numbers.Most[item];

    /// <summary>The litres of water a climber carries: the tents' stove melts snow into them, and a
    /// meal is cooked with it (#258).</summary>
    public double Water(string id) => PackOf(id).Items[PackItem.Water];

    /// <summary>How many more litres a climber's bottles hold.</summary>
    public double Room(string id) => Math.Max(0, _numbers.Most[PackItem.Water] - PackOf(id).Items[PackItem.Water]);

    /// <summary>Pours <paramref name="litres"/> into a climber's bottles, as far as there's room, or
    /// out of them below nought, as far as there's water.</summary>
    public void Pour(string id, double litres)
    {
        var items = PackOf(id).Items;
        items[PackItem.Water] = Math.Min(_numbers.Most[PackItem.Water], Math.Max(0, items[PackItem.Water] + litres));
    }

    /// <summary>The kits a climber has used up since the pack last counted come out of it (#241).</summary>
    private void Spend(string id, PackState pack)
    {
        var used = _harness.KitsSpent(id);
        var items = pack.Items;
        items[PackItem.FirstAid] = Math.Max(0, items[PackItem.FirstAid] - (used.FirstAid - pack.Used.FirstAid));
        items[PackItem.RescueKit] = Math.Max(0, items[PackItem.RescueKit] - (used.RescueKit - pack.Used.RescueKit));
        pack.Used = used;
    }

    /// <summary>The pack with its bottles as the oxygen system counts them now.</summary>
    private OrderedDictionary<PackItem, double> Counted(string id, OrderedDictionary<PackItem, double> items) =>
        new(items) { [PackItem.Oxygen] = _bottles.Climber(id).Bottles };

    /// <summary>In a camp, on their feet: one of an item out of its store into the pack, or back.</summary>
    private void Change(PackChange action)
    {
        var (climber, item, change) = action;
        var pack = PackOf(climber);
        var camp = CampOf(climber);
        if (camp is null)
        {
            return;
        }
        var endless = camp.Store.Endless.Contains(item);
        var have = Counted(climber, pack.Items)[item];
        if (change == PackMove.Take)
        {
            if (have + 1 > _numbers.Most[item] || (!endless && camp.Stock[item] < 1))
            {
                return;
            }
            camp.Stock[item] -= endless ? 0 : 1;
            Put(climber, pack.Items, item, have + 1);
        }
        else
        {
            if (have <= 0)
            {
                return;
            }
            // What's left of an opened litre goes back with it.
            var left = Math.Min(1, have);
            camp.Stock[item] += endless ? 0 : left;
            Put(climber, pack.Items, item, have - left);
        }
    }

    /// <summary>A drink of their water, or a bar of their food, if they have it.</summary>
    private void Use(UseItem action)
    {
        var (climber, item) = action;
        var pack = PackOf(climber);
        var (falling, dead) = _harness.Climber(climber);
        if (dead || falling)
        {
            return;
        }
        if (item == Provision.Water)
        {
            var litres = Math.Min(_numbers.Sip, pack.Items[PackItem.Water]);
            if (litres > 0)
            {
                pack.Items[PackItem.Water] -= litres;
                _shoulders.Drink(climber, litres);
            }
        }
        else if (CanUse(PackItem.Food, pack.Items[PackItem.Food]))
        {
            pack.Items[PackItem.Food] -= 1;
            _shoulders.Eat(climber, _numbers.Bar);
        }
    }

    private void Put(string id, OrderedDictionary<PackItem, double> items, PackItem item, double count)
    {
        if (item == PackItem.Oxygen)
        {
            _bottles.Stock(id, count);
        }
        else
        {
            items[item] = count;
        }
    }

    /// <summary>The camp a climber stands in, on their feet, or none.</summary>
    private CampState? CampOf(string id)
    {
        var climber = _harness.Climber(id);
        if (climber.Falling || climber.Dead || climber.DownOrCarried)
        {
            return null;
        }
        var along = _harness.Along(id);
        return _camps.FirstOrDefault(camp => along >= camp.Store.From && along <= camp.Store.To);
    }

    private PackState PackOf(string id) =>
        _packs.TryGetValue(id, out var pack) ? pack : throw new ArgumentException($"{id} has no pack on this expedition");

    /// <summary>An item as today's game writes it: <c>ice-tool</c>.</summary>
    private static string Word(PackItem item) => JsonNamingPolicy.KebabCaseLower.ConvertName(item.ToString());

    /// <summary>A climber's pack as saves keep it: with the kits the pack has counted as used up so
    /// far (#241), missing from a scenario's start and from the saves of builds before them.</summary>
    private sealed record PackSave(string Id, double Base, IReadOnlyDictionary<PackItem, double> Items, KitsUsed? Used = null);

    private sealed record PacksSave(IReadOnlyList<PackSave> Climbers, IReadOnlyList<CampStore> Camps);

    /// <summary>A climber's pack as the rule keeps it (today's <c>Pack</c>, which C# can't name
    /// beside <see cref="Pack"/>).</summary>
    private sealed class PackState(double @base, OrderedDictionary<PackItem, double> items, KitsUsed used)
    {
        public double Base { get; } = @base;

        public OrderedDictionary<PackItem, double> Items { get; } = items;

        public KitsUsed Used { get; set; } = used;
    }

    /// <summary>A camp's store as the rule keeps it: what it holds now, in the order its save names
    /// them.</summary>
    private sealed record CampState(CampStore Store, OrderedDictionary<PackItem, double> Stock);
}
