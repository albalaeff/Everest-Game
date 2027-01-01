using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Everest.Core.Swayambhu;
using Everest.Core.Swayambhu.Monkeys;
using Everest.Kathmandu.Shrine;
using Godot;
using N3 = System.Numerics.Vector3;

namespace Everest.Swayambhu;

/// <summary>What the visitor's hands do: hold out and throw food, turn the prayer wheels, carry offerings to the shrines,
/// take pictures, clap, and pick up what the monkeys give back.</summary>
public partial class Temple
{
    private const float Reach = 1.75f;
    private readonly Satchel _satchel = new();
    private readonly Kora _kora = new(HillPlan.Stupa, HillPlan.DomeRadius, 24);
    private readonly List<Thing> _early = [], _laid = [];
    private readonly HashSet<int> _served = [];
    private readonly HashSet<Gift> _given = [];
    private readonly List<(Fires Fire, float Age)> _lamps = [];
    private Album _album = new();
    private Kathmandu.Traveller.PoseCue _cue;
    private Vector3 _palm;
    private float _out, _held, _fling = 1, _wheel, _aiming, _zoom = 34, _jolt, _clapped, _blink, _judged, _astray;
    private bool _toldFood, _toldTheft;

    /// <summary>What is in the right hand.</summary>
    internal Thing? Hand { get; private set; }
    internal Satchel Bag => _satchel;
    internal Album Album => _album;
    internal IReadOnlySet<Gift> Given => _given;
    internal string Prompt { get; private set; } = "";
    internal string Notice { get; private set; } = "";
    internal float Toast { get; private set; }
    /// <summary>0 with the camera down, 1 with it at the eye.</summary>
    internal float Aiming => _aiming;
    internal float Zoom => 71 / _camera.Fov;
    internal float Blink => _blink;
    /// <summary>What the picture would show if it were taken now.</summary>
    internal (string Id, int Stars, bool CanDevelop)? Sees { get; private set; }

    private void Say(string text, float seconds = 4.5f) => (Notice, Toast) = (text, seconds);

    internal static string Called(ThingKind kind) => kind switch { ThingKind.Glasses => "sunglasses", ThingKind.Phone => "phone", ThingKind.Bottle => "water bottle", ThingKind.Garland => "marigolds", ThingKind.Corn => "maize", _ => kind.ToString().ToLowerInvariant() };
    internal static string Called(Gift gift) => gift switch { Gift.Flowers => "marigolds", Gift.Light => "a butter lamp", Gift.Rice => "a bowl of rice", Gift.Sweets => "sweets", _ => "incense" };
    private static string Who(Monkey m) => $"A {m.Nature.Word} {(m.Role switch { Role.Juvenile => "young one", Role.Infant => "little one", Role.Loner => "loner", Role.Female => "female", Role.Alpha => "leader of the troop", _ => "male" })}";

    // A new troop gets to know the visitor and what lies about.
    private void Meet(Troop troop, List<Thing> things)
    {
        foreach (var t in things)
        {
            t.Holder = null;
            if (!troop.Things.Contains(t)) troop.Things.Add(t);
        }
        foreach (var t in _satchel.Own)
        {
            if (!troop.Things.Contains(t)) troop.Things.Add(t);
            // Whatever the troop before it had taken comes back.
            if (!t.Worn && t.Stolen) (t.Worn, t.Stolen, t.Resting) = (true, false, false);
            if (t.Worn) troop.Visitor.Worn.Add(t);
        }
        foreach (var spot in _place.Offerings) troop.Larders.Add(N(spot));
        troop.Stole = (m, t) =>
        {
            _album.Stolen++;
            _jolt = 1;
            _sound.Snatch(V(t.At));
            if (t == Hand) Hand = null;
            if (t.Edible) Say($"{Who(m)} has snatched the {Called(t.Kind)} from your hand.");
            else Say($"{Who(m)} has your {Called(t.Kind)}!" + (_toldTheft ? "" : "  Throw it some food, or hold some out: it may trade."), 7);
            _toldTheft |= !t.Edible;
            Keep();
        };
        troop.Returned = (_, t) =>
        {
            if (!t.Edible) Say($"It lets go of your {Called(t.Kind)}. Fetch it before somebody else does.", 6);
        };
        troop.Took = (m, t) =>
        {
            if (t == Hand) Hand = null;
            _album.Fed++;
            if (!_toldFood) Say($"{Who(m)} takes it from your fingers, and is gone.");
            _toldFood = true;
            Keep();
        };
        troop.Ate = (m, t) =>
        {
            if (_laid.Remove(t)) Say($"{Who(m)} has eaten the {(t.Kind is ThingKind.Garland ? "marigolds" : "sweets")} you laid down. Nobody here minds.");
        };
        troop.Lunged = m => _jolt = Math.Max(_jolt, .6f);
        troop.Cried = (m, call) => _sound.Cry(m, call);
    }

