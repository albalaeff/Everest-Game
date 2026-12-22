shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;

uniform sampler2D sprig : repeat_disable, filter_linear_mipmap;
uniform bool monsoon = false;
varying flat float kind;
varying vec3 world;

void vertex() {
    kind = round(UV2.x);
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    if (UV2.y > 0.0) {
        float wind = TIME * (monsoon ? 2.5 : 1.2) + dot(world.xz, vec2(0.61, 0.31));
        float gust = sin(wind) + 0.27 * sin(wind * 2.6);
        VERTEX.xz += vec2(0.78, 0.36) * gust * UV2.y * (monsoon ? 1.45 : 0.66);
    }
}

float grain(vec2 p) {
    vec3 n = fract(vec3(p.xyx) * vec3(0.1031, 0.1013, 0.0973));
    n += dot(n, n.yzx + 33.33);
    return fract((n.x + n.y) * n.z);
}

void fragment() {
    vec3 pigment = pow(COLOR.rgb, vec3(2.15));
    if (kind == 1.0) {
        vec4 mask = texture(sprig, UV, -0.75);
        if (mask.a < 0.31) {
            discard;
        }
        // Unpremultiply after sampling the dark cutout margins.
        pigment *= (mask.r / max(mask.a, 0.31)) * 1.43;
    } else if (kind == 0.0 || kind == 5.0) {
        // Bark fissures are vertical. Stone is coarser, with inclined pale seams.
        vec2 p = vec2(world.x + world.z * 0.73, world.y);
        float detail = 1.0 - smoothstep(6.0, 27.0, length(VERTEX));
        float fleck = grain(floor(p * (kind == 0.0 ? vec2(105.0, 12.0) : vec2(23.0))));
        pigment *= mix(1.0, 0.64 + fleck * 0.64, detail);
        if (kind == 5.0) {
            float seam = sin(dot(p, vec2(4.0, 32.0)) + 0.4 * sin(p.x * 17.0));
            pigment *= 1.0 + detail * 0.29 * smoothstep(0.91, 1.0, seam);
        }
    }
    if (monsoon) {
        if (kind == 3.0) {
            pigment *= vec3(0.33, 0.80, 0.49);
        } else if (kind == 4.0) {
            pigment = mix(pigment, vec3(0.11, 0.19, 0.045), 0.84);
        } else if (kind == 2.0) {
            pigment *= vec3(0.55, 0.92, 0.86);
        }
    }
    ALBEDO = pigment;
    ROUGHNESS = monsoon ? 0.62 : 0.91;
}
