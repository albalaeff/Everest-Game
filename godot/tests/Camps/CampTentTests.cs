using System.Text.Json;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Xunit;
using static Everest.Tests.Camps.Recorded;

namespace Everest.Tests.Camps;

/// <summary>A camp's own tent as it stands (#454, today's <c>CampTent</c>): two at Base Camp on
/// rubble and two at Camp 1 on snow, on the same slope as today's, with the same fly, door, guy
/// lines, stones, snow banks and things by it, and the door opened step by step as today's opens.</summary>
public class CampTentTests
{
    public static TheoryData<int> Stands => [0, 1, 2, 3];

    private static JsonElement Tent(int at) => Json.GetProperty("tents")[at];

    private static TentStand Stand(JsonElement tent) => new(
        tent.GetProperty("camp").GetString()!,
        tent.GetProperty("index").GetInt32(),
        V(tent.GetProperty("at")),
        tent.GetProperty("heading").GetDouble(),
        tent.GetProperty("rubble").GetBoolean());

    private static CampTent Made(int at, bool drawStones = true) => new(Stand(Tent(at)), Form, Cloth, Ground, drawStones);

    [Theory]
    [MemberData(nameof(Stands))]
    public void Stands_where_todays_stands_and_hangs_its_lantern_where_todays_hangs(int at)
    {
        var tent = Tent(at);
        var made = Made(at);
        Near(tent.GetProperty("frame"), made.Frame, 1e-8, "frame");
        Near(tent.GetProperty("lanternOwn"), made.LanternOwn, 1e-8, "lantern in the tent");
        Near(tent.GetProperty("lantern"), made.Lantern, 1e-7, "lantern in the world");
        var hinge = tent.GetProperty("hinge");
        Near(hinge.GetProperty("from"), made.Hinge.From, 1e-8, "the hinge's foot");
        Near(hinge.GetProperty("way"), made.Hinge.Way, 1e-8, "the hinge's way");
        Assert.Equal(hinge.GetProperty("sign").GetInt32(), made.Hinge.Sign);
        Assert.Equal(tent.GetProperty("triangles").GetProperty("outside").GetInt32(), made.Triangles.Outside);
        Assert.Equal(tent.GetProperty("triangles").GetProperty("inside").GetInt32(), made.Triangles.Inside);
    }

    [Theory]
    [MemberData(nameof(Stands))]
    public void Lays_its_stones_where_todays_lays_them(int at)
    {
        var stones = Tent(at).GetProperty("stones");
        var made = Made(at);
        Assert.Equal(stones.GetArrayLength(), made.Stones.Count);
        for (var index = 0; index < made.Stones.Count; index++)
        {
            var stone = stones[index];
            var mine = made.Stones[index];
            Near(new V3(stone[0].GetDouble(), stone[1].GetDouble(), stone[2].GetDouble()), mine.At, 1e-7, $"stone {index}");
            Near(stone[3].GetDouble(), mine.Size, 1e-8, $"stone {index}'s size");
            Near(stone[4].GetDouble(), mine.Turn, 1e-7, $"stone {index}'s turn");
        }
    }

    [Theory]
    [MemberData(nameof(Stands))]
    public void Is_cut_and_trimmed_as_todays(int at)
    {
        var tent = Tent(at);
        var made = Made(at);
        Same(tent.GetProperty("fly"), made.Fly, "fly");
        Same(tent.GetProperty("puller"), made.PullerShape, "puller");
        Same(tent.GetProperty("zip"), made.ZipLine, "zip");
        Same(tent.GetProperty("outside"), made.Outside, "outside");
        Same(tent.GetProperty("outsidePlain"), Made(at, drawStones: false).Outside, "outside, its stones not drawn");
        Same(tent.GetProperty("sleeves"), made.Sleeves, "sleeves");
        var stakes = tent.GetProperty("stakes");
        if (stakes.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(made.Stakes);
        }
        else
        {
            Assert.NotNull(made.Stakes);
            Same(stakes, made.Stakes!, "stakes");
        }
    }

    [Theory]
    [MemberData(nameof(Stands))]
    public void Opens_its_door_as_todays_opens(int at)
    {
        var made = Made(at);
        foreach (var open in Tent(at).GetProperty("opens").EnumerateArray())
        {
            var share = open.GetProperty("open").GetDouble();
            Assert.True(made.Open(share));
            Same(open.GetProperty("door"), made.Door, $"door open {share}");
            Same(open.GetProperty("innerDoor"), made.InnerDoor, $"inner door open {share}");
            Assert.Equal(open.GetProperty("innerShown").GetBoolean(), made.InnerDoorShown);
            var puller = open.GetProperty("puller");
            Near(puller.GetProperty("at"), made.Puller.At, 1e-7, $"puller open {share}");
            var turn = puller.GetProperty("turn");
            var (x, y, z, w) = (made.Puller.Turn.X, made.Puller.Turn.Y, made.Puller.Turn.Z, made.Puller.Turn.W);
            var sign = turn[3].GetDouble() * w < 0 ? -1 : 1;
            Near(turn[0].GetDouble(), sign * x, 1e-7, $"puller's turn x open {share}");
            Near(turn[1].GetDouble(), sign * y, 1e-7, $"puller's turn y open {share}");
            Near(turn[2].GetDouble(), sign * z, 1e-7, $"puller's turn z open {share}");
            Near(turn[3].GetDouble(), sign * w, 1e-7, $"puller's turn w open {share}");
            Assert.Equal(puller.GetProperty("shown").GetBoolean(), made.Puller.Shown);
        }
        // Open as far already: nothing to move.
        Assert.False(made.Open(1));
    }

    [Fact]
    public void Opens_and_shuts_its_door_back_to_where_it_was()
    {
        var made = Made(0);
        var shut = (float[])made.Door[Geometry.Position].Data.Clone();
        made.Open(0.6);
        Assert.NotEqual(shut, made.Door[Geometry.Position].Data);
        made.Open(0);
        Assert.Equal(shut, made.Door[Geometry.Position].Data);
        Assert.True(made.Puller.Shown);
    }

    [Fact]
    public void Stands_on_the_ground_it_is_given()
    {
        var made = Made(2);
        // Snow at Camp 1, with stakes; rubble at Base Camp, with stones and none.
        Assert.NotNull(made.Stakes);
        Assert.Empty(made.Stones);
        Assert.Null(Made(0).Stakes);
        Assert.NotEmpty(Made(0).Stones);
        var corner = made.World.Point(new V3(1, 0, -2));
        Near(Ground(corner.X, corner.Z) - made.Pitched.At.Y, made.GroundAt(1, -2), 1e-9, "the ground under a point of the tent");
    }
}