    private static N3 N(Vector3 p) => new(p.X, p.Y, p.Z);
    private static Vector3 V(N3 p) => new(p.X, p.Y, p.Z);
    private Vector3 Ahead => Vector3.Forward.Rotated(Vector3.Up, _yaw);
    private bool Facing(Vector3 p, float least = .35f) => ((p - _at) with { Y = 0 }).Normalized().Dot(Ahead) > least;
    private float Off(Vector3 p) => new Vector2(p.X - _at.X, p.Z - _at.Z).Length();

    // ------------------------------------------------------------------ the hands

    private void Handle(Wish wish, float dt)
    {
        (Toast, _jolt, _clapped, _blink) = (Toast - dt, Math.Max(0, _jolt - dt * 2.2f), _clapped - dt, Math.Max(0, _blink - dt * 7));
        _aiming = Mathf.MoveToward(_aiming, wish.Aim ? 1 : 0, dt * 5.5f);
        Look(dt);
        // The food in the hand: at the hip, or held out where the visitor looks.
        _held = Mathf.MoveToward(_held, Hand is null || _fling < 1 && _fling > .45f || _aiming > .5f ? 0 : 1, dt * 4);
        _out = Mathf.MoveToward(_out, wish.Offer && Hand is { Edible: true } ? 1 : 0, dt * 2.4f);
        bool asks = _out > .5f && _troop?.Monkeys.Exists(m => m.Aim is Aim.Accept && V(m.At).DistanceTo(_at) < 2.2f && m.At.Y < _at.Y + .5f) == true;
        _lean = Mathf.Lerp(_lean, asks && _squat < .3f ? .45f : 0, 1 - Mathf.Exp(-3.2f * dt));
        var stand = new Transform3D(new Basis(Vector3.Up, _yaw), _feet.Position);
        float eye = Tall - _squat - .22f * _lean, ease = Mathf.SmoothStep(0, 1, _out);
        float down = Mathf.Clamp(_pitch - .50f, -1.15f, .25f);
        var hip = new Vector3(.30f, 1.05f - _squat * .8f, -.31f);
        var forth = new Vector3(.10f, Mathf.Clamp(eye - .08f + .64f * Mathf.Sin(down), .34f, 1.32f), -.24f - .22f * _lean - .52f * Mathf.Cos(down));
        var local = hip.Lerp(forth, ease);
        if (_fling < 1)
        {
            // Back past the ear and forward: the thing leaves at the top of the throw.
            float was = _fling;
            _fling = Math.Min(1, _fling + dt / .55f);
            float back = Mathf.SmoothStep(0, .28f, _fling) * (1 - Mathf.SmoothStep(.28f, .46f, _fling)), over = Mathf.SmoothStep(.28f, .46f, _fling) * (1 - Mathf.SmoothStep(.6f, 1, _fling));
            local = local.Lerp(new(.34f, eye - .18f, .06f), back).Lerp(new(.16f, eye - .10f, -.62f), over);
            if (was < .44f && _fling >= .44f) Release();
        }
        _palm = stand * local;
        var way = (local - new Vector3(.235f, eye - .2f, .05f)).Normalized();
        var up = Vector3.Up.Slide(way).Normalized();
        var open = stand.Basis * new Basis(way, up, way.Cross(up));
        float weight = Mathf.SmoothStep(0, 1, _held);
        _cue = new(default, weight > 0 ? new(_palm, open, weight, Hand?.Kind is ThingKind.Peanuts ? .45f : .62f) : default,
            _squat, _lean, Free: _squat < .001f && _lean < .001f);
        if (Hand is { } hand)
        {
            hand.At = N(_palm + open.Y * .012f);
            var lie = (open * new Basis(Vector3.Up, 1.2f)).GetRotationQuaternion();
            hand.Turn = new(lie.X, lie.Y, lie.Z, lie.W);
        }
        Wheels(wish, dt);
        Prompt = _aiming > .3f ? "" : Offer(false);
        // Food is taken in hand with the first step towards giving it. An empty hand goes back to the bag for the next piece.
        if (wish.Offer && Hand is null && _fling >= 1 && _aiming == 0 && _out <= 0 && _held <= 0) TakeFood();
    }

