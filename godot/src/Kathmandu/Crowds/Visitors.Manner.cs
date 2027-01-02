using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Shrine;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Crowds;

// How they are seen to do what the rules say they are at: which walk, which gesture, what is in the hand and where it lies.
internal sealed partial class Visitors
{
    private float Any() => _dice.NextSingle();

    private void Follow(Guest g, float dt)
    {
        var s = g.Soul;
        if (!s.Party.Here) { g.About = false; return; }
        var at = World(s.At);
        at.Y = Ground(at.X, at.Z);
        if (!g.About) Appear(g, at);
        float height = Mathf.Lerp(g.At.Y, at.Y + Cushion(g), 1 - Exp(-dt * 13)), on = (at.X - g.At.X) * Sin(s.Yaw) + (at.Z - g.At.Z) * Cos(s.Yaw);
        (g.At, g.Yaw) = (at with { Y = height }, s.Yaw);
        // Somebody the others hold up does not tread on the spot: what counts is how far they get, and it takes more to set off again than to go on.
        bool walks = !s.There && s.Sat <= 0;
        float going = walks ? s.Going.Length() : 0;
        g.Speed += (going - g.Speed) * (1 - Exp(-dt * 10));
        Attend(g, dt);
        if (s.Sat > 0) Sit(g, dt);
        else if (walks && Max(g.Speed, going) > (Acting.Gait(g.Clip) ? .12f : .2f)) Walk(g, on, dt);
        else Stand(g, on, dt);
        Touch(g, dt);
        Watch(g, dt);
        s.Engaged = g.Clip is Clip.Light && g.Frame < 14 * Acting.Rate || g.Clip is Clip.Photo && g.Frame < 9.2f * Acting.Rate || g.Clip is Clip.Spin && g.Frame < 1.6f * Acting.Rate;
        g.Props = g.Clip is Clip.WalkBeads or Clip.Count ? Asan.Crowd.Bit(Prop.Beads) : g.Clip is Clip.Rest ? Asan.Crowd.Bit(Prop.Tea) : 0;
    }

    // Come into the square, or found there: as they are at this moment, with nothing before it.
    private void Appear(Guest g, Vector3 at)
    {
        var s = g.Soul;
        g.About = true;
        Dress(g, Choose(g));
        (g.At, g.Yaw, g.Speed, g.Still, g.Hand, g.Whom, g.Minds, g.Strokes) = (at, s.Yaw, s.There ? 0 : s.Speed, 1, 0, null, null, 0);
        (g.Line, g.Direction, g.HadTurn, g.ReplyIn) = (null, null, false, 0);
        (g.Was, g.Told, g.Whim, g.Glance) = (Deed.Stand, false, 2 * Any(), 6 * Any());
        g.Begin(s.Sat > 0 ? Seat(g) : s.There ? Quiet(g) : Gait(g), cut: true);
        g.Frame = Any() * (g.Look.Rows[g.Clip].Count - 1);
        g.At.Y += Cushion(g);
    }

    // A seat is as high as it is, whoever sits down on it.
    private static float Cushion(Guest g) => g.Soul.Sat <= 0 ? 0 : (BoudhaSquare.Seat - Acting.Cushion(Clip.Sit) * g.Size) * Mathf.SmoothStep(0, 1, g.Soul.Sat);

    private static Clip Gait(Guest g) => g.OnWheels ? Clip.WalkWheels : g.Soul.Token switch { Token.Beads => Clip.WalkBeads, Token.Mani => Clip.WalkMani, _ => Clip.Walk };
    private static Clip Quiet(Guest g) => g.Soul.Token switch { Token.Beads => Clip.Count, Token.Mani => Clip.Twirl, _ => Clip.Stand };
    // Tea for some of them, if the figure has a glass.
    private static Clip Seat(Guest g) => g.Seed * 3.7f % 1 < .35f && (g.Look.Role & (Role.Elder | Role.Shopper)) != 0 ? Clip.Rest : Clip.Sit;

    private void Walk(Guest g, float on, float dt)
    {
        g.Still = 0;
        g.Begin(Gait(g));
        g.Blend = Min(1, g.Blend + dt * 2.6f);
        if (g.Cover(on)) _contacts.Foot(g.Here, false, _day.Rain, player: false, speed: g.Soul.Speed);
    }

