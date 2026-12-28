using Everest.Core.Kathmandu.Animals;
using Xunit;

namespace Everest.Tests.Animals;

public class PassengerTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void LooksAroundSleepsForOverAMinuteAndWakesForTheDoor(int hz)
    {
        var dog = new Passenger();
        void Ride(int seconds, bool riding = true)
        {
            for (int i = 0; i < hz * seconds; i++) dog.Step(1f / hz, riding);
        }
        Ride(2);
        Assert.True(MathF.Abs(dog.Watch) > .5f);
        Ride(15);
        Assert.Equal(0, dog.Lie);
        Ride(6);
        Assert.Equal(1, dog.Asleep);
        Ride(75);
        Assert.Equal(1, dog.Asleep);
        Ride(1, false);
        Assert.Equal(0, dog.Lie);
        Assert.Equal(0, dog.Asleep);
        Ride(117);
        Assert.Equal(0, dog.Lie);
    }
}
