using System;

namespace Everest.Core.Kathmandu;

internal enum Trade { Clerk, Keeper, Passenger, Runner, Guide, Visitor, Neighbour, Pilgrim, Vendor, Supplier, Buyer }
internal enum Errand { Home, Prepare, Meet, Deliver, Sell, Buy, Eat, Rest, Visit, Guide, Compare, Inspect, Circuit, Queue, Close }
internal readonly record struct Appointment(int Start, Errand Task);

/// <summary>One identity per route, independent of the pooled rig. A plan alone earns nothing.</summary>
internal sealed class Resident
{
    private static readonly string[] Names = ["Asha", "Kiran", "Nima", "Samir", "Tara", "Ravi", "Suman", "Pema",
        "Binita", "Roshan", "Anita", "Amit", "Sita", "Suraj", "Pratima", "Milan", "Rina", "Sunil", "Kusum", "Anil"];
    private static readonly string[] Families = ["shares a flat with a cousin", "takes lunch to a sister",
        "works near a parent's home", "shares errands with a partner", "lives above a brother's shop"];
    public readonly int Id, Age;
    public readonly string Name, Family;
    public readonly Trade Job;
    public readonly Appointment[] Day;
    public Errand Goal { get; private set; }
    public int Hunger { get; private set; }
    public int Fatigue { get; private set; }
    public int Money { get; private set; }
    public int Social { get; private set; }
    public int Mood { get; private set; }
    public bool Travelling { get; private set; }
    public int Visits { get; private set; }
    public bool ReadyToSell => Job == Trade.Vendor && Goal == Errand.Sell && _done;
    // Local movement has no economic effect. A failed appointment waits for Plan's retry.
    public bool BetweenVisits => _done && Goal is not (Errand.Home or Errand.Close)
        && Job is Trade.Passenger or Trade.Runner or Trade.Neighbour or Trade.Guide or Trade.Visitor;
    private int _slot = -1, _last = -1, _retry;
    private bool _done;

    public Resident(int id, Trade job)
    {
        Id = id;
        Job = job;
        Name = job switch { Trade.Vendor => "Mira", Trade.Buyer => "Jo", Trade.Supplier => "Hari",
            _ => Names[id * 7 % Names.Length] };
        Family = job switch { Trade.Vendor => "helps her brother with school pickup", Trade.Buyer => "finishing her mother’s sketchbook",
            Trade.Supplier => "shares a home with a cousin", _ => Families[(id / 3) % Families.Length] };
        Age = job switch { Trade.Vendor => 38, Trade.Buyer => 29, Trade.Supplier => 35, _ => 21 + id * 13 % 44 };
        Money = 100 + id * 17 % 130;
        Mood = 43 + id * 23 % 45;
        Hunger = 15 + id * 19 % 30;
        Fatigue = id * 13 % 34;
        Social = id * 11 % 50;
        int offset = id * 7 % 25 - 12;
        var work = job switch
        {
            Trade.Pilgrim => Errand.Circuit, Trade.Supplier => Errand.Deliver, Trade.Buyer => Errand.Buy,
            Trade.Vendor or Trade.Keeper => Errand.Sell, Trade.Passenger => Errand.Queue,
            Trade.Guide => Errand.Guide, Trade.Visitor => Errand.Compare, Trade.Neighbour => Errand.Visit,
            _ => Errand.Inspect
        };
        Day = [new(0, Errand.Home), new(335 + offset, Errand.Prepare), new(415 + offset, work),
            new(580 + offset, Errand.Meet), new(740 + offset, Errand.Eat),
            new(825 + offset, work), new(970 + offset, Errand.Rest),
            new(1040 + offset, work), new(1150 + offset, Errand.Close), new(1240 + offset, Errand.Home)];
        // People walk round the stupa from before dawn until after dark, most of all early and late.
        if (job == Trade.Pilgrim)
            Day = [new(0, Errand.Home), new(290 + offset, Errand.Circuit), new(545 + 2 * offset, Errand.Rest), new(575 + 2 * offset, Errand.Circuit),
                new(745 + 2 * offset, Errand.Eat), new(785 + 2 * offset, Errand.Circuit), new(930 + 2 * offset, Errand.Rest), new(955 + 2 * offset, Errand.Circuit),
                new(1235 + offset, Errand.Home)];
    }

    private void Elapse(int now)
    {
        if (_last < 0) _last = now;
        int steps = (now - _last) / 5;
        _last += steps * 5;
        Hunger = Math.Min(100, Hunger + 2 * steps);
        Fatigue = Math.Min(100, Fatigue + steps);
        Social = Math.Min(100, Social + steps);
    }

    private Errand Choose(Errand task, CityDay day)
    {
        if (task is Errand.Home or Errand.Close or Errand.Circuit) return task;
        if (day.Bandh && Job is Trade.Buyer or Trade.Supplier or Trade.Vendor) return Errand.Rest;
        if (Hunger >= 80 || task == Errand.Eat) return Errand.Eat;
        if (Fatigue >= 85 || Mood < 25) return Errand.Rest;
        if (task == Errand.Buy && (Money < day.Price || day.Stock == 0)) return Errand.Compare;
        if (Social >= 80 || day.Festival.Length > 0 && task == Errand.Rest) return Errand.Meet;
        return task;
    }

    // Re-evaluate only on a new appointment or a bounded retry. Repeated physics frames
    // and crossing a rig activation radius cannot generate new work or duplicate receipts.
    public bool Plan(CityDay day)
    {
        Elapse(day.TotalMinutes);
        int i = Day.Length - 1;
        while (Day[i].Start > day.Minute) i--;
        int key = day.Day * Day.Length + i;
        if (key == _slot && (_done || Travelling || day.TotalMinutes < _retry)) return false;
        _slot = key;
        _done = false;
        Travelling = true;
        Goal = Choose(Day[i].Task, day);
        return true;
    }

    public void Greet()
    {
        Social = Math.Max(0, Social - 35);
        Mood = Math.Min(100, Mood + 6);
    }

    public void Finish(CityDay day, bool reached, Resident? seller = null)
    {
        if (!Travelling) return;
        Travelling = false;
        _done = reached && Resolve(day, seller);
        if (!_done)
        {
            _retry = day.TotalMinutes + 4 + Id % 3;
            Mood = Math.Max(0, Mood - 6);
            return;
        }
        Visits++;
        Mood = Math.Min(100, Mood + 3);
    }

    private bool Resolve(CityDay day, Resident? seller)
    {
        switch (Goal)
        {
            case Errand.Buy:
                int price = day.Price;
                if (seller is not { ReadyToSell: true } || !day.Buy(Money)) return false;
                Money -= price;
                seller.Money += price;
                Hunger = Math.Max(0, Hunger - 35);
                break;
            case Errand.Deliver:
                if (seller is not { ReadyToSell: true, Money: >= 12 } || !day.Deliver()) return false;
                seller.Money -= 12;
                Money += 12;
                break;
            case Errand.Eat: Hunger = 5; break; // Packed meal.
            case Errand.Home: Fatigue = 0; Hunger = 10; break;
            case Errand.Rest: Fatigue = 5; Mood = Math.Max(45, Mood); break;
            case Errand.Meet: case Errand.Visit: Greet(); break;
            case Errand.Guide: case Errand.Inspect: Money += 10; break;
            case Errand.Circuit: Fatigue = Math.Min(100, Fatigue + 12); break;
        }
        return true;
    }
}
