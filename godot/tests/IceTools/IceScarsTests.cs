using Everest.Core.Climbers;
using Everest.Core.IceTools;
using Everest.Core.Level;
using Everest.Physics;
using Xunit;
using PhysicsPair = Everest.Physics.Pair;

namespace Everest.Tests.IceTools;

/// <summary>What the picks and the boots do to the ice (<see cref="IceScars"/>): the marks they leave,
/// the chips, plates and powder knocked off it, where those come down, and the ice found along a blade.</summary>
public class IceScarsTests
{
    private const double Frame = 1 / 60.0;

    /// <summary>A wall of ice facing down the valley (+z) at z = −10, from the snow at y = 0 to 6 m up.</summary>
    private sealed class Wall : IIceSurface
    {
        public (V3 At, V3 Normal)? Cast(V3 from, V3 way, double far)
        {
            if (Math.Abs(way.Z) < 1e-9)
            {
                return null;
            }
            var gone = (-10 - from.Z) / way.Z;
            var at = from + way * gone;
            return gone >= 0 && gone <= far && at.Y >= 0 && at.Y <= 6 ? (at, new V3(0, 0, 1)) : null;
        }

        public double GroundUnder(V3 at) => at.Z > -10 ? 0 : 6;
    }

    /// <summary>A pick's blade struck into the wall at <paramref name="height"/>, from a little out of it.</summary>
    private static Blade Into(double height, double aside = 0) =>
        new(new V3(aside, height + 0.05, -9.9), new V3(aside, height, -10.03), new V3(1, 0, 0));

    private static void Run(IceScars scars, double seconds)
    {
        for (var gone = 0.0; gone < seconds; gone += Frame)
        {
            scars.Update(Frame);
        }
    }

    [Fact]
    public void A_sound_strike_leaves_a_crater_on_the_face_and_its_chips_come_down_on_the_snow()
    {
        var scars = new IceScars(new Wall());
        scars.Struck(Into(1.5), poor: false, own: true);
        Assert.Equal(1, scars.Count);
        var scar = Assert.Single(scars.PickScars.OfType<Scar>());
        // On the face, a hair out from it, facing out; the slot upright, cut across the blade's flat.
        Assert.Equal(-10 + 0.003, scar.At.Z, 6);
        Assert.Equal(1.5, scar.At.Y, 1);
        Assert.Equal(1, scar.Out.Z, 6);
        Assert.True(scar.Up.Y > 0.99, $"the slot runs up the face: {scar.Up}");
        Assert.Equal(1, scar.Row);
        Assert.InRange(scar.Column, 0, 2);
        Assert.InRange(scar.Size, 0.18 * 0.85, 0.18 * 1.15);
        var chips = scars.ChipPieces.Where(chip => chip.Live).ToList();
        Assert.Equal(10, chips.Count);
        Assert.Equal(12, scars.PuffPool.Count(puff => puff is not null));
        Assert.All(chips, chip => Assert.True(chip.At.Z > -10, "out of the face"));
        Run(scars, 2);
        // Down on the snow under the face, lying flat, not in the wall.
        Assert.All(chips, chip =>
        {
            Assert.True(chip.Lain, "lying on the snow");
            Assert.Equal(0.002, chip.At.Y, 6);
            Assert.True(chip.At.Z >= -10 - 1e-9, $"out of the face: {chip.At}");
        });
        Assert.DoesNotContain(scars.PlatePieces, plate => plate.Live);
    }

    [Fact]
    public void A_poor_strike_breaks_a_plate_off_that_shatters_on_the_snow()
    {
        var scars = new IceScars(new Wall());
        scars.Struck(Into(2), poor: true, own: true);
        var scar = Assert.Single(scars.PickScars.OfType<Scar>());
        Assert.Equal(0, scar.Row);
        Assert.InRange(scar.Size, 0.34 * 0.85, 0.34 * 1.15);
        var plate = Assert.Single(scars.PlatePieces, plate => plate.Live);
        Assert.True(plate.Own);
        Assert.Equal(16, scars.ChipPieces.Count(chip => chip.Live));
        var fell = new List<IceFall>();
        for (var gone = 0.0; gone < 3 && fell.Count == 0; gone += Frame)
        {
            scars.Update(Frame);
            fell.AddRange(scars.Fallen);
        }
        // Down on the snow out from the face, shattered: gone, its pieces spread round where it fell.
        var fall = Assert.Single(fell);
        Assert.True(fall.Own);
        Assert.Equal(0, fall.At.Y, 1);
        Assert.True(fall.At.Z > -10);
        Assert.False(plate.Live);
        Assert.True(scars.ChipPieces.Count(chip => chip.Live) > 16, "the plate's pieces");
    }

