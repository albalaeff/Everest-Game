using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Pigeons;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

/// <summary>Draws the pigeons of one square. How they look and what they do is in Core/Kathmandu/Pigeons: here
/// their bones go to the shader in one texture, and each bird to the mesh its distance asks for.</summary>
internal sealed class PigeonLoft
{
    private const int Texels = Core.Kathmandu.Pigeons.Bone.Count * 3, Line = Texels * 4;
    // Every feather to 7 m, tracts of feathers to 22 m, and a small bird beyond.
    private const float Close = 7, Mid = 22, Gone = 75;

    /// <summary>Whoever may put the birds up, set by the crowd every frame. The first is the player.</summary>
    internal readonly List<Vector3> Walkers = [];
    /// <summary>People who stand still: birds only walk round them.</summary>
    internal readonly List<Vector3> Standing = [];
    /// <summary>Pigeons put up by feet since this was last cleared, and where.</summary>
    internal int Startled;
    internal Vector3 Fright;

    private readonly string _name;
    private readonly int _count;
    private readonly Vector3 _centre;
    private Task<PigeonFlock>? _settling;
    private PigeonFlock? _birds;
    private readonly ShaderMaterial _feathers;
    private readonly Node3D _loft;
    private readonly MultiMesh[] _levels = new MultiMesh[4];
    private readonly float[][] _places = new float[4][];
    private readonly int[] _shown = new int[4];
    private readonly float[] _bones;
    private readonly byte[] _pixels;
    private readonly Image _sheet;
    private readonly ImageTexture _skeletons;

    /// <summary>Milliseconds a frame spent on the birds, averaged over the last second or so.</summary>
    internal float Cost { get; private set; }

    /// <summary>Where the birds feed and what they are doing, for the checks.</summary>
    internal string Birding() => _birds is null ? "no birds yet" :
        $"{_birds.Birds.Count} birds, {Cost:F2} ms a frame, {_birds.Place.Perches.Count} perches, wheel at {_birds.Place.Wheel:F1} m, sites {string.Join(" ", _birds.Place.Sites.Select(s => $"({s.X:F1}, {s.Z:F1}; {_birds.Place.Room(s.X, s.Z):F1} m clear)"))}, "
        + string.Join(" ", _birds.Birds.GroupBy(b => b.Doing).Select(g => $"{g.Key} {g.Count()}"));

    /// <summary>A bird low over the square that has been at something for a moment, for pictures.</summary>
    internal (Vector3 At, float Yaw)? Find(string doing, float since)
    {
        foreach (var bird in _birds?.Birds ?? [])
            if (bird.Doing.ToString() == doing && bird.Since > since && bird.Since < since + .1f && (bird.At.Y < 2.5f || doing is "Wheel" or "Come"))
                return (G(bird.At) + _centre, bird.Yaw);
        return null;
    }

    /// <summary>Where one of the birds that sit or stand is, whichever comes up.</summary>
    internal Vector3? Anybody(Random random)
    {
        if (_birds is null || _birds.Birds.Count == 0) return null;
        var bird = _birds.Birds[random.Next(_birds.Birds.Count)];
        return bird.At.Y < 4 ? G(bird.At) + _centre : null;
    }

    internal static System.Numerics.Vector3 N(Vector3 v) => new(v.X, v.Y, v.Z);
    internal static Vector3 G(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>So many birds about a centre. Settling is the slow work, done by another thread, of learning the square.</summary>
    internal PigeonLoft(Node3D root, string name, Vector3 centre, int count, Task<PigeonFlock> settling)
    {
        (_name, _centre, _count, _settling) = (name, centre, count, settling);
        _bones = new float[count * Line];
        _pixels = new byte[count * Line * sizeof(float)];
        var plumage = Image.CreateFromData(Plumage.Size, Plumage.Size, false, Image.Format.Rgba8, Plumage.Paint());
        plumage.GenerateMipmaps();
        _sheet = Image.CreateFromData(Texels, count, false, Image.Format.Rgbaf, _pixels);
        _skeletons = ImageTexture.CreateFromImage(_sheet);
        _feathers = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pigeon.gdshader") };
        _feathers.SetShaderParameter("plumage", ImageTexture.CreateFromImage(plumage));
        _feathers.SetShaderParameter("bones", _skeletons);
        _loft = new Node3D { Name = name, Position = centre, Visible = false };
        root.AddChild(_loft);
        ArrayMesh[] meshes = [Bird(new(0)), Bird(new(1)), Bird(new(2))];
        // The last one throws the close birds' shadows with the middle mesh.
        for (int i = 0; i < _levels.Length; i++)
        {
            _places[i] = new float[count * 16];
            _levels[i] = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = meshes[i == 3 ? 1 : i], InstanceCount = count, VisibleInstanceCount = 0,
                CustomAabb = new(new(-24, -4, -24), new(48, 34, 48))
            };
            _loft.AddChild(new MultiMeshInstance3D
            {
                Name = "Birds" + i, Multimesh = _levels[i], MaterialOverride = _feathers,
                CastShadow = i == 0 ? GeometryInstance3D.ShadowCastingSetting.Off : i == 3 ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.On
            });
        }
    }

