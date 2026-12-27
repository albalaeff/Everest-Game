using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static Everest.Core.Kathmandu.Animals.Turns;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>Where a foot is wanted this moment, from the point on the ground below the animal, and how it is held.</summary>
internal struct Tread
{
    internal Vector3 At;
    /// <summary>Toes up; the cannon forward, by so much or to so much; folded, as in the air; stood on (0) or held (1); the
    /// knee out; toes out.</summary>
    internal float Toes, Lean, Firm, Fold, Held, Out, Splay;
}

/// <summary>What swings after the rest of it by its own weight.</summary>
internal sealed class Loose
{
    internal readonly float[] TailUp = new float[7], TailSide = new float[7], EarBack = new float[2], EarOut = new float[2], EarTip = new float[2];
    internal Vector3 Belly, Throat;
    internal float GazeSide, GazeUp;
    /// <summary>How far the tail is let go of and falls as it will.</summary>
    internal float Limp;
    /// <summary>How far it has let itself down on to the road.</summary>
    internal float Rests;
}

/// <summary>Puts every bone of an animal where a pose and its four feet want it. All in the animal's own space, at the model's size.</summary>
internal sealed class Rig
{
    private readonly Breed _breed;
    private readonly Anatomy _shape;
    private readonly Looks _looks;
    private readonly float[] _long = new float[Anatomy.Joints];
    private readonly Vector3[] _span = new Vector3[Anatomy.Joints];
    private readonly Vector3[] _thick = new Vector3[Anatomy.Joints];
    /// <summary>How much lower the trunk is than the model's, on shorter legs.</summary>
    internal readonly float Low;

    internal readonly Frame[] Bones = new Frame[Anatomy.Joints];
    /// <summary>Which way the neck and head call straight ahead: the chest's heading and roll, without its pitch.</summary>
    internal Quaternion Ahead { get; private set; } = Quaternion.Identity;
    /// <summary>How far each foot was left from where it was wanted.</summary>
    internal readonly float[] Missed = new float[4];

    internal Rig(Breed breed, Looks looks)
    {
        (_breed, _shape, _looks) = (breed, breed.Shape, looks);
        for (int i = 0; i < Anatomy.Joints; i++)
        {
            string name = ((Joint)i).ToString().TrimEnd('R', 'L');
            bool leg = name is "UpperArm" or "LowerArm" or "Hand" or "Finger" or "Thigh" or "Shin" or "Foot" or "Toe" or "Elbow" or "Wrist" or "Knee" or "Hock", trunk = i <= (int)Joint.Throat || name == "Scapula";
            bool head = name is "Head" or "Jaw" or "Tongue1" or "Tongue2" or "Eye" or "LidUp" or "LidLow" or "Lip" or "Ear1" or "Ear2" or "Ear3" or "Horn";
            bool neck = name.StartsWith("Neck", StringComparison.Ordinal), paw = name is "Finger" or "Toe";
            float by = leg ? looks.Legs : head ? looks.Skull : neck ? 1 - .16f * looks.Young : 1;
            float stout = trunk ? looks.Girth : leg ? .5f + .5f * looks.Girth + (paw ? .26f : .12f) * looks.Young : neck ? 1 + .22f * looks.Young : 1;
            // A dog's muzzle points ahead, a cow's ahead and down.
            var face = head ? Vector3.One + looks.Young * (breed.Cow ? new Vector3(.05f, -.09f, -.07f) : new Vector3(.08f, .05f, -.22f)) : Vector3.One;
            _long[i] = by;
            _span[i] = by * face;
            _thick[i] = new Vector3(by * stout, by * (trunk ? .7f + .3f * stout : 1), by * (leg || neck ? stout : 1)) * face;
        }
        _thick[(int)Joint.HornR] = _thick[(int)Joint.HornL] = new Vector3(.45f + .55f * looks.Horns, looks.Horns, .45f + .55f * looks.Horns) * (looks.Horns > 0 ? looks.Skull : 0);
        Low = (1 - looks.Legs) * (_shape[Joint.ThighR].Y + _shape[Joint.UpperArmR].Y) / 2;
    }