    private void TakeFood()
    {
        if (Hand is not null) return;
        Hand = _satchel.Draw(N(_palm));
        if (Hand is null) { if (Toast < 0) Say("Your bag is empty. The stalls on the platform sell fruit and nuts."); return; }
        (_troop?.Things ?? _early).Add(Hand);
    }

    private void PutAway()
    {
        if (Hand is not { } hand) return;
        _satchel.PutBack(hand);
        hand.Gone = true;
        Hand = null;
    }

    private void Choose(int food)
    {
        if (!_satchel.Choose(food)) return;
        bool had = Hand is not null;
        PutAway();
        if (had) TakeFood();
    }

    private void Throw()
    {
        if (_fling < 1) return;
        if (Hand is null) TakeFood();
        if (Hand is not null) _fling = 0;
    }

    private void Release()
    {
        if (Hand is not { } thing) return;
        Hand = null;
        var look = -_camera.GlobalBasis.Z;
        var speed = look * 6.4f + Vector3.Up * 1.9f + _velocity;
        if (_troop is { } troop) troop.Throw(thing, N(_palm), N(speed));
        else thing.Gone = true;
        _sound.Toss(_palm);
    }

    private void Clap()
    {
        if (_clapped > 0) return;
        _clapped = .55f;
        _sound.Clap(_camera.GlobalPosition - _camera.GlobalBasis.Z * .4f);
        _troop?.Noise(N(_camera.GlobalPosition), 1);
    }

    // ------------------------------------------------------------------ what is within reach

    /// <summary>What E would do here, and does when asked.</summary>
    private string Offer(bool act)
    {
        foreach (var t in _satchel.Own)
        {
            if (t.Worn || t.Holder is not null || !t.Resting || Off(V(t.At)) > Reach || Math.Abs(t.At.Y - _at.Y) > 2.2f) continue;
            if (act)
            {
                (t.Worn, t.Stolen, t.Resting) = (true, false, false);
                _troop?.Visitor.Worn.Add(t);
                _album.Returned++;
                _sound.Rustle();
                Say($"You have your {Called(t.Kind)} back.");
                Keep();
            }
            return $"E   Pick up your {Called(t.Kind)}";
        }
        foreach (var (gift, table) in _place.Gifts)
        {
            if (Off(table) > Reach || !Facing(table) || _satchel.Gifts.Contains(gift)) continue;
            if (act)
            {
                _satchel.Collect(gift);
                _sound.Rustle();
                Say($"You take {Called(gift)}. Lay them at a shrine: wherever lamps burn or rice lies.");
            }
            return $"E   Take {Called(gift)} for the shrines";
        }
        if (_satchel.Gifts.Count > 0)
            for (int i = 0; i < _place.Offerings.Count; i++)
            {
                var spot = _place.Offerings[i];
                if (_served.Contains(i) || Off(spot) > Reach + .2f || !Facing(spot) || Math.Abs(spot.Y - _at.Y - .5f) > 1.2f) continue;
                var gift = _satchel.Gifts[0];
                if (act) Lay(i, spot);
                return $"E   Offer {Called(gift)}";
            }
        for (int i = 0; i < _place.Counters.Count; i++)
        {
            var table = _place.Counters[i].Origin;
            if (Off(table) > 2 || !Facing(table)) continue;
            ThingKind[] sold = i % 2 == 0 ? [ThingKind.Banana, ThingKind.Peanuts, ThingKind.Apple] : [ThingKind.Corn, ThingKind.Peanuts, ThingKind.Biscuit];
            if (!sold.Any(k => _satchel.Of(k) < Satchel.Most)) continue;
            if (act)
            {
                _satchel.Fill(sold);
                _sound.Rustle();
                Say("Food for the monkeys. Hold it out with F, or throw it.");
            }
            return "E   Buy food for the monkeys";
        }
        // The road runs past the foot of the hill.
        if (_at.X > 288 && _at.Y < HillPlan.Foot + 2 && -Mathf.Sin(_yaw) > .3f)
        {
            if (act) Leave();
            return Afoot ? "E   Back to the streets of Kathmandu" : "E   Leave Swayambhu";
        }
        return AtWheels(out _, out _, out _) && _wheel == 0 ? "Hold E and walk: turn the prayer wheels" : "";
    }

