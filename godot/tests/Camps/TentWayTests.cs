using System.Text.Json;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Xunit;
using static Everest.Tests.Camps.Recorded;

namespace Everest.Tests.Camps;

/// <summary>The way into a tent and out of it in first person (#454, today's <c>TentWay</c>):
/// frame for frame as today's, and what today's tests ask of it.</summary>
public class TentWayTests
{
    /// <summary>The tent the fixtures go into, and where they stand on the trail by it.</summary>
    private static readonly TentStand RecordedTent = new("base-camp", 0, new V3(3.5, 1.2, -8.25), 1.9, true);
    private static readonly Standing RecordedBy = new(new V3(6, 2, -9), 0.2, 0.3, -0.1);

    private static string Kebab(Passage passage) => passage switch
    {
        Passage.Outside => "outside",
        Passage.GoingIn => "going-in",
        Passage.Inside => "inside",
        _ => "coming-out",
    };

    private static void Same(JsonElement expected, Passing actual, string what)
    {
        const double within = 1e-7;
        var body = expected.GetProperty("body");
        if (body.ValueKind == JsonValueKind.Null)
        {
            Assert.True(actual.Body is null, $"{what}: today no body, here one");
        }
        else
        {
            Assert.True(actual.Body is not null, $"{what}: today a body, here none");
            var mine = actual.Body!;
            Near(body.GetProperty("at"), mine.At, within, $"{what}: body at");
            Near(body.GetProperty("heading").GetDouble(), mine.Heading, within, $"{what}: heading");
            var stance = body.GetProperty("stance");
            var pose = mine.Stance;
            Near(stance.GetProperty("hips"), pose.Hips, within, $"{what}: hips");
            Near(stance.GetProperty("lean").GetDouble(), pose.Lean, within, $"{what}: lean");
            Near(stance.GetProperty("twist").GetDouble(), pose.Twist, within, $"{what}: twist");
            Near(stance.GetProperty("ankles")[0], pose.Ankles.Left, within, $"{what}: left ankle");
            Near(stance.GetProperty("ankles")[1], pose.Ankles.Right, within, $"{what}: right ankle");
            Near(stance.GetProperty("toes")[0].GetDouble(), pose.Toes.Left, within, $"{what}: left toes");
            Near(stance.GetProperty("toes")[1].GetDouble(), pose.Toes.Right, within, $"{what}: right toes");
            Near(stance.GetProperty("wrists")[0], pose.Wrists.Left.At, within, $"{what}: left wrist");
            Near(stance.GetProperty("wrists")[1], pose.Wrists.Right.At, within, $"{what}: right wrist");
            var knees = stance.GetProperty("knees");
            if (knees.GetArrayLength() == 0)
            {
                Assert.True(pose.Knees is null, $"{what}: today no knees, here some");
            }
            else
            {
                Assert.True(pose.Knees is not null, $"{what}: today knees, here none");
                Near(knees[0], pose.Knees!.Value.Left, within, $"{what}: left knee");
                Near(knees[1], pose.Knees!.Value.Right, within, $"{what}: right knee");
            }
            Near(stance.GetProperty("phase").GetDouble(), pose.Phase, within, $"{what}: phase");
            Near(stance.GetProperty("pace").GetDouble(), pose.Pace, within, $"{what}: pace");
        }
        var look = expected.GetProperty("look");
        if (look.ValueKind == JsonValueKind.Null)
        {
            Assert.True(actual.Look is null, $"{what}: today the player's own look, here led");
        }
        else
        {
            Assert.True(actual.Look is not null, $"{what}: today a led look, here the player's own");
            Near(look[0].GetDouble(), actual.Look!.Value.Yaw, within, $"{what}: look's yaw");
            Near(look[1].GetDouble(), actual.Look!.Value.Pitch, within, $"{what}: look's pitch");
        }
        Near(expected.GetProperty("open").GetDouble(), actual.Open, within, $"{what}: open");
        Near(expected.GetProperty("inside").GetDouble(), actual.Inside, within, $"{what}: inside");
        var tent = expected.GetProperty("tent");
        Assert.Equal(tent.ValueKind == JsonValueKind.Null ? null : tent.GetInt32(), actual.Tent?.Index);
        Assert.Equal(expected.GetProperty("passage").GetString(), Kebab(actual.Passage));
        Near(expected.GetProperty("zipping").GetDouble(), actual.Zipping, within, $"{what}: zipping");
    }

