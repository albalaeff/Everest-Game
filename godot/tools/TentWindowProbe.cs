using Everest.Climbing;
using Everest.Core.Camps;
using Godot;

namespace Everest;

public partial class TentWindowProbe : Node
{
    // Use the fixture's fresh climb and a real Base Camp doorway. Positioning is setup only.
    public double SetUp(Node target)
    {
        var climb = (Climb)target;
        for (var step = 0; step < 200; step++)
        {
            var along = step * 0.25;
            climb.Physics.Stand(climb.Player, along, clipped: true);
            if (climb.Rules.Tents.Door(climb.Player) is { Camp: "base-camp" })
            {
                return along;
            }
        }
        return -1;
    }

    public string Phase(Node target) => (((Climb)target).Passing?.Passage ?? Passage.Outside).ToString();

    public double Inside(Node target) => ((Climb)target).Passing?.Inside ?? 0;

    public bool Sheltered(Node target)
    {
        var climb = (Climb)target;
        return climb.Physics.Climber(climb.Player).Sheltered;
    }
}
