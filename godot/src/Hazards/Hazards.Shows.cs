using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Everest.Kit;
using Everest.Simulation;
using Godot;

namespace Everest.Hazards;

public sealed partial class Hazards
{
    /// <summary>A tower standing over a serac stretch: where and how it stands, its ice as it stands
    /// now (the stump once its top has gone), its mesh, and the rubble it has left.</summary>
    private sealed class Standing
    {
        private readonly List<MeshInstance3D> _rubble = [];
        private readonly Material? _depthOnly;
        private readonly MeshInstance3D? _depth;

        /// <param name="depthOnly">Its depth drawn first, if the picture has the prepass.</param>
        public Standing(HazardTower tower, IceMesh ice, MeshInstance3D mesh, Material? depthOnly)
        {
            Tower = tower;
            Ice = ice;
            Mesh = mesh;
            _depthOnly = depthOnly;
            _depth = Depth(mesh);
        }

        public HazardTower Tower { get; }

        public IceMesh Ice { get; private set; }

        public MeshInstance3D Mesh { get; }

        /// <summary>Whether its top is falling now, and whether it has broken before.</summary>
        public bool Falling { get; set; }

        public bool Broke { get; private set; }

        /// <summary>How tall its ice stands, in metres.</summary>
        public double Tall
        {
            get
            {
                var (low, high, _) = Ice.Bounds();
                return high.Y - low.Y;
            }
        }

        /// <summary>Its top gone: what stands is <paramref name="stump"/>, drawn as <paramref name="mesh"/>.</summary>
        public void Broken(IceMesh stump, ArrayMesh mesh)
        {
            Ice = stump;
            Mesh.Mesh = mesh;
            _depth?.Mesh = mesh;
            Broke = true;
        }

