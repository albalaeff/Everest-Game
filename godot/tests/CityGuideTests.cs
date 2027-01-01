using Everest.Kathmandu;
using Godot;
using Xunit;
using static Everest.Kathmandu.Streets;

namespace Everest.Tests;

public class CityGuideTests
{
    [Theory]
    [InlineData(1100)]
    [InlineData(1280)]
    [InlineData(1680)]
    public void The_pictures_are_separate_and_point_back_to_real_approaches(float width)
    {
        var map = new CityGuide(width);
        var icons = new List<Rect2>();
        Assert.Equal(Places.Length, Places.Select((_, i) => CityGuide.Entry(i).Title).Distinct().Count());
        for (int i = 0; i < Places.Length; i++)
        {
            var point = Places[i].Point;
            var picture = map.Picture(i);
            Assert.True(new Rect2(300, 12, width - 312, 651).Encloses(picture), Places[i].Name);
            Assert.DoesNotContain(icons, rect => rect.Intersects(picture));
            icons.Add(picture);
            Assert.Equal(i, map.Pick(picture.GetCenter()));
            Assert.Equal(i, map.Pick(map.At(point)));
            Assert.Equal(map.At(point), map.At(point + Vector3.Up * 30));
            var path = Guide(Car, point);
            Assert.Equal(map.At(point), map.At(path[^1]));
            Assert.Equal(path.Zip(path.Skip(1), (a, b) => a.DistanceTo(b)).Sum(), CityGuide.Length(path), 2);
        }
        Assert.True((map.At(P(100,0)) - map.At(P(0,0))).IsEqualApprox(Vector2.Right * 100 * map.Scale));
        Assert.True(map.At(Stupa).Y < map.At(Boudha).Y);
        Assert.Equal(-1, map.Pick(Vector2.Zero));
    }

    [Fact]
    public void Nearby_is_ordered_by_plan_distance_even_on_an_upper_floor()
    {
        for (int i = 0; i < Places.Length; i++)
        {
            var here = Places[i].Point;
            var nearest = CityGuide.Nearby(here + Vector3.Up * 18);
            Assert.Equal(i, nearest[0]);
            Assert.Equal(Enumerable.Range(0, Places.Length).OrderBy(n => Places[n].Point.DistanceTo(here)).Take(3), nearest);
        }
    }
}
