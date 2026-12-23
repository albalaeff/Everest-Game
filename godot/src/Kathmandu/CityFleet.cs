using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>One set of imported meshes for the whole city. The first six slots match
/// the original seeded choices, including the signed taxi and the blue rank hatch.</summary>
internal sealed class CityFleet
{
    internal sealed record Part(Mesh Mesh, Vector3 Origin);

    private sealed class Pattern
    {
        internal readonly Dictionary<string, Part> Parts;
        internal readonly ShaderMaterial[] Paint;
        internal readonly Color[] Tints;
        internal readonly ProxyBatch Batch;

        internal Pattern(string name, params string[] colours)
        {
            Parts = Load(name);
            Paint = Array.ConvertAll(colours, hex => FleetFinish.Body(new Color(hex), linear: true));
            Tints = Array.ConvertAll(colours, hex => new Color(hex).SrgbToLinear());
            Batch = new ProxyBatch(name, Parts["Proxy"].Mesh);
        }
    }

    private readonly Pattern _kite = new("Kite", "556776", "b1bdc5", "a74138", "52516a");
    private readonly Pattern _ridge = new("Ridge", "a45239", "64715b", "747b82", "d7cba8");
    private readonly Pattern _local = new("Local", "dddbcc", "508a8b", "d0d5da", "9ea5a8");
    private readonly Pattern _rank = new("Rank", "ece4cf", "f0f0eb", "dddcd2", "cac8b9");
    private readonly Dictionary<string, Part> _wheels = Load("Wheels");
    private readonly ShaderMaterial _rubber = FleetFinish.Body(Colors.White, .23f, true);
    private readonly ShaderMaterial _glass = FleetFinish.Glass(linear: true);

    private readonly Pattern[] _patterns;
    private readonly List<ShaderMaterial> _surfaces = [];
    private ExpeditionCar _driver = null!;
    private int _rainStep;
    private readonly ApronReflection _reflection;

    internal CityFleet(Node3D root, RoadGrade grade, IEnumerable<ParkedBike> bikes)
    {
        _reflection = new ApronReflection(root);
        var proxy = FleetFinish.Body(Colors.White, linear: true);
        proxy.SetShaderParameter("proxy_instance", true);
        _surfaces.Add(proxy);
        _patterns = [_kite, _ridge, _local, _rank];
        foreach (var pattern in _patterns)
        {
            _surfaces.AddRange(pattern.Paint);
            pattern.Batch.Attach(root, proxy);
        }
        _surfaces.Add(_rubber);
        _surfaces.Add(_glass);
        ParkedTransport.Build(root, grade, _surfaces.Add);
        ParkedTransport.Along(root, bikes, _surfaces.Add);
    }

    internal void PrepareProxies()
    {
        foreach (var pattern in _patterns) pattern.Batch.Prepare();
    }

    internal void FlushProxies()
    {
        foreach (var pattern in _patterns) pattern.Batch.Flush();
    }

    // Only the shared surfaces need updates. Keep the physics input continuous.
    internal void Weather(float rain, float daylight)
    {
        _reflection.Step(daylight, rain);
        _driver.Rain = rain;
        int step = Mathf.RoundToInt(rain * 64);
        if (_rainStep == step) return;
        _rainStep = step;
        foreach (var surface in _surfaces) surface.SetShaderParameter("rain", step / 64f);
    }