    private Vector3 Bind(Joint j) => _shape.Bind[(int)j];
    internal ref Frame this[Joint j] => ref Bones[(int)j];
    private Vector3 Off(Joint child, Joint parent) => (Bind(child) - Bind(parent)) * _span[(int)parent];
    /// <summary>Where something in the model has come to that a bone carries.</summary>
    internal Vector3 Skin(Joint bone, Vector3 model) => this[bone].Point((model - Bind(bone)) * _thick[(int)bone]);

    private void Follow(Joint child, Joint parent, Quaternion turn) => this[child] = new(turn, this[parent].Point(Off(child, parent)));
    private void Hang(Joint child, Joint parent, Quaternion own) => this[child] = this[parent] * new Frame(own, Off(child, parent));

    /// <param name="p">What it does.</param>
    /// <param name="treads">Its feet.</param>
    /// <param name="hips">How much higher the ground is under the hips than under its middle. chest: under the chest.</param>
    /// <param name="nose">Something its nose is at, and how much so.</param>
    internal void Solve(ref Pose p, ReadOnlySpan<Tread> treads, float hips, float chest, Vector3 nose, float at, Loose loose, float breath)
    {
        // On its feet nothing but them comes near the ground. Lying down, turning over or getting up it lies on it, not in it:
        // a little of its weight presses it flat. Once it rests, nor over it, whatever its build.
        bool low = p.Rump + p.Breast > (_breed.Cow ? .5f : .25f);
        float rests = loose.Rests, flat = _breed.Cow ? .028f : .012f, rump = p.Rump, breast = p.Breast;
        if (!low) (_rumpDown, _breastDown) = (0, 0);
        for (int again = 0; ; again++)
        {
            float hind = _rumpDown > 0 ? _rumpDown * rests : _rumpDown, fore = _breastDown > 0 ? _breastDown * rests : _breastDown;
            (p.Rump, p.Breast) = (rump + hind, breast + fore);
            Trunk(ref p, hips, chest);
            Neck(ref p);
            if (at > .001f) Reach(nose, at);
            Rest(ref p, loose, breath, hips);
            for (int leg = 0; leg < 4; leg++) Limb(leg, treads[leg], ref p, leg < 2 ? chest : hips);
            if (!low) return;
            float under = 9, before = 9;
            foreach (var (bone, skin) in _breed.Sides)
            {
                bool behind = skin.Z > (_breed.Cow ? .24f : 0);
                // A cow's paunch and udder spread under her.
                float y = Skin(bone, skin).Y + (_breed.Cow && behind && bone is (Joint.Udder or Joint.Belly) ? .085f : flat);
                if (behind) under = Math.Min(under, y - hips);
                else before = Math.Min(before, y - chest);
            }
            // However a dog's thigh is turned, so much of it is round the hip.
            if (!_breed.Cow) under = Math.Min(under, Math.Min(this[Joint.ThighR].At.Y, this[Joint.ThighL].At.Y) - .045f * _looks.Girth + flat - hips);
            // The trunk tips as one end goes down, and more comes with it.
            (_rumpDown, _breastDown) = (hind + .4f * under, fore + .4f * before);
            float off = MathF.Abs((_rumpDown > 0 ? _rumpDown * rests : _rumpDown) - hind) + MathF.Abs((_breastDown > 0 ? _breastDown * rests : _breastDown) - fore);
            if (again == 5 || off < .004f) return;
        }
    }

    // How much lower it lies than the pose has it, behind and in front.
    private float _rumpDown, _breastDown;

