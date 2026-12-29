shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
#include "square_light.gdshaderinc"
#include "res://shaders/city_weather.gdshaderinc"

// Cloth hung round the harmika, the parasol and the wheels' niches. COLOR is the dye and how open to the sky it hangs,
// UV2.x how far down from its hem, and so how loose, UV2.y the way out from what it hangs on, in turns from +z to +x: not
// the normal, which is two at a fold, and would tear it there.
uniform float seconds = 0.0;
uniform float rain = 0.0;
varying vec2 weave;

void vertex() {
    vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
    float t = seconds * 2.1 + at.x * 1.7 + at.z * 1.9;
    float gust = .55 + .45 * sin(seconds * .37 + at.x * .05);
    vec3 out_ = vec3(sin(UV2.y * TAU), 0., cos(UV2.y * TAU));
    // Air across the folds has less purchase than air blowing into them.
    vec2 outward = (mat3(MODEL_MATRIX) * out_).xz;
    gust *= .70 + .11 * min(9., abs(dot(outward, city_weather.zw)));
    VERTEX += out_ * UV2.x * UV2.x * .035 * gust * (sin(t) + .5 * sin(t * 2.6 + 1.3)) * (1. - .7 * rain);
    weave = UV;
}

void fragment() {
    vec3 dye = pow(COLOR.rgb, vec3(2.2));
    float open = COLOR.a;
    // The threads are 2.4 mm apart: from where a pixel is wider than a quarter of that they would swim.
    float near = 1. - smoothstep(.0004, .0009, max(fwidth(weave.x), fwidth(weave.y)));
    dye *= 1. + .10 * near * sin(weave.x * 2600.) * sin(weave.y * 2600.);
    float damp = Wetness * smoothstep(.44, .9, open);
    if (damp > 0. && length(VERTEX) < 32.) damp *= city_exposure((INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz);
    ALBEDO = dye * mix(.55, 1., open) * mix(1., .74, damp);
    BACKLIGHT = dye * .35;
    ROUGHNESS = .95 - .21 * damp;
    AO = mix(.35, 1., open);
    EMISSION = thrown_back(ALBEDO, 0., (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).xyz, vec3(0., -1., 0.));
}
