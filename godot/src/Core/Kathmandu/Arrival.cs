using System;
using System.IO;
using Everest.Simulation;

namespace Everest.Core.Kathmandu;

public sealed record Supply(string Name, PackItem Item, int Count, int Price);

/// <summary>One expedition's shopping list. Receipts set a minimum in the next pack editor.
/// The guide's basic ration (two bars and two litres) is included in the food/water targets.</summary>
public sealed class Arrival
{
    public const int Budget = 24000;
    public static readonly Supply[] Stock =
    [
        new("Second ice tool", PackItem.IceTool, 1, 8500),
        new("Rescue kit", PackItem.RescueKit, 1, 6400),
        new("Oxygen cylinder", PackItem.Oxygen, 1, 11500),
        new("Two extra trail bars", PackItem.Food, 4, 600),
        new("Extra litre of water", PackItem.Water, 3, 150)
    ];

    private const string Filename = "kathmandu.txt";
    private int _items;
    public bool Cleared { get; private set; }
    public int Cash { get; private set; } = Budget;
    public void Clear() => Cleared = true;
    public bool Stowed { get; private set; }

    public bool Stow()
    {
        if (!Cleared || Stowed) return false;
        Stowed = true;
        return true;
    }

    public bool Has(int index) => (_items & (1 << index)) != 0;

    public bool Buy(int index)
    {
        if (!Cleared || (uint)index >= Stock.Length || Has(index) || Stock[index].Price > Cash)
            return false;
        _items |= 1 << index;
        Cash -= Stock[index].Price;
        return true;
    }

    public enum PurchaseResult { Unavailable, SaveFailed, Saved }

    public PurchaseResult BuyAndSave(int index, string folder)
    {
        // Stage the receipt until disk accepts it. The current trip remains usable even
        // when the save path cannot be read back.
        var staged = (Arrival)MemberwiseClone();
        if (!staged.Buy(index)) return PurchaseResult.Unavailable;
        if (!staged.Save(folder)) return PurchaseResult.SaveFailed;
        (_items, Cash) = (staged._items, staged.Cash);
        return PurchaseResult.Saved;
    }

    public double Packed(PackItem item, double current)
    {
        int i = Array.FindIndex(Stock, s => s.Item == item);
        return i >= 0 && Has(i) ? Math.Max(Stock[i].Count, current) : current;
    }

    // KTM1 saves predate the suitcase. Upgrade only once it is in the car.
    public string Write() => !Cleared ? "" : Stowed ? $"KTM2:{_items}" : $"KTM1:{_items}";
    public static Arrival Read(string data)
    {
        var trip = new Arrival();
        bool stowed = data.StartsWith("KTM2:", StringComparison.Ordinal);
        if ((stowed || data.StartsWith("KTM1:", StringComparison.Ordinal)) && int.TryParse(data.AsSpan(5), out var flags)
            && flags >= 0 && flags < 1 << Stock.Length)
        {
            trip.Clear();
            for (int i = 0; i < Stock.Length; i++)
                if ((flags & (1 << i)) != 0 && !trip.Buy(i)) return new Arrival();
            if (stowed) trip.Stow();
        }
        return trip;
    }

    public static Arrival Load(string folder)
    {
        try { return Read(File.ReadAllText(Path.Combine(folder, Filename))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new Arrival(); }
    }

    public bool Save(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, Filename);
            File.WriteAllText(file + ".tmp", Write());
            File.Move(file + ".tmp", file, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}

public static class Tyre
{
    // Friction circle in the wheel's contact plane. Limit the small-speed gain to keep
    // the impulse below the momentum of a quarter of the loaded vehicle per physics tick.
    public static (double Along, double Across) Forces(double load, double speed, double slip,
        double drive, double brake, double grip)
    {
        if (load <= 0) return (0, 0);
        double lateral = -Math.Atan2(slip, Math.Max(4.5, Math.Abs(speed))) * 46000;
        double rolling = 0.016 * load * Math.Clamp(speed * 3, -1, 1);
        double longitudinal = drive - rolling - Math.Clamp(speed * 12000, -brake * 4800, brake * 4800);
        double request = Math.Sqrt(lateral * lateral + longitudinal * longitudinal);
        double share = Math.Min(1, grip * load / Math.Max(1, request));
        return (longitudinal * share, lateral * share);
    }
}
