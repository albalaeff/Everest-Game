using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>
/// The camps' tents, as a rule of the core: a climber on their feet at a tent's door goes in, and
/// comes out when they choose; one knocked off their feet, or stood somewhere else, is out. Inside
/// they stay put, under cover, and take up a chore at a time. The stove melts snow into their
/// bottles and cooks a meal, burning the camp's gas as it goes: a flame that runs out of gas
/// leaves the pot as it was. A meal takes its water from the bottles, and feeds the body when it's
/// done. A sleeper sleeps through the mountain's own time while any player is awake; once every
/// living player sleeps, the clock skips to the first of them to wake
/// (<see cref="MountainClock.Skip"/>, the night camp skips), and the Sherpa sleeps through it with
/// them. The guitar only passes the time. It runs after the clock and the packs, whose bottles it
/// fills, and before the body, which sleeps this step, and the slope physics, which keeps whoever is
/// inside where they are. Its numbers are handed to it; who's inside, their chores and the camps'
/// gas and meals are its state, which a scenario starts and a save keeps. A save from before it
/// existed goes on with the camps as the route pitches them (<see cref="Missing"/>).
/// </summary>
public sealed class Tents : IRule
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "tents";

    /// <summary>What a climber does in a tent that takes time, in this order: melts snow into their
    /// bottles, cooks a meal and eats it, naps, sleeps until the alarm, or plays the camp's guitar.
    /// Every <see cref="Chore"/> but its Stop, which is the action's own.</summary>
    public static readonly IReadOnlyList<Chore> Chores = [Chore.Melt, Chore.Cook, Chore.Nap, Chore.Sleep, Chore.Guitar];

    /// <summary>Less than this of a chore's time or a camp's gas is none: sums of fractions end a
    /// hair off.</summary>
    private const double Spent = 1e-6;

    private readonly TentNumbers _numbers;
    private readonly MountainClock _clock;
    private readonly ICampground _ground;
    private readonly IFlasks _flasks;
    private readonly ISleeper _sleeper;
    /// <summary>The camps as the route pitches them: what a save from before the tents goes on with.</summary>
    private readonly TentStart _pitched;
    private readonly OrderedDictionary<string, Dweller> _inside = new(StringComparer.Ordinal);
    private List<CampState> _camps = [];
    private IReadOnlyList<string> _npcs = [];

    public Tents(TentNumbers numbers, MountainClock clock, ICampground ground, IFlasks flasks, ISleeper sleeper, TentStart pitched)
    {
        _numbers = numbers;
        _clock = clock;
        _ground = ground;
        _flasks = flasks;
        _sleeper = sleeper;
        _pitched = pitched;
    }

    public string Name => RuleName;

    /// <summary>The state a scenario starts the tents in: the camps pitched and stocked, nobody inside.</summary>
    public static JsonElement StartState(TentStart start)
    {
        foreach (var (id, doors, gas, meals, _) in start.Camps)
        {
            var stocked = (gas is null || gas >= 0) && (meals is null || meals >= 0);
            if (!stocked || !doors.All(door => door >= 0))
            {
                throw new ArgumentException($"The tents of {id} need doors on the ground and no stock below nought");
            }
        }
        return JsonState.From(new TentsSave(start.Camps, start.Npcs, []));
    }

    public JsonElement? Missing() => StartState(_pitched);

    public void Load(JsonElement state)
    {
        var save = JsonState.To<TentsSave>(state);
        var campIds = save.Camps.Select(camp => camp.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var dweller in save.Inside)
        {
            if (!campIds.Contains(dweller.Camp))
            {
                throw new ArgumentException($"{dweller.Id} is in a tent of {dweller.Camp}, which isn't a camp");
            }
        }

        _camps = [.. save.Camps.Select(camp => new CampState(camp))];
        _npcs = save.Npcs;
        _inside.Clear();
        foreach (var dweller in save.Inside)
        {
            _inside[dweller.Id] = dweller;
        }
    }

    public JsonElement Save() => JsonState.From(new TentsSave([.. _camps.Select(camp => camp.Saved)], _npcs, [.. _inside.Values]));

    public void Advance(Moment moment)
    {
        // The chores in hand live through this step's time before anything new begins in it.
        foreach (var dweller in _inside.Values.ToList())
        {
            if (Stays(dweller))
            {
                _ground.Shelter(dweller.Id, true);
                Work(dweller);
            }
            else
            {
                Leave(dweller.Id);
            }
        }
        foreach (var action in moment.Actions)
        {
            if (action is TentDoorway doorway)
            {
                Pass(doorway);
            }
            else if (action is TentChore chore)
            {
                Take(chore);
            }
        }
        Night();
    }

    /// <summary>A climber's tent, while they're in one.</summary>
    public TentView? Tent(string id)
    {
        if (!_inside.TryGetValue(id, out var dweller))
        {
            return null;
        }
        var camp = CampOf(dweller);
        var task = dweller.Task;
        var timed = task is not null && task.Whole > 0;
        return new TentView(
            dweller.Camp,
            dweller.Tent,
            task?.Kind,
            timed ? Math.Min(1, Math.Max(0, 1 - task!.Left / task.Whole)) : 0,
            timed ? task!.Whole : 0,
            camp.Gas,
            camp.Meals,
            camp.Guitar,
            Chores.ToDictionary(chore => chore, chore => LackOf(dweller, chore)),
            dweller.Slept);
    }

    /// <summary>The door a climber could go in at now: the nearest within reach of where they stand,
    /// on their feet on the trail, which the doors face, and outside; none for one inside, off their
    /// feet, off the trail across the glacier (#338) or away from every door, nor for one who lies
    /// with a bone broken, carries a casualty or is being carried (#241).</summary>
    public TentDoor? Door(string id)
    {
        var (falling, dead, down, carrying, onTrail, carriedBy) = _ground.Climber(id);
        if (falling || dead || down || carrying is not null || !onTrail || carriedBy is not null || _inside.ContainsKey(id))
        {
            return null;
        }
        var at = _ground.Along(id);
        TentDoor? nearest = null;
        foreach (var camp in _camps)
        {
            for (var tent = 0; tent < camp.Doors.Count; tent += 1)
            {
                var along = camp.Doors[tent];
                var away = Math.Abs(along - at);
                if (away <= _numbers.Reach && (nearest is null || away < Math.Abs(nearest.Along - at)))
                {
                    nearest = new TentDoor(camp.Id, tent, along);
                }
            }
        }
        return nearest;
    }

    /// <summary>In at the door they stand at, or out of the tent they're in.</summary>
    private void Pass(TentDoorway action)
    {
        var (climber, go) = action;
        if (go == Going.Out)
        {
            Leave(climber);
            return;
        }
        var door = Door(climber);
        if (door is not null)
        {
            _inside[climber] = new Dweller { Id = climber, Camp = door.Camp, Tent = door.Tent };
            _ground.Shelter(climber, true);
        }
    }

    private void Leave(string id)
    {
        if (_inside.Remove(id))
        {
            _ground.Shelter(id, false);
        }
    }

    /// <summary>Whether someone inside is still there: on their feet, at their tent's door.</summary>
    private bool Stays(Dweller dweller)
    {
        var (falling, dead, _, _, _, carriedBy) = _ground.Climber(dweller.Id);
        var doors = CampOf(dweller).Doors;
        double? door = dweller.Tent >= 0 && dweller.Tent < doors.Count ? doors[dweller.Tent] : null;
        return !falling
            && !dead
            && carriedBy is null
            && door is { } along
            && Math.Abs(_ground.Along(dweller.Id) - along) <= _numbers.Reach;
    }

    /// <summary>Starts a different chore if it has what it needs, or stops the chore in hand.</summary>
    private void Take(TentChore action)
    {
        var (climber, chore) = action;
        if (!_inside.TryGetValue(climber, out var dweller))
        {
            return;
        }
        if (chore == Chore.Stop)
        {
            Rest(dweller);
            return;
        }
        if (dweller.Task?.Kind == chore || LackOf(dweller, chore) is not null)
        {
            return;
        }
        Rest(dweller);
        var (melt, meal, nap) = (_numbers.Melt, _numbers.Meal, _numbers.Nap);
        if (chore == Chore.Cook)
        {
            var camp = CampOf(dweller);
            camp.Meals = camp.Meals is null ? null : camp.Meals - 1;
            _flasks.Pour(climber, -meal.Water);
        }
        var whole = chore switch
        {
            Chore.Melt => melt.Seconds,
            Chore.Cook => meal.Seconds,
            Chore.Nap => nap,
            Chore.Sleep => UntilTheAlarm,
            _ => 0,
        };
        dweller.Task = new Task(chore, whole, whole);
        if (chore is Chore.Nap or Chore.Sleep)
        {
            var now = _clock.Elapsed;
            dweller.Slept = new SleepTime(now, now);
        }
    }

    /// <summary>The mountain's seconds from now to the alarm: a whole day's when it's ringing now.</summary>
    private double UntilTheAlarm
    {
        get
        {
            var day = MountainClock.SecondsADay;
            var until = _numbers.Wake - _clock.TimeOfDay;
            var ahead = until - Math.Floor(until / day) * day;
            return ahead > Spent ? ahead : day;
        }
    }

    /// <summary>What a chore lacks to begin here, if anything (today's <c>lack</c>, which C# can't
    /// name beside the <see cref="Lack"/> it gives).</summary>
    private Lack? LackOf(Dweller dweller, Chore chore)
    {
        var camp = CampOf(dweller);
        var noGas = camp.Gas is <= Spent;
        // The first missing supply for each chore is the one the tent reports.
        return chore switch
        {
            Chore.Melt when noGas => Lack.Gas,
            Chore.Melt when _flasks.Room(dweller.Id) <= Spent => Lack.Room,
            Chore.Cook when camp.Meals is < 1 => Lack.Meals,
            Chore.Cook when _flasks.Water(dweller.Id) + Spent < _numbers.Meal.Water => Lack.Water,
            Chore.Cook when noGas => Lack.Gas,
            Chore.Guitar when !camp.Guitar => Lack.Guitar,
            _ => null,
        };
    }

    /// <summary>A step of the chore in hand: the stove burns the camp's gas, and what's done is done.</summary>
    private void Work(Dweller dweller)
    {
        var task = dweller.Task;
        if (task is null || task.Whole <= 0)
        {
            return;
        }
        var seconds = Math.Min(_clock.SecondsAStep, task.Left);
        if (task.Kind is Chore.Melt or Chore.Cook)
        {
            var gas = task.Kind == Chore.Melt ? _numbers.Melt.Gas : _numbers.Meal.Gas;
            if (!Burn(dweller, gas * seconds / task.Whole))
            {
                dweller.Task = null;
                return;
            }
        }
        else
        {
            _sleeper.Sleep(dweller.Id);
        }
        task.Left -= seconds;
        if (task.Left <= Spent)
        {
            Finish(dweller, task.Kind);
        }
    }

    /// <summary>Burns <paramref name="grams"/> of the camp's gas: false when there wasn't that much,
    /// and the flame is out.</summary>
    private bool Burn(Dweller dweller, double grams)
    {
        var camp = CampOf(dweller);
        if (camp.Gas is not { } gas)
        {
            return true;
        }
        var enough = gas + Spent >= grams;
        camp.Gas = Math.Max(0, gas - grams);
        if (camp.Gas <= Spent)
        {
            camp.Gas = 0;
        }
        return enough;
    }

    private void Finish(Dweller dweller, Chore chore)
    {
        if (chore == Chore.Melt)
        {
            _flasks.Pour(dweller.Id, _numbers.Melt.Litres);
        }
        else if (chore == Chore.Cook)
        {
            _sleeper.Eat(dweller.Id, _numbers.Meal.Kcal);
        }
        Rest(dweller);
    }

    /// <summary>Puts the chore in hand down: a sleeper wakes now.</summary>
    private void Rest(Dweller dweller)
    {
        if (dweller.Task is { Kind: Chore.Nap or Chore.Sleep } && dweller.Slept is { } slept)
        {
            dweller.Slept = slept with { To = _clock.Elapsed };
        }
        dweller.Task = null;
    }

    /// <summary>Once every living player sleeps, the clock skips to the first of them to wake:
    /// everyone asleep sleeps through it, and so do the climbers an agent steers.</summary>
    private void Night()
    {
        var living = _ground.Climbers;
        var players = living.Where(id => !_npcs.Contains(id)).ToList();
        var sleepers = new List<(Dweller Dweller, Task Task)>();
        foreach (var dweller in _inside.Values)
        {
            if (dweller.Task is { Kind: Chore.Nap or Chore.Sleep } task)
            {
                sleepers.Add((dweller, task));
            }
        }
        bool Asleep(string id) => sleepers.Any(sleeper => sleeper.Dweller.Id == id);
        if (players.Count == 0 || !players.All(Asleep))
        {
            return;
        }
        // JavaScript's Math.min of nothing is +∞, where LINQ's Min throws.
        var skipped = sleepers.Count == 0 ? double.PositiveInfinity : sleepers.Min(sleeper => sleeper.Task.Left);
        if (!(skipped > Spent))
        {
            return;
        }
        _clock.Skip(skipped);
        foreach (var (dweller, task) in sleepers)
        {
            _sleeper.Sleep(dweller.Id);
            task.Left -= skipped;
            if (task.Left <= Spent)
            {
                Rest(dweller);
            }
        }
        foreach (var id in living)
        {
            if (_npcs.Contains(id))
            {
                _sleeper.Sleep(id);
            }
        }
    }

    private CampState CampOf(Dweller dweller) =>
        _camps.FirstOrDefault(camp => camp.Id == dweller.Camp)
        ?? throw new ArgumentException($"{dweller.Id} is in a tent of {dweller.Camp}, which isn't a camp");

    /// <summary>A chore in hand, as saves keep it: the mountain's seconds it began with and has left.</summary>
    private sealed class Task(Chore kind, double whole, double left)
    {
        public Chore Kind { get; } = kind;

        public double Whole { get; } = whole;

        public double Left { get; set; } = left;
    }

    /// <summary>Someone in a tent, as saves keep them.</summary>
    private sealed class Dweller
    {
        public required string Id { get; init; }

        public required string Camp { get; init; }

        public required int Tent { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public Task? Task { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public SleepTime? Slept { get; set; }
    }

    /// <summary>A camp's tents as the rule keeps them: their gas and meals, which run down.</summary>
    private sealed class CampState(TentCamp camp)
    {
        public string Id { get; } = camp.Id;

        public IReadOnlyList<double> Doors { get; } = camp.Doors;

        public double? Gas { get; set; } = camp.Gas;

        public double? Meals { get; set; } = camp.Meals;

        public bool Guitar { get; } = camp.Guitar;

        public TentCamp Saved => new(Id, Doors, Gas, Meals, Guitar);
    }

    private sealed record TentsSave(IReadOnlyList<TentCamp> Camps, IReadOnlyList<string> Npcs, IReadOnlyList<Dweller> Inside);
}
