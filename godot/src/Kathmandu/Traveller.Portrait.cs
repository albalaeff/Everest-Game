using Godot;

namespace Everest.Kathmandu;

internal sealed partial class Traveller
{
    private float _lidTime = -2.5f;
    private int _blink;

    // The eyelid bones are children of the head. Their local X runs upwards
    // and Y points out towards the cornea. Always start from the resting lids
    // so that sampling, switching lenses and stopping a walk cannot add drift.
    internal void Blink(float dt)
    {
        _lidTime += dt;
        float open = _blink == 1 ? .215f : .17f;
        float close = _blink == 1 ? .105f : .082f;
        float held = close + .035f;
        if (_lidTime > held + open)
        {
            _blink = (_blink + 1) % 4;
            _lidTime = _blink switch { 1 => -4.3f, 2 => -3.1f, 3 => -5.6f, _ => -2.8f };
        }
        float shut = Mathf.SmoothStep(0, close, _lidTime) - Mathf.SmoothStep(held, held + open, _lidTime);
        // The cornea stands proud of the socket. Carry the margin out over
        // it on the way down. The two upper lids have different peak skin
        // weights (68% left, 76% right) on this rig.
        float arc = .08f * 4 * shut * (1 - shut);
        if (_external) _skin.SetInstanceShaderParameter("lid_close", shut);
        foreach (var side in _sides)
        {
            var upper = _standing[side.UpperLid].Origin;
            var lower = _standing[side.LowerLid].Origin;
            float span = upper.X - lower.X;
            float drop = Mathf.Lerp(.057f, side.Side < 0 ? .95f : .88f, shut);
            _rig.SetBonePosePosition(side.UpperLid, upper + new Vector3(-drop, .04f + .318f * shut + arc, 0) * span);
            _rig.SetBonePosePosition(side.LowerLid, lower + new Vector3(.26f, .07f, 0) * (span * shut));
        }
    }
}