    [Fact]
    public void Goes_in_sits_cooks_and_comes_out_frame_for_frame_as_todays()
    {
        var way = new TentWay();
        var frames = Json.GetProperty("way").GetProperty("frames");
        var index = 0;
        foreach (var frame in frames.EnumerateArray())
        {
            var seconds = 0.1 + 0.013 * (index * 7 % 5);
            Near(frame.GetProperty("seconds").GetDouble(), seconds, 1e-9, $"frame {index}'s seconds");
            var passed = way.Advance(
                seconds,
                frame.GetProperty("sheltered").GetBoolean(),
                frame.GetProperty("tent").GetBoolean() ? RecordedTent : null,
                RecordedBy,
                frame.GetProperty("stove").GetBoolean());
            Same(frame.GetProperty("passing"), passed, $"frame {index}");
            Assert.Equal(frame.GetProperty("passage").GetString(), Kebab(way.Passage));
            index++;
        }
    }

    [Fact]
    public void Sits_one_first_seen_inside_as_todays()
    {
        Same(Json.GetProperty("way").GetProperty("firstSeen"), new TentWay().Advance(0.1, true, RecordedTent, RecordedBy, false), "first seen inside");
    }

    // Today's tests of the way, on the tent they're made on: Base Camp's second, where today's
    // Icefall pitches it, gone into from the trail by its door, facing up the trail. (Which way a
    // body turns round to sit, the short way from facing in to facing out, half a turn either way,
    // hangs on the heading's last digits: on the tent above, its head turns by the right wall.)
    private static readonly TentStand Tent = new("base-camp", 1, new V3(-1.8966034803660081, 0, -8.077823538585779), 1.675336004411424, true);
    private static readonly Standing By = new(new V3(-0.2556113212942845, 0, -8.25), 0.10453967761652759, 0.10453967761652759, -0.1);
    private static readonly FigurePose Figure = new();

    /// <summary>The way in or out, frame by frame at 60 a second, from its first frame to its last.</summary>
    private static Passing[] Frames(TentWay way, bool sheltered, double seconds) =>
        Enumerable.Range(0, (int)Math.Ceiling(seconds * 60) + 2)
            .Select(_ => way.Advance(1.0 / 60, sheltered, sheltered ? Tent : null, By, false))
            .ToArray();

    /// <summary>Where the eyes are, in the tent's own frame, for a frame's body and look: across to
    /// the tent's right, up, and in along it.</summary>
    private static V3 Eyes(Passing passing)
    {
        var body = passing.Body ?? throw new InvalidOperationException("No body to see from");
        Figure.Place(body.At.X, body.At.Y, body.At.Z, body.Heading);
        Figure.Pose(body.Stance);
        var look = passing.Look ?? (body.Heading, -0.2);
        var world = Figure.Eyes(look.Yaw - body.Heading, look.Pitch);
        var dx = world.X - Tent.At.X;
        var dz = world.Z - Tent.At.Z;
        var cos = Math.Cos(Tent.Heading);
        var sin = Math.Sin(Tent.Heading);
        return new V3(dx * cos - dz * sin, world.Y - Tent.At.Y, -(dx * sin + dz * cos));
    }

    [Fact]
    public void Takes_the_pictures_time_in_and_sits_on_the_seat_facing_the_door()
    {
        var way = new TentWay();
        way.Advance(0, false, null, By, false);
        var going = Frames(way, true, TentWay.Seconds.In);
        Assert.All(going[..^3], passing => Assert.Equal(Passage.GoingIn, passing.Passage));
        var sat = going[^1];
        Assert.Equal(Passage.Inside, sat.Passage);
        var seat = TentWay.World(Tent, TentKit.Seat.Along, TentKit.Seat.Across);
        Near(seat.X, sat.Body!.At.X, 5e-7, "sat across");
        Near(seat.Z, sat.Body!.At.Z, 5e-7, "sat along");
        Near(Tent.Heading + Math.PI, sat.Body!.Heading, 5e-7, "facing the door");
    }

