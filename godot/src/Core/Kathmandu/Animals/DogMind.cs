using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Traffic;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>A street dog. It sleeps through the day by the kerb, knows its own street and those it shares it with, and takes the
/// player as they come: most are friendly, some keep their distance until one stands still long enough, some bark first.</summary>
internal sealed class DogMind : Mind
{
    /// <summary>From 0 to 1: how bold it is, how fond of people, how much it would rather lie where it is.</summary>
    internal readonly float Bold, Kind, Lazy;
    internal readonly bool Pup;
    private float _met, _barked, _bikes;
    private bool _made;

    private bool Shy => Bold < .24f && Trust < .2f;
    private bool Guards => Bold > .74f && Kind < .6f && Trust < .2f;

    internal DogMind(Stray self, Body body, Neighbourhood around, int seed) : base(self, body, around, seed)
    {
        Pup = self.Size < .8f;
        (Bold, Kind, Lazy) = (Chance.NextSingle(), Chance.NextSingle(), .15f + .6f * Chance.NextSingle());
        if (Pup) (Bold, Kind, Lazy) = (.5f, 1, .05f);
        _met = 3 * Chance.NextSingle();
    }

    internal override string Name => Pup ? "puppy" : "dog";
    internal override bool Tame => base.Tame && !Shy && Doing is not ("barks" or "romps");

    protected override Stance Bed()
    {
        float draw = Chance.NextSingle(), rolled = Night || Around.Rain > .2f ? .65f : .22f;
        return draw < rolled ? Stance.Curl : draw < rolled + .3f && !Night ? Stance.Flat : Stance.Lie;
    }

    private bool Asleep => Body.Stance is Stance.Flat or Stance.Curl || Body.Doing == "rest";

    protected override void Sense(float dt)
    {
        _met -= dt;
        _barked -= dt;
        _bikes -= dt;
        // Somebody comes running at it.
        if (Nearing > 3.4f && Away < (Shy ? 6 : 4) && Trust < .55f && !Pup) Do(Rank.Flight, "flees", Flee());
        foreach (var (at, loud, who) in Around.Noises)
        {
            float far = Vector2.Distance(at, Self.At);
            if (who == this || far > 70 * loud) continue;
            // By night one bark is answered down the whole street. By day a head comes up.
            if (who is not null && Night && _barked <= 0 && Might(.45f)) Do(Rank.Alarm, "answers", Answer(at, Some(.4f, 3.5f)));
            else if (far < 11 && Level == Rank.Idle && Might(.25f)) Do(Rank.Company, "listens", Listens(at));
        }
        if (Level < Rank.Meeting && _barked <= 0 && _bikes <= 0 && Bold > .6f && !Asleep && Self.Gait != Gait.Walk)
        {
            _bikes = .4f;
            var bike = Around.City.Near(Self.At, 6).Find(v => v.Machine.Bike && v.Speed > 4 && Vector2.Distance(v.Front, Self.At) < 7);
            if (bike != null && Might(.12f)) Do(Rank.Alarm, "barks", Barks(() => On(bike.Front, .9f), 1));
        }
        if (!Around.Afoot || _met > 0 || Level >= Rank.Meeting || Away > (Asleep ? 2.8f : Trust > .3f ? 14 : 7.5f)) return;
        _met = Some(25, 70);
        if (Shy) Do(Rank.Meeting, "is wary", Wary());
        else if (Guards && !Asleep && (Night || Around.Going.Length() > 3.2f || Might(.4f))) Do(Rank.Alarm, "barks", Guard());
        else if (!Asleep || Away < 2 || Might(.5f)) Do(Rank.Meeting, "meets", Meet());
    }

    protected override IEnumerable<Beat> Idle(Gait gait) => gait switch { Gait.Walk => Going(), Gait.Lie => Lying(), _ => Standing() };

    // On to its feet; after a long sleep with a stretch or a shake.
    private IEnumerable<Beat> Up(bool quick = false)
    {
        _made = false;
        bool lay = Body.Stance is not (Stance.Stand or Stance.Sit);
        yield return All(Into(Stance.Stand));
        if (quick || !lay) yield break;
        float draw = Chance.NextSingle();
        if (draw < .45f) yield return Play(DogActs.Stretch);
        if (draw is > .35f and < .7f) yield return Play(DogActs.Shake);
    }

