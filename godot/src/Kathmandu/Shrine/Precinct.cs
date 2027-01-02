using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>The Boudhanath Stupa and what stands in its square: the parts of the Kit in their places, and what one can
/// walk into. Sizes in BoudhaPlan, notes and references in docs/kathmandu-boudhanath.md.</summary>
internal sealed partial class Precinct
{
    private readonly Node3D _root;
    private readonly StaticBody3D _solid = new() { Name = "BoudhaSolid" };
    private readonly Kit _kit;
    private readonly Figures _figures;
    private readonly Fires _fires;
    private readonly Shades _shades = new();
    private float _rain;

    /// <summary>Its middle on the ground, in the city.</summary>
    internal Vector3 Centre { get; }

    internal Precinct(Node3D city, Vector3 centre, Texture2D grain)
    {
        Centre = centre;
        _root = new Node3D { Name = "Boudhanath", Position = centre };
        city.AddChild(_root);
        _root.AddChild(_solid);
        _kit = new(grain);
        _kit.Take("Court");
        _figures = new(grain);
        _fires = new(_kit, _root);
        Monument();
        Court();
        Wall();
        Solids();
        Flags();
        Square();
        Lights();
        _shades.Lay(_root);
    }

    private void Put(string part, Transform3D at, params ReadOnlySpan<float> reach) => _kit.Put(_root, part, at, reach);

    private static Transform3D At(float x, float y, float z, float turn = 0) => new(new Basis(Vector3.Up, turn), new(x, y, z));

    private void Monument()
    {
        // From the path round it the middle is 52 m away: everything there is seen at its best.
        // Their shadows are cast by the next level down, which is a quarter as heavy and no different at the edge.
        foreach (var part in new[] { "Plinths", "Dome", "Harmika", "Spire", "Parasol" })
        {
            Put(part, Transform3D.Identity, 82, 210, 0);
            var near = _root.GetChild<GeometryInstance3D>(_root.GetChildCount() - 3);
            near.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _root.AddChild(new MeshInstance3D { Name = part + "Shadow", Mesh = _kit.Part(part, 1), CustomAabb = near.CustomAabb, VisibilityRangeEnd = 82, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly });
        }
        // Amitabha in each niche of the dome: painted over many times, or bare again.
        var round = new Figure[108];
        var dice = new Random(9);
        float Between(float a, float b) => a + (b - a) * dice.NextSingle();
        for (int i = 0; i < round.Length; i++)
        {
            float a = (i + .5f) * Tau / round.Length;
            round[i] = new(Kit.Way(a) * 18.0f + Vector3.Up * 7.08f, a, _kit.Roll(.54f, .58f), dice.Next(10) < 7 ? Coat.Painted : Coat.Clay, Between(.15f, .50f), Between(.25f, .60f));
        }
        _figures.Row(_root, Figures.Amitabha, round);
    }

    /// <summary>What stands on the first terrace, along the wall and in the ring of houses.</summary>
    private void Court()
    {
        float terrace = BoudhaPlan.Plinths[0].Top;
        for (int i = 0; i < 4; i++)
        {
            var turn = new Basis(Vector3.Up, i * Tau / 4);
            foreach (int s in new[] { 1, -1 })
            {
                var p = turn * new Vector3(s * 17.4f, terrace, 37.2f);
                Put("Chorten", new(turn, p), 30, 80, 400);
                Solid(p + Vector3.Up * 1.1f, new(2.2f, 2.2f, 2.2f), i * Tau / 4);
            }
            var pole = turn * new Vector3(30.2f, terrace, 30.2f);
            Put("Mast", new(turn, pole), 45, 260);
            Solid(pole + Vector3.Up, new(.7f, 2, .7f), i * Tau / 4);
        }
        // The pair that kneels at the foot of the north stairs' second flight.
        foreach (int s in new[] { 1, -1 })
        {
            // Facing south up the steps, east is on the visitor's left. Each seat is
            // modelled in the same frame as the elephant, including the curve of its cloth.
            var mount = At(s * 3.3f, terrace, -34.6f, PI);
            Put("Elephant", mount, 34, 120);
            Put(s > 0 ? "Warrior" : "Bearer", mount, 34, 120);
            Solid(mount * new Vector3(0, .7f, 0), new(1.1f, 1.4f, 2.4f), 0);
            Solid(mount * new Vector3(0, 2.025f, -.26f), new(1.1f, 1.25f, 1.1f), 0);
        }
        // Hearths for juniper on both sides of the way in, inside the wall.
        foreach (int s in new[] { 1, -1 }) Hearth(Kit.Way(PI + s * .26f) * 44.6f);
        // Two monasteries stand among the houses, one across from the way in.
        foreach (float slot in BoudhaPlan.Gompas)
        {
            var monastery = Ring(slot, BoudhaPlan.Fronts);
            if (slot == BoudhaPlan.GuruLhakhang) Guru(monastery);
            else Put("Gompa", monastery, 62, 150, 900);
            _shades.Lit = true;
            _shades.Under(monastery * new Transform3D(Basis.Identity, new(0, .003f, -3.9f)), new(8.2f, 3.9f), .45f, .45f, 0, 42, Joined.Both);
            _shades.Lit = false;
        }
    }

