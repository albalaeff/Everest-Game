shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap;
#include "res://shaders/city_weather.gdshaderinc"

uniform sampler2D sprig : repeat_disable, filter_linear_mipmap_anisotropic;
uniform sampler2D blade : repeat_disable, filter_linear_mipmap_anisotropic;
uniform sampler2D bark : source_color, repeat_enable, filter_linear_mipmap;
uniform float monsoon = 0.;
varying flat float kind;
varying vec3 crown_normal;

void vertex() {
    kind = round(UV2.x);
    mat3 to_local = inverse(mat3(MODEL_MATRIX));
    crown_normal = mat3(VIEW_MATRIX) * transpose(to_local) * NORMAL;
    vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
    float phase = TIME * 1.2 - dot(p.xz, vec2(.078, .036));
    float gust = sin(phase) + .27 * sin(phase * 2.6);
    float exposed = mix(.52, 1., smoothstep(0., 95., p.y));
    float bend = .086 * gust * smoothstep(.25, 1., VERTEX.y);
    float flutter = sin(phase - .32) + .33 * sin(4.2 * phase + p.y * 1.7);
    float flex = kind >= 1. && kind <= 3. ? UV2.y : 0.;
    vec2 flow = city_weather.zw;
    float speed = length(flow);
    vec3 displacement = vec3(flow.x, 0., flow.y) * ((bend + .033 * flutter * flex) / max(1., speed));
    displacement.y = .007 * flex * sin(6. * TIME + p.z * 4.);
    if (kind == 2.) {
        displacement.y += UV.y * .011 * sin(6.2 * TIME + dot(p, vec3(4., 3., 5.)));
    }
    // Invert rotation and nonuniform instance scale so every tree sees the
    // same wind in world metres. The bole is fixed below the first forks.
    VERTEX += to_local * displacement * exposed * (.72 + .096 * min(10., speed));
    // The detailed mesh also carries the medium sprays. Hand each shoot
    // over separately using the same eye in the colour and shadow passes.
    // By 22 m both batches draw identical geometry, before streaming at 24 m.
    if (INSTANCE_CUSTOM.r > .5 && kind >= 1. && kind <= 3.) {
        vec3 centre = MODEL_MATRIX[3].xyz + MODEL_MATRIX[1].xyz * .56;
        float range_m = distance(MAIN_CAM_INV_VIEW_MATRIX[3].xyz, centre);
        bool detailed = range_m < 16. + 24. * fract(UV2.x);
        if (detailed == (kind == 1.)) VERTEX = vec3(0.);
    }
}

void fragment() {
    vec3 tint = pow(COLOR.rgb, vec3(2.2));
    float damp = max(Wetness, .4 * monsoon);
    ROUGHNESS = mix(.87, .55, damp);
    SPECULAR = .21;
    if (kind == 1. || kind == 2.) {
        vec4 leaf = kind == 1. ? texture(sprig, UV, -.56) : texture(blade, UV, -.42);
        float level = kind == 1. ? textureQueryLod(sprig, UV).x : textureQueryLod(blade, UV).x;
        if (leaf.a < mix(.44,.17,smoothstep(1.5,6.,level))) discard;
        // Transparent texels are black. Undo mip coverage before decoding sRGB.
        tint *= pow(leaf.rgb / leaf.a, vec3(2.2));
        // Wrap the light around the crown, including the undersides of leaves.
        NORMAL = normalize(crown_normal);
        BACKLIGHT = tint * vec3(.47, .65, .31);
        SPECULAR = .12;
        ROUGHNESS = mix(.68,.34,damp);
    } else if (kind == 0.) {
        vec3 grain = texture(bark, UV).rgb;
        vec3 plates = texture(bark, UV * vec2(2.7, 4.6) + grain.rg * .14).rgb;
        tint *= clamp(.28 + dot(grain + plates * .52, vec3(1.55, 1.57, 1.1)), .35, 1.6);
    }
    ALBEDO = tint * (1. - .18 * damp);
}
