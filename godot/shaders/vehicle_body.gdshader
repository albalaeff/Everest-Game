shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/hero_uv.gdshaderinc"

uniform sampler2D base_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D arm_map : filter_linear_mipmap_anisotropic, repeat_disable;
varying flat vec3 panel_axis;
// The generated wagon stores sRGB swatches. glTF vertex colors arrive in linear space.
uniform bool linear_vertex = false;
uniform bool proxy_instance = false;
uniform vec4 paint : source_color = vec4(0.918, 0.702, 0.329, 1.0);
uniform float dust : hint_range(0.0, 1.0) = 0.35;
uniform float rain : hint_range(0.0, 1.0) = 0.0;
uniform float headlights : hint_range(0.0, 1.0) = 0.0;
// Rest pivot in body coordinates keeps dirt continuous across separately hinged parts.
// -1 preserves the wagon finish. Traffic selects clean, dusty, dented, scored or repaired.
instance uniform vec3 part_origin = vec3(0.0);
instance uniform float wear = -1.0;
instance uniform float damage_side = -1.0;
instance uniform float dipped = 0.0;
instance uniform float brake : hint_range(0.0, 1.0) = 0.0;
// Signed lamp intensity. The traffic controller owns the phase and the maneuver.
instance uniform float turn_signal : hint_range(-1.0, 1.0) = 0.0;

varying vec3 local;
varying flat vec3 running; // Headlamp, rear position lamp and indicator side.
varying flat vec4 finish; // Paint, metal, opaque glazing, stop lens.

bool swatch(vec3 c, vec3 reference) {
    // Allow one linear 8-bit quantization step in either direction.
    vec3 error = abs(c - reference);
    return max(max(error.r, error.g), error.b) < 0.005;
}

// Door skin coordinates, in metres relative to the centre of the affected area.
const vec2 CENTER = vec2(-0.443, 0.65);
const vec2 RADIUS = vec2(0.31, 0.173);

void vertex() {
    local = VERTEX + part_origin;
    panel_axis = NORMAL;
    vec3 c = COLOR.rgb;
    if (!linear_vertex) {
        c = mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c));
    }
    // These are material IDs before the livery is applied. Retinting a red car
    // must not turn its fenders into stop lamps.
    finish = vec4(0.0);
    running = vec3(0.0);
    if (swatch(c, vec3(0.82279, 0.45079, 0.08866))) { // eab354
        finish.x = 1.0;
        c = proxy_instance ? INSTANCE_CUSTOM.rgb : paint.rgb;
        if (wear == 2.0 && damage_side * local.x > 0.94) {
            // Zero offset and slope at the rim. Only the metal moves, never the handle or glass.
            vec2 d = (local.zy - CENTER) / RADIUS;
            float bowl = max(0.0, 1.0 - dot(d, d));
            VERTEX.x -= damage_side * 0.022 * bowl * bowl;
            NORMAL.zy -= 0.088 * bowl * d / RADIUS;
            NORMAL = normalize(NORMAL);
        }
    } else if (swatch(c, vec3(0.42869, 0.44520, 0.42327)) ||
               swatch(c, vec3(0.42869, 0.46778, 0.46778))) { // afb2ae, afb6b6
        finish.y = 1.0;
    } else if (swatch(c, vec3(0.53328, 0.49693, 0.39157)) ||
               swatch(c, vec3(0.25818, 0.25818, 0.23455))) { // c1bba8, 8b8b85
        finish.y = 0.72;
    } else if (swatch(c, vec3(0.02122, 0.03955, 0.05448))) { // 283842
        finish.z = 1.0;
    } else if (swatch(c, vec3(0.90466, 0.05613, 0.02416)) ||
               swatch(c, vec3(0.84687, 0.05286, 0.02519)) ||
               swatch(c, vec3(0.58408, 0.01938, 0.01600))) { // f4432b, ed412c, c92622
        finish.w = 1.0;
        // The small tail strips share their lenses with the brake lamps.
        // Leave the central high-mounted lamp dark until the brakes come on.
        if (linear_vertex && local.z > 2.0 && abs(local.x) > 0.35) {
            running.y = 1.0;
        }
    } else if (linear_vertex && local.z < -2.05 && local.y > 0.64 && abs(local.x) > 0.4 &&
               swatch(c, vec3(0.84687, 0.85499, 0.85499))) { // edeeee
        running.x = 1.0;
    } else if (VERTEX.z < -2.245 && VERTEX.y > 0.70 &&
               (swatch(c, vec3(0.81485, 0.84687, 0.73791)) ||
                swatch(c, vec3(0.59062, 0.70838, 0.71569)))) { // e9eddf, cadbdc
        running.x = 1.0;
    } else if (swatch(c, vec3(0.26636, 0.00972, 0.01850))) { // 8d1925
        running.y = 1.0;
    } else if (swatch(c, vec3(0.81485, 0.24620, 0.01938))) { // e98826
        running.z = sign(VERTEX.x);
    }
    COLOR.rgb = c;
}

