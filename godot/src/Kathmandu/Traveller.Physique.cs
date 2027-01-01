using System;
using Godot;
using Slot = Godot.Mesh.ArrayType;

namespace Everest.Kathmandu;

internal sealed partial class Traveller
{
    private readonly Vector3 _pelvisLift;

    // Fit the playable instance once, in Approach's metre bind space. The
    // cutaway at the passport desk has its own choreography and shares the
    // source PackedScene, so never edit its Skin, mesh or animation resource.
    private sealed class Physique
    {
        private readonly Skeleton3D _rig;
        private readonly Skin _skin;
        private readonly int[] _slot;
        private readonly Vector3[] _start, _shift;
        private readonly Vector3[] _across = new Vector3[2];
        private readonly int _neck;
        internal readonly Vector3[] Delta;

        internal Physique(Skeleton3D rig, MeshInstance3D body, Limb[] sides, int hips, int spine, int chest, int neck)
        {
            _rig = rig;
            _neck = neck;
            _skin = (Skin)body.Skin.Duplicate();
            int count = rig.GetBoneCount();
            _slot = new int[count];
            Array.Fill(_slot, -1);
            _start = new Vector3[count];
            _shift = new Vector3[count];
            Delta = new Vector3[count + 2];
            for (int i = 0; i < _skin.GetBindCount(); i++)
            {
                int bone = _skin.GetBindBone(i);
                if (bone < 0) bone = rig.FindBone(_skin.GetBindName(i));
                _slot[bone] = i;
                _start[bone] = _skin.GetBindPose(i).AffineInverse().Origin;
            }

            // The extra height comes from femur, shin and thorax. On this
            // skeleton the thighs branch from Spine below Spine1.
            Move(hips, Vector3.Up * .046f);
            Extend(spine, .010f);
            Extend(chest, .011f);
            Extend(neck, .013f);
            foreach (var side in sides)
            {
                var outwards = Vector3.Left * side.Side;
                Move(side.Hip, outwards * .005f);
                Extend(side.Knee, .024f);
                Extend(side.Foot, .022f);
                Move(side.Collar, outwards * .005f);
                Extend(side.Arm, .024f);
                Extend(side.Elbow, .023f);
                Extend(side.Wrist, .019f);
            }
            // Godot orders parents before children. Carry the change down
            // the chain and rebase every bind, including fingers and eyelids.
            for (int i = 0; i < count; i++)
            {
                int parent = rig.GetBoneParent(i);
                if (parent >= 0) _shift[i] += _shift[parent];
                int slot = _slot[i];
                if (slot < 0) continue;
                var inverse = _skin.GetBindPose(slot);
                inverse.Origin -= inverse.Basis * _shift[i];
                _skin.SetBindPose(slot, inverse);
            }
            foreach (var side in sides)
            {
                string name = side.Side < 0 ? "Bip01 L Toes" : "Bip01 R Toes";
                int toe = side.Toes = rig.AddBone(name);
                var foot = _skin.GetBindPose(_slot[side.Foot]);
                _across[side.Side < 0 ? 0 : 1] = foot.AffineInverse().Basis.Z.Normalized();
                var joint = new Transform3D(Basis.Identity, Ball * foot.Basis.X.Length());
                rig.SetBoneParent(toe, side.Foot);
                rig.SetBoneRest(toe, joint);
                rig.SetBonePose(toe, joint);
                _skin.AddNamedBind(name, joint.AffineInverse() * foot);

                // Rudi's paw meets the front of the trousers. Carry the
                // same surface point through the cut, then express it in
                // each of the two newly fitted bone frames, in metres.
                var point = Cut(side.Side < 0 ? new(.1091f, .5303f, .1029f) : new Vector3(-.1088f, .5303f, .1022f), side);
                Vector3 Local(int bone) => _skin.GetBindPose(_slot[bone]).AffineInverse().Orthonormalized().Inverse() * point;
                side.TrouserThigh = Local(side.Hip);
                side.TrouserShin = Local(side.Knee);
            }
            var mesh = new ArrayMesh();
            for (int surface = 0; surface < body.Mesh.GetSurfaceCount(); surface++)
            {
                using var arrays = body.Mesh.SurfaceGetArrays(surface);
                Tailor(arrays, surface, sides);
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                mesh.SurfaceSetMaterial(surface, body.Mesh.SurfaceGetMaterial(surface));
            }
            body.Skin = _skin;
            body.Mesh = mesh;
        }

