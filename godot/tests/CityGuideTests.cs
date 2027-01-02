using Everest.Kathmandu;
using Godot;
using Xunit;
using static Everest.Kathmandu.Streets;

namespace Everest.Tests;

public class CityGuideTests
{
    // The scene supplies these from Civic and Valley. Keep this native fixture
    // independent of the renderer so a displaced symbol fails before export.
    private static readonly CityGuide.Sites Sites = new(P(-370,130),P(-45,112),P(-265,-315),
        P(-49,-318),P(-703,-154),P(453,-113),P(-55,412));

    [Fact]
    public void Each_landmark_has_a_distinct_small_symbol_and_a_detailed_print()
    {
        var symbols = new HashSet<string>();
        var prints = new HashSet<string>();
        // Include the Shechen hall even on the guide branch before the gate route lands.
        for (int i = 0; i < Math.Max(19, Places.Length); ++i)
        {
            var symbol = System.Xml.Linq.XElement.Parse(GuideArt.Svg(i, compact: true));
            var print = System.Xml.Linq.XElement.Parse(GuideArt.Svg(i, compact: false));
            Assert.Equal("0 0 120 100", (string?)symbol.Attribute("viewBox"));
            Assert.Equal("0 0 120 100", (string?)print.Attribute("viewBox"));
            Assert.True(symbols.Add(symbol.ToString()), CityGuide.Entry(i).Title);
            Assert.True(prints.Add(print.ToString()), CityGuide.Entry(i).Title);
            Assert.True(symbol.Descendants().Count() < print.Descendants().Count(),
                $"{CityGuide.Entry(i).Title} needs a simpler silhouette at street scale");
        }
    }

    [Theory]
    [InlineData(1100)]
    [InlineData(1140)]
    [InlineData(1280)]
    [InlineData(1680)]
    public void Pictures_and_labels_are_separate_and_the_route_still_ends_at_the_entrance(float width)
    {
        var map = new CityGuide(width, Sites);
        var icons = new List<Rect2>();
        Assert.Equal(Places.Length, Places.Select((_, i) => CityGuide.Entry(i).Title).Distinct().Count());
        for (int i = 0; i < Places.Length; i++)
        {
            var point = Places[i].Point;
            var picture = map.Picture(i);
            Assert.True(picture.GetCenter().IsEqualApprox(map.At(Sites.Centre(i))), Places[i].Name);
            foreach (var part in new[] { picture, map.Label(i) })
            {
                Assert.True(new Rect2(311, 11, width - 322, 653).Encloses(part), $"{Places[i].Name} at {part}");
                Assert.DoesNotContain(icons, rect => rect.Intersects(part));
                icons.Add(part);
                Assert.Equal(i, map.Pick(part.GetCenter()));
            }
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
    public void Prints_are_on_the_buildings_even_when_the_player_arrives_outside()
    {
        Assert.Equal(Stupa,Sites.Centre(4));
        Assert.Equal(P(677,150),Sites.Centre(6));
        Assert.Equal(P(-631,41),Sites.Centre(3));
        for (int i = 0; i < Shops.Length; ++i)
            Assert.True(Sites.Centre(i).IsEqualApprox(Shops[i].Door - Vector3.Back.Rotated(Vector3.Up,Shops[i].Yaw)*4));
        var hall = Everest.Core.Kathmandu.ShechenPlan.At(0,-11);
        Assert.Equal(Stupa + P(hall.X,hall.Y),Sites.Centre(18));
        Assert.Equal(ShechenGate,Places[18].Point);
        Assert.True(Sites.Centre(18).DistanceTo(Stupa) > 300);
    }

    [Fact]
    public void Shechen_arrival_is_confined_to_the_garden_court_and_hall()
    {
        Assert.False(CityGuide.AtShechen(18, Stupa));
        Assert.False(CityGuide.AtShechen(18, Everest.Kathmandu.Shechen.Site.Point(12,66)));
        Assert.False(CityGuide.AtShechen(18, Everest.Kathmandu.Shechen.Site.Point(0,76)));
        Assert.False(CityGuide.AtShechen(4, ShechenGate));
        Assert.True(CityGuide.AtShechen(18, ShechenGate));
        foreach (float z in new[] { 58, 48, 39, 23, 7, -11 })
            Assert.True(CityGuide.AtShechen(18, Everest.Kathmandu.Shechen.Site.Point(0,z)));
    }

    [Fact]
    public void Nearby_is_ordered_by_plan_distance_even_on_an_upper_floor()
    {
        for (int i = 0; i < Places.Length; i++)
        {
            var here = Sites.Centre(i);
            var nearest = Sites.Nearby(here + Vector3.Up * 18);
            Assert.Equal(i, nearest[0]);
            Assert.Equal(Enumerable.Range(0, Places.Length).OrderBy(n => Sites.Centre(n).DistanceTo(here)).Take(3), nearest);
        }
    }
}
