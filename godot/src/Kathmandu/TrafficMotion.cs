using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

internal sealed class TrafficMotion(FleetCar car)
{
    private sealed class Hub
    {
        private readonly MeshInstance3D _mesh;
        private readonly TrafficRide.Wheel _wheel;
        private readonly Basis _facing;
        private readonly Vector3 _mount;
        private Vector3 _last;
        internal readonly bool Front;
        internal float Steer => _wheel.Steer;

        internal Hub(FleetKind kind, MeshInstance3D mesh)
        {
            _mesh = mesh;
            _mount = _last = mesh.Position;
            _facing = FleetKind.Facing(_mount);
            Front = _mount.Z < kind.Middle;
            _wheel = new(_mount.X, Front, kind.Radius, kind.Wheelbase);
        }

        internal void Step(Transform3D previous, Transform3D pose, Basis tangent,
            float travel, float turn, float dt, bool visible, RoadGrade grade, FleetKind kind)
        {
            var centre = _mount;
            if (visible)
            {
                // The four sampled patches need not lie on one plane. Apply only
                // the residual from AxlePose along the local suspension axis.
                var patch = pose * (_mount with { Y = 0 });
                centre.Y += (grade.Height(patch) - patch.Y) / pose.Basis.Y.Y;
            }
            var delta = (pose.Origin - previous.Origin) + (pose.Basis * centre - previous.Basis * _last);
            _last = centre;
            _wheel.Step(-delta.Dot(tangent.Z), delta.Dot(tangent.X), travel, turn, dt);
            if (!visible) return;
            var roll = new Basis(Vector3.Left, _wheel.Spin) * _facing;
            _mesh.Transform = kind.Parts.ContainsKey("Fork") && Front ? kind.Turned(_wheel.Steer) * new Transform3D(roll, centre)
                : new(new Basis(Vector3.Up, _wheel.Steer) * roll, centre);
        }
    }

    private readonly Hub[] _hubs = Array.ConvertAll(car.Wheels, mesh => new Hub(car.Kind, mesh));
    private readonly TrafficRide _ride = new();
    private Transform3D _previous;
    internal bool Braking => _ride.Braking;
    internal float TurnSignal => _ride.TurnSignal;

    internal void Step(Transform3D pose, float speed, float dt, bool visible, RoadGrade grade)
    {
        var previous = _previous;
        _previous = pose;
        // Place(..., 0) seeds the history at the actual spawn, never at the origin.
        if (dt <= 0) return;
        var before = previous.Basis.Z with { Y = 0 };
        var after = pose.Basis.Z with { Y = 0 };
        float turn = before.SignedAngleTo(after, Vector3.Up);
        _ride.Step(speed, turn, dt);
        var tangent = previous.Basis.Slerp(pose.Basis, .5f);
        foreach (var hub in _hubs) hub.Step(previous, pose, tangent, speed * dt, turn, dt, visible, grade, car.Kind);
        // A tempo and a rickshaw have one wheel in front, the rest two.
        float steer = _hubs[1].Front ? (_hubs[0].Steer + _hubs[1].Steer) * .5f : _hubs[0].Steer;
        _ride.Indicate(steer, dt);
        if (!visible) return;
        if (car.Fork != null) car.Fork.Transform = car.Kind.Turned(steer);
        // A bike leans as a whole into the bend instead, about its tyres.
        var frame = Basis.FromEuler(new(_ride.Pitch, 0, car.Kind.Bike ? 0 : _ride.Roll));
        var pivot = Vector3.Up * .52f;
        car.Shell.Transform = new(frame, pivot - frame * pivot);
    }
}
