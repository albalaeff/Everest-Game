using System;
using System.IO;
using Godot;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Walking;

// Read after all gameplay hooks, including rope work, falls and tools.
public partial class PaceProbe : Node, IFigureHook
{
    private Climb _climb = null!;
    private Walker _walker = null!;
    private StreamWriter _log = null!;
    private Route _route = null!;
    public int Order => int.MaxValue;
    public override void _Ready()
    {
        _climb = GetNode<Climb>("../Climb");
        _walker = GetNode<Walker>("../Walker");
        _route = Route.Parse(Godot.FileAccess.GetFileAsString("res://level/route.json"));
        _log = new StreamWriter(ProjectSettings.GlobalizePath("user://motion.csv"));
        _log.WriteLine("frame,tick,actor,along,dist,x,y,side,mode,ladder,gait,moving,fall,hang,dead,down,haul,lower,ice,picks,clip,grip,phase,pace,yaw,rx,ry,rz,lx,ly,lz,tx,ty,tz,hx,hy,hz,jx,jy,jz,cx,cy,cz,tired,duty");
        AddToGroup(IFigureHook.Group);
    }

    // Separate headless end-zone drill. The ordinary through-run never calls these.
    public void StandAt(double along) => _walker.Teleport(_route.DistanceAt(along));

    public void Drive(int forward, double turn)
    {
        _climb.Driven = (forward, 0);
        _climb.Look.Turn(turn, 0);
    }

    public override void _ExitTree() => _log?.Dispose();
    public void Posing(FigureFrame frame) { }
    public void Posed(FigureFrame frame)
    {
        if (frame.Climber is not { } id) return;
        var view = _climb.Physics.Climber(id);
        var body = _climb.Rules.Body.Climber(id);
        var along = _climb.AlongOf(id);
        var pose = frame.Pose;
        var yaw = Math.Atan2(pose.Root.Az.X, pose.Root.Az.Z);
        var left = pose.OnBone(ClimberRig.FootL, 0, -ClimberGait.Ankle, -ClimberGait.Sole);
        var right = pose.OnBone(ClimberRig.FootR, 0, -ClimberGait.Ankle, -ClimberGait.Sole);
        var duty = id == _climb.Sherpa ? _climb.Rules.Sherpa.View.Doing.ToString() : "";
        var camera = _walker.Camera.GlobalPosition;
        static string XYZ(V3 v) => FormattableString.Invariant($"{v.X:F6},{v.Y:F6},{v.Z:F6}");
        _log.Write(FormattableString.Invariant($"{Engine.GetProcessFrames()},{_climb.Solo.Step},{id},{along:F6},{_route.DistanceAt(along):F6},{view.X:F6},{view.Y:F6},{view.Side:F5},{frame.Mode},{view.Ladder},{body.Pace},{view.Moving},"));
        _log.Write(FormattableString.Invariant($"{view.Falling},{view.Hanging},{view.Dead},{view.Down},{view.Hauling},{view.Lowering},{view.OnIce},{view.Picks.Count},{view.Clipping},{Math.Max(frame.Grips.Left, frame.Grips.Right):F3},{frame.Stance.Phase:F6},{frame.Stance.Pace:F4},{yaw:F6},"));
        _log.WriteLine(FormattableString.Invariant($"{XYZ(pose.Root.Origin)},{XYZ(left)},{XYZ(right)},{XYZ(pose.Hand(0))},{XYZ(pose.Hand(1))},{camera.X:F5},{camera.Y:F5},{camera.Z:F5},{body.Tiredness},{duty}"));
    }
}
