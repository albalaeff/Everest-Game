using Everest.Core.Camps;
using Everest.Core.Climbers;
using Xunit;
using static Everest.Tests.Camps.Recorded;

namespace Everest.Tests.Camps;

/// <summary>A tent's cloth (#454, today's <c>TentCloth</c>): the same sheets, poles and zip as
/// today's, and what today's tests ask of them.</summary>
public class TentClothTests
{
    private static readonly Fineness Fine = new(56, 48);

    private static System.Text.Json.JsonElement Sheets => Json.GetProperty("sheets");

    [Fact]
    public void Bends_its_poles_and_runs_its_zip_where_todays_do()
    {
        var poles = Sheets.GetProperty("poles");
        Assert.Equal(poles.GetArrayLength(), Cloth.Poles.Count);
        for (var pole = 0; pole < Cloth.Poles.Count; pole++)
        {
            Assert.Equal(poles[pole].GetArrayLength(), Cloth.Poles[pole].Length);
            for (var point = 0; point < Cloth.Poles[pole].Length; point++)
            {
                Near(poles[pole][point], Cloth.Poles[pole][point], 4e-8, $"pole {pole}, point {point}");
            }
        }
        var zip = Sheets.GetProperty("zip");
        var mine = Cloth.Zip();
        Assert.Equal(zip.GetArrayLength(), mine.Length);
        for (var point = 0; point < mine.Length; point++)
        {
            Near(zip[point], mine[point], 4e-8, $"zip, point {point}");
        }
    }

    [Fact]
    public void Cuts_its_doors_where_todays_are()
    {
        var door = Cloth.DoorPatch();
        double[] doors = [door.Along, door.AlongTo, door.Share, door.ShareTo];
        var inner = Cloth.InnerDoorPatch();
        double[] inners = [inner.Along, inner.AlongTo, inner.Share, inner.ShareTo];
        for (var index = 0; index < 4; index++)
        {
            Near(Sheets.GetProperty("doorPatch")[index].GetDouble(), doors[index], 1e-8, $"door {index}");
            Near(Sheets.GetProperty("innerDoorPatch")[index].GetDouble(), inners[index], 1e-8, $"inner door {index}");
        }
    }

    [Fact]
    public void Cuts_the_same_sheets_as_todays()
    {
        Same(Sheets.GetProperty("fly"), Cloth.Fly(new Fineness(72, 44), true), "fly");
        Same(Sheets.GetProperty("far"), Cloth.Fly(new Fineness(26, 14), false, 0x3f9488), "far fly");
        Same(Sheets.GetProperty("door"), Cloth.Door(new Fineness(20, 30)), "door");
        Same(Sheets.GetProperty("sleeves"), Cloth.Sleeves(), "sleeves");
        Same(Sheets.GetProperty("inner"), Cloth.Inner(Fine, true), "inner");
        Same(Sheets.GetProperty("innerDoor"), Cloth.InnerDoor(new Fineness(18, 20)), "inner door");
        Same(Sheets.GetProperty("floor"), Cloth.Floor(), "floor");
    }

    [Fact]
    public void Bakes_the_same_pole_shadows_as_todays()
    {
        var recorded = Sheets.GetProperty("poleShade");
        var shade = Cloth.PoleShadeOf();
        Near(recorded.GetProperty("from").GetDouble(), shade.From, 1e-8, "from");
        Near(recorded.GetProperty("length").GetDouble(), shade.Length, 1e-8, "length");
        Near(recorded.GetProperty("dark").GetDouble(), shade.Dark, 1e-8, "dark");
        Assert.Equal(recorded.GetProperty("sum").GetInt64(), shade.Texels.Sum(texel => (long)texel));
        Assert.Equal(recorded.GetProperty("hash").GetString(), Fnv(shade.Texels));
    }

