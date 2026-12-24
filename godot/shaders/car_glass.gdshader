shader_type spatial;
render_mode blend_premul_alpha, cull_back, diffuse_burley, specular_schlick_ggx;

// A car's panes and lamp covers. The tint hides, the reflections add: both at once, so glass
// stays bright where the sky lies in it. UV2.x: 0 pane, 1 lamp cover. UV2.y: how dark it is.
#include "res://shaders/car_street.gdshaderinc"

uniform float dust : hint_range(0.0, 1.0) = 0.35;
instance uniform float wear = 0.4;
varying vec3 local;

void vertex() {
    local = VERTEX;
}

float speck(vec2 p) {
    vec3 v = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
    v += dot(v, v.yzx + 33.33);
    return fract((v.x + v.y) * v.z);
}

void fragment() {
    bool cover = UV2.x > 0.5;
    float edge = 1.0 - COLOR.a; // Dust gathers along the seals.
    float film = dust * (0.4 + wear) * (cover ? 0.25 : 1.0) * (0.10 + 0.55 * edge) * (1.0 - 0.7 * rain);
    float beads = 0.0;
    float close = 1.0 - smoothstep(0.003, 0.012, length(fwidth(local)));
    if (rain > 0.0 && close > 0.0) {
        vec2 uv = vec2(local.x + local.z, local.y) * vec2(70.0, 44.0);
        vec2 cell = floor(uv);
        float seed = speck(cell);
        vec2 d = fract(uv) - 0.3 - 0.4 * vec2(seed, speck(cell + 1.9));
        beads = close * rain * smoothstep(0.4, 0.7, seed) * (1.0 - smoothstep(0.08, 0.22, length(d)));
    }
    float hide = clamp(UV2.y + film * 0.6 + beads * 0.2, 0.0, 0.95);
    ALBEDO = mix(COLOR.rgb * 0.03 * UV2.y, vec3(0.27, 0.215, 0.155), clamp(film * 1.2, 0.0, 1.0)) * hide;
    ALPHA = hide;
    ROUGHNESS = 0.03 + film * 0.5;
    SPECULAR = cover ? 0.5 : 0.7;
    vec3 away = reflect(-VIEW, NORMAL);
    vec4 seen = street_seen(transpose(mat3(MODEL_MATRIX)) * (mat3(INV_VIEW_MATRIX) * away), local, 0.03);
    RADIANCE = seen;
}
