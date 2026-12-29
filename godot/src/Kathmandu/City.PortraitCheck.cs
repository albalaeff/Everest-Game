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
                for (int i = 0; i < at.Length; i++)
                {
                    int k = 4 * i, bits = Mathf.RoundToInt(kind[i].X);
                    var part = (Part)(bits & 7);
                    bool face = part == Part.Head;
                    if (face)
                    {
                        head++;
                        if (skin[k + 3] > 20) shade++;
                        if (bits >> 3 == 1) globes |= at[i].X < 0 ? 1 : 2;
                        if (bits >> 3 >= 2) fibres++;
                    }
                    else if (part == Part.Hair || skin[k + 3] == 0) continue;
                    else
                    {
                        rigid++;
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
                    if (rigid > 0) fitted++;
                    if (fibres == 0) yield return $"{id} missing close hair";
                    if (id is "m008d" or "m014t" or "m008m" or "m010f" or "f015t" or "f016e" && (rigid == 0 || shade == 0))
                        yield return $"{id} missing fitted edge or contact";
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
        GD.Print($"KTM PORTRAIT {looks.Count} looks {checkedLevels} levels {fitted} fitted, head vertices {near}/{middle}/{distant}");
    }
}
