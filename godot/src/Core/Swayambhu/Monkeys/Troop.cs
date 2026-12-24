using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>The whole troop: makes its families, keeps them together, passes frights from one to the next, and answers what
/// each asks about the others, the ground and the visitor.</summary>
public sealed class Troop
{
    public readonly Macaque Kind;
    public readonly Ground Ground;
    public readonly Solids Solids;
    public readonly Seats Seats;
    public readonly Tuning Tuning;
    public readonly List<Monkey> Monkeys = [];
    public readonly List<Thing> Things = [];
    public readonly Visitor Visitor = new();
    /// <summary>People and other moving things to walk round: where, how wide.</summary>
    public readonly List<(Vector3 At, float Reach)> Others = [];
    /// <summary>Where offerings lie and food is dropped.</summary>
    public readonly List<Vector3> Larders = [];
    private readonly List<Thread> _threads = [];
    private readonly List<(Thread Thread, float S, Vector3 From)> _starts = [];
    private readonly Haunt[] _haunts;
    private readonly Random _dice;
    private readonly Ground.Search _search = new();
    private int _searches;
    private float _move;

    public float Time { get; private set; }
    public float Dt { get; private set; }
    public Haunt Station { get; private set; }
    /// <summary>0 cool, 1 the heat of the day, when they rest more.</summary>
    public float Heat;
    /// <summary>0 by day, 1 when it is dark: then they sleep, high up, where nothing reaches them.</summary>
    public float Night;
    public int Asking { get; private set; }
    public float NextTheft = 20;

    public Action<Monkey, Call>? Cried;
    public Action<Monkey, Thing>? Stole, Returned, Ate, Took;
    public Action<Monkey>? Lunged;
    public Action<Monkey, bool, float>? Leapt;

    public Troop(Macaque kind, Ground ground, Solids solids, Tuning tuning, IReadOnlyList<Haunt> haunts, IEnumerable<Thread> threads)
    {
        (Kind, Ground, Solids, Tuning, _haunts) = (kind, ground, solids, tuning, [.. haunts]);
        _dice = new Random(tuning.Seed);
        ground.Prune(haunts[0].At);
        Seats = new Seats(ground, solids);
        Station = _haunts[0];
        _move = 90 + 90 * _dice.NextSingle();
        foreach (var t in threads) Tie(t);
        People();
    }

