using System;
using System.Collections.Generic;
using Everest.Saves;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>The player's actions since the last step, for the next one (today's `ActionQueue`).
/// The panels a key opens stay with the Godot game: only the game's actions are queued.</summary>
public sealed class ActionQueue
{
    private List<GameAction> _queued = [];

    public void Send(GameAction action) => _queued.Add(action);

    /// <summary>Everything queued, which the queue then forgets.</summary>
    public IReadOnlyList<GameAction> Take()
    {
        var taken = _queued;
        _queued = [];
        return taken;
    }
}

/// <summary>
/// The expedition played alone, paced by the game's clock (today's `SoloGame`): each frame turns
/// the real time gone by into whole steps, through a <see cref="StepPacer"/>, and sends the
/// player's queued actions with the first of them. A PC at 30 frames a second and one at 144 take
/// the same steps. Every ten seconds of play, and whenever the game asks, the expedition is saved,
/// so the game started again tomorrow goes on from where it was (#28). The player's climber starts
/// holding nothing, as the controls do: a climb saved mid-stride doesn't walk on alone.
/// </summary>
public sealed class SoloClimb
{
    /// <summary>The most steps one frame takes, a second's worth. A longer frame is a game that drew
    /// nothing, a window dragged or a PC asleep, and that pauses the climb alone: it goes on where it
    /// was, rather than leaping ahead.</summary>
    public const int MaxStepsAFrame = SimulationClock.StepsPerSecond;
    public const int SaveEverySeconds = 10;

    private readonly Expedition _expedition;
    private readonly ActionQueue _actions;
    private readonly IExpeditionStore _store;
    private StepPacer _pacer = new(MaxStepsAFrame);
    private int _unsaved;

    public SoloClimb(Expedition expedition, ActionQueue actions, IExpeditionStore store, string player)
    {
        _expedition = expedition;
        _actions = actions;
        _store = store;
        foreach (var action in new LetGo(player).Actions())
        {
            actions.Send(action);
        }
    }

    /// <summary>The climb saved, resumed on <paramref name="rules"/>, or null when there's none, or
    /// none this build can go on with: a save from before a rule changed, which a new climb replaces.</summary>
    public static Expedition? Resume(ExpeditionSave? saved, IReadOnlyList<IRule> rules)
    {
        if (saved is null)
        {
            return null;
        }
        try
        {
            return Expedition.Resume(saved, rules);
        }
        catch (Exception)
        {
            // Whatever a rule makes of a state it doesn't know, as today's game: a new climb.
            return null;
        }
    }

    /// <summary>How many steps have been played: the next is the god mode's to stage what comes on (#245).</summary>
    public int Step => _expedition.Step;

    /// <summary>How many times faster than real time it runs: once, but at the god mode's word (#245).</summary>
    public double Times { get; private set; } = 1;

    /// <summary>How far the next step has come, from 0 up to 1: the picture draws between two steps.</summary>
    public double Progress => _pacer.Progress;

    /// <summary>What the player's climber does each step besides what the player pressed, asked
    /// before each step: the careful footwork that climbs for them while the game has no way to
    /// teach them the ropes and the tools yet (<c>Footwork</c>), or nothing.</summary>
    public Func<IReadOnlyList<GameAction>>? Assist { get; set; }

    /// <summary>Runs <paramref name="times"/> times faster than real time from now on, a frame taking
    /// that many seconds' steps at most: the god mode's speed (#245), and 1 for real time.</summary>
    public void Faster(double times)
    {
        if (!(times >= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(times), $"The climb can't run {times} times faster than real time");
        }
        Times = times;
        _pacer = new StepPacer((int)(MaxStepsAFrame * times));
    }

    /// <summary>Plays the steps <paramref name="seconds"/> of real time are worth, the player's
    /// actions with the first: how many it took.</summary>
    public int Advance(double seconds)
    {
        var steps = _pacer.Due(seconds * Times);
        for (var step = 0; step < steps; step++)
        {
            var pressed = step == 0 ? _actions.Take() : [];
            var assisted = Assist?.Invoke() ?? [];
            _expedition.Advance(assisted.Count == 0 ? pressed : [.. pressed, .. assisted]);
        }
        _unsaved += steps;
        if (_unsaved >= SaveEverySeconds * SimulationClock.StepsPerSecond)
        {
            Save();
        }
        return steps;
    }

    /// <summary>Saves the expedition now: the game paused, the window closing.</summary>
    public void Save()
    {
        _unsaved = 0;
        _store.Store(_expedition.Save());
    }
}
