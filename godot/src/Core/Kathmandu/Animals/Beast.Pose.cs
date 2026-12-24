using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using Everest.Core.Kathmandu.Traffic;

namespace Everest.Core.Kathmandu.Animals;

// What the rest of it does over its feet: the trunk, the neck and what it looks at, ears, jaw and tail.
internal sealed partial class Beast
{
    private enum Whim { Rest, Look, Sniff }

    private Whim _whim;
    private bool _headDown;
    private float _whimFor, _lookYaw, _chew, _flick, _swish = 1, _swishSide = 1;
    // Neck and head, up is positive and right is positive, and how far it bows to the ground, as they are and how fast
    // they change.
    private readonly float[] _aim = new float[5], _pace = new float[5];

    private static Quaternion Pitch(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, a);
    private static Quaternion Yaw(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, -a);
    private static Quaternion Roll(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, a);

    private void Mood(float dt, float speed, Gait gait, Vector2? look)
    {
        if ((_whimFor -= dt) < 0)
        {
            float dice = _chance.NextSingle();
            _whim = dice < .35f ? Whim.Rest : dice < .7f ? Whim.Look : Whim.Sniff;
            _whimFor = _whim == Whim.Sniff ? 4 + 9 * _chance.NextSingle() : 1.5f + 5 * _chance.NextSingle();
            _lookYaw = (_chance.NextSingle() * 2 - 1) * .8f;
            if (_whim == Whim.Rest && gait == Gait.Lie) _headDown = !_build.Cow && _chance.NextSingle() < .75f;
        }
        bool lying = _downFor > .5f, down = !_build.Cow && lying && _headDown, sniffs = _whim == Whim.Sniff && gait != Gait.Lie && _downFor == 0 && speed < .06f;
        Span<float> to = stackalloc float[5];
        if (_build.Cow)
        {
            float nod = speed > .06f ? .035f * MathF.Sin(MathF.Tau * (2 * _phase + .1f)) : 0;
            (to[0], to[1]) = lying ? (.12f, 0) : speed > .06f ? (-.16f + nod, .08f - nod * .5f) : (-.05f, 0);
            // Something edible among the rubbish.
            if (sniffs) (to[0], to[1], to[4]) = (-1.5f, .1f, .15f);
        }
        else
        {
            (to[0], to[1]) = down ? (-1.6f, .58f) : lying ? (.05f, -.05f) : speed > .06f ? (-.22f, .12f) : (0, 0);
            if (sniffs) (to[0], to[1], to[4]) = (-1.6f, -.1f, .085f);
        }
        if (_whim == Whim.Look && !down) (to[2], to[3]) = (_lookYaw * .55f, _lookYaw * .6f);
        // Somebody close by is worth a look, asleep or not.
        if (look is { } it && !sniffs)
        {
            var p = In(it);
            float yaw = Math.Clamp(MathF.Atan2(p.X, -p.Y), -1.5f, 1.5f);
            (to[2], to[3]) = (yaw * .45f, yaw * .45f);
        }
        float quick = _build.Cow ? 3 : 5.8f, left = MathF.Exp(-quick * dt);
        for (int i = 0; i < to.Length; i++)
        {
            // Critically damped, whatever the step: it eases into every turn of the head and out of it.
            float off = _aim[i] - to[i], drive = _pace[i] + quick * off;
            _aim[i] = to[i] + (off + drive * dt) * left;
            _pace[i] = (_pace[i] - quick * drive * dt) * left;
        }
        // Cud, a while at a time.
        float chewing = _build.Cow && (lying || sniffs) && _time % 58 < 47 ? 1 : 0;
        _chew = Ease.Lerp(_chew, chewing, 1 - MathF.Exp(-2 * dt));
        if ((_flick -= dt) < -.28f) _flick = 1 + 5 * _chance.NextSingle();
        if ((_swish -= dt) < -1.5f) (_swish, _swishSide) = (.6f + 5 * _chance.NextSingle(), _chance.NextSingle() < .5f ? -1 : 1);
    }

