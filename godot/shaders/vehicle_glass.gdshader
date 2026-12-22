shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

// Only the separately mounted expedition windscreen follows the linkage.
uniform bool windscreen = false;
uniform bool cockpit = false;
uniform float wipe_phase = 0.0;
uniform float since_park = 8.0;
uniform bool linear_vertex = false;
uniform float dust : hint_range(0.0, 1.0) = 0.35;
uniform float rain : hint_range(0.0, 1.0) = 0.0;
// Rest pivot in body coordinates keeps dirt continuous across separately hinged parts.
// -1 preserves the wagon finish. Traffic selects clean, dusty, dented, scored or repaired.
instance uniform vec3 part_origin = vec3(0.0);
instance uniform float wear = -1.0;
varying vec3 local;

void vertex() {
    local = VERTEX + part_origin;
    if (!linear_vertex) {
        COLOR.rgb = pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4));
    }
}

float offset(vec2 p) {
    vec3 v = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
    v += dot(v, v.yzx + 33.33);
    return fract((v.x + v.y) * v.z);
}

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

void fragment() {
    float grazing = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 5.0);
    float soil = wear == 0.0 ? 0.0 : (wear == 1.0 ? 1.0 : dust);
    float grime = soil * (0.08 + 0.32 * (1.0 - smoothstep(1.1, 1.36, local.y)));
    float beads = 0.0;
    float close = 1.0 - smoothstep(0.003, 0.012, length(fwidth(local)));
    if (rain > 0.0 && close > 0.0) {
        vec2 uv = windscreen ? vec2(local.x, local.y) * vec2(92.0, 104.0)
                              : vec2(local.x + local.z, local.y) * vec2(56.0, 32.0);
        vec2 cell = floor(uv);
        float seed = offset(cell);
        vec2 delta = fract(uv) - 0.3 - 0.4 * vec2(seed, offset(cell + 1.9));
        float drop = 1.0 - smoothstep(0.085, 0.22, length(delta));
        float trail = (1.0 - smoothstep(0.02, 0.08, abs(delta.x))) * smoothstep(0.0, 0.31, delta.y);
        beads = close * rain * (drop + 0.22 * trail) * smoothstep(0.42, 0.71, seed);
        if (windscreen) {
            beads *= water_left(local);
        }
    }
    ALBEDO = mix(COLOR.rgb, vec3(0.245, 0.173, 0.112), grime);
    ROUGHNESS = 0.145 + grime * 0.66 - beads * 0.08;
    SPECULAR = 0.56;
    // Keep an unobstructed view from the driver's seat between droplets.
    ALPHA = cockpit ? min(0.34, beads * 0.29)
                    : clamp(0.39 + 0.39 * grazing + grime + beads * 0.22, 0.0, 0.93);
}