        /// <summary>The rubble its fall left, drawn as <paramref name="mesh"/> under <paramref name="parent"/>.</summary>
        public void Lay(ArrayMesh mesh, Material material, Node parent)
        {
            var rubble = new MeshInstance3D
            {
                Name = $"{Mesh.Name}-rubble-{_rubble.Count}",
                Mesh = mesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
            parent.AddChild(rubble);
            Depth(rubble);
            _rubble.Add(rubble);
        }

        /// <summary><paramref name="drawn"/>'s depth drawn first, if the picture has the prepass.</summary>
        private MeshInstance3D? Depth(MeshInstance3D drawn)
        {
            if (_depthOnly is null)
            {
                return null;
            }
            var depth = new MeshInstance3D
            {
                Name = "depth",
                Mesh = drawn.Mesh,
                MaterialOverride = _depthOnly,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            drawn.AddChild(depth);
            return depth;
        }

        public void Free()
        {
            foreach (var rubble in _rubble)
            {
                rubble.QueueFree();
            }
            _rubble.Clear();
            Mesh.QueueFree();
        }
    }

    /// <summary>A hazard being shown: from the step its seconds begin at, where it is (for the shake
    /// to be felt by how far off it is), how far off it's felt, and what it raises.</summary>
    private abstract class Sight(double starts, double within)
    {
        public double Starts { get; } = starts;

        public double Within { get; } = within;

        public abstract Vector3 At { get; }

        /// <summary>Its own seconds at <paramref name="now"/>, the expedition's steps as drawn.</summary>
        public double Seconds(double now) => (now - Starts) * SimulationClock.StepSeconds;

        public abstract IEnumerable<Puff> Puffs { get; }

        public abstract void Draw(double seconds);

        public abstract double Shake(double seconds);

        public abstract bool Over(double seconds);

        /// <summary>Done: what it moved, let go; what it leaves, left.</summary>
        public abstract void Finish();

        /// <summary>Cleared away before it's done, as for a climb begun over.</summary>
        public virtual void Cancel() => Finish();
    }

    /// <summary>A serac's fall: the tower's top leaning out, breaking into blocks that fall and shatter
    /// into rubble; the stump left standing in its place. Its fall is worked out on a thread of its
    /// own (a few tens of milliseconds, too long for a frame), the tower standing as it was until then:
    /// it's drawn from where it has got to by then, a frame or two into its crack.</summary>
    private sealed class Collapse : Sight
    {
        private readonly Hazards _hazards;
        private readonly Standing _standing;
        private readonly Task<SeracFall> _working;
        private SeracFall? _fall;
        private IReadOnlyList<IceMesh> _pieces = [];
        private MeshInstance3D?[] _drawn = [];
        private bool[] _shown = [];
        private bool _failed;
        private bool _laid;

        public Collapse(Hazards hazards, Standing standing, Task<SeracFall> working, double starts)
            : base(starts, ShakenWithin)
        {
            _hazards = hazards;
            _standing = standing;
            _working = working;
            Zone = standing.Tower.Over;
            var (_, high, _) = standing.Ice.Bounds();
            Top = new Vector3((float)standing.Tower.Foot.X, (float)high.Y, (float)standing.Tower.Foot.Z);
            At = Vector(standing.Tower.Trail);
            standing.Falling = true;
            Draw(0);
        }

        public string Zone { get; }

        /// <summary>Where its top was, for its crack to be heard from.</summary>
        public Vector3 Top { get; }

        public override Vector3 At { get; }

        public override IEnumerable<Puff> Puffs => _fall?.Dust ?? [];

        public override void Draw(double seconds)
        {
            if (_laid || !Ready())
            {
                return;
            }
            var fall = _fall!;
            if (seconds >= fall.Ends)
            {
                Lay();
                return;
            }
            Array.Clear(_shown);
            foreach (var pose in fall.At(Math.Max(seconds, 0)))
            {
                var mesh = _drawn[pose.Piece] ??= Piece(pose.Piece);
                mesh.Transform = KitMesh.Transform(pose.Place);
                mesh.Visible = true;
                _shown[pose.Piece] = true;
            }
            for (var index = 0; index < _drawn.Length; index++)
            {
                if (!_shown[index] && _drawn[index] is { } mesh)
                {
                    mesh.Visible = false;
                }
            }
        }

        public override double Shake(double seconds) => _fall?.Shake(seconds) ?? 0;

        public override bool Over(double seconds) => _failed || (_fall is not null && seconds >= _fall.Settles);

        public override void Finish()
        {
            if (_fall is not null)
            {
                Lay();
            }
            _standing.Falling = false;
        }

        public override void Cancel()
        {
            _laid = true;
            foreach (var mesh in _drawn)
            {
                mesh?.QueueFree();
            }
            _standing.Falling = false;
        }

        /// <summary>Whether its fall is worked out: once it is, the stump stands where the tower did,
        /// and its top, the same ice, is drawn moving from then on.</summary>
        private bool Ready()
        {
            if (_fall is not null)
            {
                return true;
            }
            if (_failed || !_working.IsCompleted)
            {
                return false;
            }
            if (!_working.IsCompletedSuccessfully)
            {
                _failed = true;
                GD.PushError($"Hazards: a serac's fall couldn't be worked out: {_working.Exception?.GetBaseException().Message}");
                return false;
            }
            var fall = _fall = _working.Result;
            _pieces = fall.Pieces;
            _drawn = new MeshInstance3D?[_pieces.Count];
            _shown = new bool[_pieces.Count];
            _standing.Broken(fall.Stump, IceMeshes.Of([fall.Stump], detailed: false));
            return true;
        }

        /// <summary>A piece of ice, its points where they stood in the tower, moved by its place.</summary>
        private MeshInstance3D Piece(int index)
        {
            var mesh = new MeshInstance3D
            {
                Name = $"{_standing.Mesh.Name}-piece-{index}",
                Mesh = IceMeshes.Of([_pieces[index]], detailed: false),
                MaterialOverride = _hazards._moving,
                // A shard's shadow is under a texel of the sun's shadow map: it would only flicker.
                CastShadow = _pieces[index].Volume > 0.2 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _hazards.AddChild(mesh);
            return mesh;
        }

        /// <summary>All come to rest: the rubble laid in one mesh, as a reload lays it, and the moving
        /// pieces let go.</summary>
        private void Lay()
        {
            if (_laid || _fall is null)
            {
                return;
            }
            _laid = true;
            _standing.Lay(IceMeshes.Of(_fall.Rubble(), detailed: false), _hazards._still, _hazards);
            foreach (var mesh in _drawn)
            {
                mesh?.QueueFree();
            }
            Array.Clear(_drawn);
        }
    }

    /// <summary>An avalanche's powder cloud, or a cornice's, pouring down the wall across the trail.</summary>
    private sealed class Cloud(PowderCloud cloud, double starts) : Sight(starts, AvalancheShakenWithin)
    {
        public override Vector3 At { get; } = Vector(cloud.Path.Count > 0 ? cloud.Point(cloud.ToTrail) : V3.Zero);

        public override IEnumerable<Puff> Puffs => cloud.Puffs;

        public override void Draw(double seconds)
        {
        }

        public override double Shake(double seconds) => cloud.Shake(seconds);

        public override bool Over(double seconds) => seconds >= cloud.Settles;

        public override void Finish()
        {
        }
    }

    /// <summary>A snow bridge dropping into its crevasse, or a lip crumbling after a ladder's end.</summary>
    private sealed class Crumbling : Sight
    {
        /// <summary>How far the eye goes from a snow bridge's hole before it's let go, in metres.</summary>
        private const float HoleSeenWithin = 40;

        /// <summary>The longest a hole is kept, in seconds.</summary>
        private const double HoleKept = 180;

        private readonly Hazards _hazards;
        private readonly Crumble _crumble;
        private readonly MeshInstance3D[] _lumps;
        private readonly MeshInstance3D? _top;
        private readonly MeshInstance3D? _down;
        private readonly float _edge;
        private readonly ShaderMaterial? _under;

        public Crumbling(Hazards hazards, Crumble crumble, double starts)
            : base(starts, ShakenWithin * 0.25)
        {
            _hazards = hazards;
            _crumble = crumble;
            if (crumble.Hole is { } hole && hazards._pitTop is { } pitTop && hazards._pitDown is { } pitDown && hazards._pitLumps is { } pitLumps)
            {
                var (top, down, edge) = PitMeshes.Of(hole, hazards._height);
                _edge = edge;
                _top = Part("hole", top, pitTop);
                _down = Part("hole-down", down, pitDown);
                _under = (ShaderMaterial)pitLumps.Duplicate();
                _under.SetShaderParameter("edge", edge);
                hazards._holes.Add(_under);
            }
            _lumps = [.. crumble.Lumps.Select((lump, index) => Part($"lump-{index}", IceMeshes.Of([lump.Mesh], detailed: false), hazards._moving))];
            At = crumble.Lumps.Count > 0 ? Vector(crumble.Lumps[0].From) : Vector3.Zero;
        }

        public override Vector3 At { get; }

        public override IEnumerable<Puff> Puffs => _crumble.Puffs;

        public override void Draw(double seconds)
        {
            var shown = seconds >= 0;
            _top?.Visible = shown;
            _down?.Visible = shown;
            for (var index = 0; index < _lumps.Length; index++)
            {
                var lump = _lumps[index];
                if (_crumble.Lumps[index].At(seconds) is { } at)
                {
                    lump.Transform = KitMesh.Transform(at.Place).ScaledLocal(Vector3.One * (float)at.Scale);
                    lump.Visible = true;
                    // Down in the hole it's seen through it, as the crevasse is.
                    if (_down is not null)
                    {
                        var under = lump.Position.Y < _edge - Crumble.BridgeSnow * 0.5f;
                        lump.MaterialOverride = under ? _under : _hazards._moving;
                    }
                }
                else
                {
                    lump.Visible = false;
                }
            }
        }

        public override double Shake(double seconds) => seconds >= 0 && seconds < 0.6 ? 0.35 * (1 - seconds / 0.6) : 0;

        /// <summary>Its snow settled; a bridge's hole kept while the eye is near it.</summary>
        public override bool Over(double seconds) =>
            seconds >= _crumble.Settles
            && (_top is null || seconds > HoleKept || _hazards._walker is not { } walker || walker.Camera.GlobalPosition.DistanceTo(At) > HoleSeenWithin);

        public override void Finish()
        {
            foreach (var lump in _lumps)
            {
                lump.QueueFree();
            }
            _top?.QueueFree();
            _down?.QueueFree();
            if (_under is not null)
            {
                _hazards._holes.Remove(_under);
            }
        }

        private MeshInstance3D Part(string name, Mesh mesh, Material material)
        {
            var part = new MeshInstance3D
            {
                Name = name,
                Mesh = mesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            _hazards.AddChild(part);
            return part;
        }
    }
}
