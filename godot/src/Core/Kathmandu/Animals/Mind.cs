using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using Everest.Core.Kathmandu.Traffic;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>One animal as somebody meets it. Where it lives and wanders is its <see cref="Stray"/>'s business and how it moves its
/// <see cref="Body"/>'s; here it notices things, makes up its mind, and remembers who was kind to it.</summary>
internal abstract class Mind
{
    /// <summary>A part of a plan: so many seconds of going on as it is, or a plan of its own.</summary>
    protected readonly record struct Beat(float Seconds, IEnumerable<Beat>? Part)
    {
        public static implicit operator Beat(float seconds) => new(seconds, null);
    }

    /// <summary>How much something matters. What matters more breaks off what matters less.</summary>
    protected enum Rank { Idle, Company, Meeting, Alarm, Hand, Flight }

    internal readonly Stray Self;
    internal readonly Body Body;
    protected readonly Neighbourhood Around;
    protected readonly Random Chance;
    // Its plan and the parts of it, each with what it was about before.
    private readonly Stack<(IEnumerator<Beat> Part, Rank Level, string Doing)> _plan = new();
    private float _wait;
    private Gait _gait;
    private int _hooted;
    private Func<Vector3?>? _watch;

    /// <summary>What it is about, for the checks and for whoever it is about it with.</summary>
    internal string Doing { get; private set; } = "";
    protected Rank Level { get; private set; }
    /// <summary>What it thinks of the player, -1 to 1.</summary>
    internal float Trust { get; private protected set; }
    /// <summary>Metres to the player.</summary>
    protected float Away { get; private set; } = 1e3f;
    /// <summary>How fast the player comes nearer, m/s.</summary>
    protected float Nearing { get; private set; }
    protected float Glad, Fear;
    protected bool Night => Around.Night;

    protected Mind(Stray self, Body body, Neighbourhood around, int seed)
    {
        (Self, Body, Around, Chance) = (self, body, around, new Random(seed));
        around.Minds.Add(this);
    }

    protected float Some(float least, float most) => least + (most - least) * Chance.NextSingle();
    protected bool Might(float often) => Chance.NextSingle() < often;
    protected Vector3 On(Vector2 p, float up) => new(p.X, Around.Ground(p) + up, p.Y);

    // Its own moment to moment, whatever it is doing.
    protected abstract void Sense(float dt);
    /// <summary>What to do next, when there is nothing it must.</summary>
    protected abstract IEnumerable<Beat> Idle(Gait gait);

    /// <summary>Goes out of mind: nobody is near enough to see it.</summary>
    internal void Doze()
    {
        if (Self.Rooted == null) return;
        Drop();
        Self.Release();
        Self.Rooted = null;
        _placed = false;
    }

    private bool _placed;

    internal void Step(float dt)
    {
        if (!_placed)
        {
            _placed = true;
            _gait = Self.Gait;
            Body.Place(Self.At, Self.Heading, Self.Gait == Gait.Lie ? Bed() : Stance.Stand, Around.Ground);
        }
        var to = Around.Player - Self.At;
        Away = to.Length();
        Nearing = Around.Afoot ? -Vector2.Dot(Around.Going, to) / Math.Max(Away, .1f) : 0;
        // Its street moves it on, or a driver does.
        if (Self.Hooted != _hooted)
        {
            _hooted = Self.Hooted;
            if (Level < Rank.Hand) Drop();
        }
        else if (!Self.Led && Self.Gait != _gait && Level == Rank.Idle) Drop();
        _gait = Self.Gait;
        Sense(dt);
        if (_plan.Count == 0)
        {
            // Nothing more to see to: its street's ways again.
            Self.Release();
            (Glad, Fear, _gait) = (0, 0, Self.Gait);
            Do(Rank.Idle, Self.Gait.ToString(), Idle(Self.Gait));
        }
        Run(dt);
        Self.Rooted = Body.Stance != Stance.Stand || Body.Shifting || Body.Fixed;
        Body.LookAt = _watch?.Invoke();
        if (Body.LookAt == null) _watch = null;
        Body.Glad += (Glad - Body.Glad) * Ease.Near(Glad > Body.Glad ? 3 : 1, dt);
        Body.Fear += (Fear - Body.Fear) * Ease.Near(Fear > Body.Fear ? 7 : .8f, dt);
        Body.Lively += (Lively - Body.Lively) * Ease.Near(3, dt);
        Body.Step(dt, Self.At, Self.Heading, Self.Speed, Around.Ground);
        foreach (var (what, loud) in Body.Cues)
            if (what is "bark" or "howl") Around.Noise(Self.At, loud, this);
    }