    private void Trunk(ref Pose p, float hips, float chest)
    {
        Vector3 h0 = Bind(Joint.Hips), c0 = Bind(Joint.Chest), span = c0 - h0;
        // Sat down its rump is on the road, however long its legs.
        float sat = _breed.Cow ? 0 : Math.Clamp(p.Rump / .35f, 0, 1);
        var at = h0 + new Vector3(p.Aside, hips - p.Rump - Low * (1 - sat), p.Aft);
        float want = c0.Y - p.Breast - Low * (1 - .6f * sat) + chest - at.Y, reach = new Vector2(span.Y, span.Z).Length();
        float pitch = MathF.Asin(Math.Clamp(want / reach, -.97f, .97f)) - MathF.Atan2(span.Y, -span.Z);
        for (int i = 0; ; i++)
        {
            this[Joint.Hips] = new(Of(pitch, p.Turn, p.Roll) * Pitch(p.Tuck + p.Arch * .5f) * Yaw(-p.Bend * .5f), at);
            Hang(Joint.Loin1, Joint.Hips, Of(-p.Arch * .30f - p.Tuck * .4f, p.Bend * .24f, p.Twist * .2f));
            Hang(Joint.Loin2, Joint.Loin1, Of(-p.Arch * .30f - p.Tuck * .3f, p.Bend * .27f, p.Twist * .25f));
            Hang(Joint.Back, Joint.Loin2, Of(-p.Arch * .25f - p.Tuck * .3f, p.Bend * .27f, p.Twist * .3f));
            Hang(Joint.Chest, Joint.Back, Of(-p.Arch * .15f, p.Bend * .22f, p.Twist * .25f));
            if (i == 2) break;
            pitch += Math.Clamp((want + at.Y - this[Joint.Chest].At.Y) / (reach * Math.Max(.35f, MathF.Cos(pitch))), -.4f, .4f);
        }
    }

    private void Neck(ref Pose p)
    {
        var c = this[Joint.Chest];
        float yaw = MathF.Atan2(-c.Z.X, c.Z.Z), roll = MathF.Asin(Math.Clamp(-c.X.Y, -1, 1));
        if (c.Y.Y < 0) roll = MathF.Sign(roll) * MathF.PI - roll;
        var q = Ahead = Yaw(yaw) * Roll(roll);
        var own = Quaternion.CreateFromRotationMatrix(Matrix(c));
        Follow(Joint.Neck1, Joint.Chest, Quaternion.Slerp(own, q * Of(p.Neck * .7f, p.NeckTurn * .3f, p.NeckRoll * .25f), .55f));
        Follow(Joint.Neck2, Joint.Neck1, q * Of(p.Neck, p.NeckTurn * .55f, p.NeckRoll * .5f));
        Follow(Joint.Neck3, Joint.Neck2, q * Of(p.Neck + p.Crest * .5f, p.NeckTurn * .8f, p.NeckRoll * .75f));
        Follow(Joint.Neck4, Joint.Neck3, q * Of(p.Neck + p.Crest, p.NeckTurn, p.NeckRoll));
        Follow(Joint.Head, Joint.Neck4, q * Of(p.Head, p.NeckTurn + p.HeadTurn, p.NeckRoll + p.HeadRoll));
    }

    private static Matrix4x4 Matrix(Frame f) => new(f.X.X, f.X.Y, f.X.Z, 0, f.Y.X, f.Y.Y, f.Y.Z, 0, f.Z.X, f.Z.Y, f.Z.Z, 0, 0, 0, 0, 1);

    private static readonly Joint[] Nape = [Joint.Neck1, Joint.Neck2, Joint.Neck3, Joint.Neck4, Joint.Head];

    // The neck follows the nose to where it is wanted, the head turned as it was.
    private void Reach(Vector3 nose, float at)
    {
        Span<Vector3> was = stackalloc Vector3[5], now = stackalloc Vector3[5];
        Span<float> gaps = stackalloc float[4];
        for (int i = 0; i < 5; i++) was[i] = now[i] = this[Nape[i]].At;
        for (int i = 0; i < 4; i++) gaps[i] = Vector3.Distance(was[i], was[i + 1]);
        var goal = now[4] + (nose - Skin(Joint.Head, _breed.Nose)) * at;
        for (int pass = 0; pass < 10; pass++)
        {
            now[4] = goal;
            for (int i = 3; i > 0; i--) now[i] = now[i + 1] + Vector3.Normalize(now[i] - now[i + 1]) * gaps[i];
            for (int i = 1; i < 5; i++) now[i] = now[i - 1] + Vector3.Normalize(now[i] - now[i - 1]) * gaps[i - 1];
        }
        for (int i = 0; i < 4; i++)
        {
            var f = this[Nape[i]];
            var turn = Between(was[i + 1] - was[i], now[i + 1] - now[i]);
            this[Nape[i]] = new(turn.On(f.X), turn.On(f.Y), turn.On(f.Z), now[i]);
        }
        this[Joint.Head] = this[Joint.Head] with { At = now[4] };
    }