        private void Extend(int bone, float extra) =>
            Move(bone, _start[_rig.GetBoneParent(bone)].DirectionTo(_start[bone]) * extra);

        private void Move(int bone, Vector3 by)
        {
            var rest = _rig.GetBoneRest(bone);
            Delta[bone] = rest.Basis * (_skin.GetBindPose(_slot[bone]).Basis * by);
            rest.Origin += Delta[bone];
            _rig.SetBoneRest(bone, rest);
            _shift[bone] = by;
        }

        private static float Band(float x, float a, float b, float c, float d) =>
            Mathf.SmoothStep(a, b, x) * (1 - Mathf.SmoothStep(c, d, x));

        // Project onto the segment before adding girth. This preserves the
        // crook of the sleeve, relief of the pockets and folds at the joints.
        private Vector3 Sleeve(Limb side, Vector3 p)
        {
            Vector3 Segment(int a, int b, bool upper)
            {
                var axis = _start[b] - _start[a];
                float t = (p - _start[a]).Dot(axis) / axis.LengthSquared();
                var radial = p - (_start[a] + axis * t);
                float bulk = upper ? .095f + .115f * Band(t, -.15f, .14f, .55f, .96f)
                    : (.075f + .095f * Band(t, 0, .24f, .44f, .88f)) * (1 - Mathf.SmoothStep(.57f, .92f, t));
                return _shift[a].Lerp(_shift[b], Mathf.Clamp(t, 0, 1)) + radial * bulk;
            }
            float elbow = Mathf.SmoothStep(.36f, .47f, Mathf.Abs(p.X));
            var shift = Segment(side.Arm, side.Elbow, true).Lerp(Segment(side.Elbow, side.Wrist, false), elbow);
            // The cuff and bare hand share a ring of vertices at x >= .565.
            return shift.Lerp(_shift[side.Wrist], Mathf.SmoothStep(.50f, .56f, Mathf.Abs(p.X)));
        }

        private Vector3 Cut(Vector3 p, Limb side)
        {
            float x = Mathf.Abs(p.X), y = p.Y;
            var leg = _start[side.Hip];
            float thigh = Mathf.SmoothStep(.47f, .90f, y);
            var centre = _start[side.Foot].Lerp(_start[side.Knee], Mathf.SmoothStep(.10f, .47f, y)).Lerp(leg, thigh);
            var rise = _shift[side.Foot].Lerp(_shift[side.Knee], Mathf.Clamp((y - .105f) / .39f, 0, 1))
                .Lerp(_shift[side.Hip], Mathf.Clamp((y - .495f) / .4f, 0, 1));
            float calf = Band(y, .14f, .28f, .37f, .49f);
            float quad = Band(y, .45f, .66f, .74f, .92f);
            var legFit = rise + ((p - centre) with { Y = 0 }) * (.105f * calf + .128f * quad);
            // Broaden the last across the shoe, retaining the heel, ball and
            // toe distances along its own forward axis.
            var across = _across[side.Side < 0 ? 0 : 1];
            legFit += across * ((p - centre).Dot(across) * .075f * (1 - Mathf.SmoothStep(.09f, .20f, y)));
            legFit.X *= Mathf.SmoothStep(.002f, .068f, x);

            float back = Band(y, .95f, 1.34f, 1.445f, 1.56f);
            float pec = Band(y, 1.075f, 1.30f, 1.39f, 1.52f);
            float taper = Mathf.SmoothStep(.025f, .17f, x);
            var trunk = new Vector3(Mathf.Sign(p.X) * taper * (.008f + .024f * back),
                .046f + .034f * Mathf.Clamp((y - 1.015f) / .505f, 0, 1),
                p.Z * (.04f + (p.Z > 0 ? .13f * pec : .115f * back)));
            trunk = trunk.Lerp(_shift[_neck], Mathf.SmoothStep(1.47f, 1.54f, y));
            var coat = trunk.Lerp(Sleeve(side, p), Mathf.SmoothStep(.167f, .267f, x));
            return p + legFit.Lerp(coat, Mathf.SmoothStep(.74f, .91f, y));
        }