    protected virtual float Lively => Fear > .5f || Level >= Rank.Alarm ? 1 : Body.Stance is Stance.Flat or Stance.Curl ? .1f : Body.Stance == Stance.Stand ? .6f : .4f;
    /// <summary>How it lies when it is found lying.</summary>
    protected abstract Stance Bed();

    /// <summary>Takes something up unless it is at something that matters as much.</summary>
    protected bool Do(Rank rank, string what, IEnumerable<Beat> plan)
    {
        if (_plan.Count > 0 && rank <= Level && Level > Rank.Idle) return false;
        Drop();
        (Level, Doing, _wait) = (rank, what, 0);
        _plan.Push((plan.GetEnumerator(), Rank.Idle, ""));
        return true;
    }

    /// <summary>What it is at matters more from here on, or less.</summary>
    protected void Now(Rank rank, string what) => (Level, Doing) = (rank, what);

    private void Drop()
    {
        while (_plan.TryPop(out var plan)) plan.Part.Dispose();
        (Level, Doing, _wait, _watch) = (Rank.Idle, "", 0, null);
        Body.Stop();
    }

    private void Run(float dt)
    {
        if ((_wait -= dt) > 0) return;
        // A plan that never waits is one that has gone wrong: it gets a few steps at a time.
        for (int i = 0; i < 12 && _plan.Count > 0; i++)
        {
            var now = _plan.Peek().Part;
            if (!now.MoveNext())
            {
                now.Dispose();
                var was = Level;
                (_, Level, Doing) = _plan.Pop();
                // Back to its own street's ways after it was busy with somebody.
                if (_plan.Count > 0 && Level == Rank.Idle && was > Rank.Idle)
                {
                    Self.Release();
                    (Glad, Fear, _gait) = (0, 0, Self.Gait);
                }
                continue;
            }
            if (now.Current.Part is { } part) { _plan.Push((part.GetEnumerator(), Level, Doing)); continue; }
            _wait = now.Current.Seconds;
            return;
        }
    }

    // What plans are made of.

    protected static Beat All(IEnumerable<Beat> part) => new(0, part);

    protected IEnumerable<Beat> Into(Stance stance)
    {
        while (Body.Stance != stance || Body.Shifting)
        {
            Body.Settle(stance);
            yield return 0;
        }
    }

    /// <summary>One act, from its beginning for as long as it lasts, or as it is given.</summary>
    protected Beat Play(Act act, float seconds = 0)
    {
        Body.Begin(act);
        return act.Length > 0 ? act.Length : seconds;
    }

    /// <summary>One act that has no end of its own, for so long.</summary>
    protected IEnumerable<Beat> For(Act act, float seconds)
    {
        Body.Begin(act);
        yield return seconds;
        Body.Stop();
    }

    protected void Watch(Func<Vector3?>? what, float keen = 1) => (_watch, Body.Keen) = (what, keen);
    protected void WatchPlayer(float keen = 1) => Watch(() => Away < 25 ? Around.Eyes : null, keen);
    protected void WatchOther(Mind other, float keen = 1) => Watch(() => other.Body.Nose, keen);

    /// <summary>Goes somewhere, and is told anew where that is as it goes.</summary>
    /// <param name="seconds">When it gives up.</param>
    protected IEnumerable<Beat> Reach(Func<Vector2> where, Func<float> pace, float close, float seconds)
    {
        for (float t = 0; t < seconds; t += .05f)
        {
            Self.Go(where(), pace(), close);
            if (Self.There && Self.Speed < .3f || Self.Lost) yield break;
            yield return .05f;
        }
    }