    private IEnumerable<Beat> Going()
    {
        yield return All(Up());
        while (true)
        {
            Watch(Might(.5f) ? Something() : null, .6f);
            yield return Some(1.5f, 4);
            // There is news on every corner.
            if (Self.Speed < .5f || !Edge(Self.At) || Might(.74f)) continue;
            Self.Stay();
            Watch(null);
            yield return .35f;
            if (Post() is { } side && Might(.5f)) yield return Play(DogActs.Mark(side));
            else yield return All(For(DogActs.Sniff, Some(2, 6)));
            Self.Resume();
        }
    }

    // Something that stands right beside it, on its right (1) or its left.
    private float? Post()
    {
        if (Pup) return null;
        var right = new Vector2(-Self.Heading.Y, Self.Heading.X);
        foreach (int side in new[] { 1, -1 })
            foreach (var f in Around.City.Solids(Self.At, 1))
                if (f.Holds(Self.At + right * (side * .42f) - Self.Heading * .3f, .1f)) return side;
        return null;
    }

    private IEnumerable<Beat> Lying()
    {
        if (Body.Stance is Stance.Stand or Stance.Sit)
        {
            if (!_made)
            {
                // Round and round first, as dogs do.
                yield return All(Into(Stance.Stand));
                Self.Stay();
                if (Might(.5f)) yield return All(For(DogActs.Sniff, Some(1.5f, 3)));
                Self.Stay((Might(.5f) ? 1 : -1) * Some(1.6f, 2.1f));
                yield return Some(1.8f, 4.5f);
                _made = true;
                Self.Bed();
            }
            yield return All(Into(Bed()));
        }
        while (true)
        {
            Watch(null);
            if (Body.Stance != Stance.Lie)
            {
                yield return Some(25, 70);
                yield return All(Into(Stance.Lie));
            }
            float draw = Chance.NextSingle();
            if (draw < .34f) yield return All(For(DogActs.Rest, Some(15, 45)));
            else if (draw < .46f) yield return All(For(DogActs.LickPaw, Some(5, 12)));
            else if (draw < .60f && !Night && Around.Rain < .1f) yield return All(For(DogActs.Pant, Some(7, 16)));
            else if (draw < .67f) yield return Play(DogActs.Yawn);
            else if (draw < .73f) yield return Play(DogActs.LickNose);
            else if (draw < .90f) yield return All(LookAbout(Some(5, 12)));
            else yield return All(Into(Bed()));
        }
    }

    private IEnumerable<Beat> Standing()
    {
        yield return All(Up());
        while (true)
        {
            Watch(null);
            float draw = Chance.NextSingle();
            if (draw < .30f && Friend() is { } other)
            {
                if (Pup || other.Pup || Might(.45f)) yield return All(Ask(other));
                else yield return All(Hello(other));
            }
            else if (draw < .55f)
            {
                yield return All(Into(Stance.Sit));
                yield return All(LookAbout(Some(3, 9)));
                if (Might(.4f)) yield return Play(DogActs.Scratch);
                if (Might(.2f)) yield return Play(DogActs.Yawn);
                yield return All(LookAbout(Some(2, 6)));
            }
            else
            {
                if (Body.Stance != Stance.Stand) yield return All(Into(Stance.Stand));
                if (draw < .72f) yield return All(For(DogActs.Sniff, Some(3, 8)));
                else if (draw < .80f) yield return Play(DogActs.Shake);
                else if (draw < .85f) yield return Play(DogActs.LickNose);
                else if (draw < .88f && Night) yield return Play(Might(.4f) ? DogActs.Howl : DogActs.Bark);
                else yield return All(LookAbout(Some(3, 7)));
            }
        }
    }

    private IEnumerable<Beat> Listens(Vector2 at)
    {
        Watch(() => On(at, 1), .9f);
        yield return Some(1.5f, 3);
    }

    private IEnumerable<Beat> Answer(Vector2 at, float after)
    {
        _barked = Some(14, 45);
        yield return after;
        if (Asleep) yield return All(Into(Stance.Lie));
        Watch(() => On(at, 1), .7f);
        if (Might(.18f)) yield return Play(DogActs.Howl);
        else for (int i = Chance.Next(1, 4); i > 0; i--) { yield return Play(DogActs.Bark); yield return Some(.2f, 1.4f); }
        yield return Some(1, 3);
    }

