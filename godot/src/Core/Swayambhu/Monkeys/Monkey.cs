using System;
using System.Collections.Generic;
using System.Numerics;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>What a monkey may set out to do. Each has a worth that depends on its needs and its nature (Weigh), and a script
/// that plays it out (Monkey.Doings.cs).</summary>
public enum Aim { Watch, Rest, Forage, Fetch, Groom, Play, Slide, Hang, Follow, Beg, Accept, Steal, Raid, Flee, Yield, Warn, Chase, Displace, Cling, Partner }

/// <summary>Two monkeys busy with each other: grooming, playing, wrestling. Either may end it.</summary>
public sealed class Bond(Monkey a, Monkey b, Aim aim)
{
    public readonly Monkey First = a, Second = b;
    public readonly Aim Aim = aim;
    public bool Met, Over, Swapped;
    public float Clock;
    public Monkey Other(Monkey m) => m == First ? Second : First;
}

/// <summary>One macaque of the troop: who it is, what it needs, what it is doing and why.</summary>
public sealed partial class Monkey
{
    public readonly int Id;
    public readonly Role Role;
    public readonly Nature Nature;
    public readonly Body Body;
    public readonly Traveller Way;
    /// <summary>1 is the head of the troop, 0 the least of it.</summary>
    public readonly float Rank;
    public Monkey? Mother { get; internal set; }
    public readonly List<Monkey> Young = [];
    /// <summary>How red the face is, how the coat differs, for the drawing.</summary>
    public readonly float Red, Shade, Old;

    // Needs, 0 to 1. Fear passes quickly, the others grow slowly.
    public float Hunger, Curiosity, Fear, Company, Tired;
    /// <summary>How far it has come to trust the visitor.</summary>
    public float Trust;

    public Aim Aim { get; private set; } = Aim.Watch;
    /// <summary>What it carries, and whether in its mouth.</summary>
    public Thing? Holds { get; internal set; }
    internal Bond? Bond;
    /// <summary>What it runs from or warns off.</summary>
    internal Vector3 Threat;
    internal Monkey? Rival;
    internal float Heard = -1, HeardFear;

    private readonly Troop _troop;
    private readonly Random _dice;
    private IEnumerator<bool>? _doing;
    private float _think, _lookFor, _stole = -99, _slid, _chased = -99, _gaveUp;
    private Func<Vector3>? _looksAt;
    private bool _firm;
    // Where it sleeps tonight.
    private Vector3? _bed;
    private float _worth, _begun;
    private readonly List<Seat> _seats = [];

    internal Monkey(Troop troop, int id, Role role, float rank, Nature nature, float size, float head, Random dice)
    {
        (_troop, Id, Role, Rank, Nature, _dice) = (troop, id, role, rank, nature, dice);
        Body = new Body(troop.Kind, Manner.Of(dice), size, head);
        Way = new Traveller(Body, troop.Ground, troop.Solids, dice);
        Way.Sprang = (up, hard) => troop.Leapt?.Invoke(this, up, hard);
        (Hunger, Curiosity, Company, Tired) = (dice.NextSingle() * .7f, dice.NextSingle() * .6f, dice.NextSingle() * .8f, dice.NextSingle() * .6f);
        Red = Clamp((role is Role.Alpha ? .85f : role is Role.Female ? .6f : role is Role.Infant ? .05f : role is Role.Juvenile ? .25f : .6f) + (dice.NextSingle() - .5f) * .3f);
        Shade = dice.NextSingle() * 2 - 1;
        Old = role is Role.Infant ? 0 : role is Role.Juvenile ? .35f : .7f + .3f * dice.NextSingle();
        _think = dice.NextSingle();
        _slid = 10 + 40 * dice.NextSingle();
    }

    public Vector3 At => Body.Root;
    public bool Young_ => Role is Role.Infant or Role.Juvenile;
    /// <summary>Carried under its mother or on her back.</summary>
    public bool Carried => Way.Going is Going.Carried;
    internal float Far(Vector3 p) => Vector3.Distance(At, p);
    private float Roll(float a, float b) => a + (b - a) * _dice.NextSingle();
    private bool Chance(float p) => _dice.NextSingle() < p;
    /// <summary>It sits or stands about and may be asked to join in something.</summary>
    internal bool Idle => !_firm && !Carried && Bond is null && Fear < .25f && Holds is null && Way.Going is Going.Still && Aim is Aim.Watch or Aim.Rest;