    protected IEnumerable<Beat> Turn(Func<Vector2> to, float seconds = 3)
    {
        for (float t = 0; t < seconds; t += .1f)
        {
            Self.Face(to());
            if (Self.Faces) yield break;
            yield return .1f;
        }
    }

    /// <summary>Somewhere so many metres off in its own street, as far as may be from a place.</summary>
    protected Vector2 Off(Vector2 from, float metres)
    {
        var best = Self.At;
        float most = float.MinValue, start = MathF.Tau * Chance.NextSingle();
        for (int i = 0; i < 12; i++)
        {
            var (y, x) = MathF.SinCos(start + MathF.Tau * i / 12);
            var at = Self.Within(Self.At + new Vector2(x, y) * metres);
            // Along the edge of the street, rather than out among the wheels.
            float worth = Vector2.Distance(at, from) + .5f * Vector2.Distance(at, Self.At) - (Edge(at) ? 0 : 5);
            if (worth > most) (most, best) = (worth, at);
        }
        return best;
    }

    /// <summary>Whether a place is by the kerb, on this side of the street.</summary>
    protected bool Edge(Vector2 at)
    {
        float left = Self.Home.Local(at).Left;
        return MathF.Abs(left) > Self.Home.Half - 1.6f && left * Self.Home.Local(Self.At).Left > 0;
    }

    // Something worth a look: what drives, walks or flies past.
    protected Func<Vector3?>? Something()
    {
        var all = new List<Func<Vector3?>>();
        foreach (var v in Around.City.Near(Self.At, 14))
            if (v.Speed > 1 && Vector2.Distance(v.Front, Self.At) < 15)
                all.Add(() => Vector2.Distance(v.Front, Self.At) < 20 ? On(v.Front, 1) : null);
        foreach (var o in Around.Minds)
            if (o != this && Vector2.Distance(o.Self.At, Self.At) < 14) all.Add(() => o.Body.Nose);
        foreach (var p in Around.City.Passers)
            if (p.Kind == PasserKind.Person && Vector2.Distance(p.Box.Middle, Self.At) < 9)
            {
                // Only a glimpse: who it was is not known the next moment.
                var (at, going, since) = (p.Box.Middle, p.Going, Body.Time);
                all.Add(() => Body.Time - since < 5 ? On(at + going * (Body.Time - since), 1.5f) : null);
            }
        if (Around.Afoot && Away < 12) { all.Add(() => Around.Eyes); all.Add(() => Around.Eyes); }
        return all.Count == 0 ? null : all[Chance.Next(all.Count)];
    }

    /// <summary>Looks about for so long.</summary>
    protected IEnumerable<Beat> LookAbout(float seconds, float keen = .8f)
    {
        while (seconds > 0)
        {
            float one = Some(1.2f, 4);
            Watch(Might(.75f) ? Something() : null, keen);
            seconds -= one;
            yield return one;
        }
        Watch(null);
    }

    // The player's hand.

    private bool _held;
    /// <summary>Whether it would let itself be touched just now.</summary>
    internal virtual bool Tame => Level < Rank.Hand && Fear < .4f && Self.Speed < 1.2f;
    /// <summary>What the player would be told it is.</summary>
    internal abstract string Name { get; }

    /// <summary>A hand is laid on it.</summary>
    internal bool Pet()
    {
        if (!Tame) return false;
        _held = true;
        return Do(Rank.Hand, "petted", Petted());
    }

    /// <summary>And taken away.</summary>
    internal void Leave() => _held = false;
    protected bool Held => _held && Away < 2.6f;
    /// <summary>Whether it is in the way of a hand by now: on its feet or lying, but between nothing.</summary>
    internal bool Steady => Level == Rank.Hand && !Body.Shifting;
    protected abstract IEnumerable<Beat> Petted();
}
