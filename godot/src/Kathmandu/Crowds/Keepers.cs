using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Houses;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Crowds;

/// <summary>Those who keep the small shops under the houses, for as long as their shop is set out (Valley.Fronts.cs): with
/// hands on the counter or resting naturally at their sides. They look up at whoever comes to their step,
/// ask them in, and have a word to say about their trade. The house's wall keeps them out of everybody's way.</summary>
internal sealed class Keepers : IThrong, IHosts
{
    internal static bool BehindCounter(Figure f) => f is Keeper;

    private sealed class Keeper(Valley.Till till, int number, float floor) : Figure
    {
        internal readonly Valley.Till Till = till;
        internal readonly int Number = number;
        internal readonly Func<Vector3, float> Floor = _ => floor;
        /// <summary>Until something else comes to them, the eyes go elsewhere, they look for a customer again, and they ask the
        /// player in again.</summary>
        internal float Whim, Glance, Scan, Quiet;
        /// <summary>For how long they still talk with the player, and with a customer.</summary>
        internal float Hears, Sells;
        internal bool Bows;
        /// <summary>Who stands before the shop and looks.</summary>
        internal Vector3? Customer;
    }

    // Who comes so near the step is seen, and asked in no more often than every so many seconds.
    private const float Near = 2.5f, Again = 80;

    private readonly Valley _valley;
    private readonly Troupe _troupe;
    private readonly Mouths _voices;
    private readonly Func<Vector3, float, Vector3?> _browser;
    private readonly Random _dice = new(4711);
    private readonly Patter _patter = new();
    private readonly Dictionary<ShopFront, Keeper> _keepers = [];
    // Who keeps which shop stays so for as long as the game runs.
    private readonly Dictionary<ShopFront, (Look Look, VendorManner Manner)> _known = [];
    private readonly List<ShopFront> _gone = [];

    /// <summary><paramref name="browser"/> says where somebody stands within so many metres of a place and looks at a shop.</summary>
    internal Keepers(Valley valley, Troupe troupe, Passage among, Mouths voices, Func<Vector3, float, Vector3?> browser)
    {
        (_valley, _troupe, _voices, _browser) = (valley, troupe, voices, browser);
        among.Throngs.Add(this);
    }

    private float Any() => _dice.NextSingle();
    private float Hour => _valley.Day.Minute / 60f;
    private static Vector3 Out(in ShopFront front) => new(Sin(front.Yaw), 0, Cos(front.Yaw));
    private static bool Cooks(int trade) => trade is 1 or 6 or 12 or 13 or 19 or 26 or 107 or 124 or 131 or 133 or 143;

    // Not all of them open and close at the same minute, and where there is something to eat it is later.
    private bool Open(in ShopFront front, int seed) => Hour > 7 + seed % 5 * .3f && Hour < (Cooks(front.Trade) ? 21 : 19.6f) + seed % 4 * .25f;

    /// <summary>A moment later. The troupe has begun its picture.</summary>
    internal void Step(float dt, Vector3 player)
    {
        foreach (var (front, k) in _keepers)
            if (!_valley.Tills.ContainsKey(front) ||
                !Open(front, k.Number) && (!_valley.Shows(front) || !_troupe.Watched(k.At))) _gone.Add(front);
        foreach (var front in _gone) _keepers.Remove(front);
        _gone.Clear();
        foreach (var (front, till) in _valley.Tills)
        {
            if (!_keepers.TryGetValue(front, out var k))
            {
                int seed = Math.Abs((int)(front.At.X * 11 + front.At.Z * 17));
                if (!Open(front, seed)) continue;
                _keepers.Add(front, k = Come(till, seed));
            }
            if (!_valley.Shows(front)) continue;
            Mind(k, dt, player);
            _troupe.Show(k, pool: .45f, ground: k.Floor);
        }
    }

    private Keeper Come(in Valley.Till till, int seed)
    {
        var front = till.Front;
        if (!_known.TryGetValue(front, out var owner))
        {
            owner = (Choose(front), new VendorManner(front.At.X, front.At.Z, front.Trade));
            _known.Add(front, owner);
        }
        var look = owner.Look;
        var dice = new Random(seed);
        float any = dice.NextSingle(), size = look.Size * (.96f + .08f * dice.NextSingle());
        // Behind a high counter the floor is a step up, so that their hands lie on its top.
        if (till.Hands) size = Min(size, till.Counter / Acting.Counter);
        var at = till.At + Vector3.Up * Max(0, till.Counter - Acting.Counter * size);
        var k = new Keeper(till, seed, at.Y)
        {
            Seller = owner.Manner, Look = look, Sheltered = true, Dye = look.Dyes[dice.Next(look.Dyes.Length)], Size = size, Seed = Troupe.Tone(look, any), At = at, Yaw = till.Yaw, Whim = 3 * Any(), Glance = 4 * Any(),
            Scan = Any(), Quiet = 6 * Any(), Passer = new() { Busy = Busy.Fixed, Open = !look.Rig.Woman, Build = look.Room(size) }
        };
        (k.Passer.At, k.Passer.Yaw) = (Passage.Plan(at), k.Yaw + PI);
        Mouths.Give(k.Passer, look, any);
        k.CounterHeight = till.Hands ? Acting.Counter : Max(0, till.Counter / size);
        k.Begin(till.Hands && any < .6f ? Clip.Lean : any < .82f ? Clip.Ease : Clip.Stand, cut: true);
        k.Frame = Any() * (look.Rows[k.Clip].Count - 1);
        return k;
    }

