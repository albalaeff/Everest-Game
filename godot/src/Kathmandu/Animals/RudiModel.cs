using System;
using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Pigeons;
using Godot;
using Anatomy = Everest.Core.Kathmandu.Animals.Anatomy;
using Flat = System.Numerics.Vector2;
using Point = System.Numerics.Vector3;
using Posture = Everest.Core.Kathmandu.Animals.Pose;
using Rotation = System.Numerics.Quaternion;
using static System.MathF;

namespace Everest.Kathmandu.Animals;

/// <summary>One Cavalier on the city's dog rig. The root follows the street or the passenger
/// cushion while Body keeps the paws planted, carries the spine and settles each stride.</summary>
internal sealed partial class RudiModel : IFurred
{
    private const float Scale = .61f, Centre = -.11f, PadRadius = .022f;
    private static readonly Looks Build = new(Size: Scale, Legs: .90f, Girth: 1.18f, Skull: 1.075f);
    internal readonly Node3D Root = new() { Name = "Rudi", Visible = false };
    private readonly Body _body;
    private readonly Coats _coats;
    private readonly Act _play;
    private readonly Point[] _start = new Point[4];
    private readonly Spring[] _swing = new Spring[2], _spread = new Spring[2], _tips = new Spring[2];
    private readonly Func<Flat, float> _grade;
    private Func<Vector3, float> _floor = null!;
    private bool _ground;
    private float _rain, _rear, _jump, _sit, _lie, _asleep, _watch, _tilt, _pitch, _bow, _bark, _shift;
    private float _run, _turn, _round, _tread, _clock, _pant;
    private CompanionLeap _leap;
    private readonly Point[] _bowStart = new Point[2];
    private Vector3 _left, _right;

    private readonly AudioStreamPlayer3D _voice = new() { Name = "Voice", UnitSize = 1.6f, VolumeDb = -14, MaxDistance = 24 };
    private readonly AudioStream[] _barks = new AudioStream[5];

    private readonly ShaderMaterial _shade = new()
    {
        Shader = GD.Load<Shader>("res://shaders/beast_contact.gdshader"), RenderPriority = -1
    };
    private readonly MeshInstance3D _patch = new()
    {
        Name = "Contact", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Mesh = new PlaneMesh { Size = Vector2.One, SubdivideWidth = 11, SubdivideDepth = 11 }
    };
    private readonly float[] _heights = new float[13 * 13];
    private readonly Vector4[] _spots = new Vector4[9];
    private Vector3 _sample = new(float.NaN, 0, 0);

    internal RudiModel(Node3D city)
    {
        city.AddChild(Root);
        _patch.MaterialOverride = _shade;
        Root.AddChild(_patch);
        var anatomy = new Anatomy(Godot.FileAccess.GetFileAsBytes("res://animals/rudi.hide"));
        _body = new Body(new Breed(anatomy, false), Build, 741);
        _play = new Act("companion", 0, null, Perform);
        _grade = p => _ground ? _floor(new(p.X, Root.GlobalPosition.Y, p.Y)) - Root.GlobalPosition.Y : 0;
        // Coats already writes the bones in world coordinates. Keep the meshes
        // in the visibility tree without applying the dog's motion twice.
        var skin = new Node3D { Name = "Blenheim", TopLevel = true };
        Root.AddChild(skin);
        _coats = new Coats(skin, "rudi", anatomy, [this], 16);
        Root.AddChild(_voice);
        for (int i = 0; i < _barks.Length; i++)
            _barks[i] = GD.Load<AudioStream>($"res://sounds/animals/dogBark{i + 1}.ogg");
    }

    private static Point P(Vector3 v) => new(v.X, v.Y, v.Z);
    private static Vector3 V(Point v) => new(v.X, v.Y, v.Z);
    private Vector3 Origin => new(0, _body.Up * Scale, Centre * Scale);
    private Vector3 World(Point p) => Root.ToGlobal(Origin + V(p) * Scale);

    public Vector3 Middle => World(_body.Rig[Joint.Back].At);
    public float Reach => .81f;
    public Vector4 Own => new(0, .48f, .12f, 0);
    public float Ground => Root.GlobalPosition.Y;

    public void Write(Span<float> rows)
    {
        var basis = Root.GlobalBasis;
        var frame = new Frame(P(basis.X), P(basis.Y), P(basis.Z), P(Root.ToGlobal(Origin)));
        _body.Rig.Write(rows, frame, Scale);
    }

