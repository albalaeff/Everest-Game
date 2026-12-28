using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>Whose voice it is. Each has a recording of their own, sounds/city/voice*.ogg.</summary>
internal enum Speaker { Lad, Man, OldMan, Woman, OldWoman, Guest, Fellow }

/// <summary>What a word can be an answer to.</summary>
[Flags]
internal enum Meant
{
    None = 0,
    /// <summary>Somebody has leant into them, and they had to catch themselves.</summary>
    Shoved = 1,
    /// <summary>Somebody leans on them who have nowhere to go.</summary>
    Pressed = 2,
    /// <summary>They have made room for somebody.</summary>
    Aside = 4,
    /// <summary>A shoulder in passing.</summary>
    Brushed = 8,
    Hello = 16,
    /// <summary>From behind a counter to whoever looks in.</summary>
    Come = 32,
    /// <summary>Said in anger. Monks don't.</summary>
    Cross = 64
}

/// <summary>Who says something to a player who comes through, and what. A word here and there: most people make room
/// without one, nobody goes on about it, and no two speak at once.</summary>
internal sealed class Remarks(int seed)
{
    /// <summary>One word, and how loud, in decibels against a shove's.</summary>
    internal readonly record struct Remark(Passer Who, int Word, float Level);

    /// <summary>How long each word has in its recording.</summary>
    internal const float Slot = 2.6f;

    /// <summary>What each of them says, in the order of the recording.</summary>
    internal static readonly (string Text, string English, Meant For)[][] Words =
    [
        [
            ("ए!", "Hey!", Meant.Shoved | Meant.Pressed), ("हेरेर हिँड्नु न!", "Watch where you walk!", Meant.Shoved | Meant.Pressed | Meant.Cross), ("ओहो!", "Oho!", Meant.Shoved | Meant.Brushed),
            ("सरी, सरी।", "Sorry, sorry.", Meant.Brushed | Meant.Aside), ("ल, जानुस्।", "There, go on.", Meant.Aside), ("ऐया!", "Ouch!", Meant.Shoved),
            ("नमस्ते!", "Namaste!", Meant.Hello), ("आउनुस्, हेर्नुस् न।", "Come, have a look.", Meant.Come)
        ],
        [
            ("बिस्तारै, बिस्तारै।", "Slowly, slowly.", Meant.Shoved | Meant.Pressed), ("के गरेको यो?", "What are you doing?", Meant.Shoved | Meant.Pressed | Meant.Cross), ("ओहो!", "Oho!", Meant.Shoved | Meant.Brushed),
            ("जानुस्, जानुस्।", "Go on, go on.", Meant.Aside | Meant.Brushed), ("ए, पख्नुस् न!", "Hey, wait!", Meant.Pressed | Meant.Shoved | Meant.Cross), ("नमस्ते।", "Namaste.", Meant.Hello),
            ("आउनुस्, आउनुस्।", "Come in, come in.", Meant.Come)
        ],
        [
            ("बिस्तारै, नानी।", "Slowly, child.", Meant.Shoved | Meant.Pressed), ("ओहो!", "Oho!", Meant.Shoved | Meant.Brushed), ("ल ल, जानुस्।", "There, there, go on.", Meant.Aside | Meant.Brushed),
            ("किन यति हतार?", "Why in such a hurry?", Meant.Shoved | Meant.Pressed), ("नमस्ते, नमस्ते।", "Namaste, namaste.", Meant.Hello | Meant.Come)
        ],
        [
            ("ऐया!", "Ouch!", Meant.Shoved), ("हेरेर हिँड्नुस् न!", "Do watch where you walk!", Meant.Shoved | Meant.Pressed | Meant.Cross), ("ओहो!", "Oho!", Meant.Shoved | Meant.Pressed | Meant.Brushed),
            ("सरी है।", "Sorry.", Meant.Brushed | Meant.Aside), ("जानुस् न।", "Please, go on.", Meant.Aside), ("नमस्ते!", "Namaste!", Meant.Hello), ("भित्र हेर्नुस् न।", "Have a look inside.", Meant.Come)
        ],
        [
            ("बिस्तारै नानी, बिस्तारै।", "Slowly, child, slowly.", Meant.Shoved | Meant.Pressed), ("ऐया!", "Ouch!", Meant.Shoved | Meant.Brushed), ("होस गर है।", "Take care now.", Meant.Shoved | Meant.Pressed),
            ("ल, जाऊ।", "There, go.", Meant.Aside | Meant.Brushed), ("नमस्ते, नानी।", "Namaste, child.", Meant.Hello | Meant.Come)
        ],
        [
            ("Oh!", "Oh!", Meant.Shoved | Meant.Brushed), ("Sorry.", "Sorry.", Meant.Brushed | Meant.Aside), ("Careful!", "Careful!", Meant.Shoved | Meant.Pressed), ("Go ahead.", "Go ahead.", Meant.Aside | Meant.Pressed),
            ("Hello!", "Hello!", Meant.Hello | Meant.Come)
        ],
        [
            ("Whoa!", "Whoa!", Meant.Shoved), ("Oh, sorry.", "Oh, sorry.", Meant.Brushed | Meant.Aside), ("Hey, easy!", "Hey, easy!", Meant.Shoved | Meant.Pressed), ("After you.", "After you.", Meant.Aside | Meant.Pressed),
            ("Hey there!", "Hey there!", Meant.Hello | Meant.Come)
        ]
    ];

