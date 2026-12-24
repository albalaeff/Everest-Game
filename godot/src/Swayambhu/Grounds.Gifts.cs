using System.Collections.Generic;
using Everest.Core.Swayambhu;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>The low tables on the way up where flowers, rice, incense, lamps and sweets for the shrines are set out.</summary>
internal sealed partial class Grounds
{
    /// <summary>What lies on each table, and the middle of its top.</summary>
    internal readonly List<(Gift Gift, Vector3 Top)> Gifts = [];

    /// <summary>Where those who keep the tables sit, and which way they look.</summary>
    internal readonly List<(Vector3 At, float Yaw)> Stools = [];

    private void Tables()
    {
        Table(Gift.Flowers, 280.6f, HillPlan.Foot, 42.7f, 0, new("9c3b2b"));
        OnLanding(Gift.Rice, 91.6f, 1.95f, new("2f5f8a"));
        OnLanding(Gift.Incense, 171, -1.95f, new("8a2f4a"));
        Vacant(Gift.Light, 29.4f, 8.4f, PI, new("b06a22"));
        Vacant(Gift.Sweets, -16.5f, -25.5f, .6f, new("3f7a4a"));
    }

    // Against the balustrade of a landing, its front to those who climb past.
    private void OnLanding(Gift gift, float along, float left, Color cloth)
    {
        var p = HillPlan.OnStair(along, left);
        var (_, up, square) = HillPlan.Line(along);
        _ = up;
        float side = -Sign(left);
        Table(gift, p.X, p.Y, p.Z, Atan2(square.X * side, square.Y * side), cloth);
    }

    // The nearest place on the platform where nothing else stands.
    private void Vacant(Gift gift, float x, float z, float yaw, Color cloth)
    {
        for (int i = 0; i < 400; i++)
        {
            var p = new Vector2(x, z) + Vector2.FromAngle(i * 2.4f) * .28f * Sqrt(i);
            bool free = HillPlan.Outside(HillPlan.Platform, N(p)) < -1.4f && (p - Centre).Length() > HillPlan.KoraOuter + .8f;
            foreach (var other in _taken)
            {
                if (!free) break;
                for (int k = 0; k < 12 && free; k++) free = !Geometry2D.IsPointInPolygon(p + Vector2.FromAngle(k * Tau / 12) * 1.1f, other);
            }
            if (!free) continue;
            Take(p.X, p.Y, 2.2f, 1.0f, yaw);
            Table(gift, p.X, 0, p.Y, yaw, cloth);
            return;
        }
    }

    private void Table(Gift gift, float x, float y, float z, float yaw, Color cloth)
    {
        const float wide = .92f, deep = .50f, high = .50f;
        var place = Forge.At(x, y, z, yaw);
        _f.In(place, () =>
        {
            foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 }) _f.Box(Stuff.Wood, new(a * (wide / 2 - .05f), high / 2 - .02f, b * (deep / 2 - .05f)), new(.045f, high, .045f), "yY");
            _f.Box(Stuff.Wood, new(0, high - .02f, 0), new(wide, .035f, deep));
            // The cloth lies on the top and hangs down at the front in soft folds.
            _f.With(() =>
            {
                float w = wide / 2 + .012f, d = deep / 2 + .012f, top = high + .004f;
                _f.Quad(Stuff.Cloth, new(-w, top, -d), new(w, top, -d), new(w, top, d), new(-w, top, d), Vector3.Up);
                const int folds = 26;
                Vector3 Hem(int i, float down) => new(-w + 2 * w * i / folds, top - down, d + (.004f + .016f * down / .3f) * (1 + Sin(i * 1.9f) * .9f));
                for (int i = 0; i < folds; i++)
                {
                    _f.Quad(Stuff.Cloth, Hem(i, 0), Hem(i + 1, 0), Hem(i + 1, .15f), Hem(i, .15f), Vector3.Back);
                    _f.Quad(Stuff.Cloth, Hem(i, .15f), Hem(i + 1, .15f), Hem(i + 1, .29f), Hem(i, .29f), Vector3.Back);
                }
            }, solid: false, tint: cloth);
        });
        // Whoever keeps the table sits beside it on a stool.
        _f.In(place * new Transform3D(Basis.Identity, new(.86f, 0, -.04f)), () =>
        {
            _f.Box(Stuff.Wood, new(0, .418f, 0), new(.36f, .036f, .30f));
            foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 }) _f.Box(Stuff.Wood, new(a * .14f, .20f, b * .11f), new(.035f, .40f, .035f), "yY");
        });
        Stools.Add((place * new Vector3(.86f, 0, -.04f), yaw - .22f));
        Gifts.Add((gift, place * new Vector3(0, high + .008f, 0)));
    }
}
