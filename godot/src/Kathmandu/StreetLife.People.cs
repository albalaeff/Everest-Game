using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Crowds;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;
using Busy = Everest.Core.Kathmandu.Crowds.Busy;

namespace Everest.Kathmandu;

// The people of the streets as they are seen, and as the player meets them. StreetLife moves them on, the troupe it shares
// with the bazaar draws them, and the player comes past them by the bazaar's rules.
internal sealed partial class StreetLife : IThrong, IHosts
{
    /// <summary>What somebody stands there for.</summary>
    internal enum Purpose { None, Wait, Window, Talk, Listen, Answer, Sell }

    // Where they come into sight and go out of it again, walking on plainly beyond where the engine's walls count.
    // Prepare all directions before the chase camera or a turn can reveal a walker.
    private const float Seen = Troupe.Reach + 28, Gone = Seen + 20;
    private Troupe? _troupe;
    private Passage? _among;
    private CharacterBody3D? _player;
    private readonly List<Walker> _afar = [];
    private readonly Random _whim = new(307);
    private Func<Vector3, float> _under = null!;
    private Vector3 _seen;
    private int _tick;

    private bool Woman(Walker p) => p.Shape is { } s ? s.Look.Rig.Woman : _cast[p.Style].ResourcePath.Contains("Female");

    /// <summary>Everybody is one of the wardrobe's figures but those whose hands have work of their own (the stall, the broom,
    /// the courtyard) and the hall's staff in their uniforms.</summary>
    internal void Dress(Troupe troupe, Passage among, CharacterBody3D player)
    {
        troupe.Weather = _day;
        (_troupe, _among, _player, _under) = (troupe, among, player, _grade.WalkHeight);
        foreach (var p in _people)
        {
            bool staff = p.Person.Job == Trade.Clerk || p.Person.Job == Trade.Runner && p.FloorTrim > 0;
            if (staff || p == _vendor || p == _sweeper || p == _resident || p == _courier || p.Person.Job == Trade.Buyer) continue;
            Clothe(p);
        }
        RememberDoors();
        among.Throngs.Add(this);
        GD.Print($"Street life: {_people.Count(p => p.Shape is not null)} of them from the wardrobe");
    }

    private readonly Dictionary<Asan.Rig, List<(Vector3 At, Look Look)>> _worn = [];

    private void Clothe(Walker p)
    {
        p.Wall = Houses(p);
        var middle = (p.A + p.B) / 2;
        // Of all who would do, whose double is furthest off, and whose brother.
        Look best = null!;
        float most = -1;
        foreach (var look in _troupe!.Looks)
        {
            float suits = Suits(p, look);
            if (suits <= 0) continue;
            float far = 150;
            if (_worn.TryGetValue(look.Rig, out var others))
                foreach (var (at, worn) in others) far = Min(far, at.DistanceTo(middle) * (worn == look ? 1 : 1.5f));
            float worth = far * suits + (p.Driver == null ? 40 : 3) * _whim.NextSingle();
            if (worth > most) (most, best) = (worth, look);
        }
        if (!_worn.TryGetValue(best.Rig, out var list)) _worn[best.Rig] = list = [];
        list.Add((middle, best));
        p.Shape = new Figure
        {
            Seller = p.Seller, Look = best, Sheltered = p.Person.Job == Trade.Keeper || Indoors(p), Seed = Troupe.Tone(best, _whim.NextSingle()), Dye = best.Dyes[_whim.Next(best.Dyes.Length)], Size = best.Size * (.955f + .09f * _whim.NextSingle()),
            Passer = p.Pass = new Passer { Open = !best.Rig.Woman, Temper = .8f + .4f * _whim.NextSingle() }
        };
        Mouths.Give(p.Pass, best, _whim.NextSingle());
        p.Whim = 3 * _whim.NextSingle();
    }

    // ---- for a check to look at them (City.CrowdCheck.cs)

    /// <summary>Somebody in sight, near or far.</summary>
    internal readonly record struct Folk(object Who, string What, Vector3 At, float Yaw, float Speed, Figure Shape, Passer Pass, bool Near, bool Standing, bool Talks, float Stuck, float Kerb);

