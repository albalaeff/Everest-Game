using System;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class PackLeanTests
{
    [Theory]
    [InlineData(-0.1)]
    [InlineData(0.1)]
    public void PackLeanTipsTheTorsoTowardTheLowSideWithFeetPlanted(double lean)
    {
        var stance = ClimberRig.RestStance;
        var rig = ClimberRig.Rest();
        var chest = rig.Places[ClimberRig.Chest];
        var pelvis = rig.Places[ClimberRig.Pelvis];
        var left = rig.Places[ClimberRig.FootL];
        var right = rig.Places[ClimberRig.FootR];

        rig.Pose(stance with { PackLean = lean });

        Assert.True((rig.Places[ClimberRig.Chest].X - chest.X) * Math.Sign(lean) > 0);
        Assert.Equal(pelvis, rig.Places[ClimberRig.Pelvis]);
        Assert.Equal(left, rig.Places[ClimberRig.FootL]);
        Assert.Equal(right, rig.Places[ClimberRig.FootR]);
    }
}
