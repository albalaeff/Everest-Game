using System.Diagnostics;
using Everest.Core.Level;

namespace Everest.Tests.Level;

/// <summary>The Icefall's place built once for every test that reads it, as the game builds it.</summary>
internal static class TodaysIcefall
{
    private static readonly Lazy<(Icefall Icefall, TimeSpan Took)> Built = new(() =>
    {
        var clock = Stopwatch.StartNew();
        var icefall = Icefall.Build();
        return (icefall, clock.Elapsed);
    });

    public static Icefall Place => Built.Value.Icefall;

    /// <summary>How long it took to build, the C# core's expedition and all.</summary>
    public static TimeSpan Took => Built.Value.Took;
}
