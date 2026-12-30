using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu.Crowds;
using Godot;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    /// <summary>Local upper-body layer for the shipped Bip01 street rigs.
    /// Restore the exact input clip on release, before seeking or pooling.</summary>
    private sealed class MarketPose
    {
        private readonly Skeleton3D _rig;
        private readonly Transform3D _space;
        private readonly Dictionary<int, Quaternion> _saved = [];
        private readonly Arm _left, _right;
        private readonly int _back, _neck, _head;
        private float _look, _work, _lift, _elapsed, _greet;
        private int _take;
        private bool _weighing;

        private sealed class Arm(Skeleton3D rig, string prefix, int side)
        {
            public readonly int Side = side;
            public readonly int Collar = rig.FindBone(prefix + "Clavicle"),
                Upper = rig.FindBone(prefix + "UpperArm"), Lower = rig.FindBone(prefix + "Forearm"),
                Wrist = rig.FindBone(prefix + "Hand");
            public readonly int[] Fingers = Array.ConvertAll(new[] { "0", "01", "1", "11", "2", "21", "3", "31", "4", "41" },
                suffix => rig.FindBone(prefix + "Finger" + suffix));
        }

        public MarketPose(CharacterBody3D body, Node3D model)
        {
            _rig = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
            _space = body.GlobalTransform.AffineInverse() * _rig.GlobalTransform;
            _left = new Arm(_rig, "Bip01 L ", -1);
            _right = new Arm(_rig, "Bip01 R ", 1);
            _back = _rig.FindBone("Bip01 Spine1");
            _neck = _rig.FindBone("Bip01 Neck");
            _head = _rig.FindBone("Bip01 Head");
        }

        public void Restore()
        {
            foreach (var (bone, pose) in _saved) _rig.SetBonePoseRotation(bone, pose);
            _saved.Clear();
        }

        private Transform3D Pose(int index) => (_space * _rig.GetBoneGlobalPose(index)).Orthonormalized();

        private void Orient(int index, Basis target, float weight = 1)
        {
            var current = _rig.GetBonePoseRotation(index);
            _saved.TryAdd(index, current);
            var parent = Pose(_rig.GetBoneParent(index));
            var rotation = (parent.Basis.Transposed() * target).Orthonormalized().GetRotationQuaternion();
            _rig.SetBonePoseRotation(index, weight >= 1 ? rotation : current.Slerp(rotation, weight).Normalized());
        }

        // Spine and pelvis own the legs on these rigs. Lean only from Spine1.
        private void Look(float pitch, float yaw, float lean)
        {
            Orient(_back, new Basis(Vector3.Right, -lean) * Pose(_back).Basis);
            var gaze = Basis.FromEuler(new(-pitch * .5f, yaw * .5f, 0));
            Orient(_neck, gaze * Pose(_neck).Basis);
            Orient(_head, gaze * Pose(_head).Basis);
        }

        // Match Traveller's palm socket and two-link reach in metres. Let the
        // collar follow long reaches and preserve the sampled lengths of both bones.
        private void Reach(Arm arm, Vector3 grip, Basis palm, float weight, float close)
        {
            if (weight <= 0) return;
            var target = grip - palm * new Vector3(.066f, .039f, 0);
            var shoulder = Pose(arm.Collar);
            var start = Pose(arm.Upper).Origin;
            var middle = Pose(arm.Lower).Origin;
            float a = start.DistanceTo(middle), b = middle.DistanceTo(Pose(arm.Wrist).Origin);
            float need = start.DistanceTo(target) - a - b;
            if (need > -.045f)
            {
                var swing = new Quaternion(shoulder.Origin.DirectionTo(start), shoulder.Origin.DirectionTo(target));
                Orient(arm.Collar, new Basis(swing) * shoulder.Basis, weight * Mathf.SmoothStep(-.045f, .095f, need));
                start = Pose(arm.Upper).Origin;
            }
            var direction = start.DirectionTo(target);
            float distance = Mathf.Clamp(start.DistanceTo(target), Mathf.Abs(a - b) + .001f, a + b - .001f);
            var pole = new Vector3(arm.Side * .58f, -.75f, .61f).Slide(direction).Normalized();
            float along = (a * a + distance * distance - b * b) / (2 * distance);
            var elbow = direction * along + pole * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            var normal = direction.Cross(pole);
            Basis Frame(Vector3 x) => new(x, normal.Cross(x), normal);
            Orient(arm.Upper, Frame(elbow.Normalized()), weight);
            Orient(arm.Lower, Frame((direction * distance - elbow).Normalized()), weight);
            Orient(arm.Wrist, palm, weight);
            if (close <= 0) return;
            for (int i = 0; i < arm.Fingers.Length; i++)
            {
                int finger = arm.Fingers[i];
                if (finger < 0) continue;
                float curl = i < 2 ? .54f : i % 2 == 0 ? .51f : 1.12f;
                Orient(finger, new Basis(palm.Z, close * weight * curl) * Pose(finger).Basis);
            }
        }

        public static MeshInstance3D Broom(CharacterBody3D body)
        {
            var brush = new Model();
            brush.Box(0, .79f, 0, .031f, 1.34f, .031f, new Color("976332"));
            brush.Box(0, .151f, 0, .071f, .045f, .07f, new Color("8d3021"));
            for (int i = -7; i <= 7; i++)
                brush.Box(i * .008f, .077f, 0, .015f, .154f, .052f,
                    i % 2 == 0 ? new Color("bb9358") : new Color("d2ad63"), roll: i * .061f);
            return Model.Part(body, brush.Done(), Vector3.Zero);
        }

        public void Sweep(MeshInstance3D tool, float clock, bool working, RoadGrade grade,
            CharacterBody3D body, float dt)
        {
            // Wide draw, short flick, gather. A quiet upright hold separates bouts.
            float t = clock % 9.6f;
            int take = Math.Min(2, (int)(t / 1.85f));
            float beat = t - take * 1.85f;
            float arc = Mathf.SmoothStep(.13f, 1.25f, beat) - Mathf.SmoothStep(1.28f, 1.85f, beat);
            float lift = Mathf.SmoothStep(1.24f, 1.49f, beat) - Mathf.SmoothStep(1.53f, 1.85f, beat);
            _work = Mathf.MoveToward(_work, working && t < 5.55f ? 1 : 0, dt * 2.3f);
            float width = take switch { 0 => .72f, 1 => .41f, _ => .55f };
            float draw = take switch { 0 => .1f, 1 => .04f, _ => .235f };
            var foot = new Vector3(.36f, 0, -.26f).Lerp(
                new(.34f - arc * width, 0, -.68f + arc * draw), _work);
            var axis = foot.DirectionTo(new(.12f, 1.3f, -.27f));
            var basis = new Basis(new Quaternion(Vector3.Up, axis));
            var ground = body.ToGlobal(foot);
            foot.Y = grade.Height(ground) - body.GlobalPosition.Y + lift * _work * .085f +
                Mathf.Abs(basis.X.Y) * .104f + Mathf.Abs(basis.Z.Y) * .026f;
            tool.Transform = new(basis, foot);
            Look(.23f * _work, -.27f * foot.X, .13f * _work);
            var forward = Vector3.Forward.Slide(axis).Normalized();
            var grip = new Basis(forward, axis.Cross(forward), axis);
            Reach(_right, foot + axis * 1.29f, grip, 1, 1);
            Reach(_left, foot + axis * .984f, new Basis(forward, -grip.Y, -axis), _work, 1);
        }

        public void Serve(FruitTray tray, CharacterBody3D body, float order, bool open, float dt)
        {
            // Check a sample while setting out fruit. For a sale bring the fruit
            // to the pan, wait for the needle, then return it before settlement.
            if (!_weighing && order > 0) { _elapsed = 0; _take++; }
            _weighing = order > 0;
            _elapsed += dt;
            float period = _weighing ? 3.2f : 15;
            float t = _elapsed % period;
            float pose = open ? Mathf.SmoothStep(0, .64f, t) - Mathf.SmoothStep(2.49f, 3.11f, t) : 0;
            float pass = Mathf.SmoothStep(.7f, 1.43f, t) - Mathf.SmoothStep(1.78f, 2.46f, t);
            _lift = Mathf.MoveToward(_lift, open ? pass : 0, dt * 2.3f);
            _work = Mathf.MoveToward(_work, pose, dt * 2.7f);
            var item = body.ToLocal(tray.Weigh(_lift));
            _look = Mathf.MoveToward(_look, _weighing ? 1 : 0, dt * 2);
            // Follow the load, check the dial, glance at the waiting buyer.
            float glance = (_take % 3) switch { 0 => .15f, 1 => -.13f, _ => .04f };
            Look(.18f * _work, _work * (.3f - _lift * .43f + glance) - .59f * _look * (1 - _work), .42f * _work);
            var palm = new Basis(Vector3.Right, -.75f) * new Basis(Vector3.Forward, Vector3.Down, Vector3.Left);
            Reach(_left, item + Vector3.Up * .031f, palm, _work, .57f);
        }

        // Leave the sample in its pan until the release finishes. A price
        // gesture needs a clear beat before the next scheduled lift.
        public bool BetweenSamples => !_weighing && _work <= .001f && _elapsed % 15 is > 3.25f and < 13;

        private SalesBeat _quote;
        private float _sinceQuote, _reply;
        private bool _asked, _released;

        // Mira faces -Z in this rig. The left grip and the weighing clock
        // belong to Serve. Only her free hand answers a question about price.
        public void Quote(VendorManner seller, bool asked, bool free, float dt)
        {
            if (asked && !_asked)
            {
                _released = !free || !BetweenSamples;
                if (!_released) _quote = seller.Reply();
                _sinceQuote = 0;
            }
            _asked = asked;
            _released |= !free || !asked || _weighing;
            if (_released && _reply <= 0) return;
            _sinceQuote += dt * seller.Rate;
            float t = _sinceQuote;
            float up = Mathf.SmoothStep(.16f, .7f, t) - Mathf.SmoothStep(1.05f, 1.72f, t);
            _reply = Mathf.MoveToward(_reply, _released ? 0 : up * (1 - _work), dt * 3);
            if (_reply <= 0) return;
            float beat = Mathf.SmoothStep(.58f, .93f, t);
            var target = _quote switch
            {
                SalesBeat.Mark => new Vector3(.18f, 1.23f - .09f * beat, -.28f),
                SalesBeat.Detail => new Vector3(.19f, 1.11f, -.28f - .09f * beat),
                SalesBeat.DrawIn => new Vector3(.17f, 1.16f, -.34f + .13f * beat),
                SalesBeat.Settle => new Vector3(.22f, 1.17f - .08f * beat, -.27f),
                // Trace a span back towards the centre without moving the tray hand.
                SalesBeat.Width => new Vector3(.305f - .17f * beat, 1.185f, -.27f),
                SalesBeat.Sweep => new Vector3(.14f + .13f * beat, 1.12f, -.31f),
                _ => throw new InvalidOperationException()
            };
            var normal = _quote is SalesBeat.DrawIn or SalesBeat.Mark or SalesBeat.Width ? Vector3.Left : Vector3.Down;
            Reach(_right, target, Asan.Script.Grip(Vector3.Forward, normal), _reply * seller.Energy, .19f);
        }

        public void Explain(float chat, float clock, float dt)
        {
            if (chat > 0 && _greet <= 0) { _take++; _elapsed = 0; }
            _elapsed += dt;
            _greet = chat;
            float t = _elapsed;
            _work = Mathf.MoveToward(_work, chat > 0 ? 1 : 0, dt * 3);
            float beat = (Mathf.SmoothStep(.15f, .76f, t) - Mathf.SmoothStep(1.58f, 2.3f, t)) * _work;
            int take = _take % 3;
            float nod = Mathf.Sin(4.5f * t) * (1 - Mathf.SmoothStep(.32f, 1.5f, t));
            Look(.12f * nod * _work, -.3f * beat, .05f * _work);
            float height = take switch { 0 => 1.27f, 1 => 1.42f, _ => 1.14f };
            float side = take == 1 ? .35f : .23f + .11f * Mathf.Sin(clock * 2);
            Reach(_right, new(side, height, -.37f), new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), beat, .11f);
        }

        public void Compare(int id, float chat, float dt)
        {
            if (chat > 0 && _greet <= 0) { _take++; _elapsed = 0; }
            _greet = chat;
            _elapsed += dt;
            // Tilt the palm to ask, indicate the higher shelf or draw the
            // hand back towards the chest. Let it settle before walking.
            int take = (id + _take) % 3;
            float t = _elapsed * (1 + .07f * (id % 4));
            float beat = Mathf.SmoothStep(.07f,.65f,t) - Mathf.SmoothStep(1.38f,2.1f,t);
            _work = Mathf.MoveToward(_work, chat > .5f ? beat : 0, dt * 2.4f);
            float turn = Mathf.SmoothStep(.55f,1.22f,t);
            var target = take switch
            {
                0 => new Vector3(.17f + .13f * turn,1.1f,-.37f),
                1 => new Vector3(.25f,1.28f + .15f * turn,-.38f),
                _ => new Vector3(.13f,1.22f,-.39f + .16f * turn)
            };
            var palm = new Basis(Vector3.Right,take == 0 ? -.38f * turn : .21f)
                * new Basis(Vector3.Forward,Vector3.Up,Vector3.Right);
            Reach(_right,target,palm,_work,take == 2 ? .54f : .16f);
        }
    }
}