    // The face, the tail, the belly.
    private void Rest(ref Pose p, Loose loose, float breath, float floor)
    {
        Hang(Joint.Belly, Joint.Loin2, Quaternion.Identity);
        Hang(Joint.Udder, _breed.Cow ? Joint.Loin1 : Joint.Belly, Quaternion.Identity);
        Hang(Joint.Throat, Joint.Chest, Quaternion.Identity);
        this[Joint.Belly] = this[Joint.Belly] with { At = this[Joint.Belly].At + loose.Belly };
        this[Joint.Udder] = this[Joint.Udder] with { At = this[Joint.Udder].At + loose.Belly * 1.3f };
        this[Joint.Throat] = this[Joint.Throat] with { At = this[Joint.Throat].At + loose.Throat };
        float full = breath * p.Breath;
        _thick[(int)Joint.Belly] = new Vector3(1 + full * 1.5f, 1 + full, 1) * new Vector3(_looks.Girth, .7f + .3f * _looks.Girth, 1);
        _thick[(int)Joint.Chest] = new Vector3(1 + full * .9f, 1 + full * .5f, 1) * new Vector3(_looks.Girth, .7f + .3f * _looks.Girth, 1);
        _thick[(int)Joint.Back] = _thick[(int)Joint.Chest];
        _thick[(int)Joint.Udder] = new(_looks.Udder);

        Hang(Joint.Jaw, Joint.Head, Yaw(p.Grind) * Pitch(-p.Jaw));
        // Out between the lips and down over the teeth, or up to the nose. A cow's comes out by a hand's breadth, along its long face.
        float t = p.Tongue;
        var out_ = _breed.Cow ? new Vector3(0, -.079f, -.073f) : new Vector3(0, .004f, -.026f);
        Hang(Joint.Tongue1, Joint.Jaw, Pitch(.10f * t + .55f * p.Lick));
        this[Joint.Tongue1] = this[Joint.Tongue1] with { At = this[Joint.Tongue1].Point(out_ * t * _looks.Skull) };
        Hang(Joint.Tongue2, Joint.Tongue1, Pitch(-.75f * t * (1 - p.Lick) + 1.5f * p.Lick));
        _thick[(int)Joint.Tongue2] = new Vector3(1 + .15f * t, 1, 1 + (_breed.Cow ? .3f : .9f) * t) * _looks.Skull;
        for (int side = 0; side < 2; side++)
        {
            float s = side == 0 ? 1 : -1;
            Joint On(Joint right) => Anatomy.On(right, side);
            var hinge = _breed.Hinge * new Vector3(1, s, s);
            Hang(On(Joint.EyeR), Joint.Head, Of(loose.GazeUp, loose.GazeSide, 0));
            float shut = p.Lids + (1 - Math.Clamp(p.Lids, 0, 1)) * Math.Clamp(-loose.GazeUp * .6f, -.12f, .3f);
            Hang(On(Joint.LidUpR), Joint.Head, Quaternion.CreateFromAxisAngle(hinge, -_breed.LidUp * shut));
            Hang(On(Joint.LidLowR), Joint.Head, Quaternion.CreateFromAxisAngle(hinge, _breed.LidLow * Math.Max(0, p.Lids)));
            Hang(On(Joint.LipR), Joint.Head, Quaternion.Identity);
            this[On(Joint.LipR)] = this[On(Joint.LipR)] with { At = this[On(Joint.LipR)].Point(new Vector3(s * .002f, .009f, .004f) * p.Lips) };
            Hang(On(Joint.HornR), Joint.Head, Of(0, s * _looks.Spread * -.3f, -s * _looks.Spread));
            if (_breed.Cow)
            {
                // It stands out sideways and swings about its root: back is about the upright, down is a roll.
                Hang(On(Joint.Ear1R), Joint.Head, Yaw(s * loose.EarBack[side]) * Roll(s * loose.EarOut[side]));
                Hang(On(Joint.Ear2R), On(Joint.Ear1R), Yaw(s * loose.EarBack[side] * .25f) * Roll(s * loose.EarTip[side]));
                Hang(On(Joint.Ear3R), On(Joint.Ear2R), Yaw(s * loose.EarBack[side] * .15f) * Roll(s * loose.EarTip[side]));
            }
            else
            {
                Hang(On(Joint.Ear1R), Joint.Head, Roll(s * loose.EarOut[side]) * Pitch(loose.EarBack[side]) * Yaw(s * (.35f * loose.EarOut[side] + .5f * Math.Max(0, loose.EarBack[side]))));
                Hang(On(Joint.Ear2R), On(Joint.Ear1R), Pitch(-loose.EarTip[side] * .55f));
                Hang(On(Joint.Ear3R), On(Joint.Ear2R), Pitch(-loose.EarTip[side]));
            }
        }
        var on = Joint.Hips;
        for (int i = 0; i < 7; i++)
        {
            Hang(Joint.Tail1 + i, on, _breed.Cow ? Roll(-loose.TailSide[i]) * Pitch(-loose.TailUp[i]) : Yaw(-loose.TailSide[i]) * Pitch(-loose.TailUp[i]));
            on = Joint.Tail1 + i;
            // It lies on the ground and not in it.
            ref var tail = ref this[on];
            var way = tail.Turn(i < 6 ? Off(on + 1, on) : Off(on, on - 1));
            float far = way.Length(), room = floor + (_breed.Cow ? .035f : .020f) - tail.At.Y;
            float limp = loose.Limp * .75f * far, rise = Math.Clamp(Math.Max(room, way.Y - limp) / far, -.98f, .85f);
            if (way.Y >= room && limp < .001f) continue;
            var level = new Vector2(way.X, way.Z);
            level = level.Length() < .02f * far ? new(0, 1) : Vector2.Normalize(level);
            level *= MathF.Sqrt(1 - rise * rise);
            var turn = Between(way, new(level.X, rise, level.Y));
            tail = new(turn.On(tail.X), turn.On(tail.Y), turn.On(tail.Z), tail.At);
        }
    }

