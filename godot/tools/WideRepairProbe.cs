using Everest.Agents;
using Everest.Climbing;
using Everest.Physics;
using Everest.Simulation;
using Godot;

// Seed 1, fresh climb. The driver's "holding F" event alone cannot establish what F did.
// Measure the wait and actual hauling in simulation steps, independent of frame rate.
public partial class WideRepairProbe : Node
{
    private const string Wide = "wide-crevasse";
    private Climb _climb = null!;
    private int _last = -1;
    private bool _crossing;
    private int _ready;
    private int _joint;
    private int _whole;
    private double _raised;

    public override void _Ready() => _climb = GetNode<Climb>("../Climb");

    public string Check()
    {
        var step = _climb.Solo.Step;
        if (step == _last)
        {
            return "";
        }
        if (step != _last + 1 || _climb.Immortal || !_climb.Assisted || _climb.Sherpa is not { } sherpa)
        {
            return $"Expected consecutive steps of the mortal assisted climb with Pemba at step {step}";
        }
        if (step == 0 && (_climb.Expedition.Scenario.Seed != 1 || _climb.Along != 10))
        {
            return "Expected seed 1 from Base Camp";
        }
        _last = step;
        var physics = _climb.Physics;
        var player = physics.Climber(_climb.Player);
        var pemba = physics.Climber(sherpa);
        var along = _climb.AlongOf(_climb.Player);
        var plan = _climb.Rules.Sherpa.View.Doing;
        var condition = physics.LadderCondition(Wide);
        var raised = physics.LadderRaised(Wide);
        _crossing |= player.Ladder == Wide && condition == LadderCondition.Whole;

        if (player.Dead || pemba.Dead || step >= 220 * SimulationClock.StepsPerSecond)
        {
            return $"Unresolved exit at step {step}, ladder {condition}, raised {raised:P1}, Pemba {plan}, player hold {player.HaulHeld}";
        }
        if (_whole != 0)
        {
            if (along < 252)
            {
                return "";
            }
            if (condition != LadderCondition.Whole || player.First != "maze-ramp" || player.Second != "maze-ramp")
            {
                return "Expected the repaired ladder and both clips on maze-ramp";
            }
            var wait = (_joint - _ready) * SimulationClock.StepSeconds;
            var repair = (_whole - _joint + 1) * SimulationClock.StepSeconds;
            GD.Print($"PASS seed 1 repair wait (diagnostic only) ready={_ready} joint={_joint} " +
                $"whole={_whole} exit={step} wait={wait:F2}s repair={repair:F2}s");
            return "pass";
        }
        if (_joint == 0 && !player.HaulHeld)
        {
            if (along >= 252)
            {
                return "Exited without observing the wide ladder repair wait";
            }
            // Exclude the earlier catch, rescue and rest. Pemba alone cannot raise the ladder.
            var waiting = _crossing && condition == LadderCondition.Broken && raised == 0 && along >= 248
                && plan == SherpaDoing.Raising && pemba.HaulHeld && !pemba.Hauling
                && _climb.Driven is (1, 0) && player.Walking == Direction.Stop && player.HeldBack is null
                && !player.Falling && !player.Hanging && player.Ladder is null && player.Clipping is null
                && player.First == Wide && player.Second == Wide;
            if (_ready != 0 && !waiting)
            {
                return $"Lost the repair wait before the driver held F at step {step}";
            }
            if (_ready == 0 && waiting)
            {
                _ready = step;
            }
            return "";
        }
        if (_ready == 0 || !player.HaulHeld || !pemba.HaulHeld || !player.Hauling || !pemba.Hauling)
        {
            return $"Expected both climbers hauling at step {step}";
        }
        // Raise resets the fraction to zero on the very tick the ladder becomes whole.
        if (condition == LadderCondition.Whole && _joint != 0)
        {
            _whole = step;
            return "";
        }
        if (condition != LadderCondition.Broken || !(raised > _raised))
        {
            return $"No wide ladder repair progress at step {step}";
        }
        if (_joint == 0)
        {
            _joint = step;
        }
        _raised = raised;
        return "";
    }
}
