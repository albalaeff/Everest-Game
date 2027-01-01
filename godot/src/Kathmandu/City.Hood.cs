using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // Kerbside cars face local -Z. Their collision is a single box as tall as the
    // roof, so neither its height nor the simplified distance mesh is a handhold.
    private static bool Bonnet(StaticBody3D car, Vector3 start, Vector3 direction, float near, float width,
        out int side, out Vector3 hand, out Vector3 normal, out float peak)
    {
        (side, hand, normal, peak) = (0, default, default, 0);
        if (car.GetParent().Name.ToString() != "Kerbside" || !car.Name.ToString().StartsWith("Parked") ||
            car.GetNodeOrNull<MeshInstance3D>("Body") is not { } shell) return false;
        var toLocal = shell.GlobalTransform.AffineInverse();
        var box = shell.Mesh.GetAabb();
        float nose = box.Position.Z;
        // Reject approaches via a bumper, cabin, mirror or boot, including diagonal
        // paths whose entry is over the bonnet but whose exit crosses a pillar.
        foreach (float along in new[] { near, near + width })
        {
            float depth = (toLocal * (start + direction * along)).Z - nose;
            if (depth < .15f || depth > Mathf.Min(.74f, box.Size.Z * .18f)) return false;
        }
        var right = direction.Cross(Vector3.Up);
        side = right.Dot(shell.GlobalBasis.Z) > 0 ? 1 : -1;
        var palm = start + direction * (near + width * .46f) + right * (side * .17f);
        var strip = new DeckStrip(start, right, palm);
        strip.Read(shell, true);
        if (car.GetNodeOrNull<MeshInstance3D>("Glass") is { } glass) strip.Read(glass, false);
        if (!strip.Found || strip.Up.Y < .84f || strip.High > strip.Touch.Y + .145f) return false;
        (hand, normal, peak) = (strip.Touch, strip.Up, strip.High + .055f);
        return true;
    }

    // One pass on the jump edge over the actual painted triangles. Bound the whole
    // swept strip conservatively, and intersect the top triangle at the palm exactly.
    private sealed class DeckStrip(Vector3 origin, Vector3 right, Vector3 palm)
    {
        internal bool Found;
        internal float High = float.NegativeInfinity;
        internal Vector3 Touch, Up;

        internal void Read(MeshInstance3D part, bool paint)
        {
            var transform = part.GlobalTransform;
            var faces = part.Mesh.GetFaces();
            for (int i = 0; i + 2 < faces.Length; i += 3)
            {
                var a = transform * faces[i];
                var b = transform * faces[i + 1];
                var c = transform * faces[i + 2];
                float x = (a - origin).Dot(right), y = (b - origin).Dot(right), z = (c - origin).Dot(right);
                const float margin = .34f;
                if (x > margin && y > margin && z > margin || x < -margin && y < -margin && z < -margin) continue;
                High = Mathf.Max(High, Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y)));
                if (!paint) continue;

                var ab = b - a;
                var ac = c - a;
                var n = ab.Cross(ac);
                if (Mathf.Abs(n.Y) < 1e-9f) continue;
                var delta = palm - a;
                float u = delta.Cross(ac).Y / n.Y, v = ab.Cross(delta).Y / n.Y;
                if (u < 0 || v < 0 || u + v > 1) continue;
                var at = a + u * ab + v * ac;
                if (Found && at.Y <= Touch.Y) continue;
                (Found, Touch, Up) = (true, at, (n.Y < 0 ? -n : n).Normalized());
            }
        }
    }
}
