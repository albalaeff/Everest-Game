using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Traffic;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>A cow of the street, sure that everybody will go round her. She chews, dozes, noses about for peelings and looks after her
/// calf; whoever comes quietly may lay a hand on her brow, and whoever pushes is shown the horns.</summary>
internal sealed class CowMind : Mind
{
    internal readonly bool Calf;
    private float _met, _crowded, _tossed;
    private CowMind? _mother;

    internal CowMind(Stray self, Body body, Neighbourhood around, int seed) : base(self, body, around, seed)
    {
        Calf = self.Size < .8f;
        _met = 3 * Chance.NextSingle();
    }

    internal override string Name => Calf ? "calf" : "cow";
    private CowMind? Mother => _mother ??= Self.Kin is { } kin ? Around.Minds.OfType<CowMind>().FirstOrDefault(m => m.Self == kin) : null;

    protected override Stance Bed() => Might(Night ? .6f : .15f) ? Stance.Curl : Stance.Lie;

    protected override void Sense(float dt)
    {
        _met -= dt;
        _tossed -= dt;
        if (!Around.Afoot) return;
        if (Nearing > 3 && Away < 2.8f && _tossed <= 0) Do(Rank.Flight, "gives way", Bothered());
        // Leaned on, she goes a few steps in the end.
        bool leaned = Away < 1.05f && Level != Rank.Hand && Around.Going.Length() < .5f && Nearing > -.1f;
        _crowded = leaned ? _crowded + dt : Math.Max(0, _crowded - 2 * dt);
        if (_crowded > 14 && _tossed <= 0) Do(Rank.Flight, "gives way", Bothered());
        if (_met > 0 || Level >= Rank.Meeting || Away > (Body.Stance == Stance.Curl ? 2 : 4.5f)) return;
        _met = Some(20, 50);
        Do(Rank.Meeting, "looks", Looks());
    }

    protected override IEnumerable<Beat> Idle(Gait gait) => gait switch { Gait.Walk => Going(), Gait.Lie => Lying(), _ => Standing() };

    private IEnumerable<Beat> Up()
    {
        bool lay = Body.Stance != Stance.Stand;
        yield return All(Into(Stance.Stand));
        if (lay && Might(.5f)) yield return Play(CowActs.Stretch);
    }

    private IEnumerable<Beat> Going()
    {
        yield return All(Up());
        while (true) yield return All(LookAbout(Some(3, 8), .5f));
    }

    private IEnumerable<Beat> Lying()
    {
        if (Body.Stance == Stance.Stand)
        {
            // The ground is looked over first.
            if (Might(.6f)) yield return All(For(CowActs.Forage, Some(2, 4)));
            yield return All(Into(Bed()));
        }
        while (true)
        {
            Watch(null);
            if (Body.Stance == Stance.Curl)
            {
                yield return Some(30, 90);
                yield return All(Into(Stance.Lie));
            }
            float draw = Chance.NextSingle();
            if (draw < .60f) yield return All(Cud(Some(20, 60)));
            else if (draw < .70f) yield return Play(CowActs.LickNose);
            else if (draw < .78f) yield return Play(CowActs.Flies);
            else if (draw < .84f) yield return Play(CowActs.LickFlank);
            else if (draw < .87f) yield return Play(CowActs.Moo);
            else if (draw < .95f || !Night && Might(.6f)) yield return All(LookAbout(Some(5, 12), .7f));
            else yield return All(Into(Stance.Curl));
        }
    }

    // Chewing, she follows what goes past with her eyes.
    private IEnumerable<Beat> Cud(float seconds)
    {
        Body.Begin(CowActs.Chew);
        yield return All(LookAbout(seconds, .45f));
        Body.Stop();
    }

    private IEnumerable<Beat> Standing()
    {
        yield return All(Up());
        while (true)
        {
            Watch(null);
            float draw = Chance.NextSingle();
            if (Calf && draw < .5f)
            {
                if (Mother is { } mother && Vector2.Distance(mother.Self.At, Self.At) < 9)
                {
                    if (draw < .3f && mother.Body.Stance == Stance.Stand && mother.Self.Gait == Gait.Stand && mother.Level <= Rank.Company) yield return All(Drink(mother));
                    else yield return All(Frisk());
                    continue;
                }
                if (Might(.4f)) yield return Play(CowActs.Moo);
                else yield return All(LookAbout(Some(3, 6)));
            }
            else if (!Calf && draw < .16f && Within() is { } calf) yield return All(Groom(calf));
            else if (draw < .46f) yield return All(Cud(Some(12, 35)));
            else if (draw < .68f) yield return All(For(CowActs.Forage, Some(8, 24)));
            else if (draw < .75f) yield return Play(CowActs.LickFlank);
            else if (draw < .82f) yield return Play(CowActs.LickNose);
            else if (draw < .90f) yield return Play(CowActs.Flies);
            else if (draw < .93f) yield return Play(CowActs.Moo);
            else yield return All(LookAbout(Some(4, 9)));
        }
    }

