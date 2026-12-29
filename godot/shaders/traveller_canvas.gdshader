shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
#include "res://shaders/city_weather.gdshaderinc"

// Approach.gltf's body surface, already skinned by Godot. The other two
// surfaces (beard and hands) continue to use their own imported finishes.
uniform sampler2D canvas : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float depth = .46;
uniform float dry = .68;
instance uniform float in_cabin = 0.;
varying float height;

void vertex() {
    height = VERTEX.y;
    // Let the slack around the waist stir a few millimetres. Keep the neck,
    // sleeves, wrists and legs fixed to their animated contacts.
    float loose = (1. - smoothstep(.03, .16, abs(height - 1.03)))
                * (1. - smoothstep(.135, .21, abs(VERTEX.x)));
    if (loose > 0. && in_cabin < .5) {
        vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
        vec3 flow = vec3(city_weather.z, 0., city_weather.w);
        float gust = .62 + .38 * sin(TIME * 4.9 + 14. * VERTEX.x - 5. * VERTEX.z);
        VERTEX += transpose(mat3(MODEL_MATRIX)) * flow * (.00062 * loose * gust * city_exposure(p));
    }
}

void fragment() {
    vec3 colour = texture(canvas, UV).rgb;
    NORMAL_MAP = texture(relief, UV).rgb;
    NORMAL_MAP_DEPTH = depth;
    float damp = Wetness;
    if (damp > 0.) {
        vec3 p = (INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz;
        damp *= mix(city_exposure(p), .24, in_cabin);
        float up = (mat3(INV_VIEW_MATRIX) * NORMAL).y;
        float shoulder = smoothstep(1.07, 1.46, height);
        float cuff = 1. - smoothstep(.13, .45, height);
        damp *= clamp(.22 + .48 * shoulder + .32 * max(0., up) + .45 * cuff, 0., 1.);
    }
    ALBEDO = colour * (1. - damp * mix(.21, .12, smoothstep(.89, 1.06, height)));
    ROUGHNESS = mix(dry, .42, damp);
    SPECULAR = .5 + .045 * damp;
}
