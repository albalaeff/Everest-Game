using Godot;
using Everest.Core.Kathmandu;
using static Everest.Core.Kathmandu.ShechenPlan;
using static Everest.Kathmandu.Shechen.Site;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Precinct
{
    private readonly StreetMesh _m;
    private readonly Node3D _root, _inside;
    private readonly Hall _hall;
    private readonly RainCover _roofs;
    internal StaticBody3D Treads { get; } = new() { Name = "ShechenTreads", CollisionLayer = 2, CollisionMask = 0 };
    private readonly StaticBody3D _walk = new() { Name = "ShechenPaving", CollisionLayer = 2 };
    private readonly ShaderMaterial _flags = new() { Shader = GD.Load<Shader>("res://shaders/shechen_flags.gdshader") };
    private readonly Color _cream = new("eac584"), _white = new("e6dbbe"), _red = new("91372c"),
        _iron = new("27453a"), _sill = new("85665c"), _dark = new("3e302c");

    internal Precinct(Node3D city, StreetMesh mesh, RoadGrade grade, RainCover roofs)
    {
        (_m, _roofs) = (mesh, roofs);
        var at = Point(0,0);
        _root = new Node3D { Name = "Shechen", Transform = new(Axes, at with { Y = grade.Height(at) }) };
        city.AddChild(_root);
        _root.AddChild(_walk);
        _root.AddChild(Treads);
        _flags.SetShaderParameter("limestone", GD.Load<Texture2D>("res://textures/rock_albedo.jpg"));
        _flags.SetShaderParameter("fabric_scan", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        _flags.SetShaderParameter("threshold", _root.Position);
        _flags.SetShaderParameter("forward", Axes.Z);
        // The passage, veranda, and closed rooms all use the same doorway datum.
        Pave(new(0,Court,9), new(39.99f, 67), 2.35f);
        Pave(new(0,Court,43.3f), new(11.5f, 1.6f), 2.35f);
        Pave(new(0,Court+Deck,-8.75f), new(27.1f,27.6f), Deck);
        Stair(Landing, 0, LowerSteps, 11.5f);
        Stair(Porch, Court, Steps, 15);
        Wings();
        Garden();
        CourtDetail();
        var front = Place("Front", 0, Court + Deck, 0);
        var relief = ExteriorCraft.Repousse();
        _ = new Exterior(front, mesh.Grain, relief);
        _ = new Gate(Place("GardenGate",6.8f,0,StreetGate + 1.04f,Mathf.Pi / 2), mesh.Grain, relief);
        _ = new Gate(Place("Passage",0,Court,Passage), mesh.Grain, relief, true);
        _inside = Place("Assembly", 0, Court + Deck, 0);
        _hall = new Hall(_inside, mesh.Grain);
        _inside.Visible = false;
        Cover(0, Court + Deck + 12, -11, 27.8f, 23.8f);
        Cover(0, Court + Deck + 6, 3.1f, 14.2f, 4.62f, .65f);
        Cover(0, Court + 10.5f, Passage, 49, 8.3f);
        Cover(0, Court + 4.2f, 43.5f, 11.9f, 1.4f, .28f);
        Cover(6.8f, 4.4f, StreetGate + 1.04f, 2.95f, 5);
    }

    internal void Step(Vector3 eye, CityDay day)
    {
        var here = _root.ToLocal(eye);
        // Keep the altar visible down the entire axis from the lower steps.
        bool visible = here.Z is > -29 and < 53 && Mathf.Abs(here.X) < 24;
        if (visible != _inside.Visible) _inside.Visible = visible;
        if (visible) _hall.SetLight(day.Daylight, day.Outage);
    }

    private Node3D Place(string name, float x, float y, float z, float yaw = 0)
    {
        var node = new Node3D { Name = name, Position = new(x,y,z), Rotation = Vector3.Up * yaw };
        _root.AddChild(node);
        return node;
    }

    private Vector3 W(float x, float y, float z) => _root.Transform * new Vector3(x,y,z);
    private void Cover(float x,float y,float z,float width,float depth,float rise = 0) =>
        _roofs.Add(W(x,y,z), Axes, width, depth, rise);

    private void Box(float x,float y,float z,float w,float h,float d,Color colour,
        Finish kind = Finish.Paint, int range = 1, bool solid = false) =>
        _m.Box(W(x,y,z), new(w,h,d), colour, Yaw, kind, range, solid);

    private void Pave(Vector3 top, Vector2 span, float height)
    {
        var size = new Vector3(span.X, height, span.Y);
        var centre = top - Vector3.Up * (height / 2);
        _root.AddChild(new MeshInstance3D { Position = centre, Mesh = new BoxMesh { Size = size }, MaterialOverride = _flags });
        _walk.AddChild(new CollisionShape3D { Position = centre, Shape = new BoxShape3D { Size = size } });
    }

    private void Stair(float z, float baseY, int count, float width)
    {
        float rise = count * Rise, run = count * Run;
        // The upper edge meets the level landing. The lower edge runs a
        // little under the paving to keep support through the last step.
        var slope = new Basis(Vector3.Right, Mathf.Atan2(rise,run));
        var top = new Vector3(0,baseY + rise / 2,z + run / 2);
        _walk.AddChild(new CollisionShape3D { Transform = new(slope,top - slope.Y * .18f + slope.Z * .04f),
            Shape = new BoxShape3D { Size = new(width,.36f,Mathf.Sqrt(run*run + rise*rise) + .08f) } });
        for (int i = 0; i < count; i++)
        {
            float h = (count-i)*Rise, at = z + (i+.5f)*Run;
            var size = new Vector3(width,h,Run);
            Treads.AddChild(new CollisionShape3D { Position = new(0,baseY+h/2,at),
                Shape = new BoxShape3D { Size = size } });
            _root.AddChild(new MeshInstance3D { Position = new(0,baseY+h/2,at),
                Mesh = new BoxMesh { Size = size }, MaterialOverride = _flags });
            Box(0,baseY+h-.021f,at+Run/2+.008f,width+.012f,.042f,.019f,_white,Finish.Paint,2);
            Box(0,baseY+h-.05f,at+Run/2+.002f,width,.011f,.006f,_sill,Finish.Paint,2);
            foreach (int side in new[] { -1,1 })
            {
                float x = side * (width/2+.17f);
                Box(x,baseY+(h+.23f)/2,at,.34f,h+.23f,Run,_cream,Finish.Stucco,1,true);
                Box(x,baseY+h+.25f,at,.38f,.04f,Run,_white);
                if (i%2 == 1) Planter(x,baseY+h+.27f,at,i+side);
            }
        }
    }
}