    // One leg between its joint on the trunk and the ground: the foot is where it is wanted, the cannon leans as such
    // legs do, and the two long bones above it do the rest.
    private void Limb(int leg, Tread t, ref Pose p, float ground)
    {
        bool fore = leg < 2;
        int side = leg % 2;
        float s = side == 0 ? 1 : -1;
        Joint On(Joint right) => Anatomy.On(right, side);
        Joint top = On(fore ? Joint.UpperArmR : Joint.ThighR), mid = On(fore ? Joint.LowerArmR : Joint.ShinR), low = On(fore ? Joint.HandR : Joint.FootR), toe = On(fore ? Joint.FingerR : Joint.ToeR);
        float upper = Vector3.Distance(Bind(top), Bind(mid)) * _long[(int)top], lower = Vector3.Distance(Bind(mid), Bind(low)) * _long[(int)mid], cannon = Vector3.Distance(Bind(low), Bind(toe)) * _long[(int)low];
        // Lying on its side the leg works in the plane the trunk has turned to.
        var plane = Roll(p.Roll * t.Held);
        var back = Quaternion.Conjugate(plane);
        var pad = fore ? _breed.ForePad : _breed.HindPad;
        if (side == 1) pad.X = -pad.X;
        var foot = plane * Of(t.Toes, s * t.Splay, 0);
        var joint = t.At + foot.On((Bind(toe) - pad) * _long[(int)toe]);
        var trunk = this[fore ? Joint.Chest : Joint.Hips];

        Vector3 root;
        if (fore)
        {
            // The shoulder blade swings with the leg and lets it reach further.
            var blade = On(Joint.ScapulaR);
            var hung = Off(blade, Joint.Chest);
            var free = trunk.Point(hung + Off(top, blade));
            float now = Along(back.On(free - joint)), rest = Along(Bind(top) - Bind(toe));
            float swing = Math.Clamp(rest - now, -.7f, .8f) * (_breed.Cow ? .28f : .38f) * (1 - .6f * t.Held);
            var at = trunk.Point(hung);
            float short_ = 1 - Vector3.Distance(free, joint) / (Vector3.Distance(Bind(top), Bind(toe)) * _long[(int)top]);
            at += trunk.Y * (Math.Clamp(short_, 0, .5f) * .05f * (_breed.Cow ? 2.2f : 1) * (1 - t.Held));
            var turned = trunk * new Frame(Pitch(swing), Vector3.Zero);
            this[blade] = turned with { At = at };
            root = this[blade].Point(Off(top, blade));
        }
        else root = trunk.Point(Off(top, Joint.Hips));

        // In the leg's own plane.
        Vector3 r = back.On(root), m = back.On(joint), line = r - m;
        float lean = Along(line), full = Vector3.Distance(Bind(top), Bind(toe)) * _long[(int)top], shut = 1 - line.Length() / full;
        float angle;
        if (fore)
        {
            float rest = Along(Bind(low) - Bind(toe)), stood = Along(Bind(top) - Bind(toe));
            angle = rest + .72f * (lean - stood) + 1.5f * t.Fold;
        }
        else
        {
            float rest = _breed.Cow ? Along(Bind(low) - Bind(toe)) : -.13f, stood = _breed.Cow ? Along(Bind(top) - Bind(toe)) : .20f;
            angle = rest + .85f * (lean - stood) - (_breed.Cow ? 1.5f : 1.9f) * Math.Max(-.1f, shut - (_breed.Cow ? .02f : .075f)) - .25f * t.Fold;
        }
        angle = angle * (1 - t.Firm) + t.Lean;
        // Folded right up, the cannon comes down on the road and not into it.
        float laid = MathF.Acos(Math.Clamp((ground + (_breed.Cow ? .07f : .025f) - joint.Y) / cannon, -1, 1));
        angle = Math.Clamp(angle, -laid, laid);
        float across = line.X / Math.Max(line.Length(), .05f) * .8f * (1 - t.Firm);
        var ankle = m + Vector3.Normalize(new(across, MathF.Cos(angle), -MathF.Sin(angle))) * cannon;

        float most = (upper + lower) * .994f, least = MathF.Abs(upper - lower) * 1.05f + .01f;
        float folded = 0;
        if (!fore && !_breed.Cow && MathF.Abs(p.Roll) < .8f)
        {
            // Its foot flat behind it, sitting or lying, a dog has its hocks behind its hips, whatever its build: the shin is longer than the thigh,
            // and folded up beside a hock further forward or out the knee would go back or into the belly.
            folded = t.Firm * Ease.Step(upper, upper * .6f, r.Y - ankle.Y) * Ease.Step(.5f, .9f, -MathF.Sin(angle)) * Ease.Step(.8f, .4f, MathF.Abs(p.Roll));
            var behind = ankle - r;
            behind.Z = Math.Max(behind.Z, least * .8f);
            behind.X = s * Math.Min(s * behind.X, behind.Z * .35f);
            var by = (r + behind - ankle) * folded;
            m += by;
            ankle += by;
        }
        // Within reach, by leaning the cannon further.
        for (int i = 0; i < 6; i++)
        {
            float d = Vector3.Distance(ankle, r), want = Math.Clamp(d, least, most);
            if (MathF.Abs(d - want) < 1e-5f) break;
            ankle = m + Vector3.Normalize(r + (ankle - r) * (want / Math.Max(d, 1e-4f)) - m) * cannon;
        }
        float span = Vector3.Distance(ankle, r);
        if (fore && span > most)
        {
            // The shoulder blade slides down after it.
            var by = (ankle - r) * (Math.Min(span - most, _breed.Cow ? .06f : .035f) / span);
            r += by;
            var blade = On(Joint.ScapulaR);
            this[blade] = this[blade] with { At = this[blade].At + plane.On(by) };
            span = Vector3.Distance(ankle, r);
        }
        // A foot it still cannot reach comes along: the leg keeps its length.
        float held = Math.Clamp(span, least, most);
        Missed[leg] = MathF.Abs(span - held);
        if (span != held)
        {
            var to = r + (ankle - r) * (held / span);
            m += to - ankle;
            ankle = to;
        }
        // Elbows point back, stifles forward, folded up beside it also up, and either out as far as it is asked.
        var bend = fore ? new Vector3(s * (.10f + t.Out), -.12f, 1) : new Vector3(s * (.16f + t.Out), .15f + .35f * folded, -1);
        var reach = ankle - r;
        float far = Math.Clamp(reach.Length(), least, most), along = (upper * upper - lower * lower + far * far) / (2 * far);
        var dir = Vector3.Normalize(reach);
        var off = Vector3.Normalize(bend - dir * Vector3.Dot(bend, dir));
        float wide = MathF.Sqrt(Math.Max(0, upper * upper - along * along));

        root = plane.On(r);
        ankle = plane.On(ankle);
        joint = plane.On(m);
        (dir, off) = (plane.On(dir), plane.On(off));
        // Turned aside where the ground is in its way.
        var round = Vector3.Cross(dir, off);
        var elbow = root + dir * along;
        float rises = MathF.Sqrt(off.Y * off.Y + round.Y * round.Y) * wide, clear = ground + (_breed.Cow ? .055f : .024f) * _looks.Girth - elbow.Y;
        if (off.Y * wide < clear && rises > 1e-4f)
        {
            float top_ = MathF.Atan2(round.Y, off.Y), open = MathF.Acos(Math.Clamp(clear / rises, -1, 1));
            var (sin, cos) = MathF.SinCos(top_ - MathF.CopySign(open, top_));
            off = off * cos + round * sin;
        }
        var knee = elbow + off * wide;
        // The leg's hinges stay square to the plane it bends in.
        var square = Vector3.Cross(knee - root, ankle - knee);
        var across_ = trunk.X;
        if (square.LengthSquared() > 1e-9f)
        {
            square = Vector3.Normalize(square) * (fore ? -1 : 1);
            if (Vector3.Dot(square, across_) < 0) square = -square;
            across_ = Vector3.Normalize(Vector3.Lerp(across_, square, .75f));
        }
        this[top] = Set(top, mid, root, knee, across_);
        this[mid] = Set(mid, low, knee, ankle, across_);
        this[low] = Set(low, toe, ankle, joint, Vector3.Lerp(across_, foot.On(Vector3.UnitX), .5f));
        this[toe] = new(foot, joint);
        this[On(fore ? Joint.ElbowR : Joint.KneeR)] = Half(this[top], this[mid]);
        this[On(fore ? Joint.WristR : Joint.HockR)] = Half(this[mid], this[low]);
    }

