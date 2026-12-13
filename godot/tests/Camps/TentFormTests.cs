using Everest.Core.Camps;
using Xunit;
using static Everest.Tests.Camps.Recorded;

namespace Everest.Tests.Camps;

/// <summary>An expedition dome's shape (#454, today's <c>TentForm</c>): the same as today's
/// everywhere over it, and what today's tests ask of it.</summary>
public class TentFormTests
{
    private static readonly TentForm Form_ = Form;

    [Fact]
    public void Is_cut_from_the_same_sizes_and_profile_as_todays()
    {
        var shape = Json.GetProperty("shape");
        var sizes = shape.GetProperty("sizes");
        Near(sizes.GetProperty("length").GetDouble(), Sizes.Length, 1e-12, "length");
        Near(sizes.GetProperty("width").GetDouble(), Sizes.Width, 1e-12, "width");
        Near(sizes.GetProperty("height").GetDouble(), Sizes.Height, 1e-12, "height");
        Near(sizes.GetProperty("vestibule").GetDouble(), Sizes.Vestibule, 1e-12, "vestibule");
        Near(sizes.GetProperty("tail").GetDouble(), Sizes.Tail, 1e-12, "tail");
        Near(sizes.GetProperty("dome").GetProperty("width").GetDouble(), Sizes.Dome.Width, 1e-12, "dome's width");
        Near(sizes.GetProperty("dome").GetProperty("height").GetDouble(), Sizes.Dome.Height, 1e-12, "dome's height");

        var profile = TentForm.Profile(Sizes);
        var recorded = shape.GetProperty("profile");
        Assert.Equal(recorded.GetArrayLength(), profile.Length);
        for (var index = 0; index < profile.Length; index++)
        {
            Near(recorded[index][0].GetDouble(), profile[index].Along, 1e-8, $"profile {index} along");
            Near(recorded[index][1].GetDouble(), profile[index].Up, 1e-8, $"profile {index} up");
        }

        Near(shape.GetProperty("length").GetDouble(), Form_.Length, 1e-8, "length");
        Near(shape.GetProperty("width").GetDouble(), Form_.Width, 1e-8, "width");
        Near(shape.GetProperty("tall").GetDouble(), Form_.Tall, 1e-8, "tall");
        Near(shape.GetProperty("span").GetDouble(), Form_.Span, 1e-8, "span");
        Near(shape.GetProperty("room")[0].GetDouble(), Form_.Room.From, 1e-8, "room from");
        Near(shape.GetProperty("room")[1].GetDouble(), Form_.Room.To, 1e-8, "room to");
        Near(shape.GetProperty("covered").GetDouble(), Form_.Covered, 1e-6, "covered");
    }

    [Fact]
    public void Stands_where_todays_stands_all_over_it()
    {
        double[] shares = [-1, -0.97, -0.6, -0.25, 0, 0.13, 0.5, 0.9, 1];
        double[] xs = [-1.2, -0.5, 0, 0.3, 1.05];
        foreach (var sample in Json.GetProperty("shape").GetProperty("alongs").EnumerateArray())
        {
            var along = sample.GetProperty("along").GetDouble();
            var where = $"along {along}";
            Near(sample.GetProperty("crest").GetDouble(), Form_.Crest(along), 1e-7, $"{where}: crest");
            Near(sample.GetProperty("reach").GetDouble(), Form_.Reach(along), 1e-7, $"{where}: reach");
            Near(sample.GetProperty("half").GetDouble(), Form_.Half(along), 1e-7, $"{where}: half");
            Near(sample.GetProperty("innerCrest").GetDouble(), Form_.InnerCrest(along), 1e-7, $"{where}: inner crest");
            for (var at = 0; at < shares.Length; at++)
            {
                var on = new OnFly(along, shares[at]);
                Near(sample.GetProperty("fly")[at], Form_.Fly(on), 1e-7, $"{where}, share {shares[at]}: fly");
                Near(sample.GetProperty("normal")[at], Form_.FlyNormal(on), 1e-7, $"{where}, share {shares[at]}: fly's normal");
                Near(sample.GetProperty("inner")[at], Form_.Inner(on), 1e-7, $"{where}, share {shares[at]}: inner");
            }
            for (var at = 0; at < xs.Length; at++)
            {
                Near(sample.GetProperty("over")[at][0].GetDouble(), Form_.FlyOver(xs[at], -along), 1e-7, $"{where}, x {xs[at]}: fly over");
                Near(sample.GetProperty("over")[at][1].GetDouble(), Form_.InnerOver(xs[at], -along), 1e-7, $"{where}, x {xs[at]}: inner over");
            }
        }
    }

