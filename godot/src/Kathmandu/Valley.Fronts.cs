using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Everest.Kathmandu.Houses;
using Godot;

namespace Everest.Kathmandu;

// The small shops under the houses. Each is set out in full, with its shelves and all it sells, while somebody is near
// enough to make things out; from further off a picture on its back wall stands for it (HouseKit.Ground).
internal sealed partial class Valley
{
    // Stock before the visible band, including side streets around a corner.
    private const float SetOut = 94, Display = 78, Retain = 84, Cleared = 106;
    private const int Quarter = 48;
    // Only the nearest shops' tubes throw light on what is round them.
    private const int Lamps = 4;
    private const float Lamplit = 17;
    // What one frame may spend on setting shops out.
    private const double Spare = 3;

    private readonly GDScript _frontScript = GD.Load<GDScript>("res://src/Kathmandu/ShopFront.gd");
    private readonly Dictionary<(int, int), List<ShopFront>> _fronts = [];
    private readonly Dictionary<ShopFront, Node3D> _setOut = [];
    private readonly Dictionary<ShopFront, Till> _tills = [];
    private readonly List<ShopFront> _leaving = [];
    private readonly List<(float Distance, ShopFront Front)> _pendingFronts = [];
    // Measured per pass for the hosted approach. One in-flight shop may finish over budget.
    internal (int Built, double Milliseconds, bool Jump) LastFrontPass { get; private set; }
    // The market lane's counters (MarketShop) and the tables round the stupa, which stay set out.
    private readonly List<(Node3D Stall, float Yaw)> _stalls = [];
    private readonly OmniLight3D[] _lamps = new OmniLight3D[Lamps];
    private (float Supply, float Daylight) _frontLight = (1, 1);
    private Vector3 _frontEye = Vector3.One * float.MaxValue;

    private void Trade(IEnumerable<ShopFront> fronts)
    {
        foreach (var front in fronts)
        {
            var key = (Mathf.FloorToInt(front.At.X / Quarter), Mathf.FloorToInt(front.At.Z / Quarter));
            if (!_fronts.TryGetValue(key, out var here)) _fronts.Add(key, here = []);
            here.Add(front);
        }
    }

    /// <summary>Where somebody keeps a shop: where they stand on its floor, which way they look, how high the counter before them
    /// is, or 0, and whether both hands have room on it.</summary>
    internal readonly record struct Till(ShopFront Front, Vector3 At, float Yaw, float Counter, bool Hands);

    /// <summary>The places of whoever keeps the shops that are set out just now.</summary>
    internal IReadOnlyDictionary<ShopFront, Till> Tills => _tills;

    /// <summary>Whether a shop that is set out is seen from here.</summary>
    internal bool Shows(in ShopFront front) => _setOut.TryGetValue(front, out var shop) && shop.Visible
        && InFront(front, _frontEye) > -.3f;

    /// <summary>The shops within so many metres of a place.</summary>
    internal IEnumerable<ShopFront> FrontsNear(Vector3 at, float reach) => _fronts.Values.SelectMany(here => here).Where(f => f.At.DistanceSquaredTo(at) < reach * reach);

    // Nobody sees into a shop from behind its own front.
    private static float InFront(in ShopFront front, Vector3 eye) =>
        (eye - front.At).Dot(new(MathF.Sin(front.Yaw), 0, MathF.Cos(front.Yaw)));

    private static bool Displayed(in ShopFront front, Vector3 eye, float range = Display) =>
        front.At.DistanceSquaredTo(eye) < range * range &&
        InFront(front, eye) > (front.Outside >= 0 ? -4 : -.3f);

    private void VisitFronts(Vector3 eye)
    {
        _leaving.Clear();
        foreach (var (front, shop) in _setOut)
        {
            shop.Visible = Displayed(front, eye, shop.Visible ? Retain : Display);
            if (front.At.DistanceSquaredTo(eye) > Cleared * Cleared) _leaving.Add(front);
        }
        foreach (var front in _leaving)
        {
            _setOut[front].QueueFree();
            _setOut.Remove(front);
            _tills.Remove(front);
        }
        // On a jump finish the visible street immediately. Preparation on the
        // way to the next block still shares the ordinary per-frame budget.
        bool arrived = eye.DistanceSquaredTo(_frontEye) > 20 * 20;
        _frontEye = eye;
        var watch = Stopwatch.StartNew();
        NearbyFronts(eye);
        int built = 0;
        foreach (var (distance, front) in _pendingFronts)
        {
            bool visible = Displayed(front, eye);
            if (built != 0 && distance > 24 * 24 && watch.Elapsed.TotalMilliseconds >= Spare)
            {
                if (!arrived) break;
                if (!visible) continue;
            }
            if (_setOut.ContainsKey(front)) continue;
            SetOutShop(front, visible);
            built++;
        }
        LastFrontPass = (built, watch.Elapsed.TotalMilliseconds, arrived);
        HangLamps(eye);
    }