    /// <summary>A fright: from the visitor, a noise, or a neighbour's scream.</summary>
    public void Scare(float fear, Vector3 from)
    {
        fear *= 1.25f - .8f * Nature.Bold;
        if (fear > .1f) Threat = from;
        Fear = Math.Min(1.3f, Fear + fear);
        if (Fear > .5f) _think = Math.Min(_think, Roll(.02f, .18f));
    }

    internal void Step(float dt)
    {
        Feel(dt);
        _think -= dt;
        bool done = _doing is null;
        if (_think <= 0 || done)
        {
            _think = Roll(.8f, 1.8f);
            Decide(done);
        }
        if (_doing is not null && !_doing.MoveNext()) End();
        Way.Step(dt);
        // The traveller sets the leaps and climbs; walking and standing about are set here.
        if (Way.Going is Going.Walking) Body.Do(Way.Speed > .04f ? Act.Go : Act.Stand);
        Attend(dt);
        Body.Fear = Fear;
    }

    private void Feel(float dt)
    {
        Hunger = Clamp(Hunger + dt / Mix(330, 130, Nature.Greedy));
        Curiosity = Clamp(Curiosity + dt / 95);
        Company = Clamp(Company + dt / Mix(330, 90, Nature.Sociable));
        bool rests = Way.Going is Going.Still or Going.Carried;
        if (_troop.Night > .5f && Tired < .9f) Tired += dt / 30;
        else Tired = Clamp(Tired + dt * (rests ? -1 / 75f : Way.Speed > 2 ? 1 / 45f : 1 / 170f));
        Fear = Math.Max(0, Fear - dt * (.055f + .10f * Nature.Bold) * (Fear > .5f ? 1.6f : 1));
        if (Heard >= 0 && (Heard -= dt) < 0) Scare(HeardFear, Threat);
        if (_troop.Visitor is { Here: true } v) Mind(v, dt);
    }

    /// <summary>How near it lets the visitor come.</summary>
    public float Shyness(Visitor v)
    {
        float room = Mix(3.6f, .75f, Clamp(Nature.Bold * .8f + Trust * .5f));
        if (Role is Role.Alpha) room = Math.Min(room, 1.0f);
        if (Role is Role.Female && Young.Exists(y => y.Role is Role.Infant)) room += .7f;
        if (Role is Role.Loner) room += .8f;
        float speed = v.Velocity.Length();
        room *= 1 + .55f * Ease(1.8f, 4.8f, speed) - (v.Crouched ? .35f : 0) - (v.Hand is { Edible: true } ? .3f * Nature.Greedy + .1f : 0);
        // High above, it hardly minds.
        return room * (1 - .55f * Ease(1.0f, 2.4f, At.Y - v.At.Y));
    }

    private void Mind(Visitor v, float dt)
    {
        float d = Far(v.At), room = Shyness(v);
        if (d > 14) return;
        bool closing = Vector3.Dot(v.Velocity, At - v.At) > .3f;
        if (d < room && Aim is not (Aim.Accept or Aim.Steal or Aim.Beg)) { Fear += dt * (1 - d / room) * (closing ? 3.2f : 1.1f); Threat = v.At; }
        // A sudden start in the visitor makes the shy ones jump.
        if (v.Startle > .2f && d < 7) Scare(v.Startle * (1 - d / 7) * .8f * (1 - .6f * Trust), v.At);
        // To be stared at is a threat among macaques. The timid look away and move off.
        if (v.Stared == this && v.Stare > 1.3f && d < 5) { if (Nature.Fierce * Nature.Bold < .38f) { Fear += dt * .22f; Threat = v.At; } }
        if (v.Crouched && d < 5 && v.Startle <= 0) Trust = Clamp(Trust + dt * .006f);
    }

    // ------------------------------------------------------------------ choosing