    [Fact]
    public void Is_the_knowledge_bases_tent_its_floor_its_peak_inside_and_its_vestibules()
    {
        Near(2.64, Form_.Length, 1e-6, "length");
        Near(2.16, Form_.Width, 1e-6, "width");
        Near(1.23, Form_.InnerCrest((Form_.Room.From + Form_.Room.To) / 2), 1e-6, "peak inside");
        // The floor, 4.5 m², and the vestibules' 1 m² in front and half that behind.
        const double vestibules = 1 + 0.5;
        const double floor = 2.64 * 2.16;
        Assert.True(Form_.Covered > floor + vestibules * 0.9);
        Assert.True(Form_.Covered < floor + vestibules * 1.3 + 0.4);
    }

    [Fact]
    public void Is_the_2D_pictures_tent_along_its_middle_line_from_stake_to_stake()
    {
        Assert.Equal(0, Form_.Crest(0));
        Assert.Equal(0, Form_.Crest(Form_.Span));
        Assert.True(Form_.Tall > Sizes.Height);
        Assert.True(Form_.Tall < Sizes.Height + 0.1);
        Near(Form_.Crest(Form_.Span / 2), Form_.Fly(new OnFly(Form_.Span / 2, 0)).Y, 0.005, "the crest");
    }

    [Fact]
    public void Comes_down_to_the_ground_all_round_and_stands_over_the_inner_tent_everywhere()
    {
        for (var along = 0.05; along < Form_.Span; along += 0.05)
        {
            Near(0, Form_.Fly(new OnFly(along, 1)).Y, 5e-7, $"the fly's right foot at {along}");
            Near(0, Form_.Fly(new OnFly(along, -1)).Y, 5e-7, $"the fly's left foot at {along}");
            for (var share = -0.98; share <= 0.98; share += 0.07)
            {
                var inner = Form_.Inner(new OnFly(along, share));
                Assert.True(Form_.FlyOver(inner.X, inner.Z) >= inner.Y, $"the inner tent through the fly at {along}, {share}");
            }
        }
    }

    [Fact]
    public void Leaves_room_to_sit_up_in_the_middle_of_the_room_and_none_at_its_walls()
    {
        var middle = (Form_.Room.From + Form_.Room.To) / 2;
        Assert.True(Form_.InnerOver(0, -middle) > 1.1);
        Assert.True(Form_.InnerOver(Form_.Width / 2 - 0.01, -middle) < 0.25);
        Assert.Equal(0, Form_.InnerOver(0, -(Form_.Room.From - 0.1)));
    }

    [Fact]
    public void Has_its_normals_pointing_out_of_the_tent_up_on_the_crest_and_out_at_the_foot()
    {
        var middle = (Form_.Room.From + Form_.Room.To) / 2;
        Assert.True(Form_.FlyNormal(new OnFly(middle, 0)).Y > 0.95);
        Assert.True(Form_.FlyNormal(new OnFly(middle, 0.97)).X > 0.6);
        Assert.True(Form_.FlyNormal(new OnFly(middle, -0.97)).X < -0.6);
        Assert.True(Form_.FlyNormal(new OnFly(0.05, 0)).Z > 0.3);
    }

    [Fact]
    public void Takes_hypot_as_V8_does()
    {
        // V8's Math.hypot scales by the largest and sums with Kahan's compensation; these are where
        // a plain square root of the squares' sum differs from it in the last digit.
        Assert.Equal(5, TentForm.Hypot(3, 4));
        Assert.Equal(0, TentForm.Hypot(0, 0, 0));
        Assert.Equal(Math.Sqrt(2) * 1e200, TentForm.Hypot(1e200, 1e200), 1e186);
    }
}
