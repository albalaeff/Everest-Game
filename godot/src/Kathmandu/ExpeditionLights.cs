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
        // Between the two lenses of a lamp, 840 mm above the road and just ahead of its cover.
        Position = new(side * .715f, .17f, -2.23f),
        RotationDegrees = new(-5f, -side * 2f, 0),
        Visible = false,
        LightColor = new("ffe6bf"),
        LightEnergy = 0,
        SpotRange = 32f,
        SpotAngle = 23f,
        SpotAttenuation = .86f,
        SpotAngleAttenuation = 1.4f,
        ShadowEnabled = true
    };

    internal float Level => _level;
    internal float Stopping => _brake;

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
        _shell.SetInstanceShaderParameter("dipped", level);
        foreach (var beam in _beams)
        {
            beam.LightEnergy = level * 7.5f;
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