    internal IEnumerable<Folk> Sights()
    {
        foreach (var p in _near.Concat(_afar))
            if (p.Shape is { } s)
                yield return new(p, $"{p.Person.Job} {p.Person.Id} at {p.Body.Position.X:F1} {p.Body.Position.Z:F1}, {s.Clip}, {p.Purpose}, {p.Speed:F2} m/s{(p.Stuck > 1 ? At(p) : "")}", p.Here, s.Yaw + p.Pass!.Swivel, p.Speed, s,
                    p.Pass, p.Body.Visible, p.Standing, p.Chat > 0, p.Stuck, p.Wall == Vector3.Zero ? 9 : (p.Body.Position - p.A).Dot(p.Wall));
    }

    /// <summary>Whether the person whose body this is can be seen: by a model of their own, or as one of the troupe.</summary>
    internal bool Drawn(Node3D body) => _people.Find(p => p.Body == body) is { } p && (p.Shape is { } s ? _troupe!.Drew(s) : p.Model?.IsVisibleInTree() == true);

    // What stands in somebody's way.
    private string At(Walker p)
    {
        var way = ((p.Sheltering ? p.Awning : p.Target) - p.Body.Position) with { Y = 0 };
        if (!p.Body.Visible || !p.Body.TestMove(p.Body.Transform, Lane(p, way, way.Normalized()) * .3f, _met)) return $", nothing at {way.Length():F1} m from the goal";
        var by = (Node3D)_met.GetCollider();
        return $", against {by.Name} at {by.GlobalPosition.X:F2} {by.GlobalPosition.Z:F2}, touching at {_met.GetPosition().X:F2} {_met.GetPosition().Y:F2} {_met.GetPosition().Z:F2}, {way.Length():F1} m from the goal, {(p.Body.Position - p.A).Dot(p.Wall):F2} towards the wall";
    }

    private int _own;

    /// <summary>One more, who stands at a place looking one way, or walks from it to another.</summary>
    internal Passer Extra(Vector3 from, Vector3 to, float yaw)
    {
        if (_own == 0) _own = _people.Count;
        var p = Person(from, to, yaw, 1, Trade.Neighbour);
        p.Body.Position = Ground(from);
        (p.Facing, p.Work, p.Cooldown) = (Vector3.Forward.Rotated(Vector3.Up, yaw), to, 1e6f);
        Clothe(p);
        if (from != to)
        {
            p.Person.Plan(_day);
            Start(p);
            p.Target = p.Home = to;
        }
        return p.Pass!;
    }

    /// <summary>All of those gone again.</summary>
    internal void Dismiss()
    {
        if (_own == 0) return;
        foreach (var p in _people.Skip(_own))
        {
            FinishVisit(p);
            _nextShop.Remove(p);
            if (p.Shown) { Show(p, false); p.Afar = false; }
            // A portrait check can pause physics before the next street tick
            // rebuilds these lists. Never retain a dismissed test pedestrian.
            _near.Remove(p);
            _afar.Remove(p);
            p.Body.QueueFree();
        }
        _people.RemoveRange(_own, _people.Count - _own);
        _own = 0;
    }

    // How well a cut goes with what somebody is about, 0 not at all.
    private static float Suits(Walker p, Look look)
    {
        bool Is(Role role) => (look.Role & role) != 0;
        // Where the visitors go.
        bool abroad = p.A.DistanceSquaredTo(Durbar) < 90 * 90 || p.A.DistanceSquaredTo(Thamel) < 110 * 110;
        if (look.Load != Prop.Always || look.Cut is 'b' or 'g' or 'i' or 'm') return 0;
        if (p.Driver is { } driver) return driver.Wears(look) ? 1 : 0;
        // A dark suit is for the office and for a flight. Tibetan dresses are seen all over town, and most of all round Boudhanath.
        float seldom = look.Cut switch
        {
            'c' when p.Person.Job != Trade.Passenger => look.Rig.Id is "m008" or "m016" or "m020" ? .3f : .7f,
            'h' => p.A.DistanceSquaredTo(Stupa) < 230 * 230 ? 1.7f : .35f,
            _ => 1
        };
        return seldom * p.Person.Job switch
        {
            Trade.Keeper => Is(Role.Keeper) ? 1 : 0,
            Trade.Guide => look.Cut is 'j' or 'v' or 'u' ? 1 : look.Cut == 'c' ? .6f : 0,
            Trade.Runner => look.Cut is 'j' or 'c' ? 1 : Is(Role.Shopper) && !look.Rig.Woman ? .7f : 0,
            Trade.Passenger => look.Cut is 'c' or 'j' or 't' or 'x' or 'k' or 'u' ? 1 : Is(Role.Shopper) ? .6f : 0,
            Trade.Visitor when abroad => look.Cut is 't' or 'x' ? 1.3f : look.Cut is 'c' or 'j' ? .6f : Is(Role.Shopper) ? .5f : 0,
            _ => Is(Role.Shopper | Role.Elder) ? 1 : look.Cut is 'j' or 'v' ? .8f : 0
        };
    }