    // At something that goes past.
    private IEnumerable<Beat> Barks(Func<Vector3?> what, int times)
    {
        _barked = Some(30, 90);
        Watch(what);
        yield return .2f;
        for (int i = 0; i < times; i++) yield return Play(DogActs.Bark);
        yield return 1;
    }

    // The player.

    // An arm's length from them, on the side it comes from.
    private Vector2 Beside()
    {
        var off = Self.At - Around.Player;
        return Around.Player + (off.LengthSquared() > .01f ? Vector2.Normalize(off) : -Around.Gaze) * (Pup ? .75f : .95f);
    }

    private IEnumerable<Beat> Meet()
    {
        WatchPlayer();
        Glad = .15f + .35f * Kind + .4f * Math.Max(0, Trust);
        yield return Some(.5f, 1.3f);
        if (Body.Stance != Stance.Stand)
        {
            if (Asleep && Body.Stance != Stance.Lie) yield return All(Into(Stance.Lie));
            Body.Stop();
            yield return Some(.5f, 1.6f);
            if (Trust < .3f && Might(Lazy))
            {
                // Too comfortable to get up. The tail says it for the rest.
                for (float t = Some(6, 14); t > 0 && Away < 6; t -= .5f) yield return .5f;
                yield break;
            }
            yield return All(Up(Trust > .3f));
        }
        yield return All(Reach(Beside, () => Away > 4.5f && (Trust > .3f || Pup) ? 4.2f : Away > 3 ? 2.1f : 1.05f, .3f, 14));
        if (Away > 3.4f) yield break;
        Glad = .5f + .5f * Math.Max(Trust, Kind - .3f);
        yield return All(Turn(() => Around.Player));
        yield return Play(DogActs.Smell(() => Around.Hand, Some(2, 3.4f)));
        yield return All(Attend(Some(8, 18)));
        if (Away < 9 && Might(Pup ? .9f : .35f * Kind + .7f * Math.Max(0, Trust))) yield return All(Follow());
    }

    // Stays by somebody who stands there, and hopes.
    private IEnumerable<Beat> Attend(float seconds)
    {
        float since = Body.Time;
        while (Body.Time - since < seconds && Away < 2.8f)
        {
            WatchPlayer();
            var to = Around.Player - Self.At;
            if (Vector2.Dot(Vector2.Normalize(to), Self.Heading) < .45f)
            {
                yield return All(Into(Stance.Stand));
                yield return All(Turn(() => Around.Player));
            }
            float draw = Chance.NextSingle();
            if (draw < .40f && Body.Stance == Stance.Stand) yield return All(Into(Stance.Sit));
            else if (draw < .50f) yield return Play(DogActs.Tilt);
            else if (draw < .58f) yield return Play(DogActs.LickNose);
            else if (draw < .68f && Body.Stance == Stance.Stand) yield return Play(Pup || Bold > .5f ? DogActs.Bow : DogActs.Shake);
            else if (draw < .76f) yield return Play(DogActs.Smell(() => Around.Hand, 2));
            else if (draw < .88f) yield return All(For(DogActs.Pant, Some(2, 5)));
            yield return Some(.5f, 2);
        }
    }

    // At their heel, for as long as they stay in its street.
    private IEnumerable<Beat> Follow()
    {
        Now(Rank.Meeting, "follows");
        yield return All(Up(true));
        Glad = .35f + .4f * Math.Max(0, Trust);
        float left = 35 + 140 * Math.Max(0, Trust), still = 0;
        for (; left > 0 && Away < 22; left -= .05f)
        {
            if (!Self.Holds(Around.Player, 2.6f))
            {
                yield return All(SeeOff());
                yield break;
            }
            float pace = Around.Going.Length();
            if (pace > .4f)
            {
                still = 0;
                var way = Around.Going / pace;
                var right = new Vector2(-way.Y, way.X);
                float side = Vector2.Dot(Self.At - Around.Player, right) > 0 ? 1 : -1;
                var spot = Around.Player + right * (side * .95f) - way * .35f;
                Self.Go(spot, Math.Clamp(pace + 1.1f * (Vector2.Distance(spot, Self.At) - .3f), .8f, 5.8f), .3f);
                WatchPlayer(.45f);
            }
            else if ((still += .05f) > 1 && Self.Speed < .2f)
            {
                yield return All(Attend(Some(4, 9)));
                yield return All(Up(true));
                still = 0;
                left -= 12;
            }
            else if (Away > 1.5f) Self.Go(Beside(), Away > 4 ? 3 : 1.6f, .3f);
            yield return .05f;
        }
    }

