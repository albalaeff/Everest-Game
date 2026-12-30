using System;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Crowds;

internal sealed partial class Live
{
    private readonly Everest.Core.Kathmandu.Crowds.Expression _face = new();
    private float _display, _ack, _bow, _refer, _shoulder, _space, _ease, _clear;
    private Vector2 _fixation;
    private Vector3 _direction;
    internal float Jaw, Roundness, Brow, Lid, PointWeight, Room;
    internal int PointSide;
    internal Vector2 Eyes;

    // An interrupted blend must start from the in-between pose that was actually seen,
    // never the destination frame of a gesture that only just began.
    private Quaternion[] _current = [], _previous = [];
    private Vector3 _root, _start;
    private Clip _clip;
    private bool _blend;

    private void ResetConversation(Figure f)
    {
        _face.Reset(f.Seed);
        (_clip, _blend, _space, Room) = (f.Clip, false, 1, 1);
        _display = _ack = _bow = Jaw = Roundness = Brow = Lid = PointWeight = _refer = _shoulder = _ease = 0;
        _clear = f.Clip == Clip.Lean ? 0 : 1;
        _direction = Vector3.Back;
        Eyes = _fixation = default;
        PointSide = 1;
    }

    private void BlendTurn(Figure f, Acting acting, Moves moves, int frame)
    {
        bool gesture = ConversationBeat.Expressive(f.Clip);
        if (_clip != f.Clip)
        {
            _blend = Drawn && _root != default && _current.Length == f.Look.Rig.Count && (gesture || ConversationBeat.Expressive(_clip));
            if (_blend)
            {
                (_current, _previous) = (_previous, _current);
                _start = _root;
            }
            _clip = f.Clip;
        }
        // Subdue the whole arc for contemplative visitors or someone in a tight space.
        if (ConversationBeat.Greeting(f) != 0)
            acting.Toward(moves, moves.Rows[Clip.Stand].From, Mathf.SmoothStep(0, 1, In));
        else if (gesture && f.Clip != Clip.Greet)
        {
            float scale = (f.Look.Role & (Role.Monk | Role.Devotee)) != 0 ? .58f : .84f + .16f * (f.Seed * 13 % 1);
            if (f.Seller is { } seller && Acting.Sales(f.Clip)) scale = seller.Energy;
            float quiet = (1 - scale * _space) * Mathf.SmoothStep(0, 1, In);
            if (quiet > .001f) acting.Toward(moves, moves.Rows[Clip.Stand].From, quiet);
        }
        if (f.Blend < 1)
        {
            float t = 1 - Mathf.SmoothStep(0, 1, f.Blend);
            if (_blend) acting.Toward(_previous, _start, t);
            else acting.Toward(moves, f.Before(frame), t);
        }
        else _blend = false;
        if (gesture || _blend || f.Clip is Clip.Stand or Clip.Listen or Clip.Lean or Clip.Ease or Clip.Adjust or Clip.Browse)
            acting.Keep(ref _current, out _root);
        else _root = default;
    }

    private void Converse(Figure f, float dt, float ease, float yaw, ref Poise poise)
    {
        _clear = Mathf.MoveToward(_clear, f.Clip == Clip.Lean ? 0 : 1, dt * 2.6f);
        _space += (Room - _space) * (1 - Exp(-dt * 10));
        var voice = f.Passer?.Voicing ?? Meant.None;
        bool call = f.Calling && voice == Meant.None && f.Line is null;
        _face.Step(dt, f.Speaking, f.Listening, f.Line, call ? Meant.Come : voice,
            call ? f.CallLips : f.Passer?.Lips ?? default, f.Seller);
        // Briefly check the goods before the fingertip arrives. A customer
        // stepping away or a physical reaction immediately takes priority.
        float check = 0;
        if (f.Seller is { } seller && f.Minds is not null && !ConversationBeat.Crowded(f)
            && f.Clip is Clip.SweepLeft or Clip.SweepRight or Clip.DetailLeft or Clip.DetailRight or Clip.ShowWidth)
        {
            float phase = f.Frame / f.Look.Rows[f.Clip].Count;
            check = (.48f + .52f * seller.Focus) * Mathf.SmoothStep(.05f, .19f, phase)
                * (1 - Mathf.SmoothStep(.32f, .53f, phase));
        }
        _display += (check - _display) * (1 - Exp(-dt * 14));
        _ease = ease;
        (Jaw, Roundness, Brow, Lid) = (_face.Open * ease, _face.Round * ease, _face.Brow * ease, _face.Blink * ease);
        if (f.Clip != Clip.Greet) poise.Lean.X += _face.Nod * .25f;
        float lift = 0, bow = 0;
        if (ConversationBeat.Greeting(f) is > 0 and var take)
        {
            float phase = f.Frame / f.Look.Rows[f.Clip].Count;
            bow = Mathf.SmoothStep(.1f, .24f, phase) * (1 - Mathf.SmoothStep(.27f, .46f, phase));
            if (take == 1)
                lift = Mathf.SmoothStep(.04f, .28f, phase) * (1 - Mathf.SmoothStep(.39f, .72f, phase));
        }
        _ack = Mathf.MoveToward(_ack, lift * _space, dt * 3.6f);
        _bow = Mathf.MoveToward(_bow, bow, dt * 5);
        float gaze = 0, show = 0;
        if (f.Clip == Clip.Point && f.Direction is { } target && f.Hand <= 0 && !ConversationBeat.Crowded(f))
        {
            var to = (target - f.Here - Vector3.Up * 1.32f * f.Size).Rotated(Vector3.Up, -yaw);
            var flat = new Vector2(to.X, to.Z).Length();
            if (flat > .3f && to.Z > .54f * flat)
            {
                if (PointWeight < .02f) PointSide = to.X > 0 ? 0 : 1;
                _direction = new Vector3(to.X, Math.Clamp(to.Y, -.17f * flat, .41f * flat), to.Z).Normalized();
                float t = f.Frame / f.Look.Rows[f.Clip].Count;
                gaze = Mathf.SmoothStep(.015f, .1f, t) * (1 - Mathf.SmoothStep(.55f, .77f, t));
                show = Mathf.SmoothStep(.11f, .31f, t) * (1 - Mathf.SmoothStep(.58f, .87f, t)) * _space;
            }
        }
        _refer += (gaze - _refer) * (1 - Exp(-dt * 17));
        PointWeight = Mathf.MoveToward(PointWeight, show * ease, dt * (show > 0 ? 4 : 3.6f));
        if (f.Hand > 0 || Bound(f.Clip) || Raised(f.Clip) || Strapped(f.Clip)) PointWeight = 0;
    }

    internal void WriteFace(Span<float> row)
    {
        (row[0], row[1], row[2], row[3]) = (Jaw, Roundness, _face.Wide * _ease, _face.Seal * _ease);
        (row[4], row[5], row[6], row[7]) = (Brow, _face.Cheek * _ease, Lid, _face.Squint * _ease);
        (row[8], row[9], row[10], row[11]) = (Eyes.X * _ease, Eyes.Y * _ease, 0, 0);
    }
}