    private void Decide(bool free)
    {
        if (_firm && Fear < 1.0f || Way.Busy && !free) return;
        // Busy with a friend, it lets nothing but a fright come between them.
        if (!free && Bond is { Over: false } && Fear < .5f) return;
        // What it is at keeps the worth it had when it was begun, less with time.
        Aim best = free ? Aim.Watch : Aim;
        float most = free ? -1 : (Aim is Aim.Watch ? .3f : _worth + .30f - .012f * (_troop.Time - _begun));
        void Try(Aim aim, float worth)
        {
            if (worth <= 0 || _troop.Time < _sulks[(int)aim]) return;
            // Some chance in every choice, and a liking for what it is already at.
            worth *= .85f + .3f * _dice.NextSingle();
            if (worth > most) (most, best) = (worth, aim);
        }
        if (Role is Role.Infant) WeighYoung(Try);
        else Weigh(Try);
        if (!free && best == Aim) return;
        (_worth, _begun) = (most, _troop.Time);
        Begin(best);
    }

    private void WeighYoung(Action<Aim, float> put)
    {
        float far = Mother is null ? 0 : Far(Mother.At);
        bool rest = Mother is not null && Mother.Way.Going is Going.Still && Mother.Fear < .3f && Mother.Aim is not Aim.Flee;
        put(Aim.Cling, Mother is null ? 0 : (Carried ? .45f : .25f) + _troop.Night + Fear * 4 + (rest ? 0 : 1.5f) + Ease(1.5f, 4, far));
        if (Mother is null || !rest) { put(Aim.Watch, .3f); return; }
        put(Aim.Play, Nature.Playful * (.25f + .7f * Company) * (_troop.Time > _slid ? 1 : .3f));
        put(Aim.Watch, .32f);
    }

    private void Weigh(Action<Aim, float> put)
    {
        var v = _troop.Visitor;
        float d = v.Here ? Far(v.At) : 99;
        put(Aim.Flee, Fear > .55f ? 3 + Fear : 0);
        put(Aim.Yield, Fear is > .22f and <= .62f && Far(Threat) < 9 ? 1.4f + Fear : 0);
        if (Rival is { } rival)
        {
            if (Far(rival.At) > 9 || rival.Carried) Rival = null;
            else put(Aim.Chase, 1.7f);
        }
        put(Aim.Watch, .30f);
        put(Aim.Rest, .28f + .75f * Tired * (.7f + .6f * _troop.Heat) + 1.6f * _troop.Night);
        if (Holds is not null) { put(Aim.Rest, 1.6f); return; }
        put(Aim.Forage, 1.05f * Hunger * Hunger + .08f);
        if (_troop.Food(this) is not null) put(Aim.Fetch, 1.1f + .9f * Nature.Greedy + .5f * Hunger);
        // In the dark nobody is in the mood for company, and only a banana held out wakes the bold.
        float mood = (1 - Clamp(Fear * 2)) * (1 - .75f * _troop.Night);
        put(Aim.Groom, Company * (.35f + .7f * Nature.Sociable) * mood * (Role is Role.Loner ? .1f : 1));
        if (Role is Role.Juvenile || Role is Role.Male or Role.Female && Nature.Playful > .45f)
        {
            put(Aim.Play, Nature.Playful * (.35f + .6f * Company) * (1 - .7f * Tired) * mood);
            if (_troop.Time > _slid && mood > .7f)
            {
                put(Aim.Slide, _troop.Near(this, true) is null ? 0 : Nature.Playful * .95f);
                put(Aim.Hang, _troop.Near(this, false) is null ? 0 : Nature.Playful * .9f);
            }
        }
        float strayed = Far(_troop.Station.At) - _troop.Station.Reach * (Role is Role.Loner ? 2.2f : 1);
        put(Aim.Follow, Ease(0, 24, strayed) * (Role is Role.Loner ? .5f : 1.15f));
        if (Role is Role.Alpha or Role.Male) put(Aim.Displace, (.16f + .30f * Nature.Fierce * (_troop.Time - _chased > 45 ? 1 : 0)) * (1 - _troop.Night));
        if (!v.Here || d > 22) return;
        float calm = mood * (.3f + .7f * Nature.Bold + .4f * Trust);
        bool fed = v.Hand is { Edible: true };
        if (fed && v.Offering && d < 9) put(Aim.Accept, calm * (.8f + .7f * Nature.Greedy + .6f * Hunger));
        else if (fed && d < 10) put(Aim.Beg, calm * (.35f + .5f * Nature.Greedy + .5f * Hunger) * (_troop.Asking < 5 ? 1 : .3f));
        if (Fear < .4f && v.Stared == this && v.Stare > 1.2f && d < 4.5f && Nature.Bold * Nature.Fierce > .38f) put(Aim.Warn, 2.2f);
        if (Role is Role.Alpha && d < 1.4f && Trust < .5f) put(Aim.Warn, 1.6f);
        if (_troop.Tuning.Thefts && _troop.Time > _troop.NextTheft && _troop.Time - _stole > 60 && d < 16 && _troop.Loot(this) is { } loot)
            put(Aim.Steal, mood * (.25f + .8f * Nature.Bold) * (.35f + .7f * Nature.Greedy) * (.7f + .6f * loot.Worth) * (.6f + .8f * _troop.Tuning.Greed) * (1 - .55f * Trust) * 1.35f);
        if (Curiosity > .6f && d is > 4 and < 14) put(Aim.Beg, calm * Curiosity * .42f * (_troop.Asking < 4 ? 1 : 0));
    }

