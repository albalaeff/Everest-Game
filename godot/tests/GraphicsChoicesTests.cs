using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class GraphicsChoicesTests
{
    [Fact]
    public void HighIsTheGameAtItsBestAndWhatItStartsWith()
    {
        var high = GraphicsChoices.Quality("high");

        Assert.Equal(new Graphics(), high);
        Assert.Equal(1, high.Scale, 9);
        Assert.Equal(0, GraphicsChoices.QualityOf(new Graphics()));
        // Every row at its best, but the edges at 4x, as sharp as 8x to the eye for half its samples.
        Assert.All(GraphicsChoices.Rows.Where(row => row != GraphicsChoices.Edges), row => Assert.Equal(0, row.Of(high)));
        Assert.Equal("4x", GraphicsChoices.Edges.Keys[GraphicsChoices.Edges.Of(high)]);
    }

    [Fact]
    public void LowIsWhatTheTestLaptopWasTunedTo()
    {
        // The second laptop sweep's run 11 (#398), the game's defaults until 14 Dec 2026.
        var tuned = new Graphics
        {
            Scale = 0.75,
            ShadowSplits = 2,
            ShadowDistance = 100,
            ShadowSize = 2048,
            ShadowFilter = 2,
            Msaa = 2,
            Aniso = 4,
            Lod = 4,
            Far = 40,
        };

        Assert.Equal(tuned, GraphicsChoices.Quality("low"));
        Assert.Equal(2, GraphicsChoices.QualityOf(tuned));
    }

    [Fact]
    public void MediumKeepsTheScreensOwnPixelsAndDrawsTheRestForLess()
    {
        var medium = GraphicsChoices.Quality("medium");

        Assert.Equal(1, medium.Scale, 9);
        Assert.Equal(2048, medium.ShadowSize);
        Assert.Equal(2, medium.Msaa);
        Assert.Equal(8, medium.Aniso);
        Assert.Equal(1, GraphicsChoices.QualityOf(medium));
    }

    [Fact]
    public void ARowSetItsOwnWayIsNoQuality()
    {
        var graphics = GraphicsChoices.Edges.Set(new Graphics(), GraphicsChoices.Edges.Keys.ToList().IndexOf("smaa"));

        Assert.True(graphics.Smaa);
        Assert.Equal(0, graphics.Msaa);
        Assert.Equal(-1, GraphicsChoices.QualityOf(graphics));
        Assert.Equal(-1, GraphicsChoices.QualityOf(new Graphics { Scale = 0.6 }));
        Assert.Equal(-1, GraphicsChoices.Resolution.Of(new Graphics { Scale = 0.6 }));
    }

    [Fact]
    public void EachRowsChoicesDifferAndHoldOnlyThemselves()
    {
        foreach (var row in GraphicsChoices.Rows)
        {
            Assert.Equal(row.Keys.Count, row.Keys.Distinct().Count());
            for (var i = 0; i < row.Choices.Count; i++)
            {
                Assert.Equal(i, row.Of(row.Set(new Graphics(), i)));
                Assert.Equal(i, row.Of(row.Set(GraphicsChoices.Quality("low"), i)));
            }
        }
    }

    [Fact]
    public void AQualityChangesOnlyWhatItsRowsSet()
    {
        var odd = new Graphics { Glow = false, Prepass = false, NearFirst = true };

        var low = GraphicsChoices.Quality("low", odd);

        Assert.False(low.Glow);
        Assert.False(low.Prepass);
        Assert.True(low.NearFirst);
        Assert.Equal(0.75, low.Scale, 9);
    }

    [Fact]
    public void WhatsKeptComesBackTheSame()
    {
        // Every pick of every row, a few at a time.
        var picks = new List<Graphics>();
        foreach (var quality in GraphicsChoices.Qualities)
        {
            var start = GraphicsChoices.Quality(quality);
            foreach (var row in GraphicsChoices.Rows)
            {
                for (var i = 0; i < row.Choices.Count; i++)
                {
                    picks.Add(row.Set(start, i));
                }
            }
        }

        foreach (var graphics in picks)
        {
            Assert.Equal(graphics, GraphicsChoices.Kept(GraphicsChoices.Keep(graphics)));
        }
    }

    [Fact]
    public void WhatTheGameNoLongerHasIsLeftAtHigh()
    {
        var kept = new Dictionary<string, string> { ["resolution"] = "75", ["shadows"] = "ultra", ["bloom"] = "on" };

        var graphics = GraphicsChoices.Kept(kept);

        Assert.Equal(new Graphics { Scale = 0.75 }, graphics);
        Assert.Equal(new Graphics(), GraphicsChoices.Kept(new Dictionary<string, string>()));
    }

    [Fact]
    public void OnlyRowsHoldingAChoiceAreKept()
    {
        var kept = GraphicsChoices.Keep(new Graphics { Scale = 0.6 });

        Assert.DoesNotContain("resolution", kept.Keys);
        Assert.Equal("high", kept["shadows"]);
    }

    [Fact]
    public void EveryChoiceHasItsWordsInBothLanguages()
    {
        var file = TextFile.Parse(Repository.Text("content/screens.json"));
        foreach (var language in new[] { Language.English, Language.Russian })
        {
            var words = file.In(language);
            Assert.True(words.Has("graphics"));
            Assert.True(words.Has("graphics.quality"));
            Assert.All(GraphicsChoices.Qualities, quality => Assert.True(words.Has($"graphics.quality.{quality}")));
            foreach (var row in GraphicsChoices.Rows)
            {
                Assert.True(words.Has($"graphics.{row.Key}"));
                if (row != GraphicsChoices.Resolution)
                {
                    Assert.All(row.Keys, choice => Assert.True(words.Has($"graphics.{row.Key}.{choice}"), $"graphics.{row.Key}.{choice}"));
                }
            }
        }
    }
}
