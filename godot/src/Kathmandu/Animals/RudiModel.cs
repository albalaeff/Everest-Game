using System;
using Godot;

namespace Everest.Kathmandu.Animals;

/// <summary>A small spaniel, with independent forelegs, stifles, hocks, feathering and facial movement.
/// Ground poses are in the space of a frame between the paws. The same frame rests on the passenger seat.</summary>
internal sealed partial class RudiModel
{
    internal readonly Node3D Root = new() { Name = "Rudi", Visible = false };
    private readonly Node3D _body, _neck, _head, _jaw;
    private readonly Node3D[] _eyes, _ears, _tail = new Node3D[5];
    private readonly Limb[] _legs = new Limb[4];
    private float _phase, _move, _run, _step, _nod, _wag, _breath;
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
        _body = Trunk();
        _neck = Ruff();
        _head = Face();
        _jaw = Jaw();
        _eyes = [Eye(-1), Eye(1)];
        _ears = [Ear(-1), Ear(1)];
        for (int i = 0; i < _tail.Length; i++)
        {
            var tuft = new Hide();
            float r = 18 - i * 1.8f;
            var c = i < 2 ? Red : White;
            tuft.Loft([new(-10, 1, 1), new(0, r, r), new(25, r, r), new(48, r * .8f, r * .8f),
                new(54, 1, 1)], _ => c, true, 12);
            for (int j = 0; j < 17; j++)
            {
                var p = new Vector3(Pick(-r, r), -5, Pick(0, 43));
                tuft.Lock(p, p + new Vector3(0, -Pick(25, 57), Pick(28, 55)),
                    new Vector3(Mathf.Sign(p.X), -.3f, 0).Normalized(), Pick(3, 7), 4, Pick(0, 6), c);
            }
            _tail[i] = tuft.Finish(i == 0 ? Root : _tail[i - 1], "Plume" + i, _fur);
        }
        for (int i = 0; i < 4; i++) _legs[i] = new(this, i);
        _head.AddChild(_voice);
        for (int i = 0; i < _barks.Length; i++)
            _barks[i] = GD.Load<AudioStream>($"res://sounds/animals/dogBark{i + 1}.ogg");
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
            _spots[i] = Spot(_body.ToGlobal(new(0, -.055f, -.14f + .094f * i)), .088f);
            _spots[5 + i] = Spot(Foot(i), .036f);
        }
        _spots[4] = Spot(Head, .09f);
        _shade.SetShaderParameter("spots", _spots);
    }

    internal void Bark(int which, float pitch)
    {
        _voice.Stream = _barks[which];
        _voice.PitchScale = pitch;
        _voice.Play();
    }

    // Aim each tapered segment from the first joint to the next, preserving its girth.
    private static void Link(Node3D part, Vector3 from, Vector3 to, float length)
    {
        var span = to - from;
        var up = span.Normalized();
        var z = Vector3.Right.Cross(up).Normalized();
        part.Transform = new(new Basis(up.Cross(z), span / length, z), from);
    }

    private sealed class Limb
    {
        private readonly Node3D _upper, _lower, _heel;
        internal readonly Node3D Paw;
        private readonly bool _front;
        private readonly int _side;
        private Vector3 _plant;
        private float _swing;

        internal Limb(RudiModel dog, int index)
        {
            _front = index < 2;
            _side = index % 2 == 0 ? -1 : 1;
            var leg = new Node3D { Name = (_front ? "Fore" : "Hind") + (_side < 0 ? "Left" : "Right") };
            dog.Root.AddChild(leg);
            var upper = new Hide();
            upper.Loft([new(-29, 2, 2), new(-17, 27, 34), new(6, 37, 49),
                new(51, 42, _front ? 49 : 63), new(91, 37, 56), new(129, 21, 27), new(141, 1, 1)],
                p => White.Lerp(Red, _front ? 0 : Mathf.SmoothStep(8, 47, p.Y + .32f * p.Z)), sides: 18);
            _upper = upper.Finish(leg, _front ? "UpperArm" : "Thigh", dog._fur, .015f);
            var lower = new Hide();
            lower.Loft([new(-16, 1, 1), new(-8, 16, 17), new(5, 20, 23), new(70, 23, 26), new(101, 27, 34),
                new(117, 20, 21), new(128, 1, 1)], _ => White, sides: 16);
            for (int j = 0; j < 18; j++)
            {
                var p = new Vector3(dog.Pick(-18, 18), dog.Pick(35, 99), 19);
                lower.Lock(p, p + new Vector3(0, -39, dog.Pick(10, 30)), Vector3.Back, 5, 4, j, White);
            }
            _lower = lower.Finish(leg, _front ? "Forearm" : "Shin", dog._fur, .012f);
            var heel = new Hide();
            heel.Loft([new(-10, 1, 1), new(0, 18, 20), new(51, 17, 19), new(62, 16, 18), new(71, 1, 1)],
                _ => White, sides: 14);
            _heel = heel.Finish(leg, _front ? "Wrist" : "Hock", dog._fur);
            var paw = new Hide();
            paw.Oval(new(0, 0, 3), new(25, 22, 27), White);
            for (int j = -1; j <= 1; j++)
                paw.Oval(new(13 * j, -6, -14 + 3 * Mathf.Abs(j)), new(12, 16, 19), White.Darkened(.04f), 10);
            for (int j = 0; j < 20; j++)
            {
                float angle = j * Mathf.Tau / 20;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                paw.Lock(dir * 18 + Vector3.Up * 12, dir * dog.Pick(24, 32) + Vector3.Down * 16,
                    dir, 3, 2, angle, White);
            }
            paw.Oval(new(0, -18, 3), new(14, 4, 15), new("945e54"), 12);
            Paw = paw.Finish(leg, "Paw", dog._fur);
        }

        // Pin each stance in world space. Use a shorter stance at the gallop,
        // a four-beat walk and opposite diagonals at a trot. In a tight turn
        // the inner pair tread in place while the outer feet pass them.
        internal void Place(RudiModel dog, Vector3 joint, float dt, float speed, float turn, float rear,
            Vector3 target, float jump, float sit, float lie, float bow, Func<Vector3, float> floor, bool ground)
        {
            float s = _side, run = dog._run, move = dog._move;
            var root = dog.Root;
            float walk = 1 - Mathf.SmoothStep(.55f, 1.55f, speed);
            float offset = _front ? (s < 0 ? 0 : .5f - run * .38f)
                : (s < 0 ? .5f - .25f * walk : 1 - .25f * walk - run * .38f);
            float phase = (dog._phase + offset) % 1, support = Mathf.Lerp(.43f + .17f * walk, .195f, run);
            float reach = Mathf.Min(.174f, speed * support / (2 * dog._step));
            float u = Mathf.Clamp((phase - support) / (1 - support), 0, 1);
            float lift = Mathf.Sin(u * Mathf.Pi);
            float stride = phase < support ? 2 * phase / support - 1 : Mathf.Cos(u * Mathf.Pi);
            var foot = new Vector3(s * .058f, .022f, _front ? -.146f - .067f * bow - .033f * lie : .152f - .106f * sit);
            foot.Z += stride * reach;
            foot = foot.Rotated(Vector3.Up, -.5f * stride * Mathf.Clamp(turn * support / dog._step, -.84f, .84f));
            foot.Y += (.044f + .048f * run) * lift * move;
            var world = root.ToGlobal(foot);
            if (ground)
            {
                // Unload, then replant. Limit the span on a sudden reversal.
                if (phase >= support || move < .08f || _plant.DistanceTo(world) > .17f || rear > 0)
                    _plant = world;
                _swing = Mathf.MoveToward(_swing, phase < support ? move : 0, dt * 24);
                world = world.Lerp(_plant, _swing);
                world.Y = floor(world) + foot.Y;
                foot = root.ToLocal(world);
            }
            foot.Y += jump * (_front ? .095f : .076f);
            foot.Z += jump * (_front ? -.043f : .051f);
            if (_front && rear > 0)
            {
                foot = foot.Lerp(root.ToLocal(target), rear);
                foot.Y += .084f * Mathf.Sin(rear * Mathf.Pi);
            }
            Paw.Position = foot;
            Paw.Rotation = new(_front ? rear * Mathf.Pi / 2 - jump * .45f : -.65f * jump, -.06f * s, 0);

            // Wrist folds backwards; a dog's hock sits behind the knee.
            float fold = _front ? Mathf.Max(lie, bow) : sit;
            var ankle = foot + new Vector3(0, _front ? .040f : .063f, _front ? .012f : .042f)
                .Lerp(_front ? new(0, .006f, .062f) : new(0, .009f, .119f), fold);
            if (_front) ankle = ankle.Lerp(foot + new Vector3(0, -.018f, .055f), rear);
            var half = (ankle - joint) * .5f;
            var bend = half.Cross(Vector3.Right).Normalized() * (_front ? 1 : -1);
            float length = _front ? .098f : .105f;
            float flex = Mathf.Sqrt(Mathf.Max(.0003f, length * length - half.LengthSquared()));
            var knee = joint + half + bend * flex;
            if (fold > 0)
                knee = knee.Lerp(_front ? new(s * .065f, joint.Y - .04f, joint.Z + .071f)
                    : new(s * .083f, .063f, -.015f), fold);
            Link(_upper, knee, joint, .11f);
            Link(_lower, ankle, knee, .11f);
            Link(_heel, foot, ankle, .06f);
        }
    }

    internal Vector3 Foot(int i) => _legs[i].Paw.GlobalPosition;
    internal Vector3 Head => _head.GlobalPosition;

    internal void Pose(float dt, float clock, float speed, float turn, float jump, float sit, float rear,
        Vector3 pawL, Vector3 pawR, float bow, float bark, float tilt, float look, float pitch,
        float lie, float asleep, float fidget, Func<Vector3, float> floor, bool ground)
    {
        float effort = Mathf.Max(speed, Mathf.Abs(turn) * .14f);
        _move = Mathf.MoveToward(_move, Mathf.SmoothStep(.025f, .43f, effort), dt * 8);
        _run = Mathf.MoveToward(_run, Mathf.SmoothStep(2.3f, 4.3f, speed), dt * 6);
        _step = Mathf.Clamp(1.4f + .76f * effort, 1.4f, 4.7f);
        _phase = (_phase + dt * _step * _move) % 1;
        _wag += dt * (6 + _move * 5 + rear * 7 + bow * 8);
        float gait = Mathf.Sin(Mathf.Tau * _phase) * _move, bounce = gait * gait;
        _breath = (_breath + dt * Mathf.Lerp(3.1f, 1.7f, asleep)) % Mathf.Tau;
        float breath = Mathf.Sin(_breath);
        float bob = .003f * breath + .012f * bounce + bark * .012f;
        var hip = new Vector3(.015f * fidget, .249f + bob - sit * .157f, .136f - sit * .04f);
        var shoulder = new Vector3(0, .25f + bob - .13f * bow - .141f * lie, -.135f + .031f * sit);
        hip = hip.Lerp(new(0, .25f, .128f), rear);
        shoulder = shoulder.Lerp(new(0, .498f, .013f), rear);
        var axis = (hip - shoulder).Normalized();
        var x = Vector3.Up.Cross(axis).Normalized();
        var y = axis.Cross(x);
        _body.Transform = new(new Basis(x, y, (hip - shoulder) / .271f), (hip + shoulder) * .5f);
        var head = shoulder + new Vector3(0, .132f + .008f * gait - .065f * bow + .014f * bark, -.086f);
        head = head.Lerp(new(.012f * fidget, .128f + .002f * breath, -.177f), lie);
        head = head.Lerp(new(0, .643f + .002f * breath, -.102f), rear);
        Link(_neck, shoulder, head, .153f);
        _nod = Mathf.Lerp(_nod, pitch + .71f * rear - .39f * bow + .15f * bark - .056f * gait, 1 - Mathf.Exp(-15 * dt));
        _head.Position = head;
        _head.Rotation = new(_nod, look, tilt);
        _jaw.Rotation = new(-.63f * bark - .22f * _run - .06f * rear, 0, 0);
        float blink = Mathf.SmoothStep(.965f, 1, Mathf.Cos(clock * 1.64f + 2.1f));
        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1;
            _eyes[i].Scale = new(1, 1 - .95f * Mathf.Max(blink, asleep), 1);
            _ears[i].Rotation = new(-.37f * _nod - .21f * bounce - .34f * jump - .43f * lie, 0,
                side * (.05f + .25f * Mathf.Abs(gait) + .13f * bark + .24f * jump + .43f * lie) - tilt * .55f);
        }
        for (int i = 0; i < _tail.Length; i++)
        {
            var tail = _tail[i];
            tail.Position = i == 0 ? hip + new Vector3(0, .043f, .041f - .042f * sit) : new(0, 0, .043f);
            float wave = Mathf.Sin(_wag - i * .43f);
            float yaw = wave * (i == 0 ? .61f : .125f);
            tail.Rotation = new(Mathf.Lerp(i == 0 ? -.28f + .08f * gait : -.055f, i == 0 ? .42f : -.1f, sit),
                Mathf.Lerp(yaw, i == 0 ? -1.38f : -.46f, sit), 0);
        }
        for (int i = 0; i < 4; i++)
        {
            var joint = (i < 2 ? shoulder : hip) + Vector3.Right * (i % 2 == 0 ? -.052f : .052f);
            _legs[i].Place(this, joint, dt, speed, turn, rear, i == 0 ? pawL : pawR,
                jump, sit, lie, bow, floor, ground);
        }
        Contact(ground, sit, jump, floor);
    }
}