    // Which way the houses are from the middle of a pavement.
    private static Vector3 Houses(Walker p)
    {
        if (p.A == p.B || p.FloorTrim > 0) return Vector3.Zero;
        var middle = (p.A + p.B) / 2;
        var way = p.A.DirectionTo(p.B);
        foreach (var road in Roads)
        {
            var off = middle - road.Nearest(middle);
            if (Abs(off.Length() - road.Width / 2 - .92f) < .06f && Abs(road.Dir.Dot(way)) > .999f) return off.Normalized();
        }
        return Vector3.Zero;
    }

    // Out of sight: whatever they were at is over.
    private void Rest(Walker p)
    {
        FinishVisit(p, unseen: true);
        p.Over?.Leave(p.Body);
        if (p == _guest) _guest = null;
        (p.With, p.Chat, p.Nook, p.Past, p.Dodge, p.Aside, p.Slow) = (null, 0, null, null, 0, 0, 1);
        p.Pass!.Reset();
    }

    private void Rouse(Walker p)
    {
        var s = p.Shape!;
        (p.Standing, p.Think, p.Speed, p.Chat, p.Toward, p.Swing, p.Going) = (true, 0, 0, 0, p.Body.Rotation.Y, 0, Vector3.Zero);
        (p.Hears, p.Bows, p.Telling, p.Welcoming) = (false, false, false, false);
        (s.Line, s.Direction, s.Speaking, s.Listening) = (null, null, false, false);
        s.Begin(Clip.Stand, true);
        (s.Speed, s.Frame) = (0, _whim.NextSingle() * (s.Look.Rows[Clip.Stand].Count - 1));
        Follow(p);
    }

    /// <summary>Who is near the player, and what they are at.</summary>
    public void Near(Vector3 at, float within, List<Passer> into)
    {
        foreach (var p in _near)
        {
            // Hari walks with the bazaar's people.
            if (p == _courier) continue;
            var off = p.Body.Position - at;
            bool near = off.X * off.X + off.Z * off.Z < within * within && Abs(off.Y) < 2;
            // Whoever is still on the way back to what they did is seen to it.
            if (near || p.Pass is { Settled: false }) into.Add(Tell(p));
        }
    }

    private Passer Tell(Walker p)
    {
        bool woman = Woman(p);
        var q = p.Pass ??= new Passer { Open = !woman, Temper = .8f + .4f * _whim.NextSingle(), Voice = woman ? Speaker.Woman : Speaker.Man };
        (q.At, q.Yaw, q.Busy) = (Passage.Plan(p.Body.Position), p.Body.Rotation.Y + PI, Doing(p));
        q.Build = p.Shape is { } f ? f.Look.Room(f.Size) : woman ? new(.095f, .135f) : new(.105f, .145f);
        q.Going = q.Busy is Busy.Walking or Busy.Wheel ? Passage.Plan(p.Going) : default;
        return q;
    }

    private Busy Doing(Walker p)
    {
        if (p.Shape is null && p.Person.Job != Trade.Buyer) return Busy.Fixed;
        if (p.Person.Job == Trade.Keeper) return Busy.Browsing;
        if (p.Shape?.Clip == Clip.WalkWheels) return Busy.Wheel;
        // Somebody held up on their way is still on their way.
        if (!p.Standing || p.Wait is > 0 and < 5 || p.Over is { Crossing: true }) return Busy.Walking;
        return p.Purpose is Purpose.Window ? Busy.Browsing : Busy.Idle;
    }

    // Somebody on their way goes on from where they have been pushed to.
    private void Carried(Walker p)
    {
        if (p.Pass is not { } q || q.Off == default) return;
        var by = q.Absorb();
        p.Body.Position = Ground(p.Body.Position + new Vector3(by.X, 0, by.Y));
    }

    /// <summary>Everybody in sight, for the troupe to draw.</summary>
    internal void Draw()
    {
        foreach (var p in _near) if (p.Shape is { } s) _troupe!.Show(s, ground: p.FloorTrim > 0 || s.Sheltered && _shopping.ContainsKey(p) ? null : _under);
        foreach (var p in _afar) _troupe!.Show(p.Shape!);
    }

