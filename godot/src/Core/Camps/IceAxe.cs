using Everest.Core.Climbers;

namespace Everest.Core.Camps;

/// <summary>
/// An ice axe as a climber carries one (#454, today's <c>IceAxe</c>), upright in its own frame: the
/// spike on the ground at the origin, the shaft up <c>y</c>, the head across its top with the pick
/// out along <c>x</c>, its teeth curving down, and the adze the other way, flat; the rubber grip at
/// the shaft's foot. A walking axe's straight shaft, or a technical tool's, bent back under its
/// head. In metal and in rubber, for a picture to draw each in its own material.
/// </summary>
public sealed class IceAxe(double length, int shaftColour, bool bent = false)
{
    /// <summary>How long a walking axe is, the 2D picture's, and a technical tool.</summary>
    public static readonly (double Axe, double Tool) Long = (0.62, 0.5);
    /// <summary>How wide its shaft is across the head's line, and how deep.</summary>
    private static readonly (double Width, double Depth) Shaft = (0.03, 0.021);

    /// <summary>Its metal: the shaft, the spike and the head.</summary>
    public CampSolid Metal()
    {
        var (width, depth) = Shaft;
        var solid = new CampSolid();
        if (bent)
        {
            // The shaft's upper part leans back from its foot, the head over the foot.
            var foot = length * 0.62;
            solid.Tube(shaftColour, new Placing(new V3(0, foot / 2, 0), new V3(width, foot, depth)), 1, 10)
                .Tube(shaftColour, new Placing(new V3(-0.025, foot + (length - foot) / 2, 0), new V3(width, length - foot + 0.01, depth), new V3(0, 0, 0.16)), 1, 10);
        }
        else
        {
            solid.Tube(shaftColour, new Placing(new V3(0, length / 2, 0), new V3(width, length, depth)), 1, 10);
        }
        // The spike, a short point under the shaft.
        solid.Tube(CampColours.ToolSteel, new Placing(new V3(0, -0.015, 0), new V3(width * 0.9, 0.04, depth * 0.9)), 0.25, 8);
        // The head: its middle on the shaft, the pick curving down along +x, the adze out along −x.
        solid.Box(CampColours.ToolSteel, new Placing(new V3(0, length, 0), new V3(0.05, 0.055, 0.026)))
            .Box(CampColours.ToolSteel, new Placing(new V3(0.075, length - 0.008, 0), new V3(0.1, 0.024, 0.008), new V3(0, 0, -0.12)))
            .Box(CampColours.ToolSteel, new Placing(new V3(0.15, length - 0.03, 0), new V3(0.065, 0.02, 0.007), new V3(0, 0, -0.42)))
            .Box(CampColours.ToolSteel, new Placing(new V3(-0.065, length + 0.004, 0), new V3(0.075, 0.007, 0.034), new V3(0, 0, 0.14)));
        return solid;
    }

    /// <summary>The rubber grip at the shaft's foot.</summary>
    public CampSolid Grip()
    {
        var (width, depth) = Shaft;
        return new CampSolid().Tube(CampColours.ToolGrip, new Placing(new V3(0, 0.1, 0), new V3(width + 0.004, 0.13, depth + 0.004)), 1, 10);
    }
}
