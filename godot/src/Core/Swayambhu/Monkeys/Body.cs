using System;
using System.Numerics;
using static System.MathF;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>Everything a monkey's body can be doing.</summary>
public enum Act { Stand, Go, Climb, Sit, Doze, Eat, Forage, Scratch, Pick, Groom, Enjoy, Sprawl, Rise, Beg, Plead, Snatch, Threaten, Cower, Yawn, Crouch, Fly, Hang, Slide, Over, Under, Nurse, Cling, Ride, Down, Wonder }

/// <summary>One monkey's body: goes from posture to posture without a jump, keeps its hands and feet where they stand, lets
/// its tail trail behind and its eyes lead its head.</summary>
public sealed class Body
{
    public readonly Rig Rig;
    public readonly Manner Manner;
    public readonly Footwork Feet;
    public readonly float Size;
    private readonly Pose _want = new(), _shown = new();
    private readonly float[] _off = new float[Pose.Size], _rate = new float[Pose.Size], _last = new float[Pose.Size], _speed = new float[Pose.Size];
    private readonly Vector2[] _tail = new Vector2[6], _tailRate = new Vector2[6];
    private float _since, _time, _soft = .10f, _sink, _sinkRate, _drop, _looking, _floor, _floorAt, _turned;
    private Vector3 _gaze;
    private bool _placed;

    public Vector3 Root;
    public Quaternion Heading = Quaternion.Identity;
    /// <summary>Over the ground, in the world.</summary>
    public Vector3 Velocity;
    public float Turning;
    /// <summary>What it looks at; the head follows as far as the act allows.</summary>
    public Vector3 Look;
    public Act Act { get; private set; }
    /// <summary>Seconds since the act began.</summary>
    public float Since => _since;
    /// <summary>Where the act's hands work, in the world: a neighbour's coat, a hat to snatch.</summary>
    public Vector3 Work;
    /// <summary>What the act needs to know: how far through a leap, how deep a crouch, how playful.</summary>
    public float Amount;
    public float Fear;
    /// <summary>It carries something in its mouth, so the jaw stays shut on it.</summary>
    public bool Mouthful;
    public Vector3 Up => Heading.Of(Vector3.UnitY);
    public Vector3 Ahead => Heading.Of(-Vector3.UnitZ);

    public Body(Macaque kind, Manner manner, float size, float head)
    {
        (Size, Manner) = (size, manner);
        Rig = new Rig(kind, size, head);
        Feet = new Footwork(size);
        _time = manner.Seed;
    }

    /// <summary>Begins an act. Quick is how soon the old posture is forgotten, in seconds.</summary>
    public void Do(Act act, float quick = .11f)
    {
        if (act == Act) return;
        (Act, _since, _soft) = (act, 0, quick);
        Write(_want, 0);
        // What it was off by, and how fast it was moving, is kept and then fades.
        for (int i = 0; i < Pose.Size; i++) (_off[i], _rate[i]) = (_last[i] - _want.V[i], Clamp(_speed[i], -6, 6));
    }

    /// <summary>A jolt downwards, as on landing: metres a second.</summary>
    public void Jolt(float speed) => _sinkRate -= speed;

    public void Appear(IFooting ground)
    {
        _placed = false;
        Settle(ground);
    }

    private void Settle(IFooting ground)
    {
        Write(_want, 0);
        Array.Copy(_want.V, _shown.V, Pose.Size);
        Array.Copy(_want.V, _last, Pose.Size);
        Array.Clear(_off);
        Array.Clear(_rate);
        Array.Clear(_speed);
        Array.Copy(_want.Contacts, _shown.Contacts, 4);
        Feet.Place(_shown, Root, Heading, ground);
        _gaze = Look;
        _placed = true;
    }