    // Her calf, when her head reaches it.
    private CowMind? Within() => Around.Minds.OfType<CowMind>().FirstOrDefault(c => c.Mother == this && c.Body.Stance != Stance.Curl && Vector2.Distance(c.Self.At, Self.At + Self.Heading * 1.2f) is > .5f and < 1.3f);

    private IEnumerable<Beat> Groom(CowMind calf)
    {
        Now(Rank.Company, "licks her calf");
        yield return Play(CowActs.Smell(() => calf.Body.Skin(Joint.Back, calf.Body.Breed.Shape[Joint.Back] + new Vector3(0, .12f, 0)), Some(5, 9), lick: true));
    }

    // To her flank, head to tail, and in under her.
    private IEnumerable<Beat> Drink(CowMind mother)
    {
        Now(Rank.Company, "drinks");
        yield return All(Up());
        var right = new Vector2(-mother.Self.Heading.Y, mother.Self.Heading.X);
        float side = Vector2.Dot(Self.At - mother.Self.At, right) > 0 ? 1 : -1;
        var udder = mother.Body.Breed.Udder;
        Vector3 Teat() => mother.Body.World(udder with { X = side * udder.X });
        var way = Vector2.Normalize(-mother.Self.Heading * .62f - right * (side * .78f));
        float reach = (MathF.Abs(Body.Breed.Nose.Z) - .16f) * Body.Looks.Size;
        var at = Teat();
        var spot = new Vector2(at.X, at.Z) - way * reach;
        // Round to that side first.
        yield return All(Reach(() => spot - way * .5f, () => .9f, .25f, 8));
        yield return All(Turn(() => Self.At + way, 3));
        Self.Close = mother.Self;
        try
        {
            yield return All(Reach(() => spot, () => .5f, .10f, 4));
            yield return All(Turn(() => Self.At + way, 2));
            if (Vector2.Distance(Self.At, spot) < .3f && mother.Self.Gait == Gait.Stand)
            {
                float seconds = Some(12, 25);
                Body.Begin(CowActs.Suckle(Teat, seconds));
                for (float t = 0; t < seconds && mother.Self.Gait == Gait.Stand && !mother.Body.Shifting; t += .2f) yield return .2f;
                Body.Stop();
            }
            var clear = Off(mother.Self.At, 2.2f);
            yield return All(Reach(() => clear, () => .8f, .4f, 6));
        }
        finally { Self.Close = null; }
    }

    // A short gallop for no reason, tail in the air.
    private IEnumerable<Beat> Frisk()
    {
        Now(Rank.Company, "frisks");
        yield return All(Up());
        for (int i = Chance.Next(2, 5); i > 0; i--)
        {
            var to = Off(Self.At + Self.Heading * Some(-2, 1), Some(2.5f, 4.5f));
            yield return All(Reach(() => to, () => 3, .5f, 4));
        }
        if (Mother is { } mother)
        {
            yield return All(Turn(() => mother.Self.At, 2));
            yield return Play(CowActs.Moo);
        }
    }

    private IEnumerable<Beat> Looks()
    {
        WatchPlayer();
        if (Body.Stance == Stance.Curl) yield return All(Into(Stance.Lie));
        if (Nearing > 1.6f) yield return All(For(CowActs.Alert, Some(2, 3.5f)));
        else if (Might(.6f)) Body.Begin(CowActs.Chew);
        for (float t = Some(4, 9); t > 0 && Away < 7; t -= .5f)
        {
            yield return .5f;
            // Somebody who stands there quietly is worth a sniff.
            if (Away > 1.9f || Around.Going.Length() > .3f || Vector2.Dot(Around.Player - Self.At, Self.Heading) < .8f) continue;
            Body.Stop();
            yield return Play(CowActs.Smell(() => Around.Hand, Some(3, 4.5f)));
            yield return Play(CowActs.LickNose);
            yield break;
        }
    }

    // The horns first, then off to where there is more room.
    private IEnumerable<Beat> Bothered()
    {
        (_tossed, _crowded, _met) = (Some(12, 25), 0, 15);
        Fear = Calf ? .8f : .3f;
        WatchPlayer();
        if (!Calf && Body.Stance == Stance.Stand) { Self.Stay(); yield return Play(CowActs.Toss); }
        yield return All(Into(Stance.Stand));
        var to = Off(Around.Player, Calf ? 7 : 5);
        yield return All(Reach(() => to, () => Calf ? 2.8f : 1.5f, .5f, 9));
        WatchPlayer();
        yield return Some(1, 2.5f);
    }

    protected override IEnumerable<Beat> Petted()
    {
        Self.Stay();
        _crowded = 0;
        WatchPlayer(.2f);
        if (Body.Stance == Stance.Curl) yield return All(Into(Stance.Lie));
        Glad = .8f;
        Body.Begin(CowActs.Petted);
        while (Held)
        {
            Trust = Math.Min(1, Trust + .008f);
            yield return .1f;
        }
        Body.Stop();
        Now(Rank.Meeting, "looks");
        _met = 30;
        WatchPlayer();
        yield return .6f;
        if (Away < 2 && Might(.6f)) yield return Play(CowActs.Smell(() => Around.Hand, 3.5f, lick: Trust > .4f));
        else yield return Play(CowActs.LickNose);
        yield return Some(1, 3);
    }
}
