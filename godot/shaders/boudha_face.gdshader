shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// A side of the harmika: gilt sheets with the eyes painted on them. The relief's blue is under a half where there is paint.
uniform sampler2D picture : source_color, repeat_disable, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : repeat_disable, filter_linear_mipmap_anisotropic;
uniform float rain = 0.0;
varying vec3 facing;

void vertex() {
    facing = NORMAL;
}

void fragment() {
    vec3 seen = texture(picture, UV).rgb;
    vec3 r = texture(relief, UV).rgb;
    float paint = 1. - smoothstep(.47, .53, r.b);
    float hollow = mix((r.b - .55) / .45, (r.b - .05) / .40, paint);
    vec3 up = normalize(facing);
    vec3 along = normalize(cross(vec3(0., 1., 0.), up));
    vec2 slope = (r.rg - .5) * 2. * .9;
    vec3 wall = normalize(up + along * slope.x + vec3(0., 1., 0.) * slope.y);
    NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(wall, 0.)).xyz);
    float dirt = (1. - smoothstep(.05, .42, seen.r)) * (1. - paint);
    ALBEDO = mix(pow(seen, vec3(.80)) * vec3(1.12, .92, .74), seen * mix(.7, 1., COLOR.a), paint);
    METALLIC = mix(mix(.94, .35, dirt), 0., paint);
    ROUGHNESS = mix(mix(.30, .74, dirt), .52, paint) - .08 * rain;
    SPECULAR = .5;
    AO = mix(.35, 1., COLOR.a) * mix(.5, 1., hollow);
    AO_LIGHT_AFFECT = .35;
}