    // Of all who keep a shop, and in a kitchen of all who cook, whoever is furthest from their double.
    private Look Choose(ShopFront front)
    {
        var role = Cooks(front.Trade) ? Role.Cook : Role.Keeper;
        Look? best = null;
        float most = float.MinValue;
        foreach (var look in _troupe.Looks)
        {
            if ((look.Role & role) == 0 || (look.Role & Role.Cook) != 0 && role != Role.Cook) continue;
            float near = 60;
            foreach (var (other, theirs) in _known)
                if (theirs.Look.Rig == look.Rig) near = Min(near, other.At.DistanceTo(front.At) * (theirs.Look == look ? 1 : 1.4f));
            float worth = near + 12 * Any();
            if (worth > most) (most, best) = (worth, look);
        }
        return best!;
    }

    private void Mind(Keeper k, float dt, Vector3 player)
    {
        var front = k.Till.Front;
        var out_ = Out(front);
        var off = player - front.At;
        float before = off.Dot(out_), beside = Abs(off.Dot(out_.Cross(Vector3.Up)));
        bool here = before is > -.3f and < Near && beside < front.Width / 2 + .5f && Abs(off.Y) < 1.2f;
        (k.Hears, k.Sells, k.Quiet) = (Max(0, k.Hears - dt), Max(0, k.Sells - dt), k.Quiet - dt);
        // Come in, have a look. Not through a closed door, and not to everybody.
        if (here && k.Quiet < 0 && !front.Glazed && k.Hears <= 0)
        {
            k.Quiet = Again * (.7f + .6f * Any());
            if (Any() < .55f) _voices.Speak(k.Passer!, Meant.Come);
            (k.Glance, k.Minds) = (2.2f, player + Vector3.Up * 1.6f);
        }
        if ((k.Scan -= dt) < 0)
        {
            k.Scan = .9f + .6f * Any();
            var was = k.Customer;
            k.Customer = _browser(front.At + out_ * 1.2f, Max(1.3f, front.Width * .5f));
            // They let somebody look for a while, say something about it, and let them look again.
            if (k.Customer is not null && was is null) (k.Sells, k.Whim) = (0, Min(k.Whim, 1 + 3 * Any()));
            else if (k.Customer is not null && k.Sells <= 0 && Any() < .12f) (k.Sells, k.Whim) = (6 + 6 * Any(), 0);
        }
        if (k.Customer is null) k.Sells = 0;
        if (k.Hears > 0 && (player.DistanceSquaredTo(k.Here) > 4.2f * 4.2f || before < -.6f))
            k.Hears = 0;
        bool replying = k.Hears > 0;
        if (!replying && k.Line is not null)
        {
            (k.Line, k.Bows, k.Minds, k.Glance, k.Whim) = (null, false, null, .7f, .65f);
            ConversationBeat.Release(k);
        }
        // Give the buyer a turn. One offer, a listening gap, then a short follow-up.
        bool selling = k.Sells > 0 && !replying;
        bool talking = replying || selling && k.Sells % 5.7f > 2.15f;
        k.Listening = !talking && (selling || k.Passer!.Heeds);
        if (talking != k.Speaking)
        {
            if (!talking) ConversationBeat.Release(k);
            k.Whim = k.Bows ? .08f : .28f;
            k.Speaking = talking;
        }
        if (ConversationBeat.Crowded(k))
        {
            ConversationBeat.Release(k);
            k.Whim = .36f;
        }
        Turn(k, dt, player);
        Regard(k, dt, here ? player : null);
        Play(k, dt);
    }

    // To whom they talk with, as far as the counter lets them.
    private static void Turn(Keeper k, float dt, Vector3 player)
    {
        float want = k.Till.Yaw;
        if ((k.Hears > 0 ? player : k.Sells > 0 ? k.Customer : null) is { } who && k.Clip != Clip.Lean)
        {
            var to = who - k.At;
            want += Math.Clamp(Mathf.AngleDifference(want, Atan2(to.X, to.Z)), -.3f, .3f);
        }
        k.Yaw = Mathf.MoveToward(k.Yaw, want, dt * .8f);
        k.Passer!.Yaw = k.Yaw + PI;
    }

