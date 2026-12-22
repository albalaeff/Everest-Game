using Godot;
using System;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // One cloth draw per site. Decouple phase from game-hour jumps and freeze
    // with the city's own pause. UV.y = 0 is the seam on the catenary.
    private const string FlagShader = """
        shader_type spatial;
        render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
        uniform float seconds = 0.;
        uniform float cloud = 0.;
        void vertex() {
            vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
            vec2 breeze = vec2(.78, .36);
            float wind = seconds * 1.2 - dot(p.xz, vec2(.078, .036));
            float gust = sin(wind - .32) + .27 * sin(wind * 2.6);
            float wave = sin(wind * 4.2 + p.y * 1.7 - 3.2 * UV.y + 1.43 * UV.x);
            float sway = UV.y * (.086 * gust + .036 * wave) * (1. - .35 * cloud);
            VERTEX.xz += breeze * sway;
            VERTEX.y += abs(sway) * UV.y * .21;
        }
        void fragment() {
            float border = step(.034, min(min(UV.x, 1.-UV.x), min(UV.y, 1.-UV.y)));
            ALBEDO = pow(COLOR.rgb, vec3(2.15)) * (.82 + .18 * border) * (1.-.24 * cloud);
            ROUGHNESS = .87;
            BACKLIGHT = ALBEDO * .29;
        }
        """;
    private readonly ShaderMaterial _prayerCloth = new() { Shader = new Shader { Code = FlagShader } };
    private float _flagSeconds;

    private void StepSacredFlags(float dt, Vector3 camera)
    {
        _flagSeconds += dt;
        if (camera.DistanceSquaredTo(Stupa) > 40000 && camera.DistanceSquaredTo(Hill) > 40000) return;
        _prayerCloth.SetShaderParameter("seconds", _flagSeconds);
        _prayerCloth.SetShaderParameter("cloud", Sky.Cloud);
    }

    private void PrayerFlags(Vector3 centre, int lines, float radius, float post, float crown, float rim, float sag)
    {
        bool hill = centre == Hill;
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int line = 0; line < lines; line++)
        {
            // Route the spokes between cardinal eye panels instead of down their centre.
            float a = (line + .5f) * Mathf.Tau / lines;
            if (hill)
            {
                // Leave the axial stair and its pair of white towers clear.
                float angle = (line % 4) switch { 0 => 12, 1 => 56, 2 => 102, _ => 149 };
                a = Mathf.DegToRad(90 + (line < 4 ? -angle : angle));
            }
            var direction = Vector3.Back.Rotated(Vector3.Up, a);
            var anchor = centre + direction * radius;
            var start = centre + direction * rim + Y(crown);
            var end = anchor + Y(post);
            float bottom = hill ? 0 : 1.83f;
            _m.Drum(anchor + Y((post + bottom) * .5f), .091f, post - bottom, Wood);
            if (hill) _m.Wall(anchor + Y(post / 2), new(.13f, post, .13f));
            Vector3 String(float t) => start.Lerp(end, t) - Y(sag * 4 * t * (1 - t));
            int count = (int)(start.DistanceTo(end) / .64f);
            var normal = direction.Cross(Vector3.Up);
            tool.SetNormal(normal);
            for (int j = 0; j < count; j++)
            {
                var left = String((float)j / count);
                var right = String((j + 1f) / count);
                _m.Beam(left, right, .023f, Ink, 1);
                if (j < 2 || j >= count - 1) continue;
                tool.SetColor(_banners[(j - 2) % 5].Lightened(.06f * (line % 3)));
                // Four knots per strip produce a travelling bend. The sewn
                // edge shares its exact endpoints with the static support line.
                void Corner(int u, int v)
                {
                    float t = u * .5f, h = v / 3f;
                    tool.SetUV(new(t, h));
                    tool.AddVertex(left.Lerp(right, .06f + .88f * t) - Y(.37f * h));
                }
                for (int v = 0; v < 3; v++)
                    for (int u = 0; u < 2; u++)
                    {
                        Corner(u, v); Corner(u + 1, v); Corner(u, v + 1);
                        Corner(u + 1, v); Corner(u + 1, v + 1); Corner(u, v + 1);
                    }
            }
        }
        tool.Index();
        _root.AddChild(new MeshInstance3D
        {
            Name = hill ? "SwayambhuFlags" : "BoudhaFlags", Position = Y(_m.Offset),
            Mesh = tool.Commit(), MaterialOverride = _prayerCloth, VisibilityRangeEnd = _streetRange,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = .24f
        });
    }
}
