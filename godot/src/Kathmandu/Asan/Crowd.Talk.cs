using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Crowds;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>A word with whoever sells in the bazaar, over their goods, and with the old people who sit over their tea. Free
/// hands greet and talk along. Hands with work in them stay at it, and only the head comes up.</summary>
internal sealed partial class Crowd : IHosts
{
    // Over a stall one talks from further off than in the street. They look round as far as the neck goes.
    private const float Over = 1.05f, Round = 1.25f, Far = 3.8f;

    private readonly Patter _patter = new();

    // Whose hands come back to the counter's edge between two rounds of their work.
    private static bool Stands(Clip own) => own is Clip.Tend or Clip.Wait or Clip.Sort or Clip.Steam or Clip.Pour;

    private static bool Sells(Soul s) => s is { Keeper: true, Away: false, Haul: null, Ride: null };

    Passer? IHosts.Before(Sight sight)
    {
        if (!_awake) return null;
        Passer? found = null;
        foreach (var s in _souls)
        {
            if (!Sells(s) || s.Hears > 0) continue;
            var to = _player - s.At;
            if (to.X * to.X + to.Z * to.Z > Far * Far || Abs(Mathf.AngleDifference(s.Yaw, Atan2(to.X, to.Z))) > Round) continue;
            if (sight.Faces(Tell(s), s.At, Over)) found = s.Passer;
        }
        return found;
    }

    float IHosts.Open(Passer who, Vector3 player) => _tole.Before(player, _souls.Find(s => s.Passer == who)!.At);

    (string, string) IHosts.Hear(Passer who, Vector3 player)
    {
        int i = _souls.FindIndex(s => s.Passer == who);
        var s = _souls[i];
        s.Hears = Kora.Word;
        if (Stands(s.Own) && (s.Clip is Clip.Wait or Clip.Call || Acting.Sales(s.Clip)) && !ConversationBeat.Crowded(s))
            Play(s, Clip.Greet);
        var names = s.Look.Rig.Woman ? Tales.Women : Tales.Men;
        s.Line = _patter.Say(s.Own == Clip.Rest ? Patter.Bench : Patter.Stall(s.Spot!.Value.Trade), i, _day.Minute / 60f, _day.Rain);
        return (names[i % names.Length], s.Line);
    }

    // They look at whoever is about to say something to them, and for as long as the talk goes on. Nobody goes on talking to
    // one who has gone.
    private void Heed(Soul s, float dt)
    {
        if (s.Hears > 0) s.Hears = Max(0, (s.At.DistanceSquaredTo(_player) > 4.2f * 4.2f ? Min(s.Hears, .4f) : s.Hears) - dt);
        s.Speaking = s.Hears > .4f;
        if (!s.Speaking) s.Line = null;
        if ((!s.Speaking || ConversationBeat.Crowded(s)) && s.Seller is not null && ConversationBeat.Expressive(s.Clip))
            Play(s, Pause(s.Own));
        s.Listening = s.Passer is { Heeds: true } && !s.Speaking;
        s.Minds = s.Speaking || s.Passer is { Heeds: true } ? _player + Vector3.Up * 1.62f : null;
    }

    // What a pair of free hands does while there is somebody to talk to, or null to go on with the work.
    private Clip? Chat(Soul s)
    {
        if (!Stands(s.Own) || s.Seller is not { } seller) return null;
        if (s.Speaking && s.Hears > 1.2f && !ConversationBeat.Crowded(s))
            return ConversationBeat.Sell(seller, s.Line);
        return s.Speaking || s.Listening ? Pause(s.Own) : null;
    }

    /// <summary>For a check to look at them (City.TalkCheck.cs), and where everybody is.</summary>
    internal IEnumerable<(Passer Who, Figure Shape, Clip Own, char Trade)> Sellers() => _souls.Where(Sells).Select(s => (Tell(s), (Figure)s, s.Own, s.Spot!.Value.Trade));
    internal IEnumerable<Vector3> Places() => _souls.Where(s => !s.Away).Select(s => s.At);
}
