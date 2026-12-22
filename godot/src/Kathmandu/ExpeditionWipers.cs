using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The glass bows 37 mm at the centre. Each blade stays on its half of
/// the windscreen. The spindle axes follow the screen, independent of the camera.</summary>
internal sealed class ExpeditionWipers
{
    private readonly WiperDrive _drive = new();
    private readonly MeshInstance3D _left, _right;
    private readonly MeshInstance3D _front;
    private readonly ShaderMaterial _pane;
    private readonly AudioStreamPlayer _out = new() { Name = "WipeOut", Stream = CityRecordings.Load("wipeOut") };
    private readonly AudioStreamPlayer _back = new() { Name = "WipeReturn", Stream = CityRecordings.Load("wipeReturn") };
    private float _phase = -1, _delay = -1;
    private bool _inside;

    internal ExpeditionWipers(Node3D car, ArrayMesh glass, Action<ShaderMaterial> register)
    {
        _front = Model.Part(car, glass, Vector3.Down * .67f);
        _front.Name = "Windscreen";
        _front.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _pane = FleetFinish.Glass();
        _pane.SetShaderParameter("windscreen", true);
        _front.MaterialOverride = _pane;
        register(_pane);

        var arm = new Model();
        var rubber = new Color("171b20");
        var steel = new Color("383e43");
        arm.Box(-.054f, 0, -.017f, .130f, .026f, .020f, steel);
        arm.Box(-.264f, 0, -.015f, .328f, .014f, .012f, steel);
        arm.Box(-.445f, 0, -.009f, .063f, .021f, .024f, rubber);
        arm.Box(-.445f, 0, -.001f, .495f, .011f, .012f, steel);
        arm.Box(-.445f, 0, .006f, .500f, .007f, .009f, rubber);
        var mesh = arm.Done(.52f);
        _left = Pivot(-.030f, -1, "LeftWiper");
        _right = Pivot(.718f, 1, "RightWiper");
        car.AddChild(_out);
        car.AddChild(_back);
        Step(0, false, false, 0);

        MeshInstance3D Pivot(float x, int sign, string label)
        {
            var rise = new Vector3(0, .7194f, .606f).Normalized();
            var across = new Vector3(1, 0, sign * .044f);
            var inward = across.Cross(rise).Normalized();
            var pivot = new Node3D
            {
                Name = label,
                Basis = new Basis(across, rise, inward),
                Position = new Vector3(x, .4106f, -1.257f + .044f * Math.Abs(x)) + rise * .057f - inward * .016f
            };
            car.AddChild(pivot);
            return Model.Part(pivot, mesh, Vector3.Zero);
        }
    }

    internal void Step(float dt, bool driving, bool inside, float rain)
    {
        _drive.Step(dt, driving, rain);
        if (_inside != inside)
        {
            _inside = inside;
            _pane.SetShaderParameter("cockpit", inside);
        }
        bool show = !inside || rain > 0;
        if (_front.Visible != show) _front.Visible = show;
        if (_phase == _drive.Phase && _delay == _drive.SincePark) return;
        // The short rubber and linkage sounds peak at each reversal. Follow
        // actual strokes, including the final return after the rain clears.
        if (_phase < .25f && _drive.Phase >= .25f)
        {
            _out.VolumeDb = inside ? -22 : -30;
            _out.Play();
        }
        if (_phase < .74f && _drive.Phase >= .74f)
        {
            _back.VolumeDb = inside ? -19 : -27;
            _back.Play();
        }
        _phase = _drive.Phase;
        _delay = _drive.SincePark;
        _left.Rotation = _right.Rotation = Vector3.Forward * _drive.Angle;
        _pane.SetShaderParameter("wipe_phase", _phase);
        _pane.SetShaderParameter("since_park", _delay);
    }
}