    private void Hang(float dt, float speed, float stride, float turn, Func<Vector2, float> ground)
    {
        var b = _build;
        float here = ground(At), moving = Math.Clamp(speed / (b.Cow ? .4f : 1f), 0, 1);
        _bend = Ease.Lerp(_bend, Math.Clamp(turn, -1.2f, 1.2f), 1 - MathF.Exp(-4 * dt));
        float Under(int i) => ground(Out(b.At[i].X, b.At[i].Z)) - here;
        float beat = MathF.Tau * _phase, breath = MathF.Sin(_time * (b.Cow ? 1.6f : 2.4f));
        // Up and down twice in a stride, and the hips from side to side once.
        float bob = moving * (b.Cow ? .011f : .012f) * MathF.Cos(2 * beat + (b.Cow ? .4f : 2.2f)), sway = moving * (b.Cow ? .035f : .02f) * MathF.Sin(beat);
        var chest = b.At[Build.Chest] + new Vector3(0, bob + Under(Build.Chest) - b.DropFore * _fore - _aim[4] * (1 - _fore), 0);
        var rump = b.At[Build.Rump] + new Vector3(0, bob * .8f + Under(Build.Rump) - b.DropHind * _hind, 0);
        // On its knees the front is low and the back still up.
        var line = chest - rump;
        var rest = b.At[Build.Chest] - b.At[Build.Rump];
        float pitch = MathF.Atan2(line.Y, -line.Z) - MathF.Atan2(rest.Y, -rest.Z), lie = _hind * _fore;
        // A cow lies over on one haunch.
        float roll = -lie * (b.Cow ? .13f : .05f) - sway * .5f;
        Bones[Build.Chest] = new(Yaw(-sway * .5f + _bend * .06f) * Pitch(pitch) * Roll(roll), chest);
        Bones[Build.Rump] = new(Yaw(sway - _bend * .16f) * Pitch(pitch) * Roll(roll * 1.25f + sway * .8f), Joint(Build.Rump, Build.Chest));
        var belly = Hung(Build.Belly, Build.Chest, Quaternion.Identity);
        float full = 1 + breath * (b.Cow ? .008f : .016f) * (1 + lie * .5f);
        Bones[Build.Belly] = belly with { X = belly.X * full, Y = belly.Y * full };

        float shake = Flick();
        Bones[Build.Neck] = Hung(Build.Neck, Build.Chest, Yaw(_aim[2] + _bend * .12f) * Pitch(_aim[0] - pitch * .7f));
        // The head keeps its own level, whatever the neck does.
        float level = _aim[1] - _aim[0] * (_aim[0] < -.5f ? .62f : .8f);
        Bones[Build.Head] = Hung(Build.Head, Build.Neck, Yaw(_aim[3]) * Pitch(level) * Roll(-_aim[3] * .15f));
        float chew = _time * MathF.Tau * .95f;
        var jaw = Hung(Build.Jaw, Build.Head, Pitch(-.035f * _chew * (1 - MathF.Cos(chew))));
        Bones[Build.Jaw] = jaw with { At = jaw.At + jaw.X * (_chew * .012f * MathF.Sin(chew)) };
        for (int side = 0; side < 2; side++)
        {
            float s = side == 0 ? 1 : -1, back = (_headDown && lie > .5f ? .35f : 0) + shake * (side == 0 ? 1 : .55f);
            Bones[Build.Ear + side] = Hung(Build.Ear + side, Build.Head, b.Cow ? Roll(-s * back * .6f) * Yaw(s * back * .7f) : Yaw(s * back * .8f) * Pitch(-back * .3f));
        }
        Wag(lie, moving);
        for (int i = 0; i < 4; i++) Limb(i, ground, here, stride);
    }

    private float _bend;