    // In the joint between two bones, turned from the one half as far as the other.
    private static Frame Half(Frame upper, Frame lower)
    {
        static Quaternion Turned(Frame f) => Quaternion.CreateFromRotationMatrix(new(f.X.X, f.X.Y, f.X.Z, 0, f.Y.X, f.Y.Y, f.Y.Z, 0, f.Z.X, f.Z.Y, f.Z.Z, 0, 0, 0, 0, 1));
        return new(Quaternion.Slerp(Turned(upper), Turned(lower), .5f), lower.At);
    }

    // How far a way that points up leans to the front.
    private static float Along(Vector3 way) => MathF.Atan2(-way.Z, way.Y);

    // A bone from one joint to the next, turned from how it is at rest.
    private Frame Set(Joint bone, Joint next, Vector3 from, Vector3 to, Vector3 across)
    {
        static Frame Axes(Vector3 way, Vector3 x)
        {
            var y = Vector3.Normalize(way);
            x = Vector3.Normalize(x - y * Vector3.Dot(x, y));
            return new(x, y, Vector3.Cross(x, y), Vector3.Zero);
        }
        var turned = Axes(to - from, across) * Axes(Bind(next) - Bind(bone), Vector3.UnitX).Inverse();
        return turned with { At = from };
    }

    /// <summary>Every bone as twelve numbers, row by row, from the model to the world.</summary>
    internal void Write(Span<float> rows, Frame root, float size)
    {
        for (int i = 0; i < Anatomy.Joints; i++)
        {
            var f = Bones[i];
            var (k, b) = (_thick[i] * size, _shape.Bind[i]);
            Vector3 x = root.Turn(f.X) * k.X, y = root.Turn(f.Y) * k.Y, z = root.Turn(f.Z) * k.Z, t = root.Point(f.At * size) - x * b.X - y * b.Y - z * b.Z;
            var r = rows.Slice(i * 12, 12);
            (r[0], r[1], r[2], r[3]) = (x.X, y.X, z.X, t.X);
            (r[4], r[5], r[6], r[7]) = (x.Y, y.Y, z.Y, t.Y);
            (r[8], r[9], r[10], r[11]) = (x.Z, y.Z, z.Z, t.Z);
        }
    }
}