    /// <summary>For how long nobody else says anything, how long the same one keeps quiet, and how long it takes to find a word.</summary>
    internal const float Quiet = 2.8f, Again = 22, Breath = .14f;

    private readonly Random _dice = new(seed);
    private readonly int[] _last = [.. Words.Select(_ => -1)];
    private float _now, _free, _talk;
    private (Remark What, float Due)? _next;

    /// <summary>The next moment among <paramref name="people"/>. What it returns is said now.</summary>
    internal Remark? Step(float dt, IReadOnlyList<Passer> people)
    {
        _now += dt;
        // Of a whole group that has been pushed past, whoever had it worst.
        Passer? who = null;
        var why = Meant.None;
        foreach (var q in people)
        {
            if (q.Reactions == q.Heard) continue;
            q.Heard = q.Reactions;
            var (meant, share) = q.Last switch
            {
                Reaction.Recover => (Meant.Shoved, .8f), Reaction.Turn => (Meant.Pressed, .65f), Reaction.Aside => (Meant.Aside, .12f), Reaction.Sway => (Meant.Brushed, .08f), _ => (Meant.None, 0)
            };
            if (meant == Meant.None || _now < _free || _next is not null || _now < q.Spoke + Again || _dice.NextSingle() >= share) continue;
            if (who is null || meant < why) (who, why) = (q, meant);
        }
        if (who is not null && Pick(who, why) is var word and >= 0)
        {
            _next = (new(who, word, why is Meant.Shoved ? 0 : why is Meant.Pressed ? -1 : -5), _now + Breath);
            _free = _now + Breath + Quiet;
            who.Spoke = _now;
        }
        if (_next is not { } next || next.Due > _now) return null;
        _next = null;
        return next.What;
    }

    /// <summary>A word of somebody's own accord: to the player who greets them, or who looks in at their shop. Nobody asks them in
    /// while somebody else talks with them.</summary>
    internal Remark? Speak(Passer who, Meant what)
    {
        if (what == Meant.Come && _now < MathF.Max(_free, _talk)) return null;
        int word = Pick(who, what);
        if (word < 0) return null;
        if (what == Meant.Hello) _talk = _now + Kora.Word;
        (_next, _free, who.Spoke) = (null, _now + Quiet, _now);
        return new(who, word, -4);
    }

    // Any that will do, but not the one that this voice has said last.
    private int Pick(Passer who, Meant what)
    {
        int voice = (int)who.Voice, found = -1, seen = 0;
        var words = Words[voice];
        for (int pass = 0; pass < 2 && found < 0; pass++)
            for (int i = 0; i < words.Length; i++)
            {
                if ((words[i].For & what) == 0 || who.Mild && (words[i].For & Meant.Cross) != 0 || pass == 0 && i == _last[voice]) continue;
                if (_dice.Next(++seen) == 0) found = i;
            }
        if (found >= 0) _last[voice] = found;
        return found;
    }
}