    // Up at the player who comes to the step, at a customer, down the street, or at nothing.
    private void Regard(Keeper k, float dt, Vector3? player)
    {
        if (k.Live is null) { k.Minds = null; return; }
        k.Glance -= dt;
        if (k.Hears > 0 || k.Passer!.Heeds) { k.Minds = (player ?? k.At) + Vector3.Up * 1.62f; k.Glance = Max(k.Glance, .6f); if (player is null) k.Minds = null; return; }
        if (k.Sells > 0 && k.Customer is { } partner) { k.Minds = partner + Vector3.Up * 1.53f; return; }
        if (k.Glance > 0) return;
        if (k.Minds is not null) { (k.Minds, k.Glance) = (null, 1.5f + 5 * Any()); return; }
        k.Glance = 1.2f + 2 * Any();
        if (player is { } you && Any() < .6f) k.Minds = you + Vector3.Up * 1.62f;
        else if (k.Customer is { } who) k.Minds = who + Vector3.Up * 1.5f;
        else k.Minds = k.Till.Front.At + Out(k.Till.Front) * 6 + new Vector3(8 * Any() - 4, 1.3f, 8 * Any() - 4);
    }

    private void Play(Keeper k, float dt)
    {
        k.Blend = Min(1, k.Blend + dt * 2.6f);
        k.Whim -= dt;
        int count = k.Look.Rows[k.Clip].Count;
        k.Frame += dt * Acting.Rate * ConversationBeat.Pace(k);
        if (k.Frame >= count)
        {
            k.Frame -= count;
            // Whoever leans on the counter goes on doing so for a while.
            if (k.Clip != Clip.Lean || Any() < .35f) k.Whim = 0;
        }
        if (k.Whim > 0) return;
        var next = Next(k);
        if (next == k.Clip && next == Clip.Lean) { k.Whim = 8; return; }
        k.Begin(next);
        k.Whim = next is Clip.Stand ? 2 + 4 * Any() : float.PositiveInfinity;
    }

    private Clip Next(Keeper k)
    {
        if (ConversationBeat.Crowded(k)) return Clip.Stand;
        if (k.Bows)
        {
            k.Bows = false;
            return Clip.Greet;
        }
        if (k.Speaking)
        {
            if (k.Hears is > 0 and < 1.1f) return Clip.Stand;
            if (k.Sells is > 0 and < 1 && k.Hears <= 0) return Clip.Listen;
            return ConversationBeat.Sell(k.Seller!, k.Line);
        }
        return ConversationBeat.Rest(k.Seller!, k.Listening, k.Till.Hands, k.Till.Counter <= 0);
    }

    // ------------------------------------------------------------------ for the player

    void IThrong.Near(Vector3 at, float within, List<Passer> into)
    {
        foreach (var k in _keepers.Values)
            if (((k.At - at) with { Y = 0 }).LengthSquared() < within * within && Abs(k.At.Y - at.Y) < 2
                && _valley.Shows(k.Till.Front)) into.Add(k.Passer!);
    }

    // Over a counter one talks from further off than in the street.
    private const float Over = 1.1f;

    Passer? IHosts.Before(Sight sight)
    {
        Passer? found = null;
        foreach (var k in _keepers.Values)
            if (!k.Till.Front.Glazed && k.Hears <= 0 && _valley.Shows(k.Till.Front) && sight.Faces(k.Passer!, k.At, Over)) found = k.Passer;
        return found;
    }

    // The house is solid from its step on.
    float IHosts.Open(Passer who, Vector3 player)
    {
        var k = _keepers.Values.First(k => k.Passer == who);
        var out_ = Out(k.Till.Front);
        float from = (player - k.Till.Front.At).Dot(out_), to = (k.At - k.Till.Front.At).Dot(out_);
        return Math.Clamp((from - .08f) / (from - to), 0, 1);
    }

    (string, string) IHosts.Hear(Passer who, Vector3 player)
    {
        var k = _keepers.Values.First(k => k.Passer == who);
        (k.Hears, k.Bows, k.Whim, k.Quiet) = (Kora.Word, true, .05f, Again);
        var names = k.Look.Rig.Woman ? Tales.Women : Tales.Men;
        k.Line = _patter.Say(k.Till.Front.Trade, k.Number, Hour, _valley.Day.Rain);
        return (names[k.Number % names.Length], k.Line);
    }

    /// <summary>For a check to look at them (City.TalkCheck.cs).</summary>
    internal IEnumerable<(Passer Who, Figure Shape, Valley.Till Till)> Sights() =>
        _keepers.Values.Where(k => _valley.Shows(k.Till.Front)).Select(k => (k.Passer!, (Figure)k, k.Till));
}
