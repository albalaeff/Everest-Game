using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Small, deterministic variations on the rig's neutral face. Compute offsets in head
/// space once to account for different skeleton import scales. Reused rigs start from rest.</summary>
internal sealed class Face
{
    private readonly Skeleton3D _rig;
    private readonly List<(int Bone, Vector3 Neutral, Vector3 Closed)> _lids = [];
    private readonly RefCounted _pose;

    public Face(Node3D actor, Vector3 address)
    {
        _rig = (Skeleton3D)actor.FindChildren("*", "Skeleton3D", true, false)[0];
        var random = new Random((int)(address.X * 1019 + address.Z * 1327));
        float Offset(float amount) => amount * (2 * random.NextSingle() - 1);
        // Keep the original two timing draws out of the cast's shape and scale sequence.
        _ = random.NextSingle();
        _ = random.NextSingle();
        _pose = GD.Load<GDScript>("res://src/Kathmandu/StreetPose.gd").New(_rig, address).As<RefCounted>();
        actor.Scale = new(1 + Offset(.04f), 1 + Offset(.036f), 1 + Offset(.04f));
        int head = _rig.FindBone("Bip01 Head");
        if (head < 0) return;
        _rig.SetBonePoseScale(head, _rig.GetBoneRest(head).Basis.Scale *
            new Vector3(1 + Offset(.025f), 1 + Offset(.025f), 1 + Offset(.043f)));
        var basis = _rig.GetBoneGlobalRest(head).Basis.Orthonormalized();
        Vector3 Local(int bone, Vector3 metres)
        {
            var parent = _rig.GetBoneGlobalRest(_rig.GetBoneParent(bone));
            return parent.Basis.Inverse() * basis * metres / _rig.GlobalBasis.Scale.Y;
        }
        void Shift(string name, Vector3 delta)
        {
            int index = _rig.FindBone("Bip01 " + name);
            if (index >= 0) _rig.SetBonePosePosition(index, _rig.GetBoneRest(index).Origin + Local(index, delta));
        }
        Shift("MNose", new(Offset(.0024f), Offset(.0032f), 0));
        Shift("MJaw", new(Offset(.0025f), Offset(.002f), 0));
        float cheek = Offset(.003f), brow = Offset(.0025f), lip = Offset(.002f);
        foreach (string side in new[] { "L", "R" })
        {
            Shift(side + "Cheek", new(0, cheek, 0));
            Shift(side + "OuterEyebrow", new(brow, 0, 0));
            Shift(side + "MouthCorner", new(lip, 0, 0));
            int upper = _rig.FindBone("Bip01 " + side + "EyeBlinkTop");
            int lower = _rig.FindBone("Bip01 " + side + "EyeBlinkBottom");
            if (upper < 0 || lower < 0 || _rig.GetBoneParent(upper) != _rig.GetBoneParent(lower)) continue;
            var top = _rig.GetBoneRest(upper).Origin;
            var bottom = _rig.GetBoneRest(lower).Origin;
            var closed = top.Lerp(bottom, .72f);
            _lids.Add((upper, top, closed));
            _lids.Add((lower, bottom, closed));
        }
        SetLids(0);
    }

    public void Breathe(float time) => _pose.Call("breathe", time);

    public void Attend(float time, Vector3 customer, float attention) => _pose.Call("attend", time, customer, attention);

    public void Release() => _pose.Call("release");

    private bool _eyesClosed;

    public void Update(float time, bool nearby = true)
    {
        if (!nearby && !_eyesClosed) return;
        float blink = nearby ? _pose.Call("blink", time).AsSingle() : 0;
        _eyesClosed = blink > 0;
        SetLids(blink);
    }

    private void SetLids(float blink)
    {
        foreach (var (bone, open, closed) in _lids)
            _rig.SetBonePosePosition(bone, open.Lerp(closed, blink));
    }
}