    // From where the engine's walls no longer count to where nobody could make them out they only go on their way.
    private void Distant(Walker p, float distance, float dt)
    {
        if (p.Shape is null || Indoors(p)) return;
        bool afar = distance < (p.Afar ? Gone * Gone : Seen * Seen) && !p.Absent && (p.Afar || About(p));
        if (afar && !p.Afar) Rouse(p);
        else if (!afar && p.Afar) Rest(p);
        p.Afar = afar;
        if (!afar) return;
        _afar.Add(p);
        Think(p, dt);
        Act(p, dt, false);
        Turn(p, dt);
        Manner(p, dt);
    }

    private static bool Indoors(Walker p) => p.FloorTrim > 0 || p.Room != null;

    // Who is out at this hour. It is settled when they come into sight: nobody vanishes at noon.
    private bool About(Walker p)
    {
        if (_own > 0 && p.Person.Id >= _own) return true;
        if (p.Hawks) return !_day.Bandh && _day.Minute is > 380 and < 1190;
        if (p.A == p.B || p.Person.Job is not (Trade.Neighbour or Trade.Visitor or Trade.Runner)) return true;
        return p.Person.Id * 37 % 100 < 100 * _day.Activity(p.A.X < -390);
    }

    // Whoever has a model of their own makes room with it, over the spot where their body stands.
    private static void Shift(Walker p)
    {
        if (p.Pass is not { } q || p.Model is not { } model) return;
        model.Position = p.Body.Basis.Inverse() * new Vector3(q.Off.X, 0, q.Off.Y) + Vector3.Up * (p.FloorTrim - .005f);
        model.Rotation = Vector3.Up * (PI + q.Swivel);
    }

    // What the player's coming near changes: a shopkeeper looks up at a customer, whoever could be asked something at
    // whoever stops before them.
    private void Attend(Walker p, Vector3 viewer, float dt)
    {
        p.Heeds = p.Pass?.Heeds == true;
        if (p.Hears)
        {
            // Nobody goes on talking to one who has gone.
            if (viewer.DistanceSquaredTo(p.Here) > 3.6f * 3.6f) p.Chat = Min(p.Chat, .4f);
            (p.Look, p.Hears) = (viewer, p.Chat > 0);
        }
        if (p.Person.Job != Trade.Keeper) return;
        var customer = p.Body.ToLocal(viewer);
        p.Heeds = customer.Z is < -.55f and > -4.7f && Abs(customer.X) < 3.2f;
        if (!p.Heeds && _serving.TryGetValue(p, out var guest) && _shopping[guest].Browsing)
        {
            p.Heeds = true;
            p.Look = guest.Here;
        }
        else if (p.Heeds) p.Look = viewer;
    }

    // ---- what they do with themselves

    private void Follow(Walker p)
    {
        var s = p.Shape!;
        (s.At, s.Yaw) = (p.Body.Position + Vector3.Up * p.FloorTrim, p.Body.Rotation.Y + PI);
    }

