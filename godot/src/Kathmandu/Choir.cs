using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>A few players with the same loop, for the many things that sound like it (Voices). Call Step with how loud each thing
/// would be at the ear, then Place every player that sounds for one.</summary>
internal sealed class Choir
{
    private readonly Voices _voices;
    private readonly int[] _on;
    private readonly Random _random;

    internal AudioStreamPlayer3D[] Players { get; }

    internal Choir(AudioStreamPlayer3D[] players, Random random)
    {
        (Players, _random, _voices) = (players, random, new(players.Length));
        Array.Fill(_on = new int[players.Length], -1);
    }

    internal void Step(float dt, ReadOnlySpan<float> loud)
    {
        _voices.Step(dt, loud);
        for (int i = 0; i < Players.Length; i++)
        {
            int thing = _voices.All[i].Thing;
            if (thing == _on[i]) continue;
            _on[i] = thing;
            Players[i].VolumeDb = -80;
            // No two begin at the same place in the loop.
            if (thing < 0) Players[i].Stop();
            else Players[i].Play(_random.NextSingle() * (float)Players[i].Stream.GetLength());
        }
    }

    /// <summary>Everybody falls silent at once: nobody is near any more.</summary>
    internal void Hush() => Step(1, []);

    /// <summary>What a player sounds for now, or -1.</summary>
    internal int On(int player) => _on[player];

    /// <summary>How loud a source is at its own size. Whoever comes nearer than that hears it no louder.</summary>
    internal static void Level(AudioStreamPlayer3D one, float level) => (one.VolumeDb, one.MaxDb) = (level, level);

    internal void Place(int player, Vector3 at, float level, float pitch = 1)
    {
        var one = Players[player];
        (one.Position, one.PitchScale) = (at, pitch);
        Level(one, level + Mathf.LinearToDb(_voices.All[player].Level));
    }
}