    private void Write(Pose p, float t)
    {
        var m = Manner;
        t += m.Seed * (Act is Act.Sit or Act.Doze or Act.Stand or Act.Go or Act.Climb or Act.Sprawl or Act.Enjoy or Act.Nurse ? 1 : 0);
        float v = Velocity.Length() / Sqrt(Size);
        switch (Act)
        {
            case Act.Stand: Stances.Stand(p, t, m); break;
            case Act.Go: Stances.Go(p, t, m, v, Feet.Phase, Fear); break;
            case Act.Climb: Stances.Climb(p, t, m, Feet.Phase, v); break;
            case Act.Sit: Stances.Sit(p, t, m); break;
            case Act.Doze: Stances.Sit(p, t, m, Ease(0, 5, _since)); break;
            case Act.Eat: Stances.Eat(p, t, m); break;
            case Act.Forage: Stances.Forage(p, t, m); break;
            case Act.Scratch: Stances.Scratch(p, t, m); break;
            case Act.Pick: Stances.Pick(p, t, m); break;
            case Act.Groom: Stances.Groom(p, t, m, Own(Work, .40f)); break;
            case Act.Enjoy: Stances.Enjoy(p, t, m); break;
            case Act.Sprawl: Stances.Sprawl(p, t, m); break;
            case Act.Rise: Stances.Rise(p, t, m); break;
            case Act.Beg: Stances.Beg(p, t, m, 0); break;
            case Act.Plead: Stances.Beg(p, t, m, 1); break;
            case Act.Snatch: Stances.Snatch(p, t, m, Own(Work, .75f)); break;
            case Act.Threaten: Stances.Threaten(p, t, m); break;
            case Act.Cower: Stances.Cower(p, t, m); break;
            case Act.Yawn: Stances.Yawn(p, t, m); break;
            case Act.Crouch: Stances.Crouch(p, t, m, Amount); break;
            case Act.Fly: Stances.Fly(p, Amount, m, Work.Y); break;
            case Act.Down: Stances.Down(p, Amount, m); break;
            case Act.Hang: Stances.Hang(p, t, m, Amount); break;
            case Act.Slide: Stances.Slide(p, t, m, Amount); break;
            case Act.Over: Stances.Wrestle(p, Amount, m, 1); break;
            case Act.Under: Stances.Wrestle(p, Amount, m, -1); break;
            case Act.Nurse: Stances.Nurse(p, t, m); break;
            case Act.Cling: Stances.Cling(p, t, m, false); break;
            case Act.Ride: Stances.Cling(p, t, m, true); break;
            case Act.Wonder: Stances.Wonder(p, t, m); break;
        }
        if (Mouthful && Act is not (Act.Eat or Act.Wonder)) p.Jaw = Max(p.Jaw, .16f) * .5f + .08f;
    }

    // A place in the world, in the animal's own space and no further off than its arms go.
    private Vector3 Own(Vector3 world, float reach)
    {
        var p = Heading.Back(world - Root) / Size;
        var shoulder = new Vector3(0, .27f, -.05f);
        var d = p - shoulder;
        float l = d.Length();
        return l > reach ? shoulder + d * (reach / l) : p;
    }

    public void Step(float dt, IFooting ground)
    {
        if (dt <= 0) return;
        if (!_placed) Settle(ground);
        _since += dt;
        _time += dt;
        Write(_want, _since);
        // The old posture's leftover dies away like a damped spring.
        float w = 1.7f / _soft, e = Exp(-w * dt);
        for (int i = 0; i < Pose.Size; i++)
        {
            float a = _off[i], b = _rate[i] + w * a;
            _off[i] = (a + b * dt) * e;
            _rate[i] = (_rate[i] - w * b * dt) * e;
            _shown.V[i] = _want.V[i] + _off[i];
        }
        for (int i = 0; i < 4; i++)
        {
            _shown.Contacts[i] = _want.Contacts[i];
            // A standing paw doesn't slide after the blend: it is lifted to where the new posture has it.
            if (_want.Contacts[i] == Contact.Ground) _shown.Plant((Paw)i, _want);
        }
        for (int i = 0; i < Pose.Size; i++)
        {
            _speed[i] = (_shown.V[i] - _last[i]) / dt;
            _last[i] = _shown.V[i];
        }
        Sink(dt);
        Feet.Step(dt, _shown, Root, Heading, Velocity, Turning, ground);
        var pelvis = _shown.Pelvis;
        _shown.Pelvis = pelvis + new Vector3(0, _sink - _drop, 0);
        Gaze(dt);
        Rig.Solve(_shown, Root, Heading, Feet.At, Feet.Turn, _gaze, _looking);
        _shown.Pelvis = pelvis;
        Reach(dt, pelvis);
        Tail(dt, ground);
    }