    private void Sit(Guest g, float dt)
    {
        var s = g.Soul;
        // Until the coast is clear to get up they are still sitting.
        if (s.There || s.Sat > .97f)
        {
            if (g.Clip is not (Clip.Rest or Clip.Sit)) g.Begin(Seat(g));
            g.Blend = s.Sat;
        }
        else
        {
            if (g.Clip is Clip.Rest or Clip.Sit) g.Begin(Clip.Stand);
            g.Blend = 1 - s.Sat;
        }
        (g.Was, g.Whim, g.Still) = (Deed.Stand, .5f, 1);
        Play(g, dt);
    }

    private static bool Play(Guest g, float dt)
    {
        int count = g.Look.Rows[g.Clip].Count;
        g.Frame += dt * Acting.Rate * (.93f + .14f * (g.Seed % 1));
        if (g.Frame < count) return false;
        g.Frame -= count;
        return true;
    }

    // Kora owns who speaks and for how long. Stagger the visible response without changing the party's route or stop.
    private static void Attend(Guest g, float dt)
    {
        var s = g.Soul;
        bool answer = s.Hears > .4f;
        bool group = s.Party.Speaker >= 0 && s.Party.Souls.Length > 1
            && (s.Deed is Deed.Talk or Deed.Sit or Deed.Walk) && s.Hears <= 0;
        bool turn = group && s.Tells;
        if (turn && !g.HadTurn) g.ReplyIn = ConversationBeat.Delay(g, s.Party.Turn % 1);
        g.HadTurn = turn;
        g.ReplyIn = Max(0, g.ReplyIn - dt);
        g.Speaking = answer || turn && g.ReplyIn <= 0;
        g.Listening = group && !s.Tells;
        if (!answer && g.Line is not null)
        {
            (g.Line, g.Whom, g.Minds, g.Glance) = (null, null, null, .55f);
            ConversationBeat.Release(g);
        }
        if (!g.Speaking || g.Clip != Clip.Point) g.Direction = null;
    }

    // Each gesture to its end, and between two of them nothing much.
    private void Stand(Guest g, float on, float dt)
    {
        var s = g.Soul;
        g.Still += dt;
        g.Blend = Min(1, g.Blend + dt * 2.6f);
        if (Acting.Gait(g.Clip))
        {
            // Held up for a moment one stays between two steps.
            if (g.Speed > .12f || g.Still < (s.There ? .12f : .32f)) { g.Cover(on); return; }
            g.Begin(Quiet(g));
            g.Frame = Any() * 45;
            (g.Was, g.Whim) = (Deed.Stand, .4f + 1.1f * Any());
            return;
        }
        bool over = Play(g, dt);
        // Far off nobody sees which shoe goes first. Near by they step round by themselves.
        bool turning = Abs(s.Swing) > .6f && g.Live is null && s.Token == Token.None;
        if (turning != (g.Clip == Clip.Shuffle)) { g.Begin(turning ? Clip.Shuffle : Clip.Stand); return; }
        if (turning) return;
        g.Whim -= dt;
        var deed = s.There ? s.Deed : Deed.Stand;
        if (deed != g.Was || deed == Deed.Talk && s.Tells != g.Told)
        {
            if (g.Was == Deed.Talk) ConversationBeat.Release(g);
            g.Whim = deed == Deed.Talk
                ? s.Hears > 0 ? .08f : s.Tells ? g.ReplyIn : .12f + .32f * Any()
                : g.Was == Deed.Stand ? Min(g.Whim, .9f) : .1f + .4f * Any();
            (g.Was, g.Told, g.Strokes) = (deed, s.Tells, 0);
        }
        else if (over && g.Clip != Quiet(g)) g.Whim = 0;
        if (deed == Deed.Talk && (s.Hears is > 0 and <= .4f || ConversationBeat.Crowded(g)))
        {
            ConversationBeat.Release(g);
            g.Whim = .4f;
            return;
        }
        if (g.Whim > 0) return;
        if (g.Clip == Clip.Spin) g.Strokes++;
        g.Direction = null;
        g.Begin(Next(g));
        g.Whim = g.Clip == Quiet(g) ? 2 + 5 * Any() : float.PositiveInfinity;
    }

