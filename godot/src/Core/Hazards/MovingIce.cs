using System;

namespace Everest.Core.Hazards;

/// <summary>
/// The ground shader made over for ice that moves (#315): a piece broken off a serac, its points kept
/// where they stood in the world, moved by its own place. The ground shader (shaders/ground.gdshader,
/// #452's) lays its scans by where a point is in the world, so a falling block drawn with it would
/// slide through its own texture; this one lays them by where the point stood, and turns the lit
/// normal with the piece. Everything else is the ground shader's, so a piece looks just as the tower
/// it broke from. Made from the ground shader's text as the game runs: if that text no longer has
/// the lines changed here, there's none, and the pieces are drawn with the ground's own.
/// </summary>
public static class MovingIce
{
    /// <summary>The lines changed, each as the ground shader has it and as the moving ice has it.</summary>
    public static readonly (string Ground, string Moving)[] Changes =
    [
        ("v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;", "v_world = VERTEX;"),
        ("v_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);", "v_normal = normalize(NORMAL);"),
        (
            "NORMAL = normalize((VIEW_MATRIX * vec4(normal_world, 0.0)).xyz);",
            "NORMAL = normalize((VIEW_MATRIX * (MODEL_MATRIX * vec4(normal_world, 0.0))).xyz);"
        ),
    ];

    /// <summary>The moving ice's shader text, from the ground shader's <paramref name="ground"/>; none
    /// if any line to change isn't there just once.</summary>
    public static string? From(string ground)
    {
        var code = ground;
        foreach (var (was, now) in Changes)
        {
            var first = code.IndexOf(was, StringComparison.Ordinal);
            if (first < 0 || code.IndexOf(was, first + was.Length, StringComparison.Ordinal) >= 0)
            {
                return null;
            }
            code = string.Concat(code.AsSpan(0, first), now, code.AsSpan(first + was.Length));
        }
        return code;
    }
}
