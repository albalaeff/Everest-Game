using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

public class VendorTests
{
    [Fact]
    public void AShopHasItsOwnRepertoireAndDoesNotCycleThroughTheSameTwoReplies()
    {
        var sequences = new HashSet<string>();
        var styles = new HashSet<(float, float, float, float)>();
        var all = new HashSet<SalesBeat>();
        for (int i = 0; i < 256; i++)
        {
            var seller = new VendorManner(i * 3.25f, 48, 4);
            var replay = new VendorManner(i * 3.25f, 48, 4);
            var replies = new List<SalesBeat>();
            styles.Add((seller.Energy, seller.Warmth, seller.Brow, seller.Pace));
            for (int j = 0; j < 40; j++)
            {
                var reply = seller.Reply();
                Assert.Equal(replay.Reply(), reply);
                Assert.DoesNotContain(reply, replies.TakeLast(2));
                Assert.InRange(seller.Rate, .82f, 1.2f);
                replies.Add(reply);
                all.Add(reply);
                // Other sellers, facial activity and frame counts cannot reroll this hand.
                if (j % 2 == 0) seller.Rest(true, false);
            }
            Assert.InRange(replies.Distinct().Count(), 4, 5);
            sequences.Add(string.Join(",", replies.Take(12)));
        }
        Assert.Equal(256, styles.Count);
        Assert.True(sequences.Count > 248);
        Assert.Equal(Enum.GetValues<SalesBeat>().Length, all.Count);
    }

    [Fact]
    public void ReactionIsPersonalButArticulationStillFollowsTheRecording()
    {
        var faces = new HashSet<(int, int, int)>();
        var neutral = new Expression();
        for (int i = 0; i < 80; i++)
        {
            var seller = new VendorManner(6, 3.4f * i, 7);
            var face = new Expression();
            face.Reset(.31f);
            neutral.Reset(.31f);
            var lips = new Viseme(.58f, .5f, .27f, 0);
            for (int j = 0; j < 38; j++)
            {
                face.Step(1f / 60, true, false, "Looking for something?", Meant.Come, lips, seller);
                neutral.Step(1f / 60, true, false, "Looking for something?", Meant.Come, lips);
            }
            Assert.Equal((neutral.Open, neutral.Round, neutral.Wide, neutral.Seal), (face.Open, face.Round, face.Wide, face.Seal));
            faces.Add(((int)(face.Brow * 30), (int)(face.Cheek * 30), (int)(face.Squint * 50)));
            for (int j = 0; j < 120; j++) face.Step(1f / 60, false, false, null, Meant.None, default, seller);
            Assert.InRange(Math.Abs(face.Brow) + Math.Abs(face.Cheek) + face.Squint + face.Open, 0, .002f);
            face.Reset(.31f);
            Assert.Equal(0, face.Nod + face.Cheek + face.Squint + face.Brow);
        }
        Assert.True(faces.Count > 48);
    }
}