    private Clip Next(Guest g)
    {
        var s = g.Soul;
        if (s.Token != Token.None) return Quiet(g);
        float r = Any();
        bool quiet = s.Party.Caller is Caller.Monk or Caller.Devout or Caller.Elder;
        return g.Was switch
        {
            Deed.Talk when s.Hears > 0 && g.Strokes++ == 0 && s.Party.Caller != Caller.Tourist => Clip.Greet,
            Deed.Talk when s.Hears is > 0 and < 1.35f => Clip.Stand,
            Deed.Talk when s.Hears > 0 && g.Clip != Clip.Point && g.Line?.StartsWith("Keep the stupa", StringComparison.Ordinal) == true
                && ConversationBeat.Point(g, _stupa.Centre + Vector3.Up * 6) => Clip.Point,
            Deed.Talk when s.Tells && s.Hears <= 0 && s.Party.Turn < 1.1f => Clip.Stand,
            Deed.Talk when s.Tells => quiet || r < .6f ? Clip.Tell : Clip.Explain,
            Deed.Talk => g.Listening && r < .7f ? Clip.Listen : Clip.Stand,
            Deed.Browse => r < .55f ? Clip.Browse : r < .68f && ConversationBeat.Strap(g) ? Clip.Adjust : Clip.Stand,
            Deed.Pray => r < .65f ? Clip.Pray : r < .85f ? Clip.Listen : Clip.Stand,
            Deed.Light => g.Clip != Clip.Light && g.Strokes++ == 0 ? Clip.Light : r < .6f ? Clip.Pray : r < .8f ? Clip.Listen : Clip.Stand,
            // A few strokes, the palms together, and the hand goes to the wheels again.
            Deed.Spin => g.Clip == Clip.Spin && g.Strokes > 2 + s.Id % 4 ? r < .7f ? Clip.Pray : Clip.Listen : Clip.Spin,
            // One takes the picture. The others look at the same thing.
            Deed.Photo => s.Place == 0 && g.Clip != Clip.Photo ? Clip.Photo : Clip.Stand,
            _ => !quiet && r < .14f && ConversationBeat.Strap(g) ? Clip.Adjust : r < .32f ? Clip.Ease : Clip.Stand
        };
    }

    // ------------------------------------------------------------------ hands

    // The right hand of somebody who walks along the wall lies on its prayer wheels, and they turn once it does. Whoever stands
    // before them sends it across, again and again.
    private void Touch(Guest g, float dt)
    {
        var s = g.Soul;
        if (g.Clip == Clip.Spin)
        {
            var (along, off) = Acting.Stroke(g.Frame / g.Look.Rows[Clip.Spin].Count);
            bool great = s.Halt?.Reason == Reason.GreatWheel;
            var palm = great ? Rail(g, along) : _stupa.Feel(g.Here, along);
            // A strange wheel, or none yet: the hand has to come to it first.
            bool on = off < .004f && g.Blend >= 1;
            if (on && !great && g.OnWheels && g.Palms.Side == palm.Side) _stupa.Sweep(g.Palms, palm, (g.Palms.Along - palm.Along) / dt);
            (g.OnWheels, g.Palms) = (on, palm);
            g.Hand = Mathf.MoveToward(g.Hand, 1, dt * 2.6f);
            g.Held = new(Precinct.Flat(palm, .35f), palm.At + palm.Out * (.018f + off));
            return;
        }
        if (g.Clip == Clip.Light)
        {
            // Lamps are where they are, however tall one is.
            float t = g.Frame / Acting.Rate;
            g.Hand = Mathf.SmoothStep(.6f, 1.6f, t) * (1 - Mathf.SmoothStep(9.8f, 10.8f, t));
            var (from, _) = g.Look.Rows[Clip.Light];
            var palms = g.Look.Moves.Palms;
            int f = (int)g.Frame;
            Transform3D a = palms[(from + f) * 2 + 1], b = palms[(from + f + 1) * 2 + 1];
            g.Held = new Transform3D(new Basis(Vector3.Up, g.Yaw), g.At) * a.InterpolateWith(b, g.Frame - f);
            return;
        }
        if (s.Deed != Deed.Wheels && g.Hand <= 0) { g.OnWheels = false; return; }
        var at = g.Here;
        var ahead = _stupa.Feel(at, .3f);
        g.OnWheels = s.Deed == Deed.Wheels && s.Speed > .3f && _stupa.Beside(at).Off < .8f && (ahead.Wheel >= 0 || _stupa.Feel(at, .75f).Wheel >= 0 || _stupa.Feel(at, 0).Wheel >= 0);
        g.Hand = Mathf.MoveToward(g.Hand, g.OnWheels ? 1 : 0, dt * 2.4f);
        if (s.Deed != Deed.Wheels) return;
        g.Held = new(Precinct.Flat(ahead, .7f), ahead.At);
        if (g.OnWheels && g.Hand > .88f) _stupa.Brush(ahead, s.Speed);
    }