float fleck(vec3 p) {
    p = fract(p * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

void fragment() {
    float panel = finish.x;
    float metal = finish.y;
    float lens = finish.z + max(finish.w, running.y) + running.x + abs(running.z);
    float footprint = max(0.0001, length(fwidth(local)));
    float close = 1.0 - smoothstep(0.002, 0.007, footprint);
    float grain = 0.0;
    if (panel > 0.0 && close > 0.0) {
        // Millimetre-scale flakes and shallow orange peel, both attached to the car.
        // Fade to the average before they turn into sparkling subpixels.
        grain = (fleck(floor(local * 235.0)) - 0.5) * close;
        vec3 slope = vec3(grain, fleck(floor(local * 140.0)) - 0.5, 0.0);
        NORMAL = normalize(NORMAL + (mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX)) * slope * (0.022 * close));
    }
    float sill = 1.0 - smoothstep(0.28, 1.04, local.y);
    float soil = wear == 0.0 ? 0.0 : (wear == 1.0 ? 1.0 : dust);
    float dirt = soil * (0.06 + 0.45 * sill) * (1.0 - 0.75 * rain);
    dirt *= mix(0.21, 1.0, panel);
    vec3 color = COLOR.rgb * (1.0 + grain * 0.075);
    float rough = 0.68 - panel * 0.36 - metal * 0.49 - lens * 0.51;
    float base_metal = 0.23;
    AO = 1.0;
    if (!linear_vertex && panel > 0.0) {
        vec3 along;
        vec3 up;
        vec2 st = hero_uv(local, panel_axis, along, up);
        vec3 arm = texture(arm_map, st).rgb;
        AO = arm.r;
        rough = arm.g;
        base_metal = arm.b;
        color *= texture(base_map, st).rgb;
        vec2 xy = texture(normal_map, st).rg * 2.0 - 1.0;
        vec3 relief = mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX) * (xy.x * along + xy.y * up);
        NORMAL = normalize(NORMAL + relief - NORMAL * dot(relief, NORMAL));
    }
    ALBEDO = mix(color, vec3(0.245, 0.173, 0.112), dirt);
    METALLIC = (metal * 0.91 + panel * (base_metal + grain * 0.16)) * (1.0 - dirt);
    ROUGHNESS = mix(rough + grain * 0.045, 0.86, dirt) * (1.0 - 0.39 * rain);
    CLEARCOAT = (panel * 0.68 + lens * 0.52) * (1.0 - dirt);
    CLEARCOAT_ROUGHNESS = 0.17 + dirt * 0.46 - rain * 0.075;
    if (wear >= 2.0 && panel > 0.0 && damage_side * local.x > 0.94) {
        vec2 p = local.zy - CENTER;
        float mark;
        vec3 exposed;
        if (wear == 4.0) {
            // Feathered primer with a slight edge left by the sanding block.
            float edge = length((p + vec2(0.0, 0.032 * sin(7.0 * p.x))) / vec2(0.216, 0.103));
            edge += 0.053 * sin(53.0 * p.x + 37.0 * p.y);
            mark = 1.0 - smoothstep(0.86, 1.06, edge);
            exposed = mix(vec3(0.16, 0.174, 0.16), vec3(0.285, 0.264, 0.218), smoothstep(0.67, 1.0, edge));
        } else {
            // A glancing scrape and the shorter score at the foot of a dent.
            float span = wear == 2.0 ? 0.146 : 0.296;
            float line = p.y - 0.14 * p.x - 0.003 * sin(27.0 * p.x);
            float taper = 1.0 - smoothstep(0.42, 1.0, abs(p.x) / span);
            float width = 0.0043 * taper;
            float dist = min(abs(line), 2.6 * abs(line + 0.016 + 0.03 * p.x));
            mark = (1.0 - smoothstep(width, width + footprint, dist)) * min(1.0, width / footprint);
            exposed = vec3(0.47, 0.422, 0.357);
        }
        ALBEDO = mix(ALBEDO, exposed, mark);
        ROUGHNESS = mix(ROUGHNESS, wear == 4.0 ? 0.73 : 0.46, mark);
        METALLIC = mix(METALLIC, wear == 4.0 ? 0.0 : 0.55, mark);
        CLEARCOAT *= 1.0 - mark;
    }
    EMISSION = vec3(2.4, 0.057, 0.018) * finish.w * brake
             + vec3(3.1, 0.74, 0.03) * max(0.0, running.z * turn_signal)
             + (vec3(3.1, 2.45, 1.6) * running.x + vec3(0.38, 0.013, 0.008) * running.y) * max(dipped, headlights);
}
