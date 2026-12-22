using Godot;

namespace Everest.Kathmandu;

/// <summary>Only the driven wagon can cast beams. Keep the two cones on the chassis
/// so switching to the cockpit can hide the exterior fittings without losing the light.</summary>
internal sealed class ExpeditionLights
{
    private readonly MeshInstance3D _shell;
    private readonly SpotLight3D[] _beams;
    private bool _on;
    private float _level, _brake;

    internal ExpeditionLights(Node3D car, MeshInstance3D shell)
    {
        _shell = shell;
        _beams = [Beam(-1), Beam(1)];
        foreach (var beam in _beams) car.AddChild(beam);
    }

    private static SpotLight3D Beam(int side) => new()
    {
        // The inner bezel is 777 mm above the road, the chassis origin is at 670 mm.
        Position = new(side * .614f, .107f, -2.274f),
        RotationDegrees = new(-3.5f, -side * 2f, 0),
        Visible = false,
        LightColor = new("ffe6bf"),
        LightEnergy = 0,
        SpotRange = 24f,
        SpotAngle = 19f,
        SpotAttenuation = .86f,
        SpotAngleAttenuation = 1.4f,
        ShadowEnabled = true
    };

    internal void Toggle() => _on = !_on;

    internal void Off()
    {
        _on = false;
        Beams(0);
        Stop(0);
    }

    internal void Step(float dt, bool braking)
    {
        Beams(Mathf.MoveToward(_level, _on ? 1f : 0f, dt * 7f));
        Stop(Mathf.MoveToward(_brake, braking ? 1f : 0f, dt * 12f));
    }

    private void Beams(float level)
    {
        if (level == _level) return;
        _level = level;
        // Only the wagon's skin and outside trim share this material.
        ((ShaderMaterial)_shell.MaterialOverride).SetShaderParameter("headlights", level);
        foreach (var beam in _beams)
        {
            beam.LightEnergy = level * 3.8f;
            beam.Visible = level > 0;
        }
    }

    private void Stop(float level)
    {
        if (level == _brake) return;
        _brake = level;
        _shell.SetInstanceShaderParameter("brake", level);
    }
}