    // Where a joint is now, by the bone it hangs on.
    private Vector3 Joint(int bone, int on) => Bones[on].Point(_build.At[bone] - _build.At[on]);
    private Frame Hung(int bone, int on, Quaternion turn) => Bones[on] * new Frame(turn, _build.At[bone] - _build.At[on]);

    // An ear twitches at a fly now and then.
    private float Flick() => _flick < 0 ? MathF.Sin(-_flick / .28f * MathF.PI * 3) * .8f : 0;

    private void Wag(float lie, float moving)
    {
        var b = _build;
        Span<float> down = stackalloc float[3], side = stackalloc float[3];
        if (b.Cow)
        {
            // It hangs, and is slung round at the flies: the end follows the root.
            float t = Math.Clamp(-_swish / 1.5f, 0, 1), gait = moving * .05f * MathF.Sin(MathF.Tau * _phase);
            for (int i = 0; i < 3; i++)
            {
                float late = Math.Clamp(t * 1.5f - i * .16f, 0, 1);
                side[i] = _swishSide * MathF.Sin(MathF.Tau * late) * (1 - late * .3f) * (.32f + .22f * i) * (1 - lie * .6f) + gait * (1 + i);
            }
            // Lying, the last of it is on the ground.
            down[2] = lie * -1.25f;
            down[1] = lie * -.25f;
            side[0] += lie * .25f;
        }
        else
        {
            float wag = (1 - lie) * (.10f + .10f * moving) * MathF.Sin(_time * (moving > .5f ? 6.3f : 8.5f));
            for (int i = 0; i < 3; i++) side[i] = wag * (1 + .5f * i);
            (down[0], down[1], down[2]) = (lie * 1.75f, lie * -.05f, lie * .35f);
        }
        int on = Build.Rump;
        for (int i = 0; i < 3; i++)
        {
            Bones[Build.Tail + i] = Hung(Build.Tail + i, on, (b.Cow ? Roll(side[i]) : Yaw(side[i])) * Pitch(down[i]));
            on = Build.Tail + i;
        }
    }

