using PassingMode = Everest.Core.Kathmandu.Crowds.Passing;
using Godot;
using N2 = System.Numerics.Vector2;

namespace Everest.Kathmandu;

public partial class City
{
    // Distances are measured on the actual approach line. No sideways correction or
    // warp to a marker. The validation and the moving capsule share this trajectory.
    internal readonly record struct VaultPlan(Vector3 Start, Vector3 End, Vector3 Hand, Vector3 Normal,
        float Width, float Height, float Duration, int Side, StaticBody3D? Hood, bool Mantle,
        float Plant, float Lift, float Settle, float Peak, float ExtraRise)
    {
        internal Vector3 At(float t)
        {
            if (t <= 0) return Start;
            if (t >= 1) return End;
            var across = (End - Start) with { Y = 0 };
            float distance = across.Length();
            // Lift before driving the hips forward and clear the far edge before dropping.
            // Allow time to lift the knees even on a late jump. The derivative
            // of each end of the arc matches the speed on the straight traverse.
            float span = distance + Lift + Settle + ExtraRise, a = t * span, b = span - a;
            float rise = 2 * Lift + ExtraRise;
            float up = Mathf.Max(0, 1 - a / rise);
            float down = Settle == 0 ? 0 : Mathf.Max(0, 1 - b / (2 * Settle));
            float s = a < rise ? Lift * Mathf.Pow(a / rise, rise / Lift)
                : a - Lift - ExtraRise - Settle * down * down;
            float high = Peak - (Peak - Start.Y) * up * up - (Peak - End.Y) * down * down;
            if (Mantle) high = Mathf.Lerp(high, End.Y, Mathf.SmoothStep(.72f, 1, t));
            return (Start + across * (s / distance)) with { Y = high };
        }
    }

    // Passage includes walkers without physics bodies. Keep both the present path and
    // the predicted crossing clear, including a person's clothes and pack.
    private bool VaultCrowdClear(Vector3 start, Vector3 end, float duration, bool separating = false)
    {
        var origin = Crowds.Passage.Plan(start);
        var run = Crowds.Passage.Plan(end) - origin;
        foreach (var q in _passage.People)
        {
            var delta = q.Here - origin;
            float room = StandingRadius + .074f + q.Build.Half + q.Build.Deep + Mathf.Max(q.Build.Pack, q.Build.Head);
            // Only on an interrupted crossing may a step separate from a newly
            // overlapping safety margin. Never allow it to cut through a person.
            if (separating && delta.LengthSquared() < room * room && N2.Dot(delta, run) < 0 &&
                N2.Dot(delta, run - q.Going * duration) < 0) continue;
            if (Crosses(delta, run, room) || Crosses(delta, run - q.Going * duration, room)) return false;
        }
        return true;

        static bool Crosses(N2 delta, N2 travel, float room)
        {
            float t = Mathf.Clamp(N2.Dot(delta, travel) / Mathf.Max(.00001f, travel.LengthSquared()), 0, 1);
            return (delta - travel * t).LengthSquared() < room * room;
        }
    }