    private void Lay(int spot, Vector3 at)
    {
        if (_satchel.Lay() is not { } gift) return;
        _served.Add(spot);
        _given.Add(gift);
        _album.Laid++;
        var kinds = Satchel.Tempting(gift);
        for (int i = 0; i < kinds.Count; i++)
        {
            float a = i * 2.1f, far = kinds.Count > 1 ? .055f : 0;
            var thing = new Thing(kinds[i], N(at + new Vector3(Mathf.Cos(a) * far, .035f, Mathf.Sin(a) * far))) { Resting = true };
            (_troop?.Things ?? _early).Add(thing);
            _laid.Add(thing);
        }
        if (kinds.Count == 0)
        {
            var node = _trifles.Make(gift);
            node.Position = at;
            AddChild(node);
        }
        if (gift is Gift.Light)
        {
            var fire = new Fires(_place.Kit, this);
            fire.Flame(at + Vector3.Up * .085f, 1);
            fire.Light();
            _lamps.Add((fire, 0));
        }
        _sound.Bell(at);
        Say(_given.Count == 5 ? "All five offerings are made: flowers, incense, light, rice and sweets." : $"You offer {Called(gift)}. {5 - _given.Count} of the five kinds still to give.", 6);
        Keep();
    }

    private void Glow(float dt)
    {
        foreach (var (fire, _) in _lamps) fire.Step(Everest.Kathmandu.Shrine.Kit.Dusk(_day.Daylight), 0);
    }

    // ------------------------------------------------------------------ the prayer wheels and the walk round

    private bool AtWheels(out WheelRow row, out Transform3D place, out Vector3 local)
    {
        for (int i = 0; i < _place.Racks.Count; i++)
        {
            place = _place.Racks[i].Place;
            local = place.AffineInverse() * _at;
            row = _place.Wheels[i];
            if (Math.Abs(local.X) < _place.Racks[i].Half + .35f && local.Z is > .1f and < 1.15f && Math.Abs(local.Y) < 1.2f) return true;
        }
        (row, place, local) = (null!, default, default);
        return false;
    }

    private float _row = float.NaN;

    // The right hand on the wheels: they turn clockwise, and so one walks with them on the right.
    private void Wheels(Wish wish, float dt)
    {
        bool near = AtWheels(out var row, out var place, out var local), lies = near && wish.Touch && _aiming == 0;
        _wheel = Mathf.MoveToward(_wheel, lies ? 1 : 0, dt * (lies ? 4.5f : 3));
        if (!near || _wheel <= 0) { _row = float.NaN; return; }
        float onward = -(place.Basis.Inverse() * _velocity).X;
        // Walking, the hand is a little ahead. Standing, it strokes the wheels before it, again and again.
        _swing = (_swing + dt * .9f) % 1;
        float x = local.X - (onward > .3f ? .34f : Mathf.Lerp(-.25f, .35f, Mathf.SmoothStep(0, .7f, _swing)));
        float high = _place.Racks[_place.Wheels.IndexOf(row)].High - .02f;
        if (lies && _wheel > .5f)
        {
            if (!float.IsNaN(_row) && x < _row) row.Sweep(_row, x, Mathf.Clamp((_row - x) / dt, .3f, 3));
            _row = x;
        }
        var centre = place * new Vector3(x, high, row.Skin(x) + .012f);
        var into = -place.Basis.Z;
        var ahead = (-place.Basis.X * .55f + Vector3.Up * .8f).Normalized();
        ahead = ahead.Slide(into).Normalized();
        _cue = _cue with { Right = new(centre, new Basis(ahead, into, ahead.Cross(into)), Mathf.SmoothStep(0, 1, _wheel), .16f) };
    }