    private static ArrayMesh Bird(PigeonMesh bird)
    {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = bird.Points.Select(G).ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = bird.Normals.Select(G).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = bird.Pattern.Select(v => new Vector2(v.X, v.Y)).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = bird.Kind.Select(v => new Vector2(v.X, v.Y)).ToArray();
        arrays[(int)Mesh.ArrayType.Color] = bird.Zone.Select(v => new Color(v.X, v.Y, v.Z, v.W)).ToArray();
        var bones = new byte[bird.Points.Count * 4];
        for (int i = 0; i < bird.Points.Count; i++)
            (bones[i * 4], bones[i * 4 + 1], bones[i * 4 + 2]) = (bird.Bones[i].A, bird.Bones[i].B, (byte)(bird.Share[i] * 255 + .5f));
        arrays[(int)Mesh.ArrayType.Custom0] = bones;
        arrays[(int)Mesh.ArrayType.Index] = bird.Index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom0Shift));
        return mesh;
    }

    // Rice and maize, thrown by the handful.
    private void Scatter(PigeonFlock flock)
    {
        var grains = flock.Grains.SelectMany(g => g).ToArray();
        var mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, InstanceCount = grains.Length,
            Mesh = new SphereMesh { Radius = .0021f, Height = .0052f, RadialSegments = 6, Rings = 3, Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .7f } }
        };
        var random = new Random(9);
        for (int i = 0; i < grains.Length; i++)
        {
            var lie = new Basis(Vector3.Up, random.NextSingle() * Tau) * new Basis(Vector3.Right, PI / 2);
            bool maize = random.NextSingle() < .3f;
            mesh.SetInstanceTransform(i, new(maize ? lie.Scaled(Vector3.One * 1.35f) : lie, G(grains[i]) + Vector3.Up * .0018f));
            mesh.SetInstanceColor(i, (maize ? new Color("d69a35") : new Color("e4d8b8")).Darkened(.15f * random.NextSingle()));
        }
        _loft.AddChild(new MultiMeshInstance3D { Name = "Grain", Multimesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 16 });
    }

    internal void Step(float dt, CityDay day)
    {
        if (_birds is null)
        {
            if (_settling is not { IsCompleted: true }) return;
            if (_settling.IsFaulted) GD.PushError($"{_name} found no place: {_settling.Exception}");
            else Scatter(_birds = _settling.Result);
            _settling = null;
            if (_birds is null) return;
        }
        if (_loft.GetViewport()?.GetCamera3D() is not { } camera) return;
        var eye = camera.GlobalPosition;
        _loft.Visible = eye.DistanceSquaredTo(_centre) < Gone * Gone;
        if (!_loft.Visible) return;
        ulong start = Time.GetTicksUsec();
        _birds.People.Clear();
        foreach (var at in Walkers) _birds.People.Add(N(at - _centre));
        _birds.Standing.Clear();
        foreach (var at in Standing) _birds.Standing.Add(N(at - _centre));
        _birds.Day = Min(day.Daylight, 1 - day.Rain * .9f);
        _birds.Step(dt);
        if (_birds.Startled > 0) (Startled, Fright, _birds.Startled) = (Startled + _birds.Startled, G(_birds.Fright) + _centre, 0);
        _feathers.SetShaderParameter("wet", day.Rain);
        Show(eye, camera.GetFrustum());
        Cost = Cost * .98f + (Time.GetTicksUsec() - start) * .00002f;
    }

    private void Show(Vector3 eye, Godot.Collections.Array<Plane> view)
    {
        Array.Clear(_shown);
        for (int i = 0; i < _count; i++)
        {
            var bird = _birds!.Birds[i];
            var at = G(bird.At) + _centre;
            float far = at.DistanceTo(eye);
            // A bird just out of the picture still throws its shadow into it.
            bool seen = true, cast = true;
            foreach (var side in view)
            {
                float outside = side.DistanceTo(at);
                seen &= outside < .4f;
                cast &= outside < 6;
            }
            if (!cast) continue;
            bird.Pose.Write(_bones.AsSpan(i * Line, Line));
            if (far < Close)
            {
                if (seen) Put(0, i, bird);
                Put(3, i, bird);
            }
            else Put(far < Mid ? 1 : 2, i, bird);
        }
        Buffer.BlockCopy(_bones, 0, _pixels, 0, _pixels.Length);
        _sheet.SetData(Texels, _count, false, Image.Format.Rgbaf, _pixels);
        _skeletons.Update(_sheet);
        for (int i = 0; i < _levels.Length; i++)
        {
            if (_shown[i] > 0) _levels[i].Buffer = _places[i];
            _levels[i].VisibleInstanceCount = _shown[i];
        }
    }

    private void Put(int level, int row, Pigeon bird)
    {
        var to = _places[level].AsSpan(_shown[level]++ * 16, 16);
        to.Clear();
        to[0] = to[5] = to[10] = bird.Size;
        (to[3], to[7], to[11]) = (bird.At.X, bird.At.Y, bird.At.Z);
        (to[12], to[13], to[14], to[15]) = (row, bird.Load, bird.Lid, bird.Seed);
    }
}
