// A car's panes and lamp covers. The tint hides, the reflections add: both at once, so glass
// stays bright where the sky lies in it. UV2.x: 0 pane, 1 lamp cover. UV2.y: how dark it is.
#include "res://shaders/car_street.gdshaderinc"

uniform float dust : hint_range(0.0, 1.0) = 0.35;
instance uniform float wear = 0.4;
varying vec3 local;

#ifdef WINDSCREEN
// The wagon's own, wiped as the linkage goes and looked through from the driver's seat.
uniform bool cockpit = false;
uniform float wipe_phase = 0.0;
uniform float since_park = 8.0;

// Project the point into the same tilted plane as ExpeditionWipers. Invert the
// crank angle to find the last time the blade passed this point in either direction.
float water_left(vec3 pos) {
    float x = pos.x < -0.03 ? -0.030 : 0.718;
    vec2 p = vec2(x - pos.x, (pos.y - 1.0806) / 0.7648 - 0.057);
    float radius = length(p);
    if (p.x <= 0.0 || radius < 0.195 || radius > 0.695) {
        return 1.0;
    }
    float fraction = (atan(p.y, p.x) - 0.108) / 1.325;
    if (fraction < 0.0 || fraction > 1.0) {
        return 1.0;
    }
    float pass = acos(clamp(1.0 - 2.0 * fraction, -1.0, 1.0)) / TAU;
    float age = wipe_phase < pass ? since_park + wipe_phase + pass
        : (wipe_phase < 1.0 - pass ? wipe_phase - pass : wipe_phase - 1.0 + pass);
    return smoothstep(0.0, 1.1 - 0.55 * rain, age);
}
#endif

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
#ifdef WINDSCREEN
        vec2 uv = local.xy * vec2(92.0, 104.0);
#else
        vec2 uv = vec2(local.x + local.z, local.y) * vec2(70.0, 44.0);
#endif
        vec2 cell = floor(uv);
        float seed = speck(cell);
        vec2 d = fract(uv) - 0.3 - 0.4 * vec2(seed, speck(cell + 1.9));
        float trail = (1.0 - smoothstep(0.02, 0.08, abs(d.x))) * smoothstep(0.0, 0.31, d.y);
        beads = close * rain * smoothstep(0.4, 0.7, seed) * (1.0 - smoothstep(0.08, 0.22, length(d)) + 0.22 * trail);
#ifdef WINDSCREEN
        beads *= water_left(local);
#endif
    }
    float hide = clamp(UV2.y + film * 0.6 + beads * 0.2, 0.0, 0.95);
    vec3 away = reflect(-VIEW, NORMAL);
    vec4 seen = street_seen(transpose(mat3(MODEL_MATRIX)) * (mat3(INV_VIEW_MATRIX) * away), local, 0.03);
    vec3 tint = mix(COLOR.rgb * 0.03 * UV2.y, vec3(0.27, 0.215, 0.155), clamp(film * 1.2, 0.0, 1.0));
#ifdef WINDSCREEN
    if (cockpit) {
        // Between the drops nothing stands in the driver's way.
        hide = min(0.34, beads * 0.29);
        tint = COLOR.rgb;
        seen = vec4(0.0, 0.0, 0.0, 1.0);
    }
#endif
    ALBEDO = tint * hide;
    ALPHA = hide;
    ROUGHNESS = 0.03 + film * 0.5;
    SPECULAR = cover ? 0.5 : 0.7;
    RADIANCE = seen;
}
