using System;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Everest.Climbing;
using Everest.Coaching;
using Everest.Content;
using Everest.Core;
using Everest.Core.Coach;
using Everest.Core.Level;
using Everest.Interface;
using Everest.Physics;
using Everest.Simulation;
using Godot;

namespace Everest;

public partial class RepairMarkerWindow : Node3D
{
    private Camera3D _camera = null!;
    private ClimbHud _hud = null!;
    private ClimbCoach _adapter = null!;
    private Coach _coach = null!;
    private CoachedClimb _world = null!;
    private Trail _trail = null!;
    private Vector3 _healthy;
    private Vector3 _broken;
    private Vector2 _previous;

    public void SetUp()
    {
        const string healthy = "twin-crevasse";
        const string broken = "wide-crevasse";
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        Expedition.Start(mountain.Scenario(1, training: false, alone: true), rules.All);
        var physics = rules.Physics;
        var state = JsonNode.Parse(physics.Save().GetRawText())!.AsObject();
        var wide = state["ladders"]!.AsArray().Single(ladder => ladder!["id"]!.GetValue<string>() == broken)!;
        wide["broke"] = 1;
        wide["free"] = "start";
        physics.Load(JsonState.Parse(state.ToJsonString()));
        physics.Stand(Section.Player, 200.25, clipped: true);
        _world = new CoachedClimb(physics, rules.Hazards, rules.Lamps, Section.Player, rules.Jolts,
            mountain.Route.Base?.To ?? 0, () => true);
        _coach = new Coach(null);
        _trail = new Trail(physics.Terrain.Points[^1].X);
        _hud = new ClimbHud();
        var overlay = new CanvasLayer();
        AddChild(overlay);
        overlay.AddChild(_hud);
        _adapter = new ClimbCoach(_hud, null);

        var healthyEnd = physics.Ladder(healthy)[^1];
        var brokenEnd = physics.Ladder(broken)[0];
        var tip = _coach.Tip(_world, SimulationClock.StepSeconds);
        var cue = CoachCard.Marks(_coach, _world, _hud.Words.Coach).SingleOrDefault();
        var climber = physics.Climber(Section.Player);
        var near = new Vector2((float)(healthyEnd.X - climber.X), (float)(healthyEnd.Y - climber.Y)).Length();
        var far = new Vector2((float)(brokenEnd.X - climber.X), (float)(brokenEnd.Y - climber.Y)).Length();
        Require(physics.LadderCondition(healthy) == LadderCondition.Whole &&
            physics.LadderCondition(broken) == LadderCondition.Broken && near < far &&
            Math.Abs(physics.Along(Section.Player) - 200.25) < 0.01,
            FormattableString.Invariant($"shared bank healthy={near:F3} broken={far:F3} along={physics.Along(Section.Player):F3}"));
        Require(tip == CoachTip.LadderBroken && cue is { Words: "Stand here, hold F", Key: null } && cue.At == brokenEnd,
            $"repair mark tip={tip} key={cue?.Key} words={cue?.Words} at={cue?.At} expected={brokenEnd}");

        _healthy = ToWorld(healthyEnd);
        _broken = ToWorld(brokenEnd);
        Endpoint(_healthy, new Color("#396a91"));
        Endpoint(_broken, new Color("#7dacc8"));
        _camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 5, Current = true };
        AddChild(_camera);
    }

    public void Pose(int frame)
    {
        var centre = (_healthy + _broken) / 2 + new Vector3(0, 0, frame * 0.10f);
        _camera.Position = centre + new Vector3(4, 3.2f, 0);
        _camera.LookAt(centre, Vector3.Up);

        // Only the trail is needed by the production projection. Do not initialize the full level.
        var climb = new Climb();
        try
        {
            typeof(Climb).GetProperty(nameof(Climb.Trail))!.SetValue(climb, _trail);
            typeof(ClimbCoach).GetMethod("Mark", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(_adapter, [climb, _coach, _world, _camera]);
        }
        finally
        {
            climb.Free();
        }
    }

    public void CheckFrame(int frame)
    {
        using var rendered = GetViewport().GetTexture().GetImage();
        var screen = GetViewport().GetVisibleRect();
        var scale = new Vector2(rendered.GetWidth(), rendered.GetHeight()) / screen.Size;
        var broken = (_camera.UnprojectPosition(_broken) - screen.Position) * scale;
        var healthy = (_camera.UnprojectPosition(_healthy) - screen.Position) * scale;
        Require(broken.DistanceTo(healthy) > 40 &&
            CountOrange(rendered, broken) > 0 && CountOrange(rendered, healthy) == 0,
            $"frame {frame} repair orange at {broken} and clear at {healthy}");
        if (frame == 0)
        {
            _previous = broken;
        }
        if (frame == 5)
        {
            Require(_previous.DistanceTo(broken) > 4, $"camera move {_previous} to {broken}");
            var png = Convert.ToBase64String(rendered.SavePngToBuffer());
            const int chunkLength = 1800;
            for (var start = 0; start < png.Length; start += chunkLength)
            {
                GD.Print($"REPAIR PNG {start / chunkLength:D3} {png.Substring(start, Math.Min(chunkLength, png.Length - start))}");
            }
        }
    }

    private Vector3 ToWorld(Point point)
    {
        var spot = _trail.Place(point);
        return new Vector3((float)spot.X, (float)spot.Y, (float)spot.Z);
    }

    private void Endpoint(Vector3 at, Color color)
    {
        var box = new MeshInstance3D
        {
            Position = at,
            Mesh = new BoxMesh { Size = new Vector3(0.35f, 0.16f, 0.35f) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = color,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            },
        };
        AddChild(box);
    }

    private static int CountOrange(Image image, Vector2 centre)
    {
        var x = (int)Math.Round(centre.X);
        var y = (int)Math.Round(centre.Y);
        var found = 0;
        for (var dy = -3; dy <= 3; dy++)
        {
            for (var dx = -3; dx <= 3; dx++)
            {
                var pixel = image.GetPixel(x + dx, y + dy);
                if (pixel.R > 0.8 && pixel.G > 0.25 && pixel.G < 0.75 && pixel.B < 0.4)
                {
                    found++;
                }
            }
        }
        return found;
    }

    private static void Require(bool good, string description)
    {
        if (!good)
        {
            throw new InvalidOperationException(description);
        }
        GD.Print($"REPAIR PASS {description}");
    }
}
