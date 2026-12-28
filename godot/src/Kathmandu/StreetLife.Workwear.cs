using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    // A model can come out of a pool for a different job. Cut once per person, always
    // from the original model, and share neither the new mesh nor any edits with the cast.
    private readonly Dictionary<int, ArrayMesh> _originalClothes = [];
    private readonly Dictionary<Walker, ArrayMesh> _workClothes = [];

    private void Workwear(Walker p)
    {
        if (p.Model is not { } model) return;
        var part = model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().FirstOrDefault(m => m.Skin != null);
        if (part is not { Mesh: ArrayMesh mesh, Skin: { } skin }) return;
        if (!_originalClothes.TryGetValue(p.Style, out var original)) _originalClothes[p.Style] = original = mesh;
        if (!_workClothes.TryGetValue(p, out var fitted))
        {
            var job = p == _vendor ? WorkCut.Seller : p == _resident ? WorkCut.Neighbour : p == _sweeper ? WorkCut.Sweeper :
                p.Person.Job == Trade.Buyer ? WorkCut.Customer : WorkCut.Uniform;
            var rig = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
            _workClothes[p] = fitted = Wardrobe.Working(original, skin, rig, job);
        }
        part.Mesh = fitted;
    }
}
