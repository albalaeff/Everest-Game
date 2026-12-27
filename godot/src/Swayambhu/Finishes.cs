using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Everest.Kathmandu;
using Everest.Kathmandu.Shrine;
using Godot;

namespace Everest.Swayambhu;

using Kit = Everest.Kathmandu.Shrine.Kit;

/// <summary>The materials of the temple, one for each kind of stuff.</summary>
internal sealed class Finishes
{
    private readonly Dictionary<Stuff, ShaderMaterial> _made = [];
    private readonly Texture2D _cloudy = Picture("cloudy.png");
    private readonly Kit _kit;

    internal static Texture2D Picture(string name) => GD.Load<Texture2D>("res://swayambhu/" + name);

    internal Finishes(Kit kit)
    {
        _kit = kit;
        Make(Stuff.Paving, "paving", 4, "ffffff", 1, 1, .74f, moss: .4f, light: 1.45f);
        Make(Stuff.Hewn, "hewn", 1.5f, "ffffff", 1, 1, .82f, moss: .55f, streaks: .35f);
        Make(Stuff.Masonry, "masonry", 2.5f, "ffffff", 1, 1.1f, .9f, moss: .75f, streaks: .3f);
        Make(Stuff.Lime, "hewn", 2.6f, "f0ebdf", .10f, .55f, .9f, streaks: .4f);
        Make(Stuff.Brick, "brick", 1.35f, "e6b7a3", 1, .9f, .88f, moss: .3f, streaks: .4f, picture: GD.Load<Texture2D>("res://textures/kt_brick.jpg"));
        Make(Stuff.Wood, "bark", 1.1f, "7a5238", .55f, .45f, .72f, streaks: .2f);
        Make(Stuff.Iron, "hewn", .8f, "3a3c40", .12f, .25f, .46f, metal: .75f);
        Make(Stuff.Steel, "hewn", .8f, "c4c7ca", .06f, .12f, .36f, metal: .7f);
        Make(Stuff.Tile, "tiles", 1.2f, "ffffff", 1, 1, .86f, moss: .5f);
        Make(Stuff.Paint, "hewn", 1.3f, "ffffff", .14f, .35f, .62f, streaks: .25f);
        Make(Stuff.Cloth, "hewn", .3f, "ffffff", .2f, .3f, .95f);
        Make(Stuff.Earth, "litter", 2, "ffffff", 1, 1, .95f, moss: .8f);
        Make(Stuff.Bark, "bark", 1, "ffffff", 1, 1, .95f, moss: .6f);
        Make(Stuff.Road, "hewn", 5, "8d8b88", 1, .5f, .93f, picture: GD.Load<Texture2D>("res://textures/kt_asphalt.jpg"));
        var foliage = GD.Load<Shader>("res://shaders/swayambhu_leaf.gdshader");
        void Leaves(Stuff kind, Texture2D texture)
        {
            var leaf = _made[kind] = new ShaderMaterial { Shader = foliage };
            leaf.SetShaderParameter("sprigs", texture);
            leaf.SetShaderParameter("atlas", kind == Stuff.Leaf);
        }
        Leaves(Stuff.Leaf, Picture("leaves.png"));
        Leaves(Stuff.Chir, TreeFoliage.Spray(TreeSpecies.Chir));
        Leaves(Stuff.Pipal, TreeFoliage.Spray(TreeSpecies.Pipal));
        var dome = _made[Stuff.Dome] = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/swayambhu_dome.gdshader") };
        Lay(dome, "hewn", 3);
        dome.SetShaderParameter("deep", .5f);
        dome.SetShaderParameter("middle", new Vector3(Core.Swayambhu.HillPlan.Stupa.X, 0, Core.Swayambhu.HillPlan.Stupa.Y));
        var face = _made[Stuff.Face] = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/swayambhu_face.gdshader") };
        face.SetShaderParameter("picture", Picture("face.jpg"));
        face.SetShaderParameter("relief", Picture("face_relief.jpg"));
    }

    private void Lay(ShaderMaterial m, string name, float metres, Texture2D? picture = null)
    {
        m.SetShaderParameter("picture", picture ?? Picture(name + ".jpg"));
        m.SetShaderParameter("relief", Picture(name + "_relief.jpg"));
        m.SetShaderParameter("cloudy", _cloudy);
        m.SetShaderParameter("metres", metres);
    }

    private void Make(Stuff stuff, string name, float metres, string paint, float share, float deep, float rough, float metal = 0, float moss = 0, float streaks = 0, float light = 1, Texture2D? picture = null)
    {
        var m = _made[stuff] = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/swayambhu.gdshader") };
        Lay(m, name, metres, picture);
        m.SetShaderParameter("paint", new Color(paint) * light);
        foreach (var (key, value) in new[] { ("picture_share", share), ("deep", deep), ("rough", rough), ("metal", metal), ("moss", moss), ("streaks", streaks) }) m.SetShaderParameter(key, value);
    }

    internal Material Of(Stuff stuff) => stuff switch { Stuff.Gilt => _kit.Gilt, Stuff.Openwork => _kit.Openwork, _ => _made[stuff] };

    internal void Step(float rain)
    {
        foreach (var m in _made.Values) m.SetShaderParameter("rain", rain);
    }
}