    // The rail of the wheel as high as a room, for one who gives it a push from in front.
    private Precinct.Palm Rail(Guest g, float along)
    {
        const float rail = .89f;
        var (middle, _) = _stupa.Great;
        var to = (g.Here - middle) with { Y = 0 };
        var out_ = to.Normalized().Rotated(Vector3.Up, -along / rail);
        return new((middle + out_ * rail) with { Y = g.At.Y + .98f }, out_, out_.Cross(Vector3.Up), -1, along, -1);
    }

    private static Transform3D Frame(Guest g) => new(new Basis(Vector3.Up, g.Yaw + g.Soul.Pass.Swivel).Scaled(Vector3.One * g.Size), g.Here);

    private void Holds(Guest g, Camera3D eye)
    {
        bool mani = g.Clip is Clip.WalkMani or Clip.Twirl, taper = g.Clip == Clip.Light && Between(Act.Take, Act.Stow), phone = g.Clip == Clip.Photo && Between(Act.Take, Act.Stow);
        if (!mani && !taper && !phone) return;
        var to = g.At + Vector3.Up * 1.1f - _eye;
        float far = to.Length() * eye.Fov / 60;
        if (far > 32 || far > 2.5f && to.Dot(-eye.GlobalBasis.Z) < -.6f) return;
        var palm = Frame(g) * g.Palm(1);
        if (mani)
        {
            var b = palm.Basis.Orthonormalized();
            // Thumb up along the handle. The drum goes round with the sun.
            var stands = new Basis(b.X, b.Z, b.X.Cross(b.Z));
            _held.Show(Good.Mani, new(stands, palm.Origin), Colors.White, far);
            _held.Show(Good.ManiHead, new(stands * new Basis(Vector3.Up, -g.Round), palm.Origin), Colors.White, far);
        }
        else if (taper) _held.Show(Good.Taper, new(new Basis(Vector3.Up, g.Yaw + g.Soul.Pass.Swivel), palm.Origin), Colors.White, far);
        else _held.Show(Good.Phone, palm.Orthonormalized() * g.Lies, Colors.White, far);

        bool Between(Act first, Act last)
        {
            float from = float.MaxValue, until = 0;
            foreach (var cue in g.Look.Moves.Cues[g.Clip])
                if (cue.Act == first) from = cue.Frame;
                else if (cue.Act == last) until = cue.Frame;
            return g.Frame >= from && g.Frame < until;
        }
    }

    // ------------------------------------------------------------------ eyes

    private void Watch(Guest g, float dt)
    {
        var s = g.Soul;
        g.Round = Mathf.PosMod(g.Round + dt * (7.4f + 1.6f * (g.Seed % 1)), Tau);
        if (g.Live is null) { (g.Minds, g.Whom) = (null, null); return; }
        g.Glance -= dt;
        // Up at the player, who has come to stand before them.
        if (s.Pass.Heeds && s.Hears <= 0) { (g.Minds, g.Whom, g.Glance) = (_player + Vector3.Up * 1.62f, null, 1); return; }
        if (s.Hears is > 0 and <= .4f) { g.Minds = null; return; }
        if (s.Eyes is { } to)
        {
            g.Whom = null;
            if (g.Glance < -.62f) g.Glance = 2 + 3.5f * Any();
            var eyes = s.Hears > 0 ? _player + Vector3.Up * 1.62f : World(to, s.High);
            g.Minds = g.Speaking || g.Listening ? ConversationBeat.Glance(g, eyes, g.Glance) : eyes;
            return;
        }
        if (g.Whom is { About: true } other) g.Minds = other.Here + Vector3.Up * (1.5f * other.Size);
        if (g.Glance > 0) return;
        if (g.Minds is not null) { (g.Minds, g.Whom, g.Glance) = (null, null, 1.6f + 5 * Any()); return; }
        g.Glance = 1 + 1.5f * Any();
        float r = Any();
        // Those who came together look at the one who speaks, and that one at them.
        if (s.Party.Souls.Length > 1 && s.Party.Speaker >= 0 && r < .75f)
        {
            int whom = s.Tells ? (s.Place + 1) % s.Party.Souls.Length : s.Party.Speaker;
            g.Whom = _guests[s.Party.Souls[whom].Id];
            return;
        }
        if (r < .3f) { g.Minds = _stupa.Centre + Vector3.Up * 27; return; }
        // Somebody who comes along, or what lies before the shops.
        if (r < .62f)
        {
            _by.Clear();
            _kora!.Near(s.At + Body.Ahead(s.Yaw) * 4, 4, _by);
            if (_by.Count > 0 && _guests[_by[_dice.Next(_by.Count)].Id] is var o && o != g) g.Whom = o;
            return;
        }
        if (s.Halt is not null) return;
        var ahead = s.At + Body.Ahead(s.Yaw) * 5;
        g.Minds = World(ahead / ahead.Length() * BoudhaPlan.Fronts, 1.35f);
    }

