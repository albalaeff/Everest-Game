using Godot;
using System;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    // On a head the five surface codes mean skin, globe, brow, lash and whisker.
    // They share the head palette and its expression weights, including the lashes.
    private const Weave Globe = (Weave)1, BrowHair = (Weave)2, Lash = (Weave)3, Whisker = (Weave)4;
    private Vector3 _eyeLeft, _eyeRight;
    private float _mouthHeight, _age;
    private bool _stubble;

    internal void Sculpt(int seed, Role role)
    {
        // The same walk is shared between builds. Work only on the copy that
        // belongs to this cut. Locate the apertures from weighted mesh vertices
        // in the bind pose, not from a particular frame of the walk.
        var skin = _r.Head;
        var min = new[] { Vector3.One * 10, Vector3.One * 10 };
        var max = new[] { -Vector3.One * 10, -Vector3.One * 10 };
        float lips = 0, sum = 0;
        for (int i = 0; i < skin.Points.Length; i++)
        {
            var v = _v[_body + i];
            uint w = (uint)(skin.Expression[i * 3] | skin.Expression[i * 3 + 1] << 8 |
                skin.Expression[i * 3 + 2] << 16 | Mathf.RoundToInt(skin.Eyes[i] * 1024) << 24);
            v.Muscles = w;
            if ((w >> 24 & 15) >= 8)
            {
                int s = v.At.X > 0 ? 1 : 0;
                min[s] = min[s].Min(v.At);
                max[s] = max[s].Max(v.At);
                v.Weave = Globe;
            }
            if (Abs(v.At.X) < .014f)
            {
                float weight = (w >> 4 & 15) + (w >> 8 & 15);
                lips += v.At.Y * weight;
                sum += weight;
            }
            _v[_body + i] = v;
        }
        Vector3 Centre(int s) => max[s].Z > -9 ?
            new((max[s].X + min[s].X) * .5f, (max[s].Y + min[s].Y) * .5f, max[s].Z) :
            _r.Brows + new Vector3(s == 0 ? -.032f : .032f, -.021f, -.009f);
        (_eyeRight, _eyeLeft) = (Centre(0), Centre(1));
        float eyes = (_eyeRight.Y + _eyeLeft.Y) * .5f;
        _mouthHeight = sum > 0 ? Mathf.Clamp(eyes - lips / sum, .055f, .085f) : .07f;
        bool child = (role & Role.Pupil) != 0;
        float Vary(float frequency) => Sin((seed + 1) * frequency);
        _age = (role & Role.Elder) != 0 ? .86f + .105f * Vary(3.8f) : child ? 0 : .26f + .22f * Vary(2.32f);
        _stubble = !_r.Woman && !child && (role & Role.Monk) == 0 && seed % 5 is 0 or 3;

        float jaw = 3.9f * Vary(1.6f), chin = 2.8f * Vary(5.47f), malar = 2.75f * Vary(3.71f);
        float bridge = 2.6f * Vary(2.77f), wing = 1.9f * Vary(1.17f);
        // Distances below are millimetres. Warp the socket and eye together.
        // Fade back to the untouched neck before the collar and leave the chest,
        // hair attachments and cranial seam intact.
        for (int i = _body; i < _hide.Length; i++)
        {
            var v = _v[i];
            Vector3 p = v.At;
            float x = Abs(p.X) * 1000, y = (p.Y - eyes) * 1000;
            float z = (p.Z - (_eyeLeft.Z + _eyeRight.Z) * .5f) * 1000;
            if (y < -133 || y > 55 || z < -133) continue;
            float front = Mathf.SmoothStep(-72, -22, z);
            float mouth = y + _mouthHeight * 1000;
            float lower = Bell(x - 49, mouth + 14, 31, 25);
            float cheek = Bell(x - 41, y + 26, 23, 17);
            float tip = Bell(x, y + 32, 14, 12);
            float nose = Bell(x, y + 12, 10, 24);
            float alar = Bell(x - 15, y + 36, 7, 8);
            float orbital = Bell(x - 32, y, 23, 12);
            float ridge = Bell(x - 32, y - 17, 26, 9);
            float point = Bell(x, mouth + 29, 29, 16);
            float dx = jaw * lower + malar * cheek + wing * alar;
            float dy = chin * point - 1.3f * _age * lower + .45f * malar * cheek;
            float dz = (1.6f + malar * .47f) * cheek + 1.45f * ridge - .92f * orbital +
                (1.15f + bridge * .67f) * nose + (1.1f + bridge) * tip + 1.25f * alar + (1.15f - chin * .6f) * point;
            float fade = front * Mathf.SmoothStep(-133, -100, y) * Mathf.SmoothStep(55, 29, y);
            dx *= Mathf.SmoothStep(0, 12, x);
            Vector3 shift = new Vector3(Sign(p.X) * dx, dy, dz) * fade;
            // A fuller helix around a recessed concha. The curled ear rim is
            // refined again by its own vertex normals in the close mesh.
            float ear = Mathf.SmoothStep(61, 76, x) * Mathf.SmoothStep(-57, -90, z);
            shift.X += Sign(p.X) * ear * (1.8f * Bell(z + 102, y + 13, 22, 37) -
                2.65f * Bell(z + 100, y + 18, 9, 17));
            _v[i] = v with { At = p + shift * .001f };
        }
        _eyeLeft = EyeFront(_eyeLeft);
        _eyeRight = EyeFront(_eyeRight);
    }

    private Vector3 EyeFront(Vector3 centre)
    {
        float front = -10;
        for (int i = _body; i < _head; i++)
            if (_v[i].Weave == Globe && centre.X * _v[i].At.X > 0) front = Max(front, _v[i].At.Z);
        return front > -9 ? centre with { Z = front } : centre;
    }

    private static float Bell(float x, float y, float width, float height)
    {
        x /= width;
        y /= height;
        return Exp(-x * x - y * y);
    }

    // Local metric coordinates stay on the skin through speech and head turns.
    private Vector3 Offset(Vector3 p)
    {
        if (_headScale != 1)
        {
            var c = _r.Bind[_r.Neck].Origin;
            p = c + (p - c) / _headScale;
        }
        Vector3 eye = p.X > 0 ? _eyeLeft : _eyeRight;
        return new Vector3(Abs(p.X) - Abs(eye.X), p.Y - eye.Y, p.Z - eye.Z) * 1000;
    }

    private Vector3 FaceSpace(in Vertex v)
    {
        var p = Offset(v.At);
        if (v.Part == Part.Head && v.Weave == Globe)
            return new(.5f + p.X / 40, .5f + p.Y / 40, .5f + p.Z / 42);
        return new(.5f + p.Y / 290, .65f + p.Z / 202, _age);
    }
}
