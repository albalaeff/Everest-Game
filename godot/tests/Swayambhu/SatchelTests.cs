using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Everest.Core.Swayambhu;
using Everest.Core.Swayambhu.Monkeys;
using Xunit;

namespace Everest.Tests.Swayambhu;

public class SatchelTests
{
    [Fact]
    public void Food_is_drawn_until_none_is_left_and_what_is_whole_goes_back()
    {
        var bag = new Satchel();
        int all = bag.Food;
        var first = bag.Draw(default)!;
        Assert.True(first.Worn);
        Assert.Equal(all - 1, bag.Food);
        bag.PutBack(first);
        Assert.Equal(all, bag.Food);
        first = bag.Draw(default)!;
        first.Left = .5f;
        bag.PutBack(first);
        Assert.Equal(all - 1, bag.Food);
        for (int i = 0; i < all - 1; i++) Assert.NotNull(bag.Draw(default));
        Assert.Null(bag.Draw(default));
        Assert.False(bag.Turn(1));
    }

    [Fact]
    public void Only_what_there_is_can_be_chosen()
    {
        var bag = new Satchel();
        int none = Satchel.Foods.ToList().FindIndex(k => bag.Of(k) == 0);
        Assert.False(bag.Choose(none));
        Assert.True(bag.Fill(Satchel.Foods[none]));
        Assert.True(bag.Choose(none));
        while (bag.Fill(Satchel.Foods[none])) { }
        Assert.Equal(Satchel.Most, bag.Of(Satchel.Foods[none]));
    }

    [Fact]
    public void Gifts_are_laid_in_the_order_they_were_taken()
    {
        var bag = new Satchel();
        Assert.True(bag.Collect(Gift.Rice));
        Assert.False(bag.Collect(Gift.Rice));
        Assert.True(bag.Collect(Gift.Flowers));
        Assert.Equal(Gift.Rice, bag.Lay());
        Assert.Equal(Gift.Flowers, bag.Lay());
        Assert.Null(bag.Lay());
    }

    [Fact]
    public void A_round_counts_clockwise_only()
    {
        int Go(float turns)
        {
            var kora = new Kora(new(3, 4), 5, 20);
            int rounds = 0;
            for (int i = 0; i <= 1000; i++)
            {
                float a = turns * i / 1000 * MathF.Tau;
                int step = kora.Step(new Vector2(3, 4) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 12);
                rounds += step;
            }
            return rounds;
        }
        Assert.Equal(1, Go(1.2f));
        Assert.Equal(3, Go(3.1f));
        // The other way round it says so, once.
        Assert.Equal(-1, Go(-2.5f));
    }

    [Fact]
    public void Leaving_the_way_round_starts_the_count_again()
    {
        var kora = new Kora(default, 5, 20);
        for (int i = 0; i < 300; i++) kora.Step(new Vector2(MathF.Cos(i * .02f), MathF.Sin(i * .02f)) * 12);
        Assert.InRange(kora.Done, .9f, 1);
        kora.Step(new(40, 0));
        Assert.Equal(0, kora.Done);
    }

    [Fact]
    public void Steps_are_counted_from_the_foot()
    {
        Assert.Equal(0, HillPlan.Climbed(0));
        Assert.Equal(HillPlan.Steps, HillPlan.Climbed(HillPlan.Length));
        int last = 0;
        for (float s = 0; s < HillPlan.Length; s += .1f)
        {
            int n = HillPlan.Climbed(s);
            Assert.InRange(n, last, last + 1);
            last = n;
        }
    }

    [Theory]
    [InlineData(6.3, -9, -5)]
    [InlineData(6.9, -2, 2)]
    [InlineData(12.07, 38, 41)]
    [InlineData(17.25, -2, 2)]
    [InlineData(0, -90, -60)]
    public void The_winter_sun_rises_before_seven_and_sets_after_five(double hour, float low, float high) => Assert.InRange(HillPlan.SunHigh(hour), low, high);
}

public class AlbumTests
{
    private static readonly Lens Ahead = new(new(0, 1.6f, 0), -Vector3.UnitZ, Vector3.UnitY, MathF.Tan(17 * MathF.PI / 180), 16 / 9f);
    private static readonly Func<Vector3, Vector3, bool> Open = (_, _) => true;

    [Fact]
    public void What_is_ahead_is_in_the_middle_and_what_is_behind_is_not_seen()
    {
        Assert.True(Ahead.Frame(new(0, 1.6f, -10), out var at, out float far));
        Assert.Equal(10, far, 3);
        Assert.True(at.Length() < 1e-5f);
        Assert.False(Ahead.Frame(new(0, 1.6f, 10), out _, out _));
        Assert.True(Ahead.Frame(new(1, 2, -10), out at, out _));
        Assert.True(at.X > 0 && at.Y > 0);
        Assert.False(Ahead.Frame(new(9, 1.6f, -10), out _, out _));
    }

    [Theory]
    [InlineData(60, 1)]
    [InlineData(22, 2)]
    [InlineData(12, 3)]
    public void Nearer_is_better(float far, int stars)
    {
        var found = Album.Judge(Ahead, null, [("vajra", new(0, 1.6f, -far), 4.4f)], Open, 30);
        Assert.Equal([("vajra", stars)], found);
    }

    [Fact]
    public void Nothing_counts_behind_a_wall_or_at_the_edge()
    {
        (string, Vector3, float)[] sights = [("vajra", new(0, 1.6f, -12), 4.4f)];
        Assert.Empty(Album.Judge(Ahead, null, sights, (_, _) => false, 30));
        sights = [("vajra", new(5.2f, 1.6f, -12), 4.4f)];
        Assert.Equal([("vajra", 1)], Album.Judge(Ahead, null, sights, Open, 30));
    }

    [Fact]
    public void The_stupa_at_dusk_needs_a_low_sun()
    {
        (string, Vector3, float)[] sights = [("stupa", new(0, 1.6f, -80), 25)];
        Assert.Empty(Album.Judge(Ahead, null, sights, Open, 30));
        Assert.Equal("dusk", Album.Judge(Ahead, null, sights, Open, 3)[0].Id);
    }

    [Fact]
    public void Only_a_better_picture_replaces_the_old_one_and_the_book_is_kept()
    {
        var album = new Album { Wheels = 3 };
        Assert.True(album.Better("chief", 1));
        album.Prints["chief"] = new(2, "chief.jpg", 1, 450);
        Assert.False(album.Better("chief", 2));
        Assert.True(album.Better("chief", 3));
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            album.Save(file);
            var read = Album.Load(file);
            Assert.Equal(3, read.Wheels);
            Assert.Equal(album.Prints["chief"], read.Prints["chief"]);
            File.WriteAllText(file, "{ torn");
            Assert.Empty(Album.Load(file).Prints);
        }
        finally { File.Delete(file); }
        Assert.Empty(Album.Load(file).Prints);
    }

    [Fact]
    public void Every_subject_has_a_name_of_its_own() => Assert.Equal(Album.Subjects.Count, new HashSet<string>(Album.Subjects.Select(s => s.Id)).Count);

    [Fact]
    public void The_troop_is_remembered_within_its_bounds()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            new Tuning { Count = 900, Greed = 4, Thefts = false }.Save(file);
            var read = Tuning.Load(file);
            Assert.Equal(Tuning.Most, read.Count);
            Assert.Equal(1, read.Greed);
            Assert.False(read.Thefts);
        }
        finally { File.Delete(file); }
        Assert.Equal(new Tuning(), Tuning.Load(file));
    }
}
