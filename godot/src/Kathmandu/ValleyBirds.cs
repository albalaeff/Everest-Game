using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Birds;
using Everest.Kathmandu.Birds;
using Godot;
using static Everest.Kathmandu.PigeonLoft;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>The valley's wild birds: the river's shelducks, the black kites over the city and flocks of rock pigeons.
/// How they live is in Core/Kathmandu/Birds; docs/kathmandu-birds.md tells how they are made.</summary>
internal sealed class ValleyBirds
{
    private const float Middle = 477;
    private readonly Node3D _wild;
    private readonly RoadGrade _grade;
    private readonly List<Node3D> _afloat = [];
    private readonly Plumed _ducks, _kites, _pigeons;
    private readonly List<Flock> _flocks = [];
    private readonly List<IFeathered> _roving = [];
    private readonly Spray _spray;
    private readonly Ripples _ripples;
    private readonly BirdVoices _voices;
    private float _storm;

    internal Raft Raft { get; }
    internal Airspace Air { get; }
    /// <summary>Whoever they mind instead of the camera, for pictures.</summary>
    internal Vector3? Visitor { get; set; }

    /// <param name="poles">The tops of poles along the streets, the way the street runs there, and towards its middle.</param>
    internal ValleyBirds(Node3D root, RoadGrade grade, ShaderMaterial water, IEnumerable<(Vector3 Top, Vector3 Along, Vector3 Face)> poles)
    {
        _grade = grade;
        _wild = new Node3D { Name = "ValleyBirds" };
        root.AddChild(_wild);
        // Quiet stretches between the bridges, with room for a pair to swim.
        float[] reaches = [.. new[] { -92f, 9f, 74f, 211f }.Where(z => !Roads.Exists(r => r.Distance(P(Middle, z)) < r.Width / 2 + 11))];
        // Where streets cross it, almost at the water.
        var decks = new List<(float From, float To)>();
        for (int z = -145; z < 305; z++)
        {
            if (!Roads.Exists(r => r.Distance(P(Middle, z)) < r.Width / 2 + 2)) continue;
            if (decks.Count > 0 && decks[^1].To == z) decks[^1] = (decks[^1].From, z + 1);
            else decks.Add((z, z + 1));
        }
        var river = new River(Middle, 6.4f, ValleyTerrain.Waterline, -145, 305, reaches, Decks: [.. decks]);
        Raft = new(river, Under, 3);
        Air = new([.. new Vector3[]
        {
            new(505, 55, 87), new(420, 73, -143), new(614, 62, -398), new(-359, 54, 6), new(-591, 79, 45), new(176, 63, 225),
            new(-95, 98, -525), new(760, 102, 458), new(-710, 108, -490), new(297, 141, 935), new(-998, 163, 280), new(940, 149, -651)
        }.Select(N)], poles.Select(p => new Pole(N(p.Top), N(p.Along), N(p.Face))), river, Under, 11);
        foreach (var (at, i) in new Vector3[] { new(623, 35, 162), new(-583, 34, 41), new(-367, 36, -21), new(617, 47, -392), new(477, 34, -72), new(-446, 34, -295) }.Select((at, i) => (at, i)))
        {
            _flocks.Add(new(N(at), 8, i + 1));
            _roving.AddRange(_flocks[^1].Birds);
        }
        _ducks = Plumed.Shelducks(_wild, Raft.Birds.Count);
        _kites = Plumed.Kites(_wild, Air.Kites.Count);
        _pigeons = Plumed.Pigeons(_wild, _roving.Count);
        _spray = new(_wild, ValleyTerrain.Waterline);
        _ripples = new(water, river.Flow);
        _voices = new(_wild);
        // Where each duck is on the water, for whoever looks for it.
        for (int i = 0; i < Raft.Birds.Count; i++)
        {
            _afloat.Add(new Node3D { Name = $"Shelduck{i}", Visible = false });
            _wild.AddChild(_afloat[i]);
        }
    }

    // The top of what stands or lies below a place.
    internal float Under(System.Numerics.Vector3 at)
    {
        var here = G(at);
        float ground = _grade.Height(here);
        if (_wild.GetWorld3D()?.DirectSpaceState is not { } space) return ground;
        using var ray = PhysicsRayQueryParameters3D.Create(here with { Y = 260 }, here with { Y = -60 }, 1 | 2);
        using var hit = space.IntersectRay(ray);
        return hit.Count > 0 ? Math.Max(hit["position"].AsVector3().Y, Math.Min(ground, ValleyTerrain.Waterline)) : ground;
    }

    /// <summary>A bird that has been at something for a moment, for pictures: a duck's doing, or a kite's near the river.</summary>
    internal Winged? Find(string doing, float since)
    {
        bool Now(object what, float time) => what.ToString() == doing && time > since && time < since + .1f;
        return (Winged?)Raft.Birds.Find(b => Now(b.Doing, b.Since)) ?? Air.Kites.Find(k => Now(k.Doing, k.Since) && Math.Abs(k.At.X - Middle) < 260);
    }

    /// <summary>Walls and a car's doors keep much of their calls out.</summary>
    internal void Hear(bool inside, bool cabin) => _voices.Muffled = inside ? 13 : cabin ? 9 : 0;

    internal void Step(float dt, Vector3 camera, float rain, float hour)
    {
        _storm = Mathf.MoveToward(_storm, rain, dt * .16f);
        float daylight = Mathf.SmoothStep(5.8f, 6.7f, hour) * (1 - Mathf.SmoothStep(17, 18.4f, hour));
        Raft.People.Clear();
        Raft.People.Add(N(Visitor ?? camera));
        Air.People.Clear();
        Air.People.Add(N(Visitor ?? camera));
        (Raft.Day, Air.Day, Air.Rain) = (daylight, daylight, _storm);
        Raft.Step(dt);
        Air.Step(dt);
        // Pigeons are on their roofs at night and in a downpour.
        bool out1 = daylight * (1 - _storm * .65f) > .4f;
        if (out1) foreach (var flock in _flocks) flock.Step(dt);
        _voices.Step();
        for (int i = 0; i < _afloat.Count; i++)
        {
            var bird = Raft.Birds[i];
            _afloat[i].Position = G(bird.At) with { Y = ValleyTerrain.Waterline };
            _afloat[i].Visible = !bird.Flying && camera.DistanceSquaredTo(_afloat[i].Position) < 110 * 110;
            Listen(bird, camera);
        }
        foreach (var kite in Air.Kites) Listen(kite, camera);
        _spray.Step(dt);
        _ripples.Step(dt, Raft, camera);
        var view = _wild.IsInsideTree() ? _wild.GetViewport()?.GetCamera3D()?.GetFrustum() : null;
        _ducks.Show(Raft.Birds, camera, view, _storm);
        _kites.Show(Air.Kites, camera, view, _storm);
        _pigeons.Show(out1 ? _roving : [], camera, view, _storm);
    }

    private void Listen(Winged bird, Vector3 camera)
    {
        foreach (var cue in bird.Cues)
        {
            _voices.Play(bird, cue, camera);
            if (cue.What != "splash" || G(cue.At).DistanceSquaredTo(camera) > 60 * 60) continue;
            _spray.Throw(G(cue.At), cue.Loud, G(bird.Going));
            _ripples.Ring(G(cue.At), cue.Loud);
        }
        bird.Cues.Clear();
    }
}