    // ------------------------------------------------------------------ clothes

    private static bool Is(Look look, Role role) => (look.Role & role) != 0;

    private static float Suits(Caller who, Look look) => who switch
    {
        Caller.Monk => look.Cut == 'm' ? 1 : 0,
        Caller.Pupil => Is(look, Role.Pupil) ? 1 : 0,
        Caller.Tourist => Is(look, Role.Visitor) ? 1 : 0,
        Caller.Elder => Is(look, Role.Elder) ? 1 : 0,
        Caller.Devout => look.Cut == 'm' ? 0 : Is(look, Role.Devotee) ? 1 : 0,
        _ => look.Cut == 'm' ? 0 : Is(look, Role.Shopper) ? 1 : Is(look, Role.Keeper) && !Is(look, Role.Cook) ? .7f : 0
    };

    // Of all that would do, what nobody near them wears.
    private Look Choose(Guest g, bool initial = false)
    {
        Look? best = null;
        float most = float.MinValue;
        var looks = _troupe.Looks;
        for (int pass = 0; best is null && pass < 2; pass++)
            foreach (var look in looks)
            {
                float suits = pass == 0 ? Suits(g.Soul.Party.Caller, look) : 1;
                if (suits <= 0) continue;
                float near = 45;
                foreach (var o in initial ? Array.Empty<Guest>() : _guests)
                {
                    if (!o.About || o == g || o.Look is null || o.Look.Rig != look.Rig) continue;
                    // Nobody comes with a double, nor with somebody of the same face.
                    if (o.Soul.Party == g.Soul.Party) near = -90;
                    near = Min(near, (o.Soul.At - g.Soul.At).Length() * (o.Look == look ? 1 : 1.8f));
                }
                float worth = near * suits + 9 * Any();
                if (worth > most) (most, best) = (worth, look);
            }
        return best!;
    }

    private void Dress(Guest g, Look look)
    {
        var pass = g.Soul.Pass;
        (g.Look, g.Index, g.Passer, g.Detail) = (look, -1, pass, -1);
        (g.Dye, g.Size, g.Seed) = (look.Dyes[_dice.Next(look.Dyes.Length)], look.Size * (.955f + .09f * Any()), Troupe.Tone(look, Any()));
        (pass.Open, pass.Temper, pass.Build) = (!look.Rig.Woman, .8f + .4f * Any(), look.Room(g.Size));
        Mouths.Give(pass, look, Any());
        var (from, _) = look.Rows[Clip.Photo];
        Transform3D left = look.Moves.Palms[(from + 75) * 2], right = look.Moves.Palms[(from + 75) * 2 + 1];
        g.Lies = right.Orthonormalized().AffineInverse() * new Transform3D(new Basis(Vector3.Up, PI), (left.Origin + right.Origin) / 2);
    }

    // People walk at different speeds, so doubles meet sooner or later. Whichever of two is out of sight then is somebody else.
    private void Mix()
    {
        int changed = 0;
        foreach (var g in _guests)
        {
            if (!g.About || g.Live is not null || changed > 2 || _troupe.Watched(g.Here) || _kora!.Seen(g.Soul.At)) continue;
            _by.Clear();
            _kora.Near(g.Soul.At, 16, _by);
            if (!_by.Exists(s => s != g.Soul && _guests[s.Id].Look is var look && (look == g.Look || look.Rig == g.Look.Rig && (s.At - g.Soul.At).LengthSquared() < 49))) continue;
            var clip = g.Clip;
            Dress(g, Choose(g));
            g.Begin(clip is Clip.Rest or Clip.Sit ? Seat(g) : clip, cut: true);
            changed++;
        }
    }
}