    // One leg between its joint on the trunk and the ground.
    private void Limb(int leg, Func<Vector2, float> ground, float here, float stride)
    {
        var b = _build;
        int up = Build.Leg + leg * 4;
        bool fore = leg < 2;
        float s = leg % 2 == 0 ? 1 : -1, size = b.Cow ? 1 : .42f;
        ref var f = ref _feet[leg];
        float upper = b.Length(up, up + 1), lower = b.Length(up + 1, up + 2), shank = b.Length(up + 2, up + 3);
        var root = Joint(up, fore ? Build.Chest : Build.Rump);

        // The foot turns about its tip.
        var tip = In(f.At);
        float lift = f.Up ? MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(f.Gone, .8f)), 1.4f) * (b.Cow ? fore ? .10f : .08f : fore ? .075f : .06f) * Math.Clamp(stride / b.Stride, .5f, 1) : 0;
        var toe = new Vector3(tip.X, ground(f.At) - here + lift, tip.Y);
        var ankle = toe + Vector3.Transform(b.At[up + 3] - b.Toe(leg), Pitch(f.Tilt));
        // The shank leans the way the whole leg does. In the air it folds.
        var stood = Vector3.Normalize(b.At[up + 2] - b.At[up + 3]);
        var line = Vector3.Normalize(root - ankle);
        var lean = Vector3.Normalize(Vector3.Lerp(stood, line, fore ? .75f : .45f));
        if (f.Up)
        {
            float fold = MathF.Sin(MathF.PI * MathF.Pow(f.Gone, .7f));
            lean = Vector3.Transform(lean, Pitch(-(fore ? 1.0f : .45f) * fold * fold));
        }
        var knee = ankle + lean * shank;

        // Lying, it has places of its own.
        float k = fore ? _fore : _hind, tilt = f.Tilt;
        if (k > 0)
        {
            var (kneeDown, ankleDown, tiltDown) = Folded(fore, s);
            float place = ground(Out(kneeDown.X, kneeDown.Z)) - here;
            // The feet leave the ground only once there is no weight on them.
            float go = Ease.Step(.25f, 1, k);
            knee = Vector3.Lerp(knee, kneeDown + Vector3.UnitY * place, go);
            var way = Vector3.Lerp(ankle, ankleDown + Vector3.UnitY * place, go) - knee;
            ankle = knee + Vector3.Normalize(way) * shank;
            tilt = Ease.Lerp(tilt, tiltDown, go);
        }

        // Within reach, by leaning the shank further.
        float most = (upper + lower) * .995f, least = MathF.Abs(upper - lower) * 1.05f + .01f * size;
        for (int i = 0; i < 5; i++)
        {
            float d = Vector3.Distance(knee, root), want = Math.Clamp(d, least, most);
            if (d == want) break;
            knee = ankle + Vector3.Normalize(root + (knee - root) * (want / d) - ankle) * shank;
        }
        // At the end of a step the shoulder blade slides after the leg, and so does the hip a little.
        float span = Vector3.Distance(knee, root);
        if (span > most)
        {
            root += (knee - root) * (Math.Min(span - most, (fore ? .065f : .03f) * size) / span);
            span = Vector3.Distance(knee, root);
        }
        // A foot it still cannot reach comes along: the leg keeps its length.
        float held = Math.Clamp(span, least, most);
        if (span != held)
        {
            var to = root + (knee - root) * (held / span);
            ankle = to + Vector3.Normalize(ankle - to) * shank;
            knee = to;
        }
        var across = Bones[fore ? Build.Chest : Build.Rump].X;
        // Elbows point back, stifles forward and, lying, out.
        var bend = fore ? new Vector3(s * .10f * k, -.15f * (1 - k), 1) : new Vector3(s * (.10f + (b.Cow ? .55f : .45f) * k), .55f * k, -1);
        var reach = knee - root;
        float far = Math.Clamp(reach.Length(), least, most), along = (upper * upper - lower * lower + far * far) / (2 * far);
        var dir = Vector3.Normalize(reach);
        var off = Vector3.Normalize(bend - dir * Vector3.Dot(bend, dir));
        var elbow = root + dir * along + off * MathF.Sqrt(Math.Max(0, upper * upper - along * along));

        Bones[up] = Set(up, up + 1, root, elbow, across);
        Bones[up + 1] = Set(up + 1, up + 2, elbow, knee, across);
        Bones[up + 2] = Set(up + 2, up + 3, knee, ankle, across);
        Bones[up + 3] = new(Pitch(tilt), ankle);
    }

    // The knee, the ankle and how the foot is turned when it lies.
    private (Vector3 Knee, Vector3 Ankle, float Tilt) Folded(bool fore, float s) => _build.Cow
        ? fore ? (new(s * .17f, .050f, -.64f), new(s * .135f, .050f, -.42f), -2.2f) : (new(s * .27f, .055f, .66f), new(s * .285f, .045f, .335f), 1.15f)
        : fore ? (new(s * .070f, .020f, -.335f), new(s * .064f, .030f, -.418f), .1f) : (new(s * .102f, .026f, .290f), new(s * .108f, .032f, .165f), .1f);

    // A bone from one joint to the next, turned from how it is at rest.
    private Frame Set(int bone, int next, Vector3 from, Vector3 to, Vector3 across)
    {
        static Frame Axes(Vector3 way, Vector3 x)
        {
            var y = Vector3.Normalize(way);
            x = Vector3.Normalize(x - y * Vector3.Dot(x, y));
            return new(x, y, Vector3.Cross(x, y), Vector3.Zero);
        }
        var turned = Axes(to - from, across) * Axes(_build.At[next] - _build.At[bone], Vector3.UnitX).Inverse();
        return turned with { At = from };
    }
}
