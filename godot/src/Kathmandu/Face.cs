using System;
using System.Collections.Generic;
using Godot;
using Everest.Core.Kathmandu.Crowds;

namespace Everest.Kathmandu;

/// <summary>Small, deterministic variations on the rig's neutral face. Compute offsets in head
/// space once to account for different skeleton import scales. Reused rigs start from rest.</summary>
internal sealed class Face
{
    private readonly Skeleton3D _rig;
    private readonly List<(int Bone, Vector3 Neutral, Vector3 Closed)> _lids = [];
    private readonly RefCounted _pose;
    // A few citizens still use a full Skeleton3D for their jobs, e.g. the fruit seller.
    // Keep the neutral positions after individual face shaping, never last frame's offsets.
    private readonly Everest.Core.Kathmandu.Crowds.Expression _speech = new();
    private readonly List<(int Bone, Vector3 Neutral, Basis Local, char Region, int Side)> _muscles = [];
    private bool _moving;
    private string? _reply;
    private float _replyFor;

    // A transaction may end before the subtitle. Only the face keeps reading it.
    internal void Answer(string line) => (_reply, _replyFor) = (line, Kora.Word);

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
        _speech.Reset(Mathf.PosMod(address.X * .31f + address.Z * .73f, 1));
        var model = actor.GlobalBasis.Inverse() * _rig.GlobalBasis;
        void Muscle(string name, char region, int side = 0)
        {
            int bone = _rig.FindBone("Bip01 " + name);
            if (bone < 0) return;
            int parent = _rig.GetBoneParent(bone);
            if (parent < 0) return;
            var local = (model * _rig.GetBoneGlobalRest(parent).Basis).Inverse();
            _muscles.Add((bone, _rig.GetBonePosePosition(bone), local, region, side));
        }
        Muscle("MJaw", 'j');
        Muscle("MUpperLip", 'u');
        Muscle("MBottomLip", 'l');
        Muscle("MMiddleEyebrow", 'b');
        foreach (var side in new[] { "L", "R" })
        {
            int sign = side == "L" ? 1 : -1;
            Muscle(side + "MouthCorner", 'm', sign);
            Muscle(side + "Upperlip", 'u');
            Muscle(side + "MouthBottom", 'l');
            Muscle(side + "InnerEyebrow", 'b');
            Muscle(side + "OuterEyebrow", 'b');
            Muscle(side + "Cheek", 'c');
            Muscle(side + "Eye", 'e');
        }
    }

    public void Breathe(float time) => _pose.Call("breathe", time);

    public void Attend(float time, Vector3 customer, float attention) => _pose.Call("attend", time, customer, attention);

    public void Release()
    {
        Restore();
        _pose.Call("release");
    }

    private void Restore()
    {
        if (!_moving) return;
        foreach (var m in _muscles) _rig.SetBonePosePosition(m.Bone, m.Neutral);
        SetLids(0);
        _moving = false;
    }

    internal void Converse(float dt, Passer? who, float distanceSquared, bool talking, bool listening, VendorManner? seller = null)
    {
        _replyFor -= dt;
        if (_replyFor <= 0 || distanceSquared > 3.6f * 3.6f) _reply = null;
        _speech.Step(dt, talking || _reply is not null, listening && _reply is null, _reply,
            who?.Voicing ?? Meant.None, who?.Lips ?? default, seller);
        if (distanceSquared >= 14 * 14) { Restore(); return; }
        _moving = true;
        var face = _speech;
        SetLids(Math.Max(face.Blink, face.Squint));
        foreach (var m in _muscles)
        {
            // Lower lip controls are children of the jaw. They already inherit its translation.
            Vector3 by = m.Region switch
            {
                'j' => new(0, -.0065f * face.Open, -.0012f * face.Open),
                'u' => new(0, .0017f * face.Open - .0006f * face.Seal, .004f * face.Round),
                'l' => new(0, -.0025f * face.Open + .0006f * face.Seal, .004f * face.Round),
                'm' => new(m.Side * (.003f * face.Wide - .004f * face.Round), .003f * face.Cheek - .002f * face.Open, .0026f * face.Round),
                'b' => new(0, .0036f * face.Brow, 0),
                'c' => new(0, .003f * face.Cheek, 0),
                _ => new(.011f * face.Across, -.011f * face.Down, 0)
            };
            _rig.SetBonePosePosition(m.Bone, m.Neutral + m.Local * by);
        }
    }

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
