using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Everything on wheels in the city that is not the player's: one set of imported meshes a kind,
/// one material for all bodies and one for all panes. What differs from car to car, its paint, its age and
/// its plate, is set on the instance.</summary>
internal sealed class CityFleet
{
    internal sealed record Part(Mesh Mesh, Vector3 Origin);

    // How often each kind comes by in a hundred, from Kathmandu's streets: small taxis and hatchbacks,
    // compact SUVs, more electric cars every year, microbuses, three-wheeled Safa tempos. Buses and
    // lorries keep to the roads wide enough for them.
    private static readonly (string Kind, int Share)[] Mix =
    [
        ("Rank", 18), ("Kite", 17), ("Crest", 19), ("Volt", 11), ("Ridge", 9), ("Local", 9), ("Tempo", 6), ("Bus", 7), ("Freight", 4)
    ];

    private readonly Dictionary<string, FleetKind> _kinds = [];
    private readonly Dictionary<string, ProxyBatch> _batches = [];
    private readonly ShaderMaterial _many = FleetFinish.Car(many: true);
    internal ShaderMaterial Paint { get; } = FleetFinish.Car();
    internal ShaderMaterial Glass { get; } = FleetFinish.Panes();
    private readonly List<ShaderMaterial> _surfaces = [];
    private readonly Node3D _root;
    private readonly ApronReflection _reflection;
    internal NightLights Lights { get; }
    private ExpeditionCar? _driver;
    private int _rainStep = -1, _dayStep = -1;

    internal CityFleet(Node3D root, RoadGrade grade, IEnumerable<ParkedBike> bikes)
    {
        _root = root;
        _reflection = new ApronReflection(root);
        Lights = new NightLights(root);
        _surfaces.AddRange([Paint, _many, Glass]);
        ParkedTransport.Build(root, grade, this, _surfaces.Add);
        ParkedTransport.Along(root, bikes, this, _many);
    }

    internal FleetKind Kind(string name) => _kinds.TryGetValue(name, out var kind) ? kind : _kinds[name] = new(name);

    /// <summary>What comes by next, from a draw of 0 to 99.</summary>
    internal FleetKind Next(int draw, bool wide)
    {
        foreach (var (kind, share) in Mix)
        {
            if (draw < share) return Kind(wide || kind is not ("Bus" or "Freight") ? kind : draw % 2 == 0 ? "Rank" : "Local");
            draw -= share;
        }
        return Kind("Rank");
    }

    internal void PrepareProxies()
    {
        foreach (var batch in _batches.Values) batch.Prepare();
    }

    internal void FlushProxies()
    {
        foreach (var batch in _batches.Values) batch.Flush();
        _driver?.Shine(Lights);
        Lights.Flush();
    }

    // Only the shared surfaces need updates. Keep the physics input continuous.
    internal void Weather(float rain, float daylight, bool dipped)
    {
        _reflection.Step(daylight, rain);
        if (_driver != null) _driver.Rain = rain;
        Lights.Set(daylight, dipped);
        foreach (var batch in _batches.Values) batch.Dip(dipped);
        int step = Mathf.RoundToInt(rain * 64), light = Mathf.RoundToInt(daylight * 64);
        if (_rainStep != step)
        {
            _rainStep = step;
            foreach (var surface in _surfaces) surface.SetShaderParameter("rain", step / 64f);
        }
        if (_dayStep == light) return;
        _dayStep = light;
        foreach (var surface in _surfaces) surface.SetShaderParameter("daylight", light / 64f);
    }

    /// <summary>The meshes of a vehicle by name, and its empties when somewhere to put them is given.</summary>
    internal static Dictionary<string, Part> Load(string name, Dictionary<string, Vector3>? places = null)
    {
        var scene = GD.Load<PackedScene>($"res://vehicles/{name}.glb").Instantiate();
        var result = new Dictionary<string, Part>();
        foreach (var node in scene.FindChildren("*", "Node3D", true, false))
        {
            if (node is MeshInstance3D mesh) result.Add(mesh.Name.ToString(), new(mesh.Mesh, mesh.Position));
            else places?.TryAdd(node.Name.ToString(), ((Node3D)node).Position);
        }
        scene.Free();
        return result;
    }

    internal void Equip(ExpeditionCar car, RoadGrade grade)
    {
        _driver = car;
        car.Build(this, grade, _surfaces.Add);
    }

