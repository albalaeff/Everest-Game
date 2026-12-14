using Everest.Core.Hazards;
using Xunit;

namespace Everest.Tests.Hazards;

/// <summary>The ground shader as falling ice needs it (<see cref="MovingIce"/>), from the game's own.</summary>
public class MovingIceTests
{
    private static readonly string Ground = Repository.Text("godot/shaders/ground.gdshader");

    [Fact]
    public void TheGroundShaderStillHasTheLinesItsChangedAt()
    {
        var moving = MovingIce.From(Ground);

        Assert.NotNull(moving);
        foreach (var (ground, changed) in MovingIce.Changes)
        {
            Assert.DoesNotContain(ground, moving);
            Assert.Contains(changed, moving);
        }
    }

    [Fact]
    public void AShaderWithoutThemIsLeftAlone()
    {
        Assert.Null(MovingIce.From("shader_type spatial;\nvoid vertex() {}\n"));
        var twice = Ground + "\n" + MovingIce.Changes[0].Ground + "\n";
        Assert.Null(MovingIce.From(twice));
    }
}
