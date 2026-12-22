using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // One reversible performance, with holds on the ground, the open struts
    // and the cargo floor. Only the latched position is written to the save.
    private const float OpenAt = 2.45f, LoadedAt = 6.85f, LatchedAt = 9.18f;
    private float _blocked, _take, _until, _approachTime, _returnPitch;
    private bool _approach, _back;
    internal bool Loading => _approach || _until > 0;
    private bool AtTrunk
    {
        get
        {
            var local = Vehicle.ToLocal(Player);
            return Mathf.Abs(local.X) < 1.35f && local.Z is > 2.43f and < 4.25f &&
                Mathf.Abs(local.Y + .67f) < .24f && Vehicle.LinearVelocity.Length() < .15f;
        }
    }

    private string LoadingPrompt => _back ? "Returning suitcase to the ground" :
        _approach ? "Moving behind the 4×4" :
        _take == OpenAt ? "E   Load suitcase" :
        _take == LoadedAt ? "E   Close trunk" :
        _take < OpenAt ? "Opening trunk" :
        _take < LoadedAt ? "Loading suitcase" : "Closing trunk";

    private void UseTrunk()
    {
        if (!Loading)
        {
            if (!AtTrunk) { Say("Walk around to the rear of the gold 4×4."); return; }
            _approach = true;
            _returnPitch = _pitch;
            _approachTime = Toast = 0;
        }
        else if (!_back && !_approach && _take == _until)
            _until = _take == OpenAt ? LoadedAt : LatchedAt;
    }

    private void CancelLoading()
    {
        if (_approach) _approach = false;
        else _back = true;
    }

    private void AtPickup(float dt)
    {
        var before = Player;
        float heading = Vehicle.Rotation.Y;
        var chassis = Vehicle.GlobalTransform;
        var axes = new Basis(Vector3.Up, heading);
        Vector3 Behind(float z) => (Vehicle.Position + axes.Z * z) with { Y = Player.Y };
        _yaw = Mathf.RotateToward(_yaw, heading, dt * 3.45f);
        if (_approach)
        {
            _approachTime += dt;
            var gap = Behind(2.71f) - Player;
            _feet.Velocity = gap.LimitLength(dt * 1.22f) / dt + Vector3.Down * 2;
            _feet.MoveAndSlide();
            Tow(before, dt);
            _step += _traveller.Step(_feet, (Player - before) with { Y = 0 }, _towYaw, dt);
            _pitch = Mathf.MoveToward(_pitch, -.57f, dt * 2);
            if (_approachTime > 3.5f || Vehicle.LinearVelocity.Length() > .15f)
            {
                _approach = false;
                Say("The loading area is blocked. Step clear and try again.");
            }
            else if (gap.Length() < .003f && Mathf.Abs(Mathf.AngleDifference(_towYaw, heading)) < .003f &&
                     _trail < .015f && Mathf.Abs(_pitch + .57f) < .01f)
            {
                _approach = false;
                _until = OpenAt;
            }
            return;
        }

        float t = Mathf.MoveToward(_take, _back ? 0 : _until, dt);
        float S(float a, float b) => Mathf.SmoothStep(a, b, t);
        float Window(float a, float b, float c, float d) => S(a, b) * (1 - S(c, d));
        float hatch = S(.65f, 2.23f) - S(7.46f, 8.86f);
        var latch = Tailgate.Grip(hatch);
        var pull = Tailgate.Pull(hatch);
        // Follow the moving edge with a backward step, then approach the
        // bumper only after the load clears it. Reverse on the same path.
        float stand = latch.Origin.Z + .43f + .06f * hatch;
        stand -= .735f * Window(4.81f, 5.86f, 6.13f, 6.83f);
        var move = Behind(stand) - Player;
        float retract = S(2.94f, 3.64f);
        float extension = 1 - retract;
        float centre = S(2.76f, 3.59f);
        float lift = S(4.06f, 5.38f);
        float over = S(5.31f, 5.92f);
        float slide = S(5.94f, 6.36f);
        float x = .422f + .048f * S(0, .45f) - .47f * centre;
        float z = 2.786f + .232f * S(0, .48f) - .1f * centre
            - .735f * S(4.81f, 5.86f) - .177f * over - .156f * slide;
        var floor = Vehicle.Position + axes * new Vector3(x, 0, z);
        floor.Y = SurfaceY(floor);
        var cargo = chassis * new Vector3(x, Tailgate.Floor + .052f * (1 - S(5.73f, 5.97f)), z);
        var basis = axes.Slerp(chassis.Basis, lift) * new Basis(Vector3.Right, -.085f * Window(4.06f, 4.72f, 4.86f, 5.29f));
        var bag = new Transform3D(basis, floor.Lerp(cargo, lift));
        // The hull is a solid driving proxy. Test the bag against the rest of
        // the scene, using the real sill and cargo floor for the car itself.
        if (_feet.TestMove(_feet.Transform, move, safeMargin: .0001f) || !Fits(bag, 1 | 8 | 16))
        {
            if (!_back) { _back = true; Say("Loading path blocked. Stepping back."); }
            _blocked += dt;
            if (_blocked > 2)
            {
                ReturnToArrivals();
                Say("Pickup blocked. Returned to arrivals with your suitcase.");
            }
            return;
        }
        _blocked = 0;
        _feet.Velocity = Vector3.Zero;
        _feet.Position += move;
        _step += _traveller.Step(_feet, move, heading, dt);
        _take = t;
        Vehicle.Hatch.Set(hatch);
        _towYaw = heading;

        _case.Pose(bag, extension, dt, lift == 0 || t >= 5.97f);
        _caseBody.Transform = bag;
        _caseBody.CollisionLayer = lift > .98f ? 0u : 32u;

        // Open with the outside latch, unload the hand as the struts take
        // over. To close, take the inner loop and release above the sill.
        float latchWeight = Window(.11f, .59f, 1.33f, 1.6f);
        float pullWeight = Window(6.91f, 7.4f, 8.04f, 8.23f);
        float handleWeight = 1 - S(.38f, .65f) + S(2.49f, 2.9f);
        float side = Window(3.55f, 4, 5.89f, 6.19f);
        var left = t < 2 ? Traveller.Contact.Latch(chassis * latch, latchWeight, false) :
            t > LoadedAt ? Traveller.Contact.Latch(chassis * pull, pullWeight, true) :
            Traveller.Contact.Side(bag, -1, side);
        // Clear the rim with the open palm before wrapping the side loop.
        var handle = Traveller.Contact.Handle(bag, Suitcase.Grip(extension), handleWeight);
        var loop = Traveller.Contact.Side(bag, 1, 1);
        float change = S(3.54f, 4);
        var path = handle.Centre.Lerp(loop.Centre, change) +
            axes * new Vector3(.105f, .129f, .045f) * (4 * change * (1 - change));
        var right = t < 4 ? new Traveller.Contact(path, handle.Palm.Slerp(loop.Palm, change), handleWeight,
            1 - Window(3.49f, 3.65f, 3.82f, 4)) :
            t < LoadedAt ? Traveller.Contact.Side(bag, 1, side) :
            Traveller.Contact.Latch(chassis * latch, Window(8.09f, 8.37f, 8.79f, 9.13f), false);
        float squat = .115f * Window(.06f, .57f, .92f, 1.48f)
            + .375f * Window(2.69f, 3.86f, 4.06f, 5.26f)
            + .12f * Window(8.2f, 8.75f, 8.87f, LatchedAt);
        float bend = .36f * Window(.07f, .6f, .99f, 1.49f)
            + 1.01f * Window(2.5f, 3.87f, 4.13f, 5.35f)
            + .47f * Window(5.22f, 5.94f, 6.18f, 6.76f)
            + .34f * Window(8.21f, 8.76f, 8.9f, LatchedAt);
        _cue = new(left, right, squat, bend);
        _pitch = -.57f + .46f * S(.81f, 2.18f) - .98f * Window(2.46f, 3.79f, 4.14f, 5.53f)
            + .43f * Window(6.31f, 7.31f, 7.47f, 8.32f) - .46f * S(8.01f, 8.85f);
        _pitch = Mathf.Lerp(_pitch, _returnPitch, S(8.88f, LatchedAt));
        if (t == 0 && _back)
        {
            _until = 0;
            _back = false;
            _trail = 0;
        }
        if (t < LatchedAt || _back) return;
        var saved = Arrival.Read(Trip.Write());
        if (!saved.Stow() || !saved.Save(SaveFolder))
        {
            _back = true;
            Say("Could not save your luggage. Returning the case to you.");
            return;
        }
        Trip = saved;
        _until = _take = 0;
        _outsideView = false;
        RideAlong();
        Say("Suitcase secured. Press E to drive.");
    }
}