    /// <summary>Alone: one that keeps its simplest model to itself instead of sharing the far-off ones' draw.</summary>
    internal FleetCar Fit(Node3D root, FleetKind kind, int serial, bool parked = false, int? paint = null, bool alone = false)
    {
        ProxyBatch? batch = null;
        if (!parked && !alone && !_batches.TryGetValue(kind.Name, out batch))
        {
            _batches[kind.Name] = batch = new(kind.Name, kind.Parts["Proxy"].Mesh);
            batch.Attach(_root, _many);
        }
        return new FleetCar(root, kind, serial, paint ?? serial * 7 / 3, parked, Paint, Glass, batch);
    }

    /// <summary>Set what is this one's own on a mesh of it.</summary>
    internal static void Dress(GeometryInstance3D part, Color paint, float wear, int plate)
    {
        part.SetInstanceShaderParameter("paint", paint);
        part.SetInstanceShaderParameter("wear", wear);
        part.SetInstanceShaderParameter("plate", (float)plate);
    }
}

/// <summary>One compact draw per occupied model at extreme range. All poses and
/// bounds are in city space, the same parent as the individual traffic bodies.</summary>
internal sealed class ProxyBatch(string name, Mesh mesh)
{
    private readonly MultiMesh _instances = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseCustomData = true,
        Mesh = mesh
    };
    private readonly Aabb _shape = mesh.GetAabb();
    private MultiMeshInstance3D _node = null!;
    private Aabb _bounds;
    private int _capacity, _count, _shown;
    private bool _dipped;

    internal void Attach(Node3D root, ShaderMaterial finish)
    {
        _node = new MultiMeshInstance3D
        {
            Name = "TrafficProxy" + name,
            Multimesh = _instances,
            MaterialOverride = finish,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // Compact slots can belong to a different car on the next tick.
            PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off,
            Visible = false
        };
        root.AddChild(_node);
    }

    internal void Reserve() => _capacity++;

    internal void Prepare()
    {
        _instances.InstanceCount = _capacity;
        _instances.VisibleInstanceCount = 0;
    }

    internal void Dip(bool lit)
    {
        if (_dipped == lit) return;
        _dipped = lit;
        _node.SetInstanceShaderParameter("dipped", lit ? 1f : 0f);
    }

    internal void Submit(Transform3D pose, Color tint)
    {
        var box = pose * _shape;
        _bounds = _count == 0 ? box : _bounds.Merge(box);
        _instances.SetInstanceTransform(_count, pose);
        _instances.SetInstanceCustomData(_count, tint);
        _count++;
    }

    internal void Flush()
    {
        if (_count > 0) _instances.CustomAabb = _bounds;
        if (_count != _shown)
        {
            _instances.VisibleInstanceCount = _shown = _count;
            _node.Visible = _count > 0;
        }
        _count = 0;
    }
}

/// <summary>A car, bus or bike in the street. Its wheels are direct children of the body, for ForecourtTaxi:
/// only the shell leans. They stay on their sampled road contacts through mesh changes.</summary>
internal sealed class FleetCar
{
    internal readonly FleetKind Kind;
    internal readonly MeshInstance3D Shell;
    internal readonly MeshInstance3D[] Wheels;
    /// <summary>A bike's fork, bars and lamp, which turn together.</summary>
    internal readonly MeshInstance3D? Fork;
    private readonly MeshInstance3D? _crank;
    /// <summary>What the rider's legs are doing, in the open where they show.</summary>
    internal readonly Legs? Legs;
    internal readonly int Serial;
    internal readonly bool Parked;
    private readonly MeshInstance3D _distance;
    private readonly MeshInstance3D? _glass;
    private readonly GeometryInstance3D[] _lamps;
    private readonly Mesh _wheel, _farWheel, _middle, _proxy;
    private readonly Node3D _body;
    private readonly ProxyBatch? _batch;
    private readonly Color _tint;
    private float _signal;
    private bool _braking, _dipped;

    /// <summary>0 the whole model, with its people, 1 one simplified mesh, 2 a few hundred triangles.</summary>
    internal int Level { get; private set; } = -1;
    internal Node3D Body => _body;