    internal static Dictionary<string, Part> Load(string name)
    {
        var scene = GD.Load<PackedScene>($"res://vehicles/{name}.glb").Instantiate();
        var result = new Dictionary<string, Part>();
        foreach (var node in scene.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)node;
            result.Add(mesh.Name.ToString(), new(mesh.Mesh, mesh.Position));
        }
        scene.Free();
        return result;
    }

    internal void Equip(ExpeditionCar car, RoadGrade grade)
    {
        var wheel = _wheels["Hero"].Mesh;
        wheel.SurfaceSetMaterial(0, _rubber);
        _driver = car;
        car.Build(wheel, grade, _surfaces.Add);
        var digits = Model.Part(car, _rank.Parts["Summit"].Mesh, Vector3.Down * .67f);
        digits.MaterialOverride = _rubber;
    }

    internal FleetCar Fit(Node3D car, int slot, int serial, bool occupied, bool parked = false)
    {
        var model = slot switch { 0 or 3 => _local, 2 => _ridge, 4 => _rank, _ => _kite };
        int variant = parked ? 0 : (serial / 3 + slot) % model.Paint.Length;
        if (slot == 3 && parked) variant = 1;
        if (slot == 5 && parked) variant = 3;
        var paint = model.Paint[variant];
        var wear = parked ? serial % 2 : serial % 5;
        return new FleetCar(car, model.Parts, paint, _glass, _rubber, _wheels["Road"].Mesh,
            _wheels["Far"].Mesh, model == _local, occupied, !parked && serial % 3 == 0,
            wear, serial % 2 == 0 ? -1 : 1, parked ? null : model.Batch, model.Tints[variant]);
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

/// <summary>Keep the original direct wheel children for ForecourtTaxi. Only the shell
/// leans. The wheels stay on their sampled road contacts through mesh changes.</summary>
internal sealed class FleetCar
{
    internal readonly MeshInstance3D Shell;
    internal readonly MeshInstance3D[] Wheels = new MeshInstance3D[4];
    internal readonly bool IsVan;
    private readonly MeshInstance3D _distance;
    private readonly Mesh _roadWheel, _farWheel, _middle, _proxy;
    private readonly Node3D _body;
    private readonly ProxyBatch? _batch;
    private readonly Color _tint;
    private int _lod = -1;
    private float _signal;
    private bool _braking, _dipped;

    internal FleetCar(Node3D root, Dictionary<string, CityFleet.Part> parts, ShaderMaterial paint,
        ShaderMaterial glass, ShaderMaterial rubber, Mesh roadWheel, Mesh farWheel,
        bool van, bool driver, bool passenger, int wear, int side, ProxyBatch? batch, Color tint)
    {
        _body = root;
        _batch = batch;
        _batch?.Reserve();
        _tint = tint;
        IsVan = van;
        _roadWheel = roadWheel;
        _farWheel = farWheel;
        _middle = parts["Distance"].Mesh;
        _proxy = parts["Proxy"].Mesh;
        MeshInstance3D Attach(Node3D parent, string name)
        {
            var part = parts[name];
            var node = Model.Part(parent, part.Mesh, part.Origin);
            node.Name = name;
            node.MaterialOverride = paint;
            node.SetInstanceShaderParameter("wear", (float)wear);
            node.SetInstanceShaderParameter("damage_side", (float)side);
            if (part.Origin != Vector3.Zero) node.SetInstanceShaderParameter("part_origin", part.Origin);
            return node;
        }
        Shell = Attach(root, "Shell");
        foreach (string key in new[] { "DoorLF", "DoorRF", "DoorLR", "DoorRR", "Hood", "Gate" })
            Attach(Shell, key);
        var panes = Attach(Shell, "Windows");
        panes.MaterialOverride = glass;
        panes.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        if (driver) Attach(Shell, "Driver");
        if (passenger) Attach(Shell, "Passenger");
        _distance = Attach(root, "Distance");
        _distance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        for (int k = 0; k < Wheels.Length; k++)
        {
            var centre = new Vector3(k % 2 == 0 ? -.9f : .9f, .38f, k < 2 ? -1.39f : 1.39f);
            Wheels[k] = Model.Part(root, roadWheel, centre);
            Wheels[k].MaterialOverride = rubber;
        }
        Detail(0);
    }

    internal void Update(float metresSquared, bool braking, float signal, bool dipped)
    {
        // Hysteresis keeps a camera near the threshold from swapping every frame.
        int near = _lod == 0 ? 43 : 37;
        int far = _lod == 2 ? 110 : 122;
        int level = metresSquared < near * near ? 0 : metresSquared < far * far ? 1 : 2;
        if (level != _lod) Detail(level);
        if (level == 2 && _batch != null)
        {
            _batch.Submit(_body.Transform, _tint);
            return;
        }
        if (_dipped != dipped)
        {
            _dipped = dipped;
            Shell.SetInstanceShaderParameter("dipped", dipped ? 1f : 0f);
            _distance.SetInstanceShaderParameter("dipped", dipped ? 1f : 0f);
        }
        if (_braking == braking && _signal == signal) return;
        _braking = braking;
        _signal = signal;
        Shell.SetInstanceShaderParameter("brake", braking ? 1f : 0f);
        Shell.SetInstanceShaderParameter("turn_signal", signal);
        _distance.SetInstanceShaderParameter("brake", braking ? 1f : 0f);
    }

    private void Detail(int level)
    {
        _lod = level;
        Shell.Visible = level == 0;
        bool individualProxy = level == 2 && _batch == null;
        _distance.Visible = level == 1 || individualProxy;
        _distance.Mesh = individualProxy ? _proxy : _middle;
        foreach (var wheel in Wheels)
        {
            wheel.Visible = level != 2;
            wheel.Mesh = level == 0 ? _roadWheel : _farWheel;
            wheel.CastShadow = level == 0 ? GeometryInstance3D.ShadowCastingSetting.On
                                         : GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }
}