    private bool TryVault(Vector3 direction, float speed, out VaultPlan plan)
    {
        plan = default;
        if (Shechen.Site.Protected(_feet.GlobalPosition)) return false;
        if (speed < 1.2f || _passage.Press.Passing is not PassingMode.Free || direction.LengthSquared() < .9f) return false;
        var start = _feet.GlobalPosition;
        var space = GetWorld3D().DirectSpaceState;
        var right = direction.Cross(Vector3.Up);
        using var ray = PhysicsRayQueryParameters3D.Create(start, start, _feet.CollisionMask);
        // Ignore neither traffic nor pedestrians. If they are first, there is no vault.
        foreach (float level in new[] { .39f, .095f, .79f, 1.03f })
        {
            ray.From = start + Vector3.Up * level;
            ray.To = ray.From + direction * .82f;
            using var hit = space.IntersectRay(ray);
            if (hit.Count == 0) continue;
            if (hit["collider"].AsGodotObject() is not StaticBody3D body || body is AnimatableBody3D ||
                body.ShapeOwnerGetOwner(body.ShapeFindOwner(hit["shape"].AsInt32())) is not CollisionShape3D shape ||
                shape.Shape is not BoxShape3D box || shape.GlobalBasis.Y.Y < .98f) return false;
            var normal = hit["normal"].AsVector3();
            float facing = -direction.Dot(normal);
            if (facing < .86f) return false;
            var local = shape.GlobalBasis.Transposed() * normal;
            bool side = Mathf.Abs(local.X) > .95f;
            float near = ray.From.DistanceTo(hit["position"].AsVector3());
            float width = (side ? box.Size.X : box.Size.Z) / facing;
            if (near < .39f || width is < .04f or > 2.1f) return false;

            // Check both edges, not just the centre ray grazing the corner of a crate.
            var inverse = shape.GlobalTransform.AffineInverse();
            float half = (side ? box.Size.Z : box.Size.X) / 2;
            foreach (float s in new[] { near, near + width })
            {
                var p = inverse * (start + direction * s);
                if (Mathf.Abs(side ? p.Z : p.X) > half - .12f) return false;
            }
            int handSide = 1;
            StaticBody3D? hood = null;
            bool mantle = width > 1.15f;
            float contact = near + Mathf.Min(.23f, width / 2);
            Vector3 hand, up;
            float peak;
            if (body.CollisionLayer == 8)
            {
                if (speed < 3.2f || !side || facing < .96f ||
                    !Bonnet(body, start, direction, near, width, out handSide, out hand, out up, out peak)) return false;
                hood = body;
                mantle = false;
                contact = (hand - start).Dot(direction);
            }
            else
            {
                if (body.CollisionLayer is not (1 or 2)) return false;
                var probe = start + direction * contact;
                // Use the actual upper face. Even when at an angle the palm must stay on the rail.
                float inset = Mathf.Min(.17f, width * .4f);
                ray.From = probe + right * inset + Vector3.Up * 1.42f;
                ray.To = ray.From + Vector3.Down * 1.42f;
                using var top = space.IntersectRay(ray);
                if (top.Count == 0 || top["collider"].AsGodotObject() != body ||
                    top["shape"].AsInt32() != hit["shape"].AsInt32()) return false;
                (hand, up) = (top["position"].AsVector3(), top["normal"].AsVector3());
                if (up.Y < .98f) return false;
                // The linked seats share a box across the empty space above the cushions.
                // Use the top strip of the curved shell in ArrivalBay.Seats, with its
                // real slope, width, padding thickness and gaps between shells.
                if (InTerminal && box.Size.IsEqualApprox(new Vector3(2.285f, .917f, .716f)))
                {
                    float sign = Mathf.Sign(shape.GlobalPosition.Z - 150);
                    var plane = shape.ToGlobal(new Vector3(0, .977f - .479f, sign * .326f));
                    if (Mathf.Abs(direction.Z) < .96f) return false;
                    contact = (plane.Z - start.Z - right.Z * inset) / direction.Z;
                    var centre = start + direction * contact + right * inset;
                    float x = shape.ToLocal(centre).X;
                    float shell = Mathf.Round(x / .571f - .5f) + .5f;
                    if (Mathf.Abs(shell) > 1.5f || Mathf.Abs(x - shell * .571f) > .212f) return false;
                    up = new Vector3(0, .042f, -sign * .008f).Normalized();
                    hand = (centre with { Y = plane.Y }) + up * .025f;
                }
                peak = hand.Y + .055f;
            }
            float height = hand.Y - start.Y;
            if (height is < .105f or > 1.29f) return false;
            // The other side must be usable even for a mantle that ends on top.
            float far = near + width + .64f;
            if (!VaultLanding(start + direction * far, right, out var end)) return false;
            if (mantle)
            {
                far = near + .57f;
                if (!VaultLanding((start + direction * far) with { Y = hand.Y }, right, out end)) return false;
            }
            float lift = near - .12f, settle = mantle ? 0 : .52f;
            float minRise = Mathf.Lerp(.16f, .27f, Mathf.SmoothStep(.22f, .96f, height));
            float extra = Mathf.Max(0, (minRise * (far + lift + settle) - 2 * lift) / (1 - minRise));
            float lead = hood is null ? .24f : .49f;
            float plant = (Mathf.Max(lift, contact - lead) + lift + extra) / (far + lift + settle + extra);
            float duration = Mathf.Clamp(far / Mathf.Max(speed, 2.5f), .32f + height * .36f, .92f);
            if (!VaultCrowdClear(start, end, duration)) return false;
            var candidate = new VaultPlan(start, end, hand, up, width, height, duration, handSide, hood,
                mantle, plant, lift, settle, Mathf.Max(peak, end.Y + .045f), extra);
            if (!VaultSweep(candidate)) return false;
            plan = candidate;
            return true;
        }
        return false;
    }

    private bool VaultLanding(Vector3 point, Vector3 right, out Vector3 foot)
    {
        var space = GetWorld3D().DirectSpaceState;
        foot = point;
        using var ray = PhysicsRayQueryParameters3D.Create(point, point, _feet.CollisionMask);
        var along = Vector3.Up.Cross(right);
        foreach (var offset in new[] { Vector3.Zero, right, -right, along, -along })
        {
            ray.From = point + offset * .24f + Vector3.Up * .33f;
            ray.To = ray.From + Vector3.Down * .74f;
            using var floor = space.IntersectRay(ray);
            if (floor.Count == 0 || floor["collider"].AsGodotObject() is not StaticBody3D { CollisionLayer: 1 or 2 } floorBody ||
                floorBody is AnimatableBody3D ||
                floor["normal"].AsVector3().Y < .96f) return false;
            float y = floor["position"].AsVector3().Y;
            if (offset == Vector3.Zero) foot.Y = y;
            else if (Mathf.Abs(foot.Y - y) > .075f) return false;
        }
        using var capsule = new CapsuleShape3D { Height = StandingHeight, Radius = StandingRadius + .014f };
        using var test = new PhysicsShapeQueryParameters3D
        {
            Shape = capsule, CollisionMask = _feet.CollisionMask, Transform = new(Basis.Identity, foot + Vector3.Up * (CentreHeight + .025f))
        };
        var blocked = space.IntersectShape(test, 1);
        return blocked.Count == 0;
    }

    private bool VaultSweep(VaultPlan plan)
    {
        var space = GetWorld3D().DirectSpaceState;
        using var capsule = new CapsuleShape3D { Height = StandingHeight, Radius = StandingRadius + .009f };
        using var test = new PhysicsShapeQueryParameters3D { Shape = capsule, CollisionMask = _feet.CollisionMask };
        // The lone roof-height proxy was checked against its actual bodywork by Bonnet.
        if (plan.Hood is { } hood) test.Exclude = [hood.GetRid()];
        const int segments = 24;
        var from = plan.Start;
        for (int i = 1; i <= segments; ++i)
        {
            var to = plan.At(i / (float)segments);
            test.Transform = new(Basis.Identity, from + Vector3.Up * (CentreHeight + .016f));
            test.Motion = to - from;
            if (space.CastMotion(test)[0] < 1) return false;
            from = to;
        }
        return true;
    }
}
