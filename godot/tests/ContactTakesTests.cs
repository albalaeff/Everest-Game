using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class ContactTakesTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void EveryRecordingPlaysOncePerRoundWithoutRepeatingAcrossRounds(int count)
    {
        var takes = new ContactTakes(count);
        var random = new Random(204);
        int previous = -1;
        for (int round = 0; round < 100; round++)
        {
            var heard = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int next = takes.Next(random);
                Assert.InRange(next, 0, count - 1);
                Assert.NotEqual(previous, next);
                Assert.True(heard.Add(next));
                previous = next;
            }
        }
    }
}