    internal void Show(Camera3D eye)
    {
        if (!Root.Visible) return;
        float lens = Tan(Mathf.DegToRad(71) / 2) / Tan(Mathf.DegToRad(eye.Fov) / 2);
        _coats.Wet(_rain);
        _coats.Show(eye.GlobalPosition, eye.GetFrustum(), Max(1, lens));
    }

    internal float JawOpen => _body.Shown.Jaw;
    internal Vector3 Head => World(_body.Rig[Joint.Head].Point(new(0, 0, -.039f)));

    // The iris poles in dog.py point .40 rad outwards. Rudi's sockets
    // turn them back in by .272 rad in rudi.py, with a slight upward tilt.
    private static Point IrisAxis(int side) => new(side == 0 ? .128f : -.128f, .06f, -.99f);

    // Measure the solved eyes, including the glance that follows the head pose.
    internal float GazeError(Vector3 target)
    {
        float error = 0;
        for (int side = 0; side < 2; side++)
        {
            var eye = _body.Rig[Anatomy.On(Joint.EyeR, side)];
            var forward = Root.GlobalBasis * V(-eye.Z);
            error = Max(error, forward.AngleTo(target - World(eye.At)));
        }
        return error;
    }

    // Body numbers the right foot first. The traveller sees the left one first.
    // Measure from the solved toe, which can fall short of its requested mark.
    private Frame Sole(int leg)
    {
        var breed = _body.Breed;
        var pad = leg < 2 ? breed.ForePad : breed.HindPad;
        if (leg % 2 != 0) pad.X = -pad.X;
        var toe = Anatomy.On(leg < 2 ? Joint.FingerR : Joint.ToeR, leg % 2);
        var bone = _body.Rig[toe];
        return bone with { At = bone.Point((pad - breed.Shape[toe]) * Build.Legs) };
    }

    internal Vector3 Foot(int i)
    {
        var pad = Sole(i ^ 1);
        return World(pad.At + pad.Y * (PadRadius / Scale));
    }