    // As far as its street goes, and no further.
    private IEnumerable<Beat> SeeOff()
    {
        yield return All(Reach(() => Self.Within(Around.Player), () => 2, .6f, 4));
        WatchPlayer();
        yield return All(Turn(() => Around.Player));
        yield return All(Into(Stance.Sit));
        for (float t = Some(5, 11); t > 0 && Away < 24; t -= 1.5f)
        {
            if (Away < 2.6f) yield break;
            if (Might(.12f)) yield return Play(DogActs.Bark);
            yield return 1.5f;
        }
    }

    // Keeps its distance. Whoever stands still is looked at longer, and in the end is come up to.
    private IEnumerable<Beat> Wary()
    {
        WatchPlayer();
        Fear = .3f;
        yield return Some(.3f, .8f);
        yield return All(Up(true));
        float calm = 0;
        for (float t = 0; t < 40 && Away < 9; t += .4f)
        {
            if (Away < 3.2f && (calm < 5 || Nearing > .5f))
            {
                calm = 0;
                Trust = Math.Max(-1, Trust - .03f);
                yield return All(Reach(() => Off(Around.Player, 4.5f), () => Away < 2 ? 3.4f : 1.5f, .5f, 3));
            }
            Self.Face(Around.Player);
            calm = Around.Going.Length() < .3f ? calm + .4f : 0;
            Fear = Math.Max(.05f, .3f - .03f * calm);
            if (calm > 7)
            {
                // A step nearer, and another.
                Trust = Math.Min(.25f, Trust + .12f);
                yield return All(Reach(Beside, () => .7f, Math.Max(.3f, Away - 2.2f), 3));
                if (Away < 1.6f)
                {
                    Trust = Math.Max(Trust, .22f);
                    yield return Play(DogActs.Smell(() => Around.Hand, 3.5f));
                    Fear = 0;
                    yield return All(Attend(8));
                    yield break;
                }
            }
            yield return .4f;
        }
    }

    private IEnumerable<Beat> Flee()
    {
        (Fear, Glad) = (1, 0);
        Trust = Math.Max(-1, Trust - .2f);
        _met = Some(12, 30);
        if (Away < 1.7f && Body.Stance == Stance.Stand) { Self.Stay(); yield return Play(DogActs.Cower) with { Seconds = .35f }; Body.Stop(); }
        yield return All(Into(Stance.Stand));
        _made = false;
        var to = Off(Around.Player, 13);
        yield return All(Reach(() => to, () => 5.4f, .6f, 5));
        WatchPlayer();
        yield return All(Turn(() => Around.Player));
        for (float t = 0; t < 4 && Away > 3.5f; t += .5f) yield return .5f;
    }

    private IEnumerable<Beat> Guard()
    {
        WatchPlayer();
        _barked = Some(40, 90);
        yield return All(Up(true));
        yield return All(Turn(() => Around.Player, 1.5f));
        for (int i = Chance.Next(2, 5); i > 0 && Away < 13; i--)
        {
            yield return Play(DogActs.Bark);
            if (Away > 4.5f) yield return All(Reach(() => Around.Player, () => 1.6f, Math.Max(3.6f, Away - 1), 1.5f));
            else if (Away < 2.4f && Nearing > .3f) yield return All(Reach(() => Off(Around.Player, 2), () => 1.6f, .4f, 1.5f));
            yield return Some(.2f, 1);
        }
        // Whoever minds it as little as that must belong here.
        if (Around.Going.Length() < .3f && Away < 6) Trust = Math.Min(.3f, Trust + .25f);
        yield return Play(DogActs.Alert);
    }

    protected override IEnumerable<Beat> Petted()
    {
        Self.Stay();
        WatchPlayer(.25f);
        if (Body.Stance is Stance.Flat or Stance.Curl) yield return All(Into(Stance.Lie));
        else if (Body.Stance == Stance.Stand) yield return All(Turn(() => Around.Player, 1));
        Self.Stay();
        Glad = 1;
        Body.Begin(DogActs.Petted);
        while (Held)
        {
            Trust = Math.Min(1, Trust + .011f);
            yield return .1f;
        }
        Body.Stop();
        Glad = .6f;
        WatchPlayer();
        _met = 40;
        Now(Rank.Meeting, "follows");
        yield return Some(.3f, .8f);
        if (Body.Stance == Stance.Lie && Might(Lazy)) yield break;
        if (Away < 2 && Might(.5f)) yield return Play(DogActs.Smell(() => Around.Hand, 2.4f));
        else if (Body.Stance == Stance.Stand) yield return Play(DogActs.LickNose);
        yield return All(Follow());
    }

