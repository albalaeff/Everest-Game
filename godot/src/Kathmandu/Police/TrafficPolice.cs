using Everest.Core.Kathmandu.Traffic;
using Godot;

namespace Everest.Kathmandu.Police;

/// <summary>The policeman on his step in the middle of a chowk. He shows with his arms what <see cref="Officer"/>
/// has decided: his palm holds a street, and his forearm beckons the next one on.</summary>
internal sealed class TrafficPolice
{
    private const float Step = .24f, Shown = 190, Animated = 85;

    private readonly Officer _officer;
    private readonly StaticBody3D _place, _figure;
    private readonly PoliceBody _body;
    private readonly PoliceActing _acts;
    private readonly Face _face;
    private readonly PoliceWhistle _whistle;
    private float _owed;

    internal Node3D Figure => _figure;

    /// <summary>Where the street is that he has just shown his palm to, or waved on.</summary>
    internal float? Showing(Gesture sign)
    {
        foreach (var arm in new[] { _officer.Left, _officer.Right })
            if (arm.Sign == sign && arm.Age is > .9f and < 1.2f && arm.To is { } way) return _officer.Bearing(way);
        return null;
    }

    internal TrafficPolice(Node3D root, Crossroad node, CityFleet fleet, RoadGrade grade)
    {
        _officer = node.Officer!;
        var at = new Vector3(node.Middle.X, 0, node.Middle.Y);
        _place = new StaticBody3D { Name = "Police" + node.Index, CollisionLayer = 8, CollisionMask = 0, Position = at with { Y = grade.Height(at) } };
        root.AddChild(_place);
        var step = Everest.Kathmandu.Model.Part(_place, CityFleet.Load("Podium")["Body"].Mesh, Vector3.Zero);
        step.MaterialOverride = fleet.Paint;
        CityFleet.Dress(step, Colors.White, .7f, 0);
        _place.AddChild(new CollisionShape3D { Position = Vector3.Up * (Step / 2), Shape = new CylinderShape3D { Radius = .7f, Height = Step } });
        _figure = new StaticBody3D { Name = "Officer", CollisionLayer = 16, CollisionMask = 0, Position = Vector3.Up * Step };
        _figure.AddChild(new CollisionShape3D { Position = Vector3.Up * .91f, Shape = new CapsuleShape3D { Radius = .24f, Height = 1.77f } });
        _place.AddChild(_figure);
        _body = new PoliceBody(_figure, node.Index % PoliceBody.Men, Shown);
        _face = new Face(_body.Model, at);
        _acts = new PoliceActing(_body, node);
        _whistle = new PoliceWhistle(_figure, node.Index);
    }

    internal void Update(float dt, float time, Vector3 viewer, bool dark)
    {
        float far = viewer.DistanceSquaredTo(_place.Position);
        bool here = _officer.OnDuty && far < Shown * Shown;
        if (_figure.Visible != here)
        {
            _figure.Visible = here;
            _figure.CollisionLayer = here ? 16u : 0;
            if (here) _acts.Start();
        }
        if (!here) return;
        _whistle.Update(_officer, far);
        _owed += dt;
        // Far off a dozen poses a second will do.
        if (far > Animated * Animated && _owed < 1 / 12f) return;
        _body.Waistcoat = dark;
        for (; _owed > .05f; _owed -= .05f) _acts.Step(.05f, false);
        _acts.Step(_owed);
        _owed = 0;
        _body.Model.Rotation = Vector3.Up * _acts.Heading;
        _face.Update(time, far < 14 * 14);
    }
}