    private float _swing;

    private void Laps()
    {
        int lap = _at.Y is > -1.5f and < 2 ? _kora.Step(new(_at.X, _at.Z)) : 0;
        if (lap > 0)
        {
            _album.Rounds++;
            Say(_album.Rounds % 3 == 0 ? "Three times round the stupa." : "Once round the stupa, clockwise, as everybody goes.");
            Keep();
        }
        else if (lap < 0) Say("Everyone walks the other way here: clockwise, with the stupa on the right.");
    }

    // ------------------------------------------------------------------ what was lost

    // A stolen thing dropped on a roof or down the slope finds its way back to where somebody can reach it.
    private void Mislaid(float dt)
    {
        if (Hand is { Gone: true } or { Holder: not null }) Hand = null;
        _astray += dt;
        if (_astray < 1) return;
        _astray = 0;
        foreach (var t in _satchel.Own)
        {
            if (t.Worn || t.Holder is not null || !(t.Resting || t.Gone) || t.Age < 6 && !t.Gone) continue;
            var at = V(t.At);
            var plan = new System.Numerics.Vector2(at.X, at.Z);
            var (along, off) = HillPlan.Beside(plan);
            float level = HillPlan.Outside(HillPlan.Platform, plan) < 0 ? 0 : HillPlan.Terrace(plan) < 0 ? HillPlan.Foot : HillPlan.Level(along);
            if (!t.Gone && Allowed(at) && Math.Abs(at.Y - level) < 1.7f) continue;
            // Not while it is being looked at.
            if (!t.Gone && _camera.IsPositionInFrustum(at) && Off(at) < 60) continue;
            var back = HillPlan.Outside(HillPlan.Platform, plan) < 0 ? at with { Y = 0 } : V(HillPlan.OnStair(Mathf.Clamp(along, 1, HillPlan.Length - 1), Math.Clamp(off, -2, 2)));
            for (int i = 0; i < 40; i++)
            {
                var p = back + new Vector3(Mathf.Cos(i * 2.4f), 0, Mathf.Sin(i * 2.4f)) * .35f * Mathf.Sqrt(i);
                if (!Allowed(p) || Under(p, 1.2f, 2) is not { } y || Math.Abs(y - back.Y) > .6f) continue;
                (t.At, t.Speed, t.Resting, t.Gone) = (N(p with { Y = y + .04f }), default, true, false);
                if (_troop?.Things.Contains(t) == false) _troop.Things.Add(t);
                break;
            }
        }
    }

    // ------------------------------------------------------------------ pictures

    private static readonly (string, N3, float)[] Sights =
    [
        ("eyes", new(HillPlan.Stupa.X, 11.9f, HillPlan.Stupa.Y), 3.6f), ("vajra", new(HillPlan.Vajra.X, 1.75f, HillPlan.Vajra.Y), 2.2f), ("harati", new(-25.5f, 4, -31), 8),
        ("stair", N(V(HillPlan.OnStair(HillPlan.Length - 34, 0))), 22), ("stupa", new(HillPlan.Stupa.X, 11, HillPlan.Stupa.Y), 25)
    ];

    private Lens Glass()
    {
        var eye = _camera.GlobalTransform;
        var size = GetViewport().GetVisibleRect().Size;
        return new(N(eye.Origin), N(-eye.Basis.Z), N(eye.Basis.Y), Mathf.Tan(Mathf.DegToRad(_camera.Fov) / 2), size.X / size.Y);
    }

    // Whether nothing but the thing itself stands between: great things may be hit on their near side.
    private bool Clear(N3 from, N3 to)
    {
        var way = to - from;
        float far = way.Length(), size = Array.Find(Sights, s => s.Item2 == to).Item3;
        return _solids is null || !_solids.Ray(from, way / far, Math.Max(.1f, far - Math.Max(.12f, size * .75f)), out _, out _);
    }

    private List<(string Id, int Stars)> Judge() => Album.Judge(Glass(), _troop, Sights, Clear, HillPlan.SunHigh(_day.LocalHour));