    private void TeachingWheel(Transform3D monastery)
    {
        // The group spans about 21% of the 16.4 m front. Cap the kit's 3 m seat
        // so the sill supports both outer lotus feet at the larger scale.
        var cap = new BoxMesh
        {
            Size = new(3.60f, .25f, .62f),
            Material = new StandardMaterial3D { AlbedoColor = new Color("76362b"), Roughness = .8f }
        };
        var seat = monastery * At(0, GuruPlan.Cap, -.12f);
        _root.AddChild(new MeshInstance3D { Name = "ParapetCap", Mesh = cap, Transform = seat, VisibilityRangeEnd = 190 });
        var casting = new Transform3D(Basis.FromScale(Vector3.One * 1.15f), new(0, cap.Size.Y / 2 - .003f, 0));
        ReadOnlySpan<float> reach = [19, 65, 190];
        for (int i = 0; i < reach.Length; i++)
            _root.AddChild(Kit.Ranged(new MeshInstance3D
            {
                Name = "Dharma" + i, Mesh = GiltProfile(_kit.Part("Dharma", i)), Transform = seat * casting
            }, reach, i));
        Kit.Align(_root, reach.Length);
    }

    private void Solid(Vector3 p, Vector3 size, float turn) =>
        _solid.AddChild(new CollisionShape3D { Position = p, Rotation = Vector3.Up * turn, Shape = new BoxShape3D { Size = size } });

    private void Pillar(Vector3 p, float radius, float high) =>
        _solid.AddChild(new CollisionShape3D { Position = p + Vector3.Up * high / 2, Shape = new CylinderShape3D { Radius = radius, Height = high } });

    // Boxes and cylinders for the big shapes: the terraces can be walked, up the ramps their stairs make.
    private void Solids()
    {
        float low = 0;
        for (int i = 0; i < 3; i++)
        {
            var q = BoudhaPlan.Plinths[i];
            float high = q.Top + 1, y = q.Top - high / 2;
            Solid(new(0, y, 0), new(2 * q.Out, high, 2 * q.Half), 0);
            Solid(new(0, y, 0), new(2 * q.Half, high, 2 * q.Out), 0);
            Solid(new(0, y, 0), new(2 * q.Corner, high, 2 * q.Corner), 0);
            var (wide, tread) = BoudhaPlan.Stairs[i];
            float rise = q.Top - low, run = Round(rise / .175f) * tread, slope = Atan2(rise, run), length = Sqrt(rise * rise + run * run);
            for (int side = 0; side < 4; side++)
            {
                float a = side * Tau / 4;
                var turn = new Basis(Vector3.Up, a);
                // The ramp's top runs through the edges of the steps.
                var ramp = turn * new Basis(Vector3.Right, slope);
                var mid = turn * new Vector3(0, low + rise / 2, q.Out + run / 2) - ramp.Y * .2f;
                _solid.AddChild(new CollisionShape3D { Transform = new(ramp, mid), Shape = new BoxShape3D { Size = new(wide, .4f, length + .1f) } });
                foreach (int s in new[] { 1, -1 })
                    Solid(turn * new Vector3(s * (wide / 2 + .21f), low + .7f, q.Out + run / 2 + .15f), new(.42f, 1.4f + rise * .5f, run + .8f), a);
            }
            low = q.Top;
        }
        Pillar(new(0, low, 0), 19.5f, 1);
        Pillar(new(0, low, 0), BoudhaPlan.DomeRadius + 1, 9);
        Pillar(new(0, low + 9, 0), 10, 12);
        // The wall, with its way in left open.
        for (int i = 0; i < BoudhaPlan.Sides; i++)
        {
            float a = i * Tau / BoudhaPlan.Sides, r = BoudhaPlan.Wall - BoudhaPlan.Thick / 2;
            var turn = new Basis(Vector3.Up, a);
            if (i != BoudhaPlan.North) Solid(turn * new Vector3(0, 1.3f, r), new(BoudhaPlan.Side, 2.6f, BoudhaPlan.Thick + .16f), a);
            else
                foreach (int s in new[] { 1, -1 })
                {
                    float w = BoudhaPlan.Side / 2 - BoudhaPlan.Gate;
                    Solid(turn * new Vector3(s * (BoudhaPlan.Gate + w / 2), 1.3f, r), new(w, 2.6f, BoudhaPlan.Thick + .16f), a);
                }
            float b = a + PI / BoudhaPlan.Sides;
            Solid(Kit.Way(b) * 47.84f + Vector3.Up * 1.3f, new(.9f, 2.6f, 1.75f), b);
        }
        foreach (float slot in BoudhaPlan.Gompas)
        {
            if (slot == BoudhaPlan.GuruLhakhang) continue;
            float a = slot * Tau / BoudhaPlan.Houses;
            var turn = new Basis(Vector3.Up, a);
            Solid(turn * new Vector3(0, 5, BoudhaPlan.Fronts + 5.05f), new(16.4f, 11, 5.5f), a);
            foreach (int s in new[] { 1, -1 }) Solid(turn * new Vector3(s * 5.95f, 5, BoudhaPlan.Fronts + 3.9f), new(4.5f, 11, 7.8f), a);
            Solid(turn * new Vector3(0, .1f, BoudhaPlan.Fronts + 1.2f), new(7.4f, 1.04f, 2.4f), a);
        }
    }

    internal void Step(float dt, Vector3 viewer, CityDay day)
    {
        float away = new Vector2(viewer.X - Centre.X, viewer.Z - Centre.Z).Length();
        if (away > 900) return;
        GuruView(viewer, day);
        _rain = day.Rain;
        _kit.Step(dt, day.Rain, day.Daylight);
        _figures.Wet(day.Rain);
        _shades.Step(Kit.Dusk(day.Daylight));
        Glow(Kit.Dusk(day.Daylight), away);
        if (away > 130) return;
        foreach (var row in _rows) row.Settle();
        Roll(dt, day);
    }
}
