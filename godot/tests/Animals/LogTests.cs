using System.Numerics;
using Everest.Core.Kathmandu.Animals;
using Xunit;
using Xunit.Abstractions;
namespace Everest.Tests.Animals;
public class LogTests(ITestOutputHelper log)
{
    [Theory] [InlineData(11)] [InlineData(23)]
    public void Tell(float hour)
    {
        var k = new Kennel(1, hour);
        var minds = new List<Mind>();
        for (int i = 0; i < 4; i++) minds.Add(k.Put(false, 30 + 4 * i, 10 + i));
        minds.Add(k.Put(false, 0, 20, minds[0].Self, true));
        minds.Add(k.Put(true, 60, 30)); minds.Add(k.Put(true, 0, 31, minds[5].Self, true));
        var was = new string[minds.Count];
        for (int t = 0; t < 60 * 600; t++)
        {
            k.Step(new(500, 500));
            for (int i = 0; i < minds.Count; i++)
            {
                var m = minds[i];
                string now = $"{m.Doing}/{m.Body.Doing}/{m.Body.Stance}{(m.Body.Shifting ? "~" : "")}/{m.Self.Gait}{(m.Self.Led ? "+" : "")}";
                if (now != was[i] && (m.Doing.Length>5 || was[i]?.Length>0 && was[i].Split('/')[0].Length>5)) log.WriteLine($"{t / 60f,7:F1} {(m is CowMind ? "cow" : "dog")}{i} {now} at {m.Self.At.X:F1},{m.Self.At.Y:F1}");
                was[i] = now;
            }
        }
    }
}