    [Fact]
    public void Keeps_the_eyes_inside_the_tent_and_under_its_roof_once_theyre_through_the_door()
    {
        var way = new TentWay();
        way.Advance(0, false, null, By, false);
        foreach (var passing in Frames(way, true, TentWay.Seconds.In))
        {
            if (passing.Inside > 0.9)
            {
                var at = Eyes(passing);
                Assert.True(at.Z > Form.Room.From - 0.6, $"the eyes at {at}, out in the vestibule");
                var roof = Math.Max(Form.InnerOver(at.X, -at.Z), Form.FlyOver(at.X, -at.Z));
                Assert.True(at.Y < roof - 0.05, $"the eyes at {at}, through the roof at {roof}");
                Assert.True(at.Y > 0.45, $"the eyes at {at}, on the floor");
            }
        }
    }

    [Fact]
    public void Sees_from_a_seated_mans_height_sat_on_the_mats()
    {
        var way = new TentWay();
        way.Advance(0, true, Tent, By, false);
        var at = Eyes(way.Advance(1.0 / 60, true, Tent, By, false));
        Assert.InRange(at.Y, 0.82, 0.98);
        Assert.True(Math.Abs(at.Z - TentKit.Seat.Along) < 0.2);
    }

    [Fact]
    public void Shuffles_up_to_the_door_to_the_stove_while_it_burns_the_door_open_and_back_after()
    {
        var way = new TentWay();
        way.Advance(0, true, Tent, By, false);
        Passing Settle(bool stove)
        {
            var last = way.Advance(1.0 / 60, true, Tent, By, stove);
            for (var frame = 0; frame < 120; frame++)
            {
                last = way.Advance(1.0 / 60, true, Tent, By, stove);
            }
            return last;
        }
        var cooking = Settle(true);
        var cook = TentWay.World(Tent, TentKit.Cook.Along, TentKit.Cook.Across);
        Assert.Equal(1, cooking.Open);
        Near(cook.X, cooking.Body!.At.X, 5e-7, "cooking across");
        Near(cook.Z, cooking.Body!.At.Z, 5e-7, "cooking along");
        // Their hands over the stove: in reach of it, sat on the mats in the room.
        Assert.True(TentKit.Cook.Along - TentKit.Stove.Along < 0.65);
        Assert.True(TentKit.Cook.Along > Form.Room.From + 0.4);
        var resting = Settle(false);
        var seat = TentWay.World(Tent, TentKit.Seat.Along, TentKit.Seat.Across);
        Assert.Equal(0, resting.Open);
        Near(seat.X, resting.Body!.At.X, 5e-7, "resting across");
        Near(seat.Z, resting.Body!.At.Z, 5e-7, "resting along");
    }

    [Fact]
    public void Sits_back_in_the_room_where_the_eyes_see_the_door_the_floor_and_the_walls()
    {
        // A metre and more from the front wall, under the roof's full height.
        Assert.True(TentKit.Seat.Along - Form.Room.From > 1);
        Assert.True(Form.InnerCrest(TentKit.Seat.Along) > Form.Height * 0.97);
    }

    [Fact]
    public void Comes_out_from_where_it_sat_at_the_stove_too()
    {
        var way = new TentWay();
        way.Advance(0, true, Tent, By, true);
        for (var frame = 0; frame < 120; frame++)
        {
            way.Advance(1.0 / 60, true, Tent, By, true);
        }
        var first = way.Advance(1.0 / 60, false, null, By, false);
        var cook = TentWay.World(Tent, TentKit.Cook.Along, TentKit.Cook.Across);
        Near(cook.X, first.Body!.At.X, 0.005, "first out across");
        Near(cook.Z, first.Body!.At.Z, 0.005, "first out along");
    }

    [Fact]
    public void Comes_out_the_way_it_went_in_and_stands_on_the_trail_where_the_physics_has_them()
    {
        var way = new TentWay();
        way.Advance(0, true, Tent, By, false);
        var coming = Frames(way, false, TentWay.Seconds.Out);
        Assert.All(coming[..^3], passing => Assert.Equal(Passage.ComingOut, passing.Passage));
        var last = coming.Last(passing => passing.Body is not null);
        Near(By.At.X, last.Body!.At.X, 0.05, "stood across");
        Near(By.At.Z, last.Body!.At.Z, 0.05, "stood along");
        Assert.Equal(Passage.Outside, coming[^1].Passage);
    }
}