    internal FleetCar(Node3D root, FleetKind kind, int serial, int paint, bool parked,
        ShaderMaterial body, ShaderMaterial glass, ProxyBatch? batch)
    {
        _body = root;
        Kind = kind;
        Serial = serial;
        Parked = parked;
        _batch = batch;
        _batch?.Reserve();
        var coat = kind.Paints[paint % kind.Paints.Length];
        _tint = coat.SrgbToLinear();
        _wheel = kind.Parts["Wheel"].Mesh;
        _farWheel = kind.Parts["WheelFar"].Mesh;
        _middle = kind.Parts["Distance"].Mesh;
        _proxy = kind.Parts["Proxy"].Mesh;
        // Some are washed every morning, some never.
        float wear = .12f + .7f * (serial * 37 % 10) / 10f;
        int plate = kind.Plate(serial);
        MeshInstance3D Attach(Node3D parent, Mesh mesh, Vector3 at, string name, bool shadow)
        {
            var node = Model.Part(parent, mesh, at);
            node.Name = name;
            node.MaterialOverride = name.EndsWith("Glass") ? glass : body;
            if (!shadow) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            CityFleet.Dress(node, coat, wear, plate);
            return node;
        }
        MeshInstance3D? Named(Node3D parent, string name, bool shadow = true) =>
            kind.Parts.TryGetValue(name, out var part) ? Attach(parent, part.Mesh, part.Origin, name, shadow) : null;
        Shell = Named(root, "Body")!;
        _glass = Named(Shell, "Glass", false);
        Fork = Named(Shell, "Fork");
        if (Fork != null) Named(Fork, "ForkGlass", false);
        _crank = Named(Shell, "Crank");
        if (kind.Open) Legs = new Legs(kind);
        if (parked) Named(Shell, "Stand");
        _distance = Attach(root, _middle, Vector3.Zero, "Distance", false);
        Wheels = [.. kind.Hubs.Select((hub, i) =>
        {
            var wheel = Attach(root, _wheel, hub, "Wheel" + i, true);
            wheel.Basis = FleetKind.Facing(hub);
            return wheel;
        })];
        _lamps = Fork != null ? [Shell, Fork, _distance] : [Shell, _distance];
        Detail(0);
    }

    /// <summary>Choose the level of detail and set the lamps. Travelled: metres since the start of the lane.</summary>
    internal void Update(float metresSquared, bool braking, float signal, bool dipped, float travelled = 0)
    {
        // Hysteresis keeps a camera near the threshold from swapping every frame.
        float near = Kind.Reach + (Level == 0 ? 3 : -3);
        float far = Kind.Reach * 2 + 36 + (Level == 2 ? -6 : 6);
        int level = metresSquared < near * near ? 0 : metresSquared < far * far ? 1 : 2;
        if (level != Level) Detail(level);
        if (level == 2 && _batch != null)
        {
            _batch.Submit(_body.Transform, _tint);
            return;
        }
        if (level == 0 && travelled != 0)
        {
            // The street slides over paint and panes as the car goes by.
            Shell.SetInstanceShaderParameter("travelled", travelled);
            _glass?.SetInstanceShaderParameter("travelled", travelled);
        }
        if (_dipped != dipped)
        {
            _dipped = dipped;
            foreach (var part in _lamps) part.SetInstanceShaderParameter("dipped", dipped ? 1f : 0f);
        }
        if (_braking == braking && _signal == signal) return;
        _braking = braking;
        _signal = signal;
        foreach (var part in _lamps)
        {
            part.SetInstanceShaderParameter("brake", braking ? 1f : 0f);
            part.SetInstanceShaderParameter("turn_signal", signal);
        }
    }

    /// <summary>The rider pedals, waits with a foot on the road, or lifts it to set off.</summary>
    internal void Work(float dt, float speed, bool standing)
    {
        Legs?.Step(dt, speed, standing);
        if (_crank != null && Level == 0) _crank.Transform = Kind.Cranked(Legs!.Turn);
    }

    private void Detail(int level)
    {
        Level = level;
        Shell.Visible = level == 0;
        bool individualProxy = level == 2 && _batch == null;
        _distance.Visible = level == 1 || individualProxy;
        _distance.Mesh = individualProxy ? _proxy : _middle;
        foreach (var wheel in Wheels)
        {
            wheel.Visible = level != 2;
            wheel.Mesh = level == 0 ? _wheel : _farWheel;
            wheel.CastShadow = level == 0 ? GeometryInstance3D.ShadowCastingSetting.On
                                         : GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }
}