    // Door review uses the blended leg surface, including the hocks behind
    // the toe markers. A toe alone can clear the board while a heel clips it.
    internal float LegClearance(Transform3D carInverse)
    {
        var skin = _body.Breed.Shape.Levels[0];
        var local = carInverse * Root.GlobalTransform;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < skin.Count; i++)
        {
            if (skin.Points[3 * i + 1] > .26f) continue;
            Point bind = new(skin.Points[3 * i], skin.Points[3 * i + 1], skin.Points[3 * i + 2]);
            Point posed = default;
            for (int j = 4 * i; j < 4 * i + 4; j++)
                if (skin.Weights[j] > 0)
                    posed += _body.Rig.Skin((Joint)skin.Bones[j], bind) * (skin.Weights[j] / 255f);
            var at = local * (Origin + V(posed) * Scale);
            // Include the step, tread and brackets modelled in fleet/hero.py.
            var gap = (at - new Vector3(.94f, -.336f, -.02f)).Abs() - new Vector3(.130f, .037f, .87f);
            nearest = Min(nearest, Max(gap.X, Max(gap.Y, gap.Z)));
        }
        return nearest;
    }

    // Use the same contact shadow as the street dogs. Sample the actual
    // tiles, crosswalk and grades outdoors and the tilted cushion in the car.
    private void Contact(bool ground, float sit, float jump, Func<Vector3, float> floor)
    {
        _patch.Visible = ground || sit >= .99f && jump == 0;
        if (!_patch.Visible) return;
        float width = ground ? 1 : .49f;
        var centre = Root.GlobalPosition;
        var normal = Root.GlobalBasis.Y;
        if (!ground || centre.DistanceSquaredTo(_sample) > .0009f || float.IsNaN(_sample.X))
        {
            _sample = ground ? centre : new(float.NaN, 0, 0);
            for (int i = 0; i < _heights.Length; i++)
            {
                var delta = new Vector3(i % 13 - 6, 0, i / 13 - 6) * (width / 12);
                _heights[i] = ground ? floor(centre + delta)
                    : centre.Y - delta.Dot(normal) / Mathf.Max(.5f, normal.Y);
            }
            _shade.SetShaderParameter("heights", _heights);
            _shade.SetShaderParameter("middle", centre);
            _shade.SetShaderParameter("wide", width);
            _shade.SetShaderParameter("strength", ground ? .83f : .63f);
        }
        static Vector4 Spot(Vector3 p, float radius) => new(p.X, p.Y, p.Z, radius);
        for (int i = 0; i < 4; i++)
        {
            var bone = _body.Rig[Joint.Hips + i];
            _spots[i] = Spot(World(bone.Point(new(0, -.096f, 0))), .083f);
            _spots[5 + i] = Spot(Foot(i), .036f);
        }
        _spots[4] = Spot(Head, .082f);
        _shade.SetShaderParameter("spots", _spots);
    }

    internal void Bark(int which, float pitch)
    {
        _voice.Stream = _barks[which];
        _voice.PitchScale = pitch;
        _voice.Play();
    }

    internal void Pose(float dt, float clock, float speed, float turn, CompanionLeap leap, float sit, float rear,
        Vector3 pawL, Vector3 pawR, Vector3 playerEyes, float bow, float bark, float tilt, float look, float pitch,
        float lie, float asleep, float fidget, Func<Vector3, float> floor, bool ground, float rain = 0)
    {
        if (rear > 0 && _rear == 0)
            for (int i = 0; i < 4; i++) _start[i] = Sole(i).At;
        if (bow > 0 && _bow == 0)
            for (int i = 0; i < 2; i++) _bowStart[i] = Sole(i).At;
        _clock = clock;
        _leap = leap;
        float jump = leap.Air;
        (_rear, _jump, _sit, _lie, _asleep, _shift) = (rear, jump, sit, lie, asleep, fidget);
        (_left, _right, _bow, _bark, _tilt, _watch) = (pawL, pawR, bow, bark, tilt, look);
        _pitch += (pitch - _pitch) * Ease.Near(13, dt);
        _run += (Ease.Step(2, 4, speed) - _run) * Ease.Near(6, dt);
        // Keep breathing through the turn and for a moment after stopping.
        // Fade out as soon as he gives a bark or reaches up to the player.
        float exertion = Max(_run, .76f * bow);
        bool quiet = !ground || bark > 0 || rear > 0;
        float rate = quiet ? 12 : exertion > _pant ? 9 : .43f;
        _pant += ((quiet ? 0 : exertion) - _pant) * Ease.Near(rate, dt);
        _turn = Math.Clamp(turn, -9, 9);
        _round = Mathf.MoveToward(_round, Ease.Step(.8f, 3, Abs(turn)) * (1 - Ease.Step(.1f, .65f, speed)), dt * 12);
        _tread = (_tread + dt * (2.3f + .16f * Abs(_turn)) * _round) % 1;
        _rain = ground ? rain : 0;
        bool landed = ground && !_ground;
        (_ground, _floor) = (ground, floor);

        // Hold the ground reference still while carried by the car. Only the
        // final transform follows its chassis, so driving never triggers a gait.
        var at = Root.ToGlobal(new(0, 0, Centre * Scale));
        var way = -Root.GlobalBasis.Z;
        var spot = ground ? new Flat(at.X, at.Z) : _body.Spot * Scale;
        var heading = ground ? Flat.Normalize(new(way.X, way.Z)) : _body.Heading;
        if (landed || _body.Doing == null || Flat.DistanceSquared(spot, _body.Spot * Scale) > 2.25f)
        {
            _body.Place(spot, heading, Stance.Stand, _grade);
            _body.Begin(_play);
        }
        _body.Lively = .66f * (1 - asleep);
        _body.Step(dt, spot, heading, ground ? speed : 0, _grade);
        if (rear > 0) MeetEyes(playerEyes);
        Ears(dt, clock);
        // Let the plume curl across the cushion before the hips turn
        // towards the seat back. Release it again after turning to leave.
        float wrap = leap.Kind switch
        {
            Bound.Across => Ease.Step(.49f, 1, leap.Progress),
            Bound.Back => 1 - Ease.Step(0, .57f, leap.Progress),
            _ => sit
        };
        if (wrap > 0) FoldTail(wrap);
        _voice.Position = Origin + V(_body.Rig[Joint.Jaw].At) * Scale;
        Contact(ground, sit, jump, floor);
    }

    // This is a continuous act over the usual dog walk, trot and gallop.
    // It leaves the regular weight transfer, breath, blink and gaze intact.
    private void Perform(Body dog, float time, PoseHolder holder)
    {
        ref var p = ref holder.P;
        p.NeckTurn -= .37f * _watch;
        p.HeadTurn -= .63f * _watch;
        p.HeadRoll -= _tilt;
        p.Neck += .21f * _pitch + .07f * _bark - .12f * (1 - _run);
        dog.NoseAt = null;
        p.Head += .70f * _pitch + .16f * _bark;
        p.Lids = .028f * (1 - _run);
        float pant = _pant * (1 - _bark) * (1 - _bow);
        // The longer muzzle needs less hinge travel. Lift the loose corners
        // as the mouth opens and draw the tongue in before the lips meet.
        // Body.Face already adds the breath cycle to a full pant.
        float call = Ease.Step(.08f, .98f, _bark);
        p.Jaw += .46f * _bark + .24f * pant;
        p.Lips += .37f * call + .16f * pant;
        p.Tongue = .085f * call + .53f * Ease.Step(.15f, 1, pant);
        p.Breast -= .021f * _bark;
        // A burst of wagging with the bow or greeting, quieter while
        // travelling. The plume follows the outside of a fast curve.
        float enthusiasm = .5f + .5f * Sin(_clock * 1.8f + .48f * Sin(_clock * .76f));
        p.Wag = .14f + .32f * enthusiasm + .14f * _run + .56f * _rear + .34f * _round;
        p.Tail = .52f + .17f * enthusiasm - .10f * _run;
        p.TailSide += .11f * _turn;
        p.Neck -= .055f * _bark * _bark;
        p.Aft += .016f * _bark;
        if (!_ground || _leap.Kind == Bound.Up && _leap.Time > -CompanionLeap.Gather)
        {
            if (_leap.Active) BoundPose(ref p);
            if (_sit > 0) Settle(ref p);
        }
        else if (_rear > 0) Rise(ref p);
        else if (_bow > 0)
        {
            // The short bow leads directly into the turn.
            p.Breast += .19f * _bow;
            p.Aft += .055f * _bow;
            p.Arch -= .18f * _bow;
            p.Neck += .19f * _bow;
            p.Head += .22f * _bow;
            p.Tail += .30f * _bow;
            p.Jaw += .15f * _bow * (1 - _bark);
            p.Wag += .68f * _bow;
            for (int i = 0; i < 2; i++)
            {
                float move = Ease.Step(i * .09f, .85f + i * .08f, _bow);
                var pad = Point.Lerp(_bowStart[i], i == 0 ? new(.088f, 0, -.320f) : new(-.085f, 0, -.311f), move);
                pad.Y += .036f * Sin(PI * move);
                p.Paws[i] = new() { Held = 1, At = pad, Lean = -1.12f * _bow };
            }
        }
        else if (_round > 0) Pivot(ref p);
    }

    // The ordinary shuffle only moves one paw at a time. A quick spin
    // needs the diagonal pairs stepping around the centre of the turn.
    private void Pivot(ref Posture p)
    {
        float travel = _turn / (2.3f + .16f * Abs(_turn));
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            var home = front ? _body.Breed.ForeHome : _body.Breed.HindHome;
            if (i % 2 != 0) home.X = -home.X;
            float phase = (_tread + (i is 0 or 3 ? 0 : .5f)) % 1;
            float fly = Math.Clamp((phase - .44f) / .56f, 0, 1);
            float angle = travel * (phase < .44f ? .22f - phase : -.22f * Cos(fly * PI));
            var centre = new Point(0, 0, Centre);
            var pad = Turns.Yaw(-angle).On(home + centre) - centre;
            pad.Y = .062f * Sin(fly * PI);
            p.Paws[i] = new() { Held = _round, At = pad, Lean = -.28f * _round, Splay = i % 2 == 0 ? -angle : angle };
        }
    }

    // Look at the traveller even in the side view. Let the eyes lead the
    // lift, but keep them inside the lids until the muzzle has caught up.
    private void MeetEyes(Vector3 playerEyes)
    {
        var rig = _body.Rig;
        var target = P((Root.ToLocal(playerEyes) - Origin) / Scale);
        float follow = .92f * Ease.Step(0, .82f, _rear);
        for (int side = 0; side < 2; side++)
        {
            var joint = Anatomy.On(Joint.EyeR, side);
            var eye = rig[joint];
            var pole = IrisAxis(side);
            var rest = rig[Joint.Head].Turn(pole);
            var aim = Point.Normalize(target - eye.At);
            float angle = Acos(Math.Clamp(Point.Dot(rest, aim), -1, 1));
            var reach = Rotation.Slerp(Rotation.Identity, Turns.Between(rest, aim), .28f / Max(.28f, angle));
            var turn = Turns.Between(eye.Turn(pole), reach.On(rest));
            var q = Rotation.Slerp(Rotation.Identity, turn, follow);
            rig[joint] = new(q.On(eye.X), q.On(eye.Y), q.On(eye.Z), eye.At);
        }
    }

    private void Rise(ref Posture p)
    {
        float t = _rear;
        p = Posture.Mix(p, new()
        {
            Rump = -.026f, Breast = -.271f, Aft = -.061f, Tail = .94f, TailSide = .25f,
            // Head is relative to the horizon. Share the lift through the nape.
            Head = 1.38f + .022f * Sin(_clock * 2.1f), Crest = .16f,
            Breath = 1, Jaw = .064f + .018f * Sin(5.4f * _clock), Wag = .64f,
            HeadRoll = p.HeadRoll * .3f + .055f * Sin(_clock * 2.4f),
            HeadTurn = .065f * Sin(_clock * 1.6f),
            Neck = .32f + .027f * Sin(_clock * 3.3f)
        }, t);
        // Compress before pushing up. The hind paws take weight one
        // after the other, then stay planted through the greeting.
        float gather = Turns.Hump(0, .055f, .095f, .32f, t);
        p.Rump += .034f * gather;
        p.Breast += .041f * gather;
        // The pads face the cloth, with toes turned up. Aim from the actual
        // last planted locations rather than snapping into a starting stance.
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            float side = i % 2 == 0 ? 1 : -1;
            Point pad;
            if (front)
            {
                var goal = Root.ToLocal(i == 0 ? _right : _left) + Vector3.Forward * PadRadius;
                pad = P(goal - Origin) / Scale;
            }
            else
            {
                pad = new(side * .093f, 0, .36f);
                var world = World(pad);
                pad.Y = (_floor(world) - world.Y) / Scale;
            }
            float step = front ? Ease.Step(.055f + i * .034f, .96f + i * .04f, t)
                : Ease.Step((i - 2) * .09f, .35f + (i - 2) * .10f, t);
            var target = Point.Lerp(_start[i], pad, step);
            target.Y += (front ? .106f : .024f) * Sin(PI * step);
            p.Paws[i] = new() { Held = 1, At = target, Toes = front ? PI * .5f * t : 0,
                Lean = front ? -.30f - 1.10f * t : -.32f, Out = front ? .08f : .05f };
        }
    }

    // Turn the plume round the haunch before it reaches the seat belt.
    // Start each segment at the end of the previous one, keeping its length.
    private void FoldTail(float weight)
    {
        var rig = _body.Rig;
        var skin = _body.Breed.Shape;
        for (int i = 0; i < 7; i++)
        {
            Joint joint = Joint.Tail1 + i;
            var bone = rig[joint];
            var at = i == 0 ? bone.At : rig[joint - 1].Point(skin[joint] - skin[joint - 1]);
            var span = i < 6 ? skin[joint + 1] - skin[joint] : skin[joint] - skin[joint - 1];
            float dip = Asin(Math.Clamp((at.Y - .060f) / span.Length(), -.4f, .42f));
            var wrap = Turns.Of(dip - Atan2(-span.Y, span.Z), -1.18f - .35f * i, 0);
            var aim = Turns.Between(bone.Turn(span), wrap.On(span));
            var q = Rotation.Slerp(Rotation.Identity, aim, weight);
            rig[joint] = new(q.On(bone.X), q.On(bone.Y), q.On(bone.Z), at);
        }
    }

    // Unlike the upright ears of the street dogs these hang by the cheek.
    // Keep their weight downward as the head tilts. The tips trail the root,
    // fly back on a bound and fold beside the paws as the chin comes down.
    private void Ears(float dt, float clock)
    {
        var rig = _body.Rig;
        var skin = _body.Breed.Shape;
        var head = rig[Joint.Head];
        float pitch = Asin(Math.Clamp(-head.Z.Y, -1, 1));
        float roll = Atan2(-head.X.Y, head.Y.Y);
        float drape = Ease.Step(.45f, 1, _lie);
        float flop = _jump * .35f + drape * .20f;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1;
            float trail = -.78f * pitch - flop - _run * .23f - _bark * .10f;
            float flutter = .05f * _run * Sin(clock * 18 + i * .4f);
            float back = _swing[i].Step(trail + flutter + side * _turn * .019f, 18, .63f, dt);
            float outwards = -.065f + .11f * _run + .15f * _jump + .008f * Abs(_turn);
            float spread = _spread[i].Step(-.58f * roll - side * outwards, 15, .70f, dt);
            float tip = _tips[i].Step((trail - back) * .45f - .33f * drape, 13, .63f, dt);
            var baseJoint = Anatomy.On(Joint.Ear1R, i);
            var parent = Joint.Head;
            for (int j = 0; j < 3; j++)
            {
                Joint joint = baseJoint + j;
                var turn = j == 0 ? Turns.Of(back, 0, spread) : Turns.Pitch(tip);
                rig[joint] = rig[parent] * new Frame(turn, (skin[joint] - skin[parent]) * Build.Skull);
                parent = joint;
            }
        }
    }
}