    [Fact]
    public void Brings_the_inner_tents_end_walls_down_to_its_floor_with_no_gap_under_them()
    {
        var (from, to) = Form.Room;
        var sheet = Points(Cloth.Inner(Fine, false));
        foreach (var end in new[] { from, to })
        {
            var row = sheet.Where(point => Math.Abs(point.Along - end) < 1e-6).ToArray();
            Assert.Equal(Fine.Across + 1, row.Length);
            Near(0, row.Max(point => point.At.Y), 5e-10, $"the end wall at {end}");
        }
        // Its steps crowd toward the ends, where the end walls stand up steeply: the first is a few
        // millimetres, so the wall stands as it is, and the next rows climb it.
        var alongs = sheet.Select(point => point.Along).Distinct().Order().ToArray();
        Assert.True(alongs[1] - from < 0.01);
        Assert.True(alongs[1] - from > 0);
        var firstHigh = sheet.Where(point => point.Along == alongs[1]).Max(point => point.At.Y);
        Assert.True(firstHigh > 0.1);
    }

    [Fact]
    public void Leaves_the_inner_doors_hole_where_its_door_is_and_the_doors_sheet_fills_it()
    {
        var door = Cloth.InnerDoorPatch();
        Assert.Equal(Form.Room.From, door.Along);
        var walls = Points(Cloth.Inner(Fine, true));
        var doorSheet = Points(Cloth.InnerDoor(new Fineness(18, 20)));
        // The door's edge is on the walls' edge round the hole: no slit to see the vestibule through.
        var edge = doorSheet.Where(point => Math.Abs(Math.Abs(point.Share) - door.ShareTo) < 1e-6).ToArray();
        Assert.NotEmpty(edge);
        foreach (var point in edge)
        {
            var nearest = walls.Min(wall => wall.At.DistanceTo(point.At));
            Assert.True(nearest < 0.06, $"a slit {nearest} m wide by the inner door at {point.At}");
        }
    }

    [Fact]
    public void Lets_the_fly_shiver_on_the_gust_between_its_poles_not_on_them_nor_at_its_stakes()
    {
        var fly = Cloth.Fly(new Fineness(72, 44), false);
        var position = fly[Geometry.Position];
        var slack = fly[TentCloth.SlackChannel];
        var poles = Cloth.Poles.SelectMany(pole => pole).ToArray();
        double most = 0;
        for (var index = 0; index < position.Count; index++)
        {
            var at = position.Vector(index);
            var free = slack[index, 0];
            most = Math.Max(most, free);
            // Staked at the foot, held on a pole: still.
            if (at.Y < 0.01 || poles.Min(on => on.DistanceTo(at)) < 0.025)
            {
                Assert.True(free < 0.05, $"the fly shivers {free} at {at}");
            }
            Assert.InRange(free, 0, 1);
        }
        // Well between the poles, all of it.
        Assert.True(most > 0.9);
    }

    [Fact]
    public void Bakes_the_poles_shadows_on_the_inner_tent_dark_on_a_poles_line_and_clear_between()
    {
        var shade = Cloth.PoleShadeOf();
        double At(double along, double share)
        {
            var row = (int)Math.Floor((along - shade.From) / shade.Length * shade.Rows - 0.5 + 0.5);
            var column = (int)Math.Floor((share + 1) / 2 * shade.Columns - 0.5 + 0.5);
            return shade.Texels[row * shade.Columns + column] / 255.0;
        }
        // The middle hoop runs across the room's middle, over its crest.
        var middle = Form.Room.From + Form.Length / 2;
        Assert.True(At(middle, 0) > 0.9);
        // Half a metre off it, toward the door, there's none.
        Assert.Equal(0, At(middle - 0.5, 0.05));
        Assert.InRange(shade.Dark, 0.2, 0.6);
    }

    /// <summary>Each point of a sheet: where it is, and where it is on the tent.</summary>
    private static (V3 At, double Along, double Share)[] Points(Geometry sheet)
    {
        var position = sheet[Geometry.Position];
        var on = sheet[TentCloth.OnChannel];
        return Enumerable.Range(0, position.Count).Select(index => (position.Vector(index), (double)on[index, 0], (double)on[index, 1])).ToArray();
    }
}
