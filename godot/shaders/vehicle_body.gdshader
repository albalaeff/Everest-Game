shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
#include "res://shaders/city_weather.gdshaderinc"

// The bicycle and the cycle rickshaw. Everything with an engine wears car_body.
uniform vec4 paint : source_color = vec4(0.918, 0.702, 0.329, 1.0);
uniform float dust : hint_range(0.0, 1.0) = 0.35;
uniform float rain : hint_range(0.0, 1.0) = 0.0;
// Rest pivot in body coordinates keeps dirt continuous across separately turning parts.
instance uniform vec3 part_origin = vec3(0.0);

varying vec3 local;
varying flat vec2 finish; // Paint, metal.

bool swatch(vec3 c, vec3 reference) {
    // Allow one linear 8-bit quantization step in either direction.
    vec3 error = abs(c - reference);
    return max(max(error.r, error.g), error.b) < 0.005;
}

void vertex() {
    local = VERTEX + part_origin;
    vec3 c = COLOR.rgb;
    // The colours are material IDs before the livery goes on.
    finish = vec2(0.0);
    if (swatch(c, vec3(0.82279, 0.45079, 0.08866))) { // eab354
        finish.x = 1.0;
        COLOR.rgb = paint.rgb;
    } else if (swatch(c, vec3(0.42869, 0.44520, 0.42327)) ||
               swatch(c, vec3(0.42869, 0.46778, 0.46778))) { // afb2ae, afb6b6
        finish.y = 1.0;
    } else if (swatch(c, vec3(0.53328, 0.49693, 0.39157)) ||
               swatch(c, vec3(0.25818, 0.25818, 0.23455))) { // c1bba8, 8b8b85
        finish.y = 0.72;
    }
}

float fleck(vec3 p) {
    p = fract(p * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

void fragment() {
    float panel = finish.x;
    float metal = finish.y;
    float close = 1.0 - smoothstep(0.002, 0.007, length(fwidth(local)));
    float grain = 0.0;
    if (panel > 0.0 && close > 0.0) {
        // Millimetre-scale flakes and shallow orange peel, faded before they turn into sparkling subpixels.
        grain = (fleck(floor(local * 235.0)) - 0.5) * close;
        vec3 slope = vec3(grain, fleck(floor(local * 140.0)) - 0.5, 0.0);
        NORMAL = normalize(NORMAL + (mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX)) * slope * (0.022 * close));
    }
    float damp = max(Wetness, .4 * rain);
    if (damp > 0. && length(VERTEX) < 32.) damp *= city_exposure((INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz);
    float sill = 1.0 - smoothstep(0.28, 1.04, local.y);
    float dirt = dust * (0.06 + 0.45 * sill) * (1.0 - 0.75 * damp) * mix(0.21, 1.0, panel);
    ALBEDO = mix(COLOR.rgb * (1.0 + grain * 0.075), vec3(0.245, 0.173, 0.112), dirt);
    ALBEDO *= 1. - .08 * panel * damp;
    METALLIC = (metal * 0.91 + panel * (0.23 + grain * 0.16)) * (1.0 - dirt);
    ROUGHNESS = mix(0.68 - panel * 0.36 - metal * 0.49 + grain * 0.045, 0.86, dirt) * (1.0 - 0.39 * damp);
    CLEARCOAT = panel * 0.68 * (1.0 - dirt);
    CLEARCOAT_ROUGHNESS = 0.17 + dirt * 0.46 - damp * 0.075;
}
