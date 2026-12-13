using System;
using System.Collections.Generic;
using Everest.Content;
using Everest.Core.Camps;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Level;

/// <summary>
/// The Icefall's place, built as today's scene builds it (`IcefallScene.build` in
/// src/rendering3d/icefall-scene.ts, and `IcefallForTests`): the route's own ground, laid by the C#
/// core's slope physics, bent into the trail; the glacier's shape hung on it; the camps' tents pitched
/// beside the trail and their ground levelled; the towers stood on the glacier; and the ground cut into
/// the sheets its meshes are made of, the sky kept off it by the towers. Pure, and the same on every
/// machine: the level's seed is today's.
/// </summary>
public sealed class Icefall
{
    /// <summary>The level's own seed: the same Icefall on every climb, as a place is.</summary>
    public const double Seed = 311;

    /// <summary>The place round the core's own route, from a fresh expedition's ground, its valley's
    /// walls made by <paramref name="walls"/> if given (#319), today's made-up ones if not.</summary>
    public static Icefall Build(ValleyWallsMaker? walls = null)
    {
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        Expedition.Start(mountain.Scenario(1, training: false), rules.All);
        var sizes = mountain.Tents.Sizes;
        return new Icefall(
            rules.Physics.Terrain,
            rules.Physics.Ice,
            mountain.Route.Parts,
            mountain.Route.Camps,
            new TentForm(sizes),
            sizes.Dome.Width,
            walls);
    }

    /// <param name="terrain">The slope physics' line.</param>
    /// <param name="ice">The stretches of it where the trail walks bare ice.</param>
    /// <param name="parts">The route's parts.</param>
    /// <param name="camps">The camps, with their tents' doors.</param>
    /// <param name="form">A tent's floor.</param>
    /// <param name="domeWidth">How wide Base Camp's big dome is across.</param>
    /// <param name="walls">Makes the valley's walls in place of today's made-up ones (#319).</param>
    public Icefall(
        Terrain terrain,
        IReadOnlyList<Stretch> ice,
        IReadOnlyList<PartData> parts,
        IReadOnlyList<Camp> camps,
        ITentFloor form,
        double domeWidth,
        ValleyWallsMaker? walls = null)
    {
        Terrain = terrain;
        Trail = new Trail(terrain.Points.Count > 0 ? terrain.Points[^1].X : 0);
        Shape = new GlacierShape(terrain, Trail, parts, ice, Seed, walls);
        // The camps' tents beside the trail, their ground levelled before it's cut (#314).
        Pitch = new TentPitch(terrain, Trail, camps, form, Shape, Seed, domeWidth);
        Shape.Level(Pitch.Pads);
        Seracs = SeracField.Stand(Shape, Seed);
        Ground = new GlacierGround(Shape, new SkyShare(Seracs));
    }

    public Terrain Terrain { get; }

    public Trail Trail { get; }

    public GlacierShape Shape { get; }

    public TentPitch Pitch { get; }

    /// <summary>The towers of ice, and the blocks fallen from them.</summary>
    public IReadOnlyList<Serac> Seracs { get; }

    /// <summary>The ground's sheets and pieces; <see cref="GlacierGround.Drawn"/> is the ground as drawn.</summary>
    public GlacierGround Ground { get; }
}