    // Where a walk is one, the feet have their own say (Stride). Whoever stands does what goes with it, each gesture to its end.
    private void Manner(Walker p, float dt)
    {
        var s = p.Shape!;
        Follow(p);
        s.Speed += ((p.Standing ? 0 : p.Speed) - s.Speed) * (1 - Exp(-dt * 10));
        s.Blend = Min(1, s.Blend + dt * 2.6f);
        bool answer = p.Hears && p.Chat > .4f;
        if (!answer && s.Line is not null)
        {
            (s.Line, s.Minds, p.Glance, p.Bows) = (null, null, .6f, false);
            ConversationBeat.Release(s);
        }
        bool customer = s.Seller is not null && p.Heeds && p.Chat <= 0;
        if (s.Seller is { } seller && p.Chat <= 0)
        {
            // These are shop staff and barrow keepers. A single welcome when
            // someone approaches, then let them browse without another pitch.
            if (customer && !s.Listening)
            {
                p.Welcoming = true;
                p.Whim = .25f + .45f * seller.Focus;
            }
            if (!customer || ConversationBeat.Crowded(s))
            {
                p.Welcoming = false;
                if (Acting.Sales(s.Clip))
                {
                    ConversationBeat.Release(s);
                    p.Whim = .58f;
                }
            }
        }
        s.Listening = customer || p.Chat > .4f && !p.Hears && !p.Telling;
        s.Speaking = answer || p.Chat > .4f && p.Telling && ConversationBeat.Expressive(s.Clip);
        if (!s.Speaking || s.Clip != Clip.Point) s.Direction = null;
        Watch(p, dt);
        if (Acting.Gait(s.Clip))
        {
            if (!p.Standing || s.Speed > .12f) return;
            s.Begin(Clip.Stand);
            s.Frame = _whim.NextSingle() * 60;
            (p.Purpose, p.Whim) = (Purpose.None, .5f + 1.2f * _whim.NextSingle());
            return;
        }
        if (!p.Standing && p.Speed > .12f) return;
        int count = s.Look.Rows[s.Clip].Count;
        s.Frame += dt * Acting.Rate * ConversationBeat.Pace(s);
        bool over = s.Frame >= count;
        if (over) s.Frame -= count;
        // Far off nobody sees which shoe goes first. Near by they step round by themselves.
        bool turning = Abs(p.Swing) > .6f && s.Live is null;
        if (turning != (s.Clip == Clip.Shuffle)) { s.Begin(turning ? Clip.Shuffle : Clip.Stand); return; }
        if (turning) return;
        p.Whim -= dt;
        if (Purposeful(p) is var now && now != p.Purpose)
        {
            if (p.Purpose is Purpose.Talk or Purpose.Answer) ConversationBeat.Release(s);
            p.Whim = now switch
            {
                Purpose.Answer => .08f,
                Purpose.Talk => ConversationBeat.Delay(s, _whim.NextSingle()),
                _ => p.Purpose == Purpose.None ? Min(p.Whim, 1.2f) : .1f + .4f * _whim.NextSingle()
            };
            p.Purpose = now;
        }
        else if (over && s.Clip != Clip.Stand) p.Whim = 0;
        if (p.Chat > 0 && (p.Chat <= .4f || ConversationBeat.Crowded(s)))
        {
            ConversationBeat.Release(s);
            p.Whim = .4f;
            return;
        }
        if (p.Whim > 0) return;
        // Hand off only at the end of the speaker's gesture, never when the listener's idle happens to wrap.
        if (over && p.Telling && p.With is { } other && other.With == p && p.Chat > 2.5f && ConversationBeat.Expressive(s.Clip))
        {
            (p.Telling, other.Telling, p.Purpose) = (false, true, Purpose.Listen);
            (s.Speaking, s.Listening) = (false, true);
        }
        s.Direction = null;
        s.Begin(Next(p));
        if (p.Telling && p.Chat > .4f) s.Speaking = ConversationBeat.Expressive(s.Clip);
        p.Whim = s.Clip == Clip.Stand ? 2 + 5 * _whim.NextSingle() : float.PositiveInfinity;
    }

    private Purpose Purposeful(Walker p) => p.Chat > 0 ? p.Hears ? Purpose.Answer : p.Telling ? Purpose.Talk : Purpose.Listen
        : p.Person.Job switch
        {
            Trade.Keeper => Purpose.Sell,
            _ when _shopping.TryGetValue(p, out var visit) && visit.Browsing => Purpose.Window,
            _ => AtWindow(p) ? Purpose.Window : Purpose.Wait
        };

    /// <summary>Where the nearest of those stands who look at a shop within so many metres of a place.</summary>
    internal Vector3? Browser(Vector3 at, float within)
    {
        Vector3? found = null;
        foreach (var p in _near)
        {
            if (!p.Standing || p.Purpose != Purpose.Window || p.Here.DistanceTo(at) is var far && far >= within) continue;
            (found, within) = (p.Here, far);
        }
        return found;
    }

    private static bool AtWindow(Walker p) => p.Wall != Vector3.Zero && p.Facing.Dot(p.Wall) > .9f && ((p.Body.Position - p.Work) with { Y = 0 }).LengthSquared() < 1;