        private void Tailor(Godot.Collections.Array arrays, int surface, Limb[] sides)
        {
            var points = arrays[(int)Slot.Vertex].AsVector3Array();
            if (surface != 0)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i];
                    var side = sides[p.X > 0 ? 0 : 1];
                    // Use the identical cut along the shared collar seam.
                    points[i] = surface != FaceSurface ? p + _shift[side.Wrist] :
                        p.Y < 1.54f ? Cut(p, side) : p + _shift[_neck];
                }
                arrays[(int)Slot.Vertex] = points;
                return;
            }
            var normals = arrays[(int)Slot.Normal].AsVector3Array();
            var tangents = arrays[(int)Slot.Tangent].AsFloat32Array();
            var rest = arrays[(int)Slot.TexUV2].AsVector2Array();
            var joints = arrays[(int)Slot.Bones].AsInt32Array();
            var weights = arrays[(int)Slot.Weights].AsFloat32Array();
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                int s = p.X > 0 ? 0 : 1;
                var side = sides[s];
                // Transform both shading axes with the local cut. Split UV
                // edges share the same displacement, independent of normals.
                var q = points[i] = Cut(p, side);
                rest[i] = new(q.X, q.Y);
                Vector3 Axis(Vector3 axis) => (Cut(p + axis * .0005f, side) - q) * 2000;
                var change = new Basis(Axis(Vector3.Right), Axis(Vector3.Up), Axis(Vector3.Back));
                normals[i] = (change.Inverse().Transposed() * normals[i]).Normalized();
                int k = i * 4;
                if (tangents.Length > 0)
                {
                    var axis = change * new Vector3(tangents[k], tangents[k + 1], tangents[k + 2]);
                    axis = axis.Slide(normals[i]).Normalized();
                    (tangents[k], tangents[k + 1], tangents[k + 2]) = (axis.X, axis.Y, axis.Z);
                }
                if (p.Y > .13f) continue;
                var inverse = _skin.GetBindPose(_slot[side.Foot]);
                float along = (inverse * q).Y / inverse.Basis.Y.Length();
                float flex = Mathf.SmoothStep(.088f, .151f, along);
                if (flex <= 0) continue;
                // The toe box has at most two influences, foot and calf.
                for (int j = k; j < k + 3; j++)
                {
                    if (joints[j] != _slot[side.Foot] || weights[j] == 0) continue;
                    joints[k + 3] = _skin.GetBindCount() - 2 + s;
                    weights[k + 3] = weights[j] * flex;
                    weights[j] -= weights[k + 3];
                    break;
                }
            }
            arrays[(int)Slot.Vertex] = points;
            arrays[(int)Slot.TexUV2] = rest;
            arrays[(int)Slot.Normal] = normals;
            if (tangents.Length > 0) arrays[(int)Slot.Tangent] = tangents;
            arrays[(int)Slot.Bones] = joints;
            arrays[(int)Slot.Weights] = weights;
        }
    }

    private void CheckProportions(Godot.Collections.Array outfit, Vector3[] points)
    {
        float Length(int a, int b) => Pose(a).Origin.DistanceTo(Pose(b).Origin);
        var l = _sides[0];
        float leg = Length(l.Hip, l.Knee) + Length(l.Knee, l.Foot);
        float arm = Length(l.Arm, l.Elbow) + Length(l.Elbow, l.Wrist);
        float span = Length(l.Arm, _sides[1].Arm);
        float height = _skin.Mesh.GetAabb().Size.Y;
        float front = 0, back = 0;
        foreach (var p in points)
        {
            if (p.Y is < 1.33f or > 1.48f || Mathf.Abs(p.X) > .16f) continue;
            front = Mathf.Max(front, p.Z);
            back = Mathf.Min(back, p.Z);
        }
        var joints = outfit[(int)Slot.Bones].AsInt32Array();
        var weights = outfit[(int)Slot.Weights].AsFloat32Array();
        int firstToe = _skin.Skin.GetBindCount() - 2;
        int left = 0, right = 0;
        for (int i = 0; i < joints.Length; i++)
        {
            if (weights[i] < .8f) continue;
            if (joints[i] == firstToe) left++;
            if (joints[i] == firstToe + 1) right++;
        }
        GD.Print($"KTM FIT bind height={height:F3} shoulders={span:F3} chest={front - back:F3} " +
            $"leg={leg:F3} arm={arm:F3} toe vertices={left}/{right}");
        if (height is not (> 1.86f and < 1.90f) || leg is not (> .84f and < .845f)
            || arm is not (> .596f and < .602f) || span < .395f || front - back < .29f || left < 8 || right < 8)
            throw new InvalidOperationException("Traveller skin or rig lost its fitted proportions");
    }
}