    // Each other.

    private DogMind? Friend() => Around.Minds.OfType<DogMind>().FirstOrDefault(o => o != this && o.Self.Home == Self.Home && o.Level == Rank.Idle && !o.Asleep && o.Self.Gait != Gait.Walk
        && Vector2.Distance(o.Self.At, Self.At) < 9 && Self.Home.Local(o.Self.At).Left * Self.Home.Local(Self.At).Left > 0);

    // Nose to nose, then nose to tail.
    private IEnumerable<Beat> Hello(DogMind other)
    {
        Now(Rank.Company, "says hello");
        if (!other.Do(Rank.Company, "says hello", other.Greeted(this))) yield break;
        WatchOther(other);
        Glad = .35f;
        yield return All(Up(true));
        yield return All(Reach(() => other.Self.At + Vector2.Normalize(Self.At - other.Self.At) * 1.05f, () => 1.1f, .25f, 7));
        yield return All(Turn(() => other.Self.At, 1.5f));
        yield return Play(DogActs.Smell(() => other.Body.Nose, 2.2f));
        if (other.Doing != "says hello" || Might(.4f)) yield break;
        yield return Play(DogActs.Smell(() => other.Body.Skin(Joint.Tail1, other.Body.Breed.Shape[Joint.Tail2]), 3));
        if (Might(.35f)) yield return All(Ask(other));
    }

    private IEnumerable<Beat> Greeted(DogMind by)
    {
        WatchOther(by);
        Glad = .3f;
        yield return All(Up(true));
        yield return All(Turn(() => by.Self.At, 2));
        for (float t = 0; t < 12 && by.Doing == "says hello"; t += .2f)
        {
            if (Vector2.Distance(by.Self.At, Self.At) < 1.4f && Body.Doing is null) yield return Play(DogActs.Smell(() => by.Body.Nose, 2));
            yield return .2f;
        }
    }

    private sealed class Game
    {
        internal DogMind Chased = null!;
        internal float Left;
    }

    // A bow asks, a bow answers, and off they go, now one in front and now the other.
    private IEnumerable<Beat> Ask(DogMind other)
    {
        var game = new Game { Chased = Might(.5f) ? this : other, Left = Some(9, 20) };
        if (other.Doing != "romps" && !other.Do(Rank.Meeting, "romps", other.Romp(this, game, false))) yield break;
        yield return All(Romp(other, game, true));
    }

    private IEnumerable<Beat> Romp(DogMind other, Game game, bool asks)
    {
        Now(Rank.Meeting, "romps");
        WatchOther(other);
        Glad = .8f;
        yield return All(Up(true));
        float Far() => Vector2.Distance(other.Self.At, Self.At);
        if (asks) yield return All(Reach(() => other.Self.At, () => 2.4f, 1.6f, 6));
        yield return All(Turn(() => other.Self.At, 1.5f));
        if (!asks) yield return Some(.5f, 1.2f);
        yield return Play(DogActs.Bow);
        var to = Self.At;
        while (game.Left > 0 && other.Doing == "romps")
        {
            if (asks) game.Left -= .05f;
            if (game.Chased == this)
            {
                if (Vector2.Distance(to, Self.At) < 1.2f || Self.Lost) to = Off(other.Self.At, Some(3.5f, 7));
                Self.Go(to, Pup ? 2.8f : 4.4f, .5f);
            }
            else
            {
                Self.Go(other.Self.At, Pup ? 3.0f : 4.8f, .9f);
                if (Far() < 1.35f)
                {
                    // Caught: a feint, and the other way about.
                    game.Chased = this;
                    Self.Stay();
                    if (Might(.4f)) yield return Play(DogActs.Bow) with { Seconds = 1.1f };
                    Body.Stop();
                    to = Self.At;
                }
            }
            yield return .05f;
        }
        Self.Stay();
        Glad = .3f;
        yield return .4f;
        if (Might(.4f)) yield return Play(DogActs.Shake);
        yield return All(For(DogActs.Pant, Some(3, 8)));
    }
}