    [Fact]
    public void The_marks_are_kept_to_their_pools_and_go_after_half_an_hour()
    {
        var scars = new IceScars(new Wall());
        for (var strike = 0; strike < IceScars.PickMarks + 10; strike++)
        {
            scars.Struck(Into(1 + strike * 0.01, strike * 0.01), poor: strike % 3 == 0, own: false);
        }
        Assert.Equal(IceScars.PickMarks, scars.Count);
        Assert.Equal(IceScars.PickMarks + 10, scars.Laid);
        Run(scars, 1);
        Assert.Equal(IceScars.PickMarks, scars.Count);
        for (var minute = 0; minute < 30; minute++)
        {
            scars.Update(60);
        }
        Assert.Equal(0, scars.Count);
    }

    [Fact]
    public void A_boots_front_points_leave_two_slots_on_the_ice_ahead_of_the_toe()
    {
        var scars = new IceScars(new Wall());
        // The sole 25 cm out from the face, the boot pointing up the valley.
        scars.KickedIn(new V3(0, 0.6, -9.75), 0);
        Assert.Equal(1, scars.Kicked);
        var scar = Assert.Single(scars.KickScars.OfType<Scar>());
        Assert.Equal(3, scar.Column);
        Assert.Equal(0.63, scar.At.Y, 6);
        Assert.Equal(-10 + 0.003, scar.At.Z, 6);
        // Pointing down the valley, away from the ice: nothing.
        scars.KickedIn(new V3(0, 0.6, -9.75), Math.PI);
        Assert.Equal(1, scars.Kicked);
    }

    [Fact]
    public void The_drawn_ice_is_met_where_a_line_goes_under_the_ground()
    {
        // A face drawn as a slope 5 cm deep from the snow at z = −10 up to 4 m.
        static double Height(double x, double z) => z > -10 ? 0 : z < -10.05 ? 4 : (-10 - z) / 0.05 * 4;
        var ice = new DrawnIce(Height);
        var hit = ice.Cast(new V3(0, 2, -9.5), new V3(0, 0, -1), 1);
        Assert.NotNull(hit);
        var (at, normal) = hit.Value;
        Assert.Equal(-10.025, at.Z, 3);
        Assert.Equal(2, at.Y, 9);
        Assert.True(normal.Z > 0.99, $"facing out of the face: {normal}");
        // Short of it, or begun inside it: none.
        Assert.Null(ice.Cast(new V3(0, 2, -9.5), new V3(0, 0, -1), 0.4));
        Assert.Null(ice.Cast(new V3(0, 2, -10.2), new V3(0, 0, -1), 1));
        Assert.Equal(4, ice.GroundUnder(new V3(3, 1, -11)));
    }

    [Fact]
    public void The_physics_ice_is_met_where_a_lines_shadow_meets_the_physics_line()
    {
        // Snow to 10 m along, a face 4 m up to 10.5 m along, and on.
        var terrain = new Terrain([new PhysicsPair(0, 0), new PhysicsPair(10, 0), new PhysicsPair(10.5, 4), new PhysicsPair(30, 5)]);
        var trail = new Trail(30);
        var ice = new TrailIce(terrain, trail);
        // The face is 10.25 m along at 2 m up: in the world, z = −10.25, beside the trail where it goes.
        var from = new V3(trail.Aside(9.5), 2, -9.5);
        var hit = ice.Cast(from, new V3(0, 0, -1), 2);
        Assert.NotNull(hit);
        var (at, normal) = hit.Value;
        Assert.Equal(-10.25, at.Z, 6);
        Assert.True(normal.Z > 0.9, $"facing down the valley: {normal}");
        Assert.Null(ice.Cast(from, new V3(0, 0, 1), 2));
        Assert.Equal(0, ice.GroundUnder(new V3(0, 3, -5)), 9);
    }
}
