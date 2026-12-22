using Godot;

namespace Everest.Kathmandu;

public partial class ExpeditionCar
{
    // One small pendant shared by the exterior and cabin. Its origin sits 2 mm
    // inside the lower lip of the mirror housing, behind the reflective plane.
    private static readonly Vector3 CharmPivot = new(0, .966f, -.628f);
    private MeshInstance3D _charm = null!;
    private Vector3 _pivotVelocity;
    private Vector2 _swing, _swingRate;
    private bool _pivotSampled;

    private void BuildCharm()
    {
        var mesh = new ExpeditionBody.Panels();
        Color thread = new("922f28"), knot = new("c24529"), brass = new("dca956");
        Color gold = new("ffbc39"), amber = new("f18a25"), orange = new("d76221");

        // Millimetres below the pivot. Alternate the raised folds of the petals
        // and finish the braid with a small bound, flared tassel.
        void Turn(int sides, params (float Drop, float Radius, float Fold, Color Tint)[] rows)
        {
            Vector3 Point(int row, int i)
            {
                var (drop, radius, fold, _) = rows[row];
                float a = Mathf.Tau * i / sides;
                float r = radius + fold * Mathf.Cos(a * (sides / 4));
                return new Vector3(r * Mathf.Cos(a), -drop, r * Mathf.Sin(a)) * .001f;
            }
            for (int j = 1; j < rows.Length; j++)
            for (int i = 0; i < sides; i++)
            {
                int k = (i + 1) % sides;
                mesh.Quad(Point(j - 1, i), Point(j, i), Point(j, k), Point(j - 1, k), rows[j].Tint);
            }
        }

        Turn(8, (0, 1.5f, 0, thread), (48, 1.4f, 0, thread),
            (50, 4, 0, brass), (53, 4, 0, brass), (54, 2, 0, brass),
            (59, 6, 0, knot), (63, 5, 0, thread), (68, 3, 0, thread));
        Turn(36, (65, 2, 0, amber), (69, 12, 2, gold), (74, 16, 2, amber),
            (76, 14, -2, orange), (81, 19, -2, gold), (86, 18, -2, amber),
            (87, 15, 2, orange), (92, 17, 2, amber), (98, 11, 1, orange), (100, 2, 0, orange));
        Turn(12, (98, 5, 0, knot), (103, 6, 0, knot), (106, 4, 0, thread),
            (109, 4, 0, brass), (110, 3, 0, thread), (138, 8, 1.5f, knot), (137, 0, 0, thread));
        _charm = Model.Part(this, mesh.Finish(.82f), CharmPivot);
        _charm.Name = "Marigold";
        _charm.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    private void ResetCharm()
    {
        _pivotSampled = false;
        _swing = _swingRate = Vector2.Zero;
        _charm.Basis = Basis.Identity;
    }

    private void StepCharm(float dt)
    {
        if (dt <= 0) return;
        // Differentiate world velocity before changing frames so cornering at
        // constant speed still pulls the flower outwards. No forces on the car.
        var frame = GlobalBasis;
        var velocity = LinearVelocity + AngularVelocity.Cross(frame * CharmPivot);
        var acceleration = _pivotSampled ? (velocity - _pivotVelocity) / dt : Vector3.Zero;
        _pivotVelocity = velocity;
        _pivotSampled = true;
        var pull = frame.Transposed() * (GetGravity() - acceleration);
        const float limit = .29f; // horizontal component of a unit cord, about 17 degrees
        var target = (new Vector2(pull.X, pull.Z) / Mathf.Max(9.8f, pull.Length())).LimitLength(limit);

        // A damped 9 cm pendulum. Bound the integration step on a stall and
        // remove outward speed at the stop while preserving tangential swing.
        float step = Mathf.Min(dt, .04f);
        _swingRate += ((target - _swing) * 109 - _swingRate * 7) * step;
        _swing += _swingRate * step;
        if (_swing.LengthSquared() > limit * limit)
        {
            var normal = _swing.Normalized();
            _swing = normal * limit;
            _swingRate -= normal * Mathf.Max(0, _swingRate.Dot(normal));
        }
        var down = new Vector3(_swing.X, -Mathf.Sqrt(1 - _swing.LengthSquared()), _swing.Y);
        _charm.Basis = new Basis(new Quaternion(Vector3.Down, down));
    }
}
