using System;
using System.Numerics;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>Whether a hand or foot stands on something, follows the body, or holds a thing in the world.</summary>
public enum Contact { Ground, Free, Grip }

/// <summary>Hands and feet: left and right hand, left and right foot.</summary>
public enum Paw { HandL, HandR, FootL, FootR }

/// <summary>How a monkey holds itself, in its own space: the ground below its middle is the origin, -z is ahead, metres of a
/// grown male. All but the contacts are plain numbers, so that one pose can pass into the next.</summary>
public sealed class Pose
{
    // Pelvis place 3 and turn 3, spine 3, neck 3, head 3; four paws of place 3, turn 3, curl, swivel; tail 4; jaw, lids, brow, breath, looks, grin, pout, ears.
    private const int Paws = 15, PerPaw = 8, Tail = Paws + 4 * PerPaw, Face = Tail + 4;
    public const int Size = Face + 8;
    public readonly float[] V = new float[Size];
    public readonly Contact[] Contacts = new Contact[4];

    private Vector3 Get(int i) => new(V[i], V[i + 1], V[i + 2]);
    private void Set(int i, Vector3 v) => (V[i], V[i + 1], V[i + 2]) = (v.X, v.Y, v.Z);

    public Vector3 Pelvis { get => Get(0); set => Set(0, value); }
    /// <summary>Pitch, yaw and roll.</summary>
    public Vector3 PelvisTurn { get => Get(3); set => Set(3, value); }
    /// <summary>The whole bend from the loins to the chest: arched back is positive pitch.</summary>
    public Vector3 Spine { get => Get(6); set => Set(6, value); }
    public Vector3 Neck { get => Get(9); set => Set(9, value); }
    public Vector3 Head { get => Get(12); set => Set(12, value); }
    /// <summary>The middle of the palm or the sole.</summary>
    public Vector3 At(Paw p) => Get(Paws + (int)p * PerPaw);
    public Vector3 Turn(Paw p) => Get(Paws + (int)p * PerPaw + 3);
    /// <summary>How far the fingers close, and how far the elbow or the knee swings out.</summary>
    public float Curl(Paw p) => V[Paws + (int)p * PerPaw + 6];
    public float Swivel(Paw p) => V[Paws + (int)p * PerPaw + 7];

    public void Put(Paw p, Contact contact, Vector3 at, Vector3 turn = default, float curl = .15f, float swivel = 0)
    {
        int i = Paws + (int)p * PerPaw;
        Set(i, at);
        Set(i + 3, turn);
        (V[i + 6], V[i + 7]) = (curl, swivel);
        Contacts[(int)p] = contact;
    }

    /// <summary>Takes one paw's place and turn from another pose.</summary>
    public void Plant(Paw p, Pose from) => Array.Copy(from.V, Paws + (int)p * PerPaw, V, Paws + (int)p * PerPaw, 6);

    /// <summary>Both hands or both feet alike, mirrored.</summary>
    public void Pair(bool hands, Contact contact, Vector3 right, Vector3 turn = default, float curl = .15f, float swivel = 0)
    {
        Put(hands ? Paw.HandR : Paw.FootR, contact, right, turn, curl, swivel);
        Put(hands ? Paw.HandL : Paw.FootL, contact, right with { X = -right.X }, new(turn.X, -turn.Y, -turn.Z), curl, swivel);
    }

    /// <summary>The tail: how far its root is raised and swung, and how far it curls on up and round.</summary>
    public (float Lift, float Swing, float Curl, float Hook) TailPose
    {
        get => (V[Tail], V[Tail + 1], V[Tail + 2], V[Tail + 3]);
        set => (V[Tail], V[Tail + 1], V[Tail + 2], V[Tail + 3]) = value;
    }
    public float Jaw { get => V[Face]; set => V[Face] = value; }
    /// <summary>0 wide open, 1 shut.</summary>
    public float Lids { get => V[Face + 1]; set => V[Face + 1] = value; }
    public float Brow { get => V[Face + 2]; set => V[Face + 2] = value; }
    public float Breath { get => V[Face + 3]; set => V[Face + 3] = value; }
    /// <summary>1 where the head is free to look about, 0 where the pose needs it.</summary>
    public float Looks { get => V[Face + 4]; set => V[Face + 4] = value; }

    /// <summary>The lips drawn back from the teeth, as in fear and in a yawn.</summary>
    public float Grin { get => V[Face + 5]; set => V[Face + 5] = value; }
    /// <summary>The lips pushed out and round, as in a threat, a coo and a smack.</summary>
    public float Pout { get => V[Face + 6]; set => V[Face + 6] = value; }
    /// <summary>The ears laid back against the head.</summary>
    public float Ears { get => V[Face + 7]; set => V[Face + 7] = value; }

    /// <summary>Standing on all fours, looking ahead: what every other pose starts from.</summary>
    public void Stand()
    {
        Array.Clear(V);
        Pelvis = new(0, .345f, .140f);
        Neck = new(.10f, 0, 0);
        Head = new(-.12f, 0, 0);
        Pair(true, Contact.Ground, new(.064f, 0, -.180f));
        Pair(false, Contact.Ground, new(.060f, 0, .100f));
        TailPose = (0, 0, 0, 0);
        Jaw = 0;
        Lids = .12f;
        Looks = 1;
    }
}