    private void HangLamps(Vector3 eye)
    {
        Span<(float Far, ShopFront Front)> near = stackalloc (float, ShopFront)[Lamps];
        near.Fill((Lamplit, default));
        foreach (var (front, shop) in _setOut)
        {
            if (!shop.Visible) continue;
            float far = front.At.DistanceTo(eye);
            for (int i = 0; i < Lamps; i++)
            {
                if (far >= near[i].Far) continue;
                near[i..^1].CopyTo(near[(i + 1)..]);
                near[i] = (far, front);
                break;
            }
        }
        for (int i = 0; i < Lamps; i++)
        {
            if (_lamps[i] is null)
            {
                _lamps[i] = new OmniLight3D { OmniRange = 2.7f, OmniAttenuation = .8f, LightColor = new("fff0d6"), LightSpecular = .3f };
                _root.AddChild(_lamps[i]);
            }
            var (far, front) = near[i];
            _lamps[i].Visible = far < Lamplit && _frontLight.Supply > .5f;
            if (!_lamps[i].Visible) continue;
            // Before the face of whoever stands behind the counter, not over their head.
            var till = _tills.GetValueOrDefault(front, new(front, front.At, 0, 0, false));
            float deep = (till.At - front.At).Dot(new(Mathf.Sin(front.Yaw), 0, Mathf.Cos(front.Yaw)));
            _lamps[i].Position = front.At + new Basis(Vector3.Up, front.Yaw) * new Vector3(0, 1.95f, deep < 0 ? Mathf.Clamp(deep + .55f, -.85f, -.35f) : -.85f);
            // They come up slowly as one walks nearer.
            _lamps[i].LightEnergy = 1.1f * Math.Min(1, (Lamplit - far) / 5);
        }
    }

    private void NearbyFronts(Vector3 eye)
    {
        _pendingFronts.Clear();
        int right = Mathf.FloorToInt((eye.X + SetOut) / Quarter);
        int bottom = Mathf.FloorToInt((eye.Z + SetOut) / Quarter);
        for (int x = Mathf.FloorToInt((eye.X - SetOut) / Quarter); x <= right; x++)
            for (int z = Mathf.FloorToInt((eye.Z - SetOut) / Quarter); z <= bottom; z++)
            {
                if (!_fronts.TryGetValue((x, z), out var here)) continue;
                foreach (var front in here)
                {
                    float far = front.At.DistanceSquaredTo(eye);
                    if (far >= SetOut * SetOut || _setOut.ContainsKey(front) || InFront(front, eye) < -16) continue;
                    _pendingFronts.Add((far, front));
                }
            }
        _pendingFronts.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
    }

    private void SetOutShop(in ShopFront front, bool visible)
    {
        var shop = _frontScript.New().As<Node3D>();
        shop.Visible = visible;
        shop.Position = front.At;
        shop.Rotation = Vector3.Up * front.Yaw;
        int stock = Math.Abs((int)(front.At.X * 7 + front.At.Z * 13));
        shop.Call("build", front.Trade, front.Width, front.Glazed, front.Look, stock, front.Outside, front.Awning);
        _root.AddChild(shop);
        shop.Call("tell", front.Yaw, _frontLight.Supply, _frontLight.Daylight, Display);
        _setOut.Add(front, shop);
        if (shop.Get("keeper").AsFloat32Array() is { Length: 5 } k)
            _tills.Add(front, new(front, front.At + new Basis(Vector3.Up, front.Yaw) * new Vector3(k[0], .04f, k[1]), front.Yaw + k[2], k[3], k[4] > 0));
    }

    private void LightFronts(bool night, bool wet, bool outage)
    {
        var light = (outage ? .12f : 1, night ? .12f : wet ? .6f : 1);
        if (light == _frontLight) return;
        _frontLight = light;
        foreach (var (front, shop) in _setOut) shop.Call("tell", front.Yaw, _frontLight.Supply, _frontLight.Daylight);
        foreach (var (stall, yaw) in _stalls) stall.Call("tell", yaw, _frontLight.Supply, _frontLight.Daylight);
    }
}