    // Knees and elbows give on landing and come up again.
    private void Sink(float dt)
    {
        const float Stiff = 190, Damp = 21;
        for (float left = dt; left > 0; left -= .008f)
        {
            float h = Min(left, .008f);
            _sinkRate += (-Stiff * _sink - Damp * _sinkRate) * h;
            _sink += _sinkRate * h;
        }
        if (_sink < -.17f) (_sink, _sinkRate) = (-.17f, Max(0, _sinkRate));
    }

    // Where a foot stands lower than the leg is long, the whole body comes down to it.
    private void Reach(float dt, Vector3 pelvis)
    {
        float need = 0;
        if (Act is Act.Stand or Act.Go or Act.Threaten or Act.Forage)
            for (int i = 0; i < 4; i++)
            {
                if (_shown.Contacts[i] != Contact.Ground || Feet.InAir((Paw)i)) continue;
                bool hand = i < 2;
                var from = Rig.At[(int)(hand ? i == 0 ? Joint.ArmL : Joint.ArmR : i == 2 ? Joint.ThighL : Joint.ThighR)];
                float low = Vector3.Dot(from - Feet.At[i], Up) / Size, most = hand ? .272f : .318f;
                need = Max(need, low - most);
            }
        _drop += (Clamp(_drop + need, 0, .11f) - _drop) * Toward(dt, .07f);
        if (need <= 0) _drop *= 1 - Toward(dt, .35f);
    }

    private void Gaze(float dt)
    {
        // The eyes jump, the head comes after.
        float want = _shown.Looks;
        _looking += (want - _looking) * Toward(dt, .16f);
        var head = Rig.At[(int)Joint.Head];
        if (head == Vector3.Zero) head = Root;
        Vector3 from = Unit(_gaze - head, Ahead), to = Unit(Look - head, Ahead);
        float far = Clamp(Vector3.Distance(Look, head), .25f, 60), angle = Acos(Clamp(Vector3.Dot(from, to), -1));
        float turn = Min(angle, (2.2f + angle * 6.5f) * dt);
        if (angle > 1e-3f)
        {
            var about = Unit(Vector3.Cross(from, to), Up);
            from = Vector3.Transform(from, Quaternion.CreateFromAxisAngle(about, turn));
        }
        _gaze = head + from * far;
    }

    private void Tail(float dt, IFooting ground)
    {
        var (lift, swing, curl, hook) = _shown.TailPose;
        float pull = Clamp(Turning * .16f, -.5f, .5f);
        for (int i = 0; i < 6; i++)
        {
            var want = new Vector2((i == 0 ? lift : curl) + hook * i * i / 25f, i == 0 ? swing : swing * .20f + pull * .3f + .05f * Drift(_time * .8f + i * .5f, Manner.Seed + i));
            float w = 15 - i * 1.4f;
            for (float left = dt; left > 0; left -= .012f)
            {
                float h = Min(left, .012f);
                _tailRate[i] += (w * w * (want - _tail[i]) - 1.1f * w * _tailRate[i]) * h;
                _tail[i] += _tailRate[i] * h;
            }
        }
        // How far down the floor is behind it: a tail hangs over a ledge and lies on paving.
        _floorAt -= dt;
        if (_floorAt < 0 || Vector3.DistanceSquared(new(_turned, 0, 0), new(Root.X + Root.Z, 0, 0)) > .04f)
        {
            _floorAt = .4f;
            _turned = Root.X + Root.Z;
            _floor = Act is Act.Hang or Act.Fly or Act.Down or Act.Cling or Act.Ride or Act.Slide ? -9 : ground.Find(Root - Ahead * .32f * Size, Up, .12f, .5f, out var at, out _) ? Min(.1f, Vector3.Dot(at - Root, Up)) : -9;
        }
        Rig.Tail(_tail, Root, Up, _floor);
    }

    /// <summary>Measures the body from another place, as from the feet and no longer from the hands. The body itself stays
    /// where it is, if an act begins right after this.</summary>
    public void Rebase(Vector3 by)
    {
        Root += by;
        var off = Heading.Back(by) / Size;
        (_last[0], _last[1], _last[2]) = (_last[0] - off.X, _last[1] - off.Y, _last[2] - off.Z);
    }

    /// <summary>The body is carried by another, or was put somewhere: nothing drags behind.</summary>
    public void Shift(Vector3 by)
    {
        Root += by;
        _gaze += by;
    }
}
