using Everest.Core.Kathmandu;
using Godot;
using Plan = System.Numerics.Vector2;

namespace Everest.Kathmandu;

internal sealed partial class Traveller
{
    internal CityDay? Weather { get; init; }

    private readonly ShaderMaterial _canvas =
        (ShaderMaterial)GD.Load<ShaderMaterial>("res://climbers/traveller/canvas.tres").Duplicate();
    private readonly ShaderMaterial _portrait = GD.Load<ShaderMaterial>("res://climbers/traveller/portrait.tres");

    private sealed class Panels(string hem, string arm, string leg)
    {
        private TravellerCloth _hem, _arm, _leg;
        private readonly StringName _waist = hem, _sleeve = arm, _trouser = leg;

        internal void Reset()
        {
            _hem = _arm = _leg = default;
        }

        internal void Pin(ShaderMaterial canvas)
        {
            Reset();
            canvas.SetShaderParameter(_waist, Vector4.Zero);
            canvas.SetShaderParameter(_sleeve, Vector4.Zero);
            canvas.SetShaderParameter(_trouser, Vector4.Zero);
        }

        internal void Follow(Traveller player, Limb side, float dt, Plan wind, float wet, float room, float grip)
        {
            Plan Anchor(int joint)
            {
                var point = player._root.Basis * player.Pose(joint).Origin;
                return new(point.X, point.Z);
            }
            void Drape(ref TravellerCloth strip, StringName name, Plan support, float slack, bool fitted)
            {
                strip.Step(dt, player._travelSpeed, support, wind, wet, fitted);
                var fold = strip.Fold * slack;
                var edge = strip.Edge * slack;
                player._canvas.SetShaderParameter(name, new Vector4(fold.X, fold.Y, edge.X, edge.Y));
            }
            Drape(ref _hem, _waist, Anchor(side.Hip), room, false);
            Drape(ref _arm, _sleeve, Plan.Lerp(Anchor(side.Elbow), Anchor(side.Wrist), .36f), room * (1 - grip), true);
            Drape(ref _leg, _trouser, Plan.Lerp(Anchor(side.Knee), Anchor(side.Foot), .48f), room, true);
        }
    }

    private readonly Panels _leftPanels = new("hem_l", "arm_l", "leg_l");
    private readonly Panels _rightPanels = new("hem_r", "arm_r", "leg_r");
    private Plan _travelSpeed;
    private float _airTime;

    private void Drape(float dt, PoseCue cue)
    {
        var at = _root.GlobalPosition;
        float wet = 0;
        Plan wind = default;
        if (Weather is { } day && StreetWeather.CoverAt(at + Vector3.Up * 1.4f) == 0)
        {
            _airTime += dt;
            wet = day.Wetness;
            var flow = new Plan(day.WindX, day.WindZ);
            float speed = flow.Length();
            wind = flow * ((1.3f + .105f * Mathf.Min(10, speed)) * Breeze.Gust(at.X, at.Z, _airTime, day.Rain)
                / Mathf.Max(1, speed));
        }
        // Squeeze, bending over the case and taking hold remove slack. Keep
        // solving underneath so release never replays an old swing.
        float room = 1 - Mathf.Clamp(Mathf.Max(Crowded, cue.Bend + cue.Squat * 2), 0, 1);
        Flex();
        _leftPanels.Follow(this, _sides[0], dt, wind, wet, room, cue.Left.Weight);
        _rightPanels.Follow(this, _sides[1], dt, wind, wet, room, cue.Right.Weight);
    }

    private void Flex()
    {
        float Bend(int start, int joint) => Mathf.SmoothStep(.025f, 1.15f,
            1 - Pose(start).Basis.X.Dot(Pose(joint).Basis.X));
        var l = _sides[0];
        var r = _sides[1];
        _canvas.SetShaderParameter("flex", new Vector4(Bend(l.Arm, l.Elbow), Bend(r.Arm, r.Elbow),
            Bend(l.Hip, l.Knee), Bend(r.Hip, r.Knee)));
    }

    // The door animation samples both ends before playing. Always apply its
    // current seat weight, including the return to the first outside pose.
    private void SeatClothing(float sit)
    {
        _canvas.SetShaderParameter("in_cabin", sit);
        if (_seated) return;
        _seated = true;
        _leftPanels.Pin(_canvas);
        _rightPanels.Pin(_canvas);
        _travelSpeed = default;
    }

    private bool _seated;

    private void FreeClothing()
    {
        _seated = false;
        _canvas.SetShaderParameter("in_cabin", 0f);
        _leftPanels.Reset();
        _rightPanels.Reset();
    }
}
