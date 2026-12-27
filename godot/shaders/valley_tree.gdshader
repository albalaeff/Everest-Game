shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap;

uniform sampler2D sprig : repeat_disable, filter_linear_mipmap_anisotropic;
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
    float flex = kind == 1. ? UV2.y : 0.;
    vec3 displacement = vec3(.78, 0., .36) * (bend + .033 * flutter * flex);
    displacement.y = .007 * flex * sin(6. * TIME + p.z * 4.);
    // Invert rotation and nonuniform instance scale so every tree sees the
    // same wind in world metres. The bole is fixed below the first forks.
    VERTEX += to_local * displacement * exposed * (1. + monsoon);
}

void fragment() {
    vec3 tint = pow(COLOR.rgb, vec3(2.2));
    ROUGHNESS = mix(.87, .55, monsoon);
    SPECULAR = .21;
    if (kind == 1.) {
        vec4 leaf = texture(sprig, UV, -.56);
        float level = textureQueryLod(sprig, UV).x;
        if (leaf.a < mix(.36,.155,smoothstep(1.5,6.,level))) discard;
        // Transparent texels are black. Undo mip coverage before decoding sRGB.
        tint *= pow(leaf.rgb / leaf.a, vec3(2.2));
        NORMAL = normalize(crown_normal);
        BACKLIGHT = tint * vec3(.58, .74, .27);
        ROUGHNESS = mix(.68,.34,monsoon);
    } else if (kind == 0.) {
        vec3 grain = texture(bark, UV).rgb;
        tint *= clamp(.47 + dot(grain, vec3(1.74, 1.8, 1.1)), .46, 1.68);
    }
    ALBEDO = tint * (1. - .18 * monsoon);
}
