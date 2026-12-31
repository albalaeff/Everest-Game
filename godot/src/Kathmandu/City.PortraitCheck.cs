using System.Collections.Generic;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // Inspect indexed data after Godot has simplified and repacked it. A head
    // can look fine at rest with a lost weight, then jump on the first turn.
    private static IEnumerable<string> CheckPortraits(IReadOnlyList<Look> looks)
    {
        int checkedLevels = 0, near = 0, middle = 0, distant = 0, fitted = 0;
        int samples = 0;
        float worst = 0;
        string widest = "";
        foreach (var look in looks)
        {
            string id = look.Rig.Id + look.Cut;
            int fine = 0, rims = 0;
            for (int level = 0; level < look.Meshes.Length; level++)
            {
                using var a = look.Meshes[level].SurfaceGetArrays(0);
                if (a[(int)Mesh.ArrayType.Custom3].VariantType == Variant.Type.Nil)
                {
                    yield return $"{id} no skin, eye or contact coordinates at level {level}";
                    break;
                }
                var skin = a[(int)Mesh.ArrayType.Custom3].AsByteArray();
                var kind = a[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
                var at = a[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normal = a[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var bone = a[(int)Mesh.ArrayType.Custom0].AsByteArray();
                var weight = a[(int)Mesh.ArrayType.Custom1].AsByteArray();
                int head = 0, rigid = 0, globes = 0, fibres = 0, shade = 0;
                float brim = float.PositiveInfinity;
                for (int i = 0; i < at.Length; i++)
                {
                    int k = 4 * i, bits = Mathf.RoundToInt(kind[i].X);
                    var part = (Part)(bits & 7);
                    bool face = part == Part.Head;
                    if (face)
                    {
                        head++;
                        if (bits == 1 && skin[k + 3] > 20 && skin[k + 2] < 253) shade++;
                        if (bits >> 3 == 1) globes |= at[i].X < 0 ? 1 : 2;
                        if (bits >> 3 >= 2) fibres++;
                    }
                    else if (part == Part.Hair || skin[k + 3] == 0) continue;
                    else
                    {
                        rigid++;
                        brim = Mathf.Min(brim, at[i].Y);
                        if (bone[k] != look.Rig.Crown || weight[k] != 255)
                            yield return $"{id} level {level} loose headwear at {i}";
                    }
                    if (!at[i].IsFinite() || !normal[i].IsFinite() || normal[i].LengthSquared() < .5f ||
                        weight[k] + weight[k + 1] + weight[k + 2] + weight[k + 3] != 255)
                    {
                        yield return $"{id} level {level} invalid skin at {i}";
                        break;
                    }
                }
                if (level == 0)
                {
                    fine = head;
                    near += head;
                    rims = rigid;
                    if (fibres == 0) yield return $"{id} missing close hair";
                    if (id is "m008d" or "m014t" or "m008m" or "m010f" or "f015t" or "f016e" && (rigid == 0 || shade == 0))
                        yield return $"{id} missing fitted edge or contact";
                }
                if (level < 2)
                {
                    if (id == "m022d")
                    {
                        // The imported head includes a baseball peak. Neither that
                        // peak nor cloth stretched over it should lead the nose.
                        float nose = 0, peak = 0;
                        for (int i = 0; i < at.Length; i++)
                        {
                            bool headPoint = (Mathf.RoundToInt(kind[i].X) & 7) == (int)Part.Head;
                            if (!headPoint && skin[4 * i + 3] == 0) continue;
                            if (at[i].Y >= brim) peak = Mathf.Max(peak, at[i].Z);
                            else if (headPoint) nose = Mathf.Max(nose, at[i].Z);
                        }
                        if (rigid == 0 || peak >= nose)
                            yield return $"{id} level {level} missing topi or projecting peak {peak:F4} vs nose {nose:F4}";
                    }
                    if (rigid > 0)
                    {
                        if (level == 0) fitted++;
                        int count = 0;
                        var triangles = a[(int)Mesh.ArrayType.Index].AsInt32Array();
                        // Test the returned edge against actual triangles, using the
                        // solid head at each level. Opacity cards provide no support.
                        for (int i = 0; i < at.Length; i++)
                        {
                            int part = Mathf.RoundToInt(kind[i].X) & 7;
                            if (part < 3 || skin[4 * i] != 255) continue;
                            count++;
                            var centre = look.Rig.Bind[look.Rig.Crown].Origin;
                            centre = new Vector3(0, at[i].Y, centre.Z + .015f);
                            var ray = (at[i] - centre).Normalized();
                            float distance = (at[i] - centre).Length();
                            float surface = 0;
                            for (int t = 0; t < triangles.Length; t += 3)
                            {
                                int index = triangles[t];
                                int layer = Mathf.RoundToInt(kind[index].X);
                                if (layer != (int)Part.Head) continue;
                                var u = at[index] - centre;
                                var v = at[triangles[t + 1]] - centre;
                                var w = at[triangles[t + 2]] - centre;
                                if (u.Y > 0 && v.Y > 0 && w.Y > 0 || u.Y < 0 && v.Y < 0 && w.Y < 0) continue;
                                var ab = v - u;
                                var ac = w - u;
                                var h = ray.Cross(ac);
                                float det = ab.Dot(h);
                                if (Mathf.Abs(det) < 1e-10f) continue;
                                float b = -u.Dot(h) / det;
                                var q = ab.Cross(u);
                                float c = ray.Dot(q) / det;
                                if (b < -.0001f || c < -.0001f || b + c > 1.0001f) continue;
                                surface = Mathf.Max(surface, ac.Dot(q) / det);
                            }
                            if (surface <= 0) { yield return $"{id} level {level} no surface under lining at {i}"; break; }
                            samples++;
                            float gap = (distance - surface) * 1000;
                            if (gap > worst) (worst, widest) = (gap, id);
                        }
                        if (count != 49) yield return $"{id} level {level} incomplete lining {count}";
                    }
                }
                if (level < 2 && globes != 3) yield return $"{id} missing eye at level {level}";
                if (level == 1)
                {
                    middle += head;
                    if (fine <= head || fibres != 0 || rigid != rims)
                        yield return $"{id} lost fit or wrong detail {fine}/{head}, {rims}/{rigid}";
                }
                if (level == 2) distant += head;
                checkedLevels++;
            }
        }
        GD.Print($"KTM PORTRAIT {samples} inner edge samples, maximum outward gap {worst:F2} mm {widest}");
        if (worst > 2) yield return $"{widest} lining gap {worst:F2} mm";
        GD.Print($"KTM PORTRAIT {looks.Count} looks {checkedLevels} levels {fitted} fitted, head vertices {near}/{middle}/{distant}");
    }
}