    private readonly float[] _sulks = new float[(int)Aim.Partner + 1];

    private void End()
    {
        // What could not be done is not tried again at once.
        if (_failed) (_sulks[(int)Aim], _failed) = (_troop.Time + Roll(5, 12), false);
        _doing?.Dispose();
        _doing = null;
        _firm = false;
    }

    internal void Begin(Aim aim)
    {
        End();
        // A little one lets go of its mother for anything but her.
        if (Carried && aim is not (Aim.Cling or Aim.Flee)) Unhold();
        if (Bond is { } bond && aim is not Aim.Partner) { bond.Over = true; Bond = null; }
        Way.Face = null;
        _looksAt = null;
        Aim = aim;
        _doing = (aim switch
        {
            Aim.Rest => Rest(),
            Aim.Forage => Forage(),
            Aim.Fetch => Fetch(),
            Aim.Groom => Groom(),
            Aim.Play => Play(),
            Aim.Slide => Ride(true),
            Aim.Hang => Ride(false),
            Aim.Follow => Follow(),
            Aim.Beg => Beg(),
            Aim.Accept => Accept(),
            Aim.Steal => Steal(),
            Aim.Flee => Flee(),
            Aim.Yield => Yield(),
            Aim.Warn => Warn(),
            Aim.Chase => Chase(),
            Aim.Displace => Displace(),
            Aim.Cling => Cling(),
            Aim.Partner => Partner(),
            _ => Watch()
        }).GetEnumerator();
    }

    // ------------------------------------------------------------------ looking about

    private void Attend(float dt)
    {
        _lookFor -= dt;
        if (_looksAt is not null && _lookFor > -99) Body.Look = _looksAt();
        if (_lookFor > 0) return;
        if (Way.Going is Going.Flying or Going.Gathering or Going.Climbing or Going.Sliding) { _looksAt = null; _lookFor = .1f; return; }
        _lookFor = Roll(.7f, 3.4f) / (1 + Fear);
        var v = _troop.Visitor;
        float d = v.Here ? Far(v.At) : 99;
        if (Fear > .2f && (Threat - At).LengthSquared() > .01f) { var from = Threat; _looksAt = d < 12 && Vector3.Distance(from, v.At) < 2 ? () => v.Eyes : () => from + Vector3.UnitY * .5f; return; }
        // The visitor's face, and then away again: a long look would be a challenge.
        if (d < 9 && Chance(.30f + .35f * Ease(9, 2, d) + (v.Hand is not null ? .2f : 0)))
        {
            _looksAt = v.Hand is not null && Chance(.6f) ? () => v.HandAt : () => v.Eyes;
            _lookFor = Math.Min(_lookFor, Mix(1.2f, 2.8f, Nature.Bold));
            return;
        }
        if (_troop.Livelier(this) is { } other && Chance(.55f)) { _looksAt = () => other.Body.Rig.At[(int)Joint.Head]; return; }
        float yaw = Roll(-1.3f, 1.3f), down = Roll(-.25f, .1f);
        var way = Vector3.Transform(Body.Ahead, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw)) + Vector3.UnitY * down;
        float reach = Roll(1.5f, 9);
        _looksAt = () => At + Vector3.UnitY * .35f * Body.Size + way * reach;
    }

    private void Eye(Func<Vector3> what, float seconds = 2)
    {
        _looksAt = what;
        _lookFor = seconds;
    }
}