    private Clip Next(Walker p)
    {
        float r = _whim.NextSingle();
        var s = p.Shape!;
        if (p.Bows)
        {
            p.Bows = false;
            if (p.Hears) return Clip.Greet;
        }
        if (s.Seller is { } seller)
        {
            if (p.Welcoming || Purposeful(p) is Purpose.Talk or Purpose.Answer)
            {
                p.Welcoming = false;
                return ConversationBeat.Sell(seller, s.Line);
            }
            return ConversationBeat.Rest(seller, s.Listening);
        }
        if (p.Driver is { } driver && p.Hears && p.Chat > 1.35f) return driver.Answer();
        if (PickupPause(p) is { } pause) return pause;
        return Purposeful(p) switch
        {
            Purpose.Talk => p.Person.Job == Trade.Guide || r < .38f ? Clip.Explain : Clip.Tell,
            Purpose.Listen => r < .72f ? Clip.Listen : Clip.Stand,
            Purpose.Answer when p.Chat < 1.35f => Clip.Stand,
            Purpose.Answer when p.Person.Job == Trade.Guide && ShowWay(s) => Clip.Point,
            Purpose.Answer => p.Person.Job == Trade.Guide || s.Line?.Contains("price", StringComparison.OrdinalIgnoreCase) == true ? Clip.Explain : Clip.Tell,
            Purpose.Window => r < .62f ? Clip.Browse : r < .75f && ConversationBeat.Strap(s) ? Clip.Adjust : Clip.Stand,
            _ => r < .16f && ConversationBeat.Strap(s) ? Clip.Adjust : r < .35f ? Clip.Ease : Clip.Stand
        };
    }

    // Only point when the actual reply gives directions. A guide may also be taking a break or sheltering.
    private bool ShowWay(Figure s)
    {
        if (s.Line is null || s.Clip == Clip.Point) return false;
        Vector3 goal;
        if (s.Line.Contains("Thamel Marg", StringComparison.Ordinal)) goal = Shops[0].Door;
        else if (s.Line.Contains("to Asan", StringComparison.Ordinal)) goal = Makhan;
        else return false;
        return ConversationBeat.Point(s, Ground(goal) + Vector3.Up * 1.45f);
    }

    // Where the eyes are: on whom they talk with, on whoever comes along, on the shop they pass.
    private void Watch(Walker p, float dt)
    {
        var s = p.Shape!;
        if (p.Person.Job == Trade.Keeper && p.Heeds && p.Chat <= 0)
        {
            (s.Minds, p.Glance) = (p.Look + Vector3.Up * 1.6f, 1);
            return;
        }
        if (!p.Heeds && p.Chat <= 0 && _shopping.TryGetValue(p, out var visit) && visit.Browsing)
        {
            s.Minds = visit.Focus;
            return;
        }
        if (p.Heeds && p.Chat <= 0) { (s.Minds, p.Glance) = (_seen + Vector3.Up * 1.6f, 1); return; }
        if (p == _curbWalker && _taxiWindow is { } window && p.Chat <= 0)
        {
            // Keep the eyes on the driver as the planted turn catches up. Release on departure.
            (s.Minds, p.Glance) = (window, 0);
            return;
        }
        if (s.Live is null && p.Chat <= 0) { s.Minds = null; return; }
        if (p.Chat > 0)
        {
            if (p.Chat <= .4f) { s.Minds = null; return; }
            p.Glance -= dt;
            if (p.Glance < -.62f) p.Glance = 2 + 3.5f * _whim.NextSingle();
            var eyes = p.With is { } other ? other.Here + Vector3.Up * (1.52f * (other.Shape?.Size ?? 1))
                : p.Look + Vector3.Up * (p.Hears ? 1.62f : 1.52f);
            s.Minds = ConversationBeat.Glance(s, eyes, p.Glance);
            return;
        }
        if ((p.Glance -= dt) > 0) return;
        if (s.Minds is not null || p.Purpose == Purpose.Window)
        {
            (s.Minds, p.Glance) = (null, 2.5f + 6 * _whim.NextSingle());
            return;
        }
        p.Glance = .9f + 1.1f * _whim.NextSingle();
        var ahead = -p.Body.Basis.Z;
        Vector3? at = null;
        float near = 7 * 7;
        if (_whim.NextSingle() < .5f)
            foreach (var o in _near)
            {
                var off = o.Here - p.Here;
                if (o == p || off.LengthSquared() > near || off.Dot(ahead) < off.Length() * .25f) continue;
                (near, at) = (off.LengthSquared(), o.Here + Vector3.Up * 1.5f);
            }
        else
            foreach (var (wall, normal, sign, _) in _fronts)
            {
                var off = (wall - p.Here) with { Y = 0 };
                if (sign.Length == 0 || off.LengthSquared() > near || off.Dot(ahead) < off.Length() * .3f) continue;
                (near, at) = (off.LengthSquared(), (wall + normal * .1f) with { Y = p.Body.Position.Y + 1.35f });
            }
        s.Minds = at;
    }
}