    private void Look(float dt)
    {
        if (_aiming < .5f) { Sees = null; return; }
        if ((_judged -= dt) > 0) return;
        _judged = .15f;
        var judged = Judge();
        if (judged.Count == 0) { Sees = null; return; }
        var fresh = judged.Find(s => CanDevelop(s.Id, s.Stars));
        var best = judged[0];
        Sees = fresh.Id is not null ? (fresh.Id, fresh.Stars, true) : (best.Id, best.Stars, false);
    }

    /// <summary>Where the notebook and its pictures are kept.</summary>
    internal string Folder => _checking ? Path.Combine(OS.GetEnvironment("EVEREST_TEMPLE"), "saves") : Path.Combine(Main.Saves, "temple");

    // Older builds could credit a picture without writing its file. Keep its score eligible
    // for an equal redo until a print is actually present.
    private bool CanDevelop(string id, int stars)
        => _album.Better(id, stars) || (_album.Prints.TryGetValue(id, out var print) &&
            stars == print.Stars && print.File == id + ".jpg" && !File.Exists(Path.Combine(Folder, print.File)));

    // The picture is what the camera sees, without what is written over it.
    private async void Snap()
    {
        if (_blink > 0) return;
        _hud.Visible = false;
        var found = Judge();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (!IsInsideTree()) return;
        using var image = GetViewport().GetTexture().GetImage();
        _hud.Visible = true;
        _blink = 1;
        _sound.Shutter();
        Develop(image, found);
    }

    private void Develop(Image image, List<(string Id, int Stars)> found)
    {
        var fresh = found.FindAll(s => CanDevelop(s.Id, s.Stars));
        if (fresh.Count == 0)
        {
            Say(found.Count == 0 ? "Nothing for the notebook in this one." : "You have a better one of that already.", 2.5f);
            return;
        }
        if (image.IsEmpty())
        {
            Say("The picture could not be saved.");
            return;
        }

        image.Resize(1280, Math.Max(1, 1280 * image.GetHeight() / image.GetWidth()), Image.Interpolation.Lanczos);
        var jpeg = image.SaveJpgToBuffer(.9f);
        if (jpeg.Length == 0)
        {
            Say("The picture could not be saved.");
            return;
        }

        var saved = new List<(string Id, int Stars)>();
        foreach (var (id, stars) in fresh)
        {
            var name = id + ".jpg";
            if (!TrySavePrint(jpeg, name)) continue;
            _album.Prints[id] = new(stars, name, _day.Day, _day.Minute);
            _hud.Forget(id);
            saved.Add((id, stars));
        }

        if (saved.Count == 0)
        {
            Say("The picture could not be saved.");
            return;
        }

        var (first, best) = saved[0];
        var others = saved.Count > 1 ? $", and {saved.Count - 1} more" : "";
        var warning = saved.Count < fresh.Count ? " Some pictures could not be saved." : "";
        Say($"{new string('★', best)}{new string('☆', 3 - best)}   {Album.Subjects.First(s => s.Id == first).Name}{others}: in the notebook.{warning}", 4);
        Keep();
    }

    private bool TrySavePrint(byte[] jpeg, string name)
    {
        var folder = Folder;
        var temporary = Path.Combine(folder, $".{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(temporary, jpeg);
            // Replace the previous print only after the new image has been written completely.
            File.Move(temporary, Path.Combine(folder, name), overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temporary); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                GD.PushWarning("Could not remove a temporary notebook image.");
            }
            return false;
        }
    }

    // ------------------------------------------------------------------ what is kept

    private string Book => Path.Combine(Folder, "notebook.json");

    private void Remember()
    {
        _album = Album.Load(Book);
        _tuning = Tuning.Load(Path.Combine(Folder, "troop.json"));
    }

    private void Keep()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            _album.Save(Book);
            _tuning.Save(Path.Combine(Folder, "troop.json"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say("The notebook could not be saved."); }
    }

    private void SetOut()
    {
        foreach (var (gift, table) in _place.Gifts)
            // A few of each lie on the table.
            for (int i = 0; i < 5; i++)
            {
                var piece = _trifles.Make(gift);
                float a = i * 1.257f + (int)gift;
                piece.Transform = new(new Basis(Vector3.Up, a * 2.3f), table + (i == 0 ? Vector3.Zero : new Vector3(Mathf.Cos(a) * .24f, 0, Mathf.Sin(a) * .15f)));
                AddChild(piece);
            }
    }
}