    // Finds where each rail can be hopped onto and each line leapt up to.
    private void Tie(Thread t)
    {
        _threads.Add(t);
        for (float s = t.Rail ? .25f : .4f; s < (t.Rail ? .3f : t.Length - .4f); s += .8f)
        {
            var at = t.At(s, out _);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 8f * MathF.PI, far = t.Rail ? .45f + i / 8 * .35f : .6f + i / 8 * .7f;
                var p = at + new Vector3(MathF.Sin(a) * far, t.Rail ? -.7f : -.9f, MathF.Cos(a) * far);
                if (Ground.Find(p, out var on, .3f, 1.0f) < 0 || at.Y - on.Y is > 1.85f or < -.2f) continue;
                if (!Solids.Clear(on + Vector3.UnitY * .3f, at + (on - at) * .15f + Vector3.UnitY * .15f)) continue;
                _starts.Add((t, s, on));
                break;
            }
        }
    }

    public int Starts(bool rail) => _starts.Count(s => s.Thread.Rail == rail);

    private void People()
    {
        int n = Tuning.Count;
        if (n <= 0) return;
        // As in a small troop of the temple: a head male or two, more females than males, their young, a loner or two at its edge.
        int alphas = n >= 34 ? 2 : 1, loners = n >= 12 ? Math.Max(1, n / 18) : 0, males = n / 8, rest = Math.Max(0, n - alphas - loners - males), females = (int)MathF.Ceiling(rest * .40f), infants = (int)MathF.Round(females * .42f), young = rest - females - infants;
        int id = 0;
        for (int i = 0; i < alphas; i++) Add(Role.Alpha, 1 - i * .06f, 1.04f - i * .03f, 1, Station.At);
        for (int i = 0; i < males; i++) Add(Role.Male, .80f - .35f * i / Math.Max(1, males), .94f + .06f * _dice.NextSingle(), 1, Station.At);
        var mothers = new List<Monkey>();
        for (int i = 0; i < females; i++) mothers.Add(Add(Role.Female, .72f - .5f * i / Math.Max(1, females), .84f + .06f * _dice.NextSingle(), .97f, Station.At)!);
        for (int i = 0; i < infants; i++)
        {
            var mother = mothers[i * mothers.Count / Math.Max(1, infants)];
            // The smallest hang under the belly, the larger ones ride.
            var m = Add(Role.Infant, mother.Rank * .3f, .35f + .17f * (i % 3) / 2f, 1.38f - .08f * (i % 3), mother.At)!;
            (m.Mother, _) = (mother, 0);
            mother.Young.Add(m);
        }
        for (int i = 0; i < young; i++)
        {
            var m = Add(Role.Juvenile, .30f - .25f * i / Math.Max(1, young), .54f + .24f * _dice.NextSingle(), 1.16f, Station.At)!;
            if (mothers.Count > 0)
            {
                m.Mother = mothers[_dice.Next(mothers.Count)];
                m.Mother.Young.Add(m);
            }
        }
        for (int i = 0; i < loners; i++) Add(Role.Loner, .34f, .96f, 1, _haunts[(i * 3 + 2) % _haunts.Length].At);

        Monkey Add(Role role, float rank, float size, float head, Vector3 round)
        {
            var dice = new Random(Tuning.Seed * 31 + id * 977);
            var m = new Monkey(this, id++, role, rank, Nature.Of(dice, role, Tuning), size, head, dice);
            for (int t = 0; t < 40; t++)
            {
                float a = dice.NextSingle() * MathF.Tau, far = (role is Role.Infant ? .7f : 11) * MathF.Sqrt(dice.NextSingle()) + .3f;
                if (Floor(round + new Vector3(MathF.Sin(a) * far, 0, MathF.Cos(a) * far)) is not { } at || Monkeys.Exists(o => o.Far(at) < .55f)) continue;
                m.Way.Appear(at, dice.NextSingle() * MathF.Tau);
                break;
            }
            Monkeys.Add(m);
            return m;
        }
    }

    // ------------------------------------------------------------------ a step in time

    public void Step(float dt)
    {
        if (dt <= 0) return;
        dt = Math.Min(dt, .05f);
        Dt = dt;
        Time += dt;
        _searches = 3;
        if ((_move -= dt) < 0) Stroll();
        Look(dt);
        Asking = Monkeys.Count(m => m.Aim is Aim.Beg);
        Crowd();
        foreach (var m in Monkeys) m.Step(dt);
        // Those who are carried come after those who carry them.
        if (Monkeys.Count > 6) Parallel.ForEach(Monkeys, m => { if (!m.Carried) m.Body.Step(dt, Solids); });
        else foreach (var m in Monkeys) if (!m.Carried) m.Body.Step(dt, Solids);
        foreach (var m in Monkeys)
            if (m.Carried)
            {
                m.Hold(false);
                m.Body.Step(dt, Solids);
            }
        Fall(dt);
    }

    // The head of the troop moves on after a while, and the rest find themselves going too.
    private void Stroll()
    {
        _move = 110 + 150 * _dice.NextSingle();
        var near = _haunts.Where(h => h.Name != Station.Name).OrderBy(h => Vector3.Distance(h.At, Station.At) * (.6f + .8f * _dice.NextSingle())).ToArray();
        if (near.Length == 0) return;
        Station = near[0];
        if (Monkeys.Count > 0) Cry(Monkeys[0], Call.Grunt);
    }

    /// <summary>Sends the troop to a part of the temple.</summary>
    public void Lead(string haunt, float stay = 180)
    {
        foreach (var h in _haunts) if (h.Name == haunt) (Station, _move) = (h, stay);
    }

    private void Look(float dt)
    {
        var v = Visitor;
        v.Startle = Math.Max(0, v.Startle - dt * 2.5f);
        if (!v.Here) return;
        float jerk = Vector3.Distance(v.Velocity, v.Was) / Math.Max(dt, .004f);
        v.Was += (v.Velocity - v.Was) * Toward(dt, .12f);
        if (jerk > 60 && v.Velocity.Length() > 3.2f) v.Startle = Math.Max(v.Startle, .5f);
        Monkey? seen = null;
        float best = .996f;
        foreach (var m in Monkeys)
        {
            var head = m.Body.Rig.At[(int)Joint.Head] - v.Eyes;
            float d = head.Length();
            if (d is > 9 or < .1f) continue;
            float dot = Vector3.Dot(head / d, v.Look);
            if (dot > MathF.Min(best, 1 - .012f / (d * d)) || dot > best) (best, seen) = (dot, m);
        }
        v.Stare = seen is not null && seen == v.Stared ? v.Stare + dt : 0;
        v.Stared = seen;
    }

    private readonly Dictionary<(int, int), List<Monkey>> _cells = [];

    private void Crowd()
    {
        foreach (var list in _cells.Values) list.Clear();
        foreach (var m in Monkeys)
        {
            var key = ((int)MathF.Floor(m.At.X / 2), (int)MathF.Floor(m.At.Z / 2));
            if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = [];
            list.Add(m);
        }
        foreach (var m in Monkeys)
        {
            m.Way.Aside = Vector3.Zero;
            if (m.Way.Going is not Going.Walking) continue;
            var push = Vector3.Zero;
            var (cx, cz) = ((int)MathF.Floor(m.At.X / 2), (int)MathF.Floor(m.At.Z / 2));
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int z = cz - 1; z <= cz + 1; z++)
                    if (_cells.TryGetValue((x, z), out var list))
                        foreach (var o in list)
                        {
                            if (o == m || o.Carried || o == m.Bond?.Other(m) || MathF.Abs(o.At.Y - m.At.Y) > .6f) continue;
                            // More room for the mighty.
                            float room = .55f + .45f * Math.Max(0, o.Rank - m.Rank), d = m.Far(o.At);
                            if (d < room && d > .01f) push += (m.At - o.At) / d * (1 - d / room) * 1.6f;
                        }
            foreach (var (at, reach) in Others)
            {
                var off = (m.At - at).Flat(Vector3.UnitY);
                float d = off.Length(), room = reach + .55f;
                if (d < room && d > .01f && MathF.Abs(at.Y - m.At.Y) < 1.5f) push += off / d * (1 - d / room) * 2.2f;
            }
            if (Visitor.Here && m.Aim is not (Aim.Steal or Aim.Accept or Aim.Beg or Aim.Warn))
            {
                var off = (m.At - Visitor.At).Flat(Vector3.UnitY);
                float d = off.Length();
                if (d is < 1.3f and > .01f && MathF.Abs(Visitor.At.Y - m.At.Y) < 1.5f) push += off / d * (1 - d / 1.3f) * 2.2f;
            }
            m.Way.Aside = push;
        }
    }

    private void Fall(float dt)
    {
        for (int i = Things.Count - 1; i >= 0; i--)
        {
            var t = Things[i];
            if (t.Gone) { Things.RemoveAt(i); continue; }
            if (t.Holder is { } m)
            {
                // Eaten and looked at in the hand, carried in the mouth.
                bool hand = m.Body.Act is Act.Eat or Act.Wonder or Act.Snatch or Act.Fly && m.Way.Going is not Going.Walking;
                m.Body.Mouthful = !hand;
                var want = hand ? m.Body.Rig.PalmOf(m.Body.Manner.Hand) : m.Body.Rig.Mouth;
                t.At += (want - t.At) * Toward(dt, .03f);
                t.Turn = Quaternion.Slerp(t.Turn, hand ? m.Body.Rig.Turn[(int)(m.Body.Manner.Left ? Joint.HandL : Joint.HandR)] : m.Body.Rig.Turn[(int)Joint.Jaw], Toward(dt, .06f));
                continue;
            }
            if (t.Worn || t.Resting) { t.Age += dt; continue; }
            t.Speed += new Vector3(0, -9.8f * dt, 0);
            var step = t.Speed * dt;
            float far = step.Length();
            if (far > 1e-6f && Solids.Ray(t.At, step / far, far + .03f, out float hit, out var normal))
            {
                t.At += step / far * Math.Max(0, hit - .03f);
                t.Speed = Vector3.Reflect(t.Speed, normal) * .34f;
                if (t.Speed.LengthSquared() < .12f && normal.Y > .6f) (t.Resting, t.Speed) = (true, Vector3.Zero);
            }
            else t.At += step;
            t.Age += dt;
            if (t.At.Y < -130) t.Gone = true;
        }
        foreach (var m in Monkeys) if (m.Holds is null) m.Body.Mouthful = false;
    }

    // ------------------------------------------------------------------ what happens to all of them

    /// <summary>A loud noise: a clap, a shout, a bell struck close by.</summary>
    public void Noise(Vector3 at, float loud)
    {
        foreach (var m in Monkeys)
        {
            float d = m.Far(at);
            if (d < 16 * loud) Tell(m, at, (1 - d / (16 * loud)) * .95f * loud, d / 60);
        }
    }

    /// <summary>One has taken fright: those near it start as well, each a little later.</summary>
    internal void Alarm(Monkey who, Vector3 from, float fear)
    {
        foreach (var m in Monkeys)
        {
            float d = m.Far(who.At);
            if (m != who && d < 8 && m.Fear < .5f) Tell(m, from, fear * (1 - d / 8), .08f + d * .05f);
        }
    }

    private void Tell(Monkey m, Vector3 from, float fear, float late)
    {
        if (fear < .04f || m.Heard >= 0 && m.HeardFear > fear) return;
        (m.Heard, m.HeardFear, m.Threat) = (late + .12f * _dice.NextSingle(), fear, from);
    }

    internal void Cry(Monkey m, Call call) => Cried?.Invoke(m, call);

    /// <summary>The visitor throws or drops something.</summary>
    public void Throw(Thing thing, Vector3 from, Vector3 speed)
    {
        (thing.At, thing.Speed, thing.Worn, thing.Resting, thing.Holder) = (from, speed, false, false, null);
        if (Visitor.Hand == thing) Visitor.Hand = null;
        Visitor.Worn.Remove(thing);
        if (!Things.Contains(thing)) Things.Add(thing);
    }

    // ------------------------------------------------------------------ what each asks

    internal bool MaySearch() => _searches-- > 0;

    internal List<Knot>? Route(Monkey m, Vector3 to, out int from)
    {
        from = Ground.Find(m.At, out _, .8f, .7f);
        int goal = Ground.Find(to, out var on, .8f, .8f);
        if (from < 0 || goal < 0) return null;
        // The small climb less gladly; fear keeps them away from what they flee.
        var shun = m.Fear > .4f ? new[] { (m.Threat, 3.5f, 12f) } : null;
        return Ground.Route(_search, from, m.At, goal, on, m.Role is Role.Infant ? 3 : m.Fear > .5f ? .7f : 1.15f, shun, m.Fear > .5f ? 2500 : 5000);
    }

    /// <summary>Ground at or below a place, on the same level more or less.</summary>
    internal Vector3? Floor(Vector3 p) => Ground.Find(p, out var on, 1.2f, 2.2f) >= 0 ? on : null;

    internal bool Level(Vector3 at, float reach)
    {
        for (int i = 0; i < 4; i++)
        {
            var p = at + new Vector3(i == 0 ? reach : i == 1 ? -reach : 0, 0, i == 2 ? reach : i == 3 ? -reach : 0);
            if (!Solids.Find(p, Vector3.UnitY, .3f, .3f, out var on, out _) || MathF.Abs(on.Y - at.Y) > .09f) return false;
        }
        return true;
    }

    internal bool Taken(Vector3 at, Monkey by) => Monkeys.Exists(m => m != by && (m.Far(at) < .75f + 1.6f * Math.Max(0, m.Rank - by.Rank - .25f) || m.Way.Going is not Going.Still && Vector3.Distance(m.Way.Goal, at) < .7f));

    /// <summary>The best thing lying about to eat that no mightier one is after.</summary>
    internal Thing? Food(Monkey m)
    {
        Thing? best = null;
        float most = .1f;
        foreach (var t in Things)
        {
            if (t.Holder is not null || t.Worn || t.Gone || !t.Edible || t.Age < .15f) continue;
            float d = m.Far(t.At);
            if (d > 15 || t.Claimed is { } other && other != m && other.Holds is null && other.Aim is Aim.Fetch && (other.Rank > m.Rank + .05f || other.Far(t.At) < d - 1.5f)) continue;
            float worth = t.Worth - d / 18;
            if (worth > most) (most, best) = (worth, t);
        }
        return best;
    }

    /// <summary>Food offered or thrown for a stolen thing.</summary>
    internal Thing? Bribe(Monkey m)
    {
        foreach (var t in Things) if (t.Edible && t.Holder is null && !t.Worn && !t.Gone && t.Age is > .3f and < 12 && m.Far(t.At) < 9 && t.Claimed is null or { Role: not Role.Alpha }) return t;
        return Visitor is { Here: true, Offering: true, Hand: { Edible: true } hand } && m.Far(Visitor.At) < 7 ? hand : null;
    }

    /// <summary>What the visitor carries that can be had.</summary>
    internal Thing? Loot(Monkey m)
    {
        var v = Visitor;
        if (v.Hand is { } hand && !(v.Offering && hand.Edible)) return hand;
        return v.Worn.Count == 0 ? null : v.Worn[(m.Id * 7 + (int)(Time / 40)) % v.Worn.Count];
    }

    /// <summary>Somewhere to look for food: a table of offerings, the foot of a shrine, or just the next bit of ground.</summary>
    internal Vector3? Bait(Monkey m, float reach)
    {
        if (Larders.Count > 0 && _dice.NextSingle() < .35f)
        {
            var larder = Larders[_dice.Next(Larders.Count)];
            if (m.Far(larder) < reach * 1.5f && !Taken(larder, m)) return Floor(larder);
        }
        for (int i = 0; i < 6; i++)
        {
            float a = _dice.NextSingle() * MathF.Tau, far = reach * (.25f + .75f * _dice.NextSingle());
            var p = m.At + new Vector3(MathF.Sin(a) * far, 0, MathF.Cos(a) * far);
            if (Vector3.Distance(p, Station.At) > Station.Reach * 1.8f && m.Role is not Role.Loner && i < 4) continue;
            if (Floor(p) is { } on && !Taken(on, m)) return on;
        }
        return null;
    }

    internal Monkey? Mate(Monkey m, Aim aim)
    {
        Monkey? best = null;
        float most = .15f;
        foreach (var o in Monkeys)
        {
            float d = m.Far(o.At);
            if (o == m || d > 12 || !o.Idle) continue;
            bool kin = o.Mother == m || m.Mother == o || m.Mother is not null && o.Mother == m.Mother;
            float worth = .5f + (kin ? .5f : 0) - d / 14 + .3f * _dice.NextSingle();
            if (aim is Aim.Play)
            {
                if (!o.Young_ && o.Nature.Playful < .5f || MathF.Abs(o.Body.Size - m.Body.Size) > .3f) continue;
                if (m.Role is Role.Infant != o.Role is Role.Infant) continue;
                worth += o.Nature.Playful * .6f;
            }
            else
            {
                if (o.Role is Role.Loner or Role.Infant || o.Body.Act is Act.Sprawl) continue;
                // Those above are groomed most: it pays.
                worth += .5f * (o.Rank - m.Rank) + (o.Role is Role.Juvenile ? -.2f : 0);
            }
            if (worth > most) (most, best) = (worth, o);
        }
        return best;
    }

    internal Monkey? Lesser(Monkey m, float reach)
    {
        Monkey? best = null;
        float most = 0;
        foreach (var o in Monkeys)
        {
            float d = m.Far(o.At);
            if (o == m || d > reach || o.Rank > m.Rank - .15f || o.Role is Role.Infant || !o.Idle) continue;
            float worth = _dice.NextSingle() + (1 - d / reach);
            if (worth > most) (most, best) = (worth, o);
        }
        return best;
    }

    /// <summary>The nearest one that is up to something, to look at.</summary>
    internal Monkey? Livelier(Monkey m)
    {
        Monkey? best = null;
        float most = 0;
        foreach (var o in Monkeys)
        {
            float d = m.Far(o.At);
            if (o == m || d > 9 || o.Mother == m && o.Carried) continue;
            float worth = (1 - d / 9) * (.3f + Math.Min(o.Way.Speed, 3) * .5f + (o.Role is Role.Alpha ? .3f : 0)) * (.5f + _dice.NextSingle());
            if (worth > most) (most, best) = (worth, o);
        }
        return best;
    }

    internal (Thread Thread, float S, Vector3 From)? Near(Monkey m, bool rail)
    {
        (Thread, float, Vector3)? best = null;
        float near = rail ? 14 : 11;
        foreach (var start in _starts)
        {
            float d = m.Far(start.From);
            if (start.Thread.Rail != rail || d >= near || Used(start.Thread, m)) continue;
            (near, best) = (d, start);
        }
        return best;
    }

    private readonly Dictionary<Thread, (Monkey, float)> _users = [];

    internal bool Used(Thread t, Monkey by)
    {
        if (_users.TryGetValue(t, out var user) && user.Item1 != by && Time - user.Item2 < 6) return true;
        if (by.Aim is Aim.Slide or Aim.Hang) _users[t] = (by, Time);
        return false;
    }
}
