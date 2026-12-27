shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;

uniform float monsoon = 0.0;
varying flat float kind;
varying vec3 world;

void vertex() {
    kind = round(UV2.x);
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec2 breeze = vec2(.78, .36);
    float wind = TIME * 1.2 - dot(world.xz, vec2(.078, .036));
    if (UV2.y > 0.0) {
        float flutter = sin(wind - .32) + .33 * sin(4.2 * wind + world.y * 1.7);
        VERTEX.xz += breeze * flutter * UV2.y * (.66 + .79 * monsoon);
    }
}

float grain(vec2 p) {
    vec3 n = fract(vec3(p.xyx) * vec3(0.1031, 0.1013, 0.0973));
    n += dot(n, n.yzx + 33.33);
    return fract((n.x + n.y) * n.z);
}

void fragment() {
    vec3 pigment = pow(COLOR.rgb, vec3(2.15));
    if (kind == 5.0) {
        vec2 p = vec2(world.x + world.z * 0.73, world.y);
        float detail = 1.0 - smoothstep(6.0, 27.0, length(VERTEX));
        float fleck = grain(floor(p * 23.0));
        pigment *= mix(1.0, 0.64 + fleck * 0.64, detail);
        float seam = sin(dot(p, vec2(4.0, 32.0)) + 0.4 * sin(p.x * 17.0));
        pigment *= 1.0 + detail * 0.29 * smoothstep(0.91, 1.0, seam);
    }
    vec3 dry = pigment;
    if (monsoon > 0.) {
        if (kind == 3.0) {
            pigment *= vec3(0.33, 0.80, 0.49);
        } else if (kind == 4.0) {
            pigment = mix(pigment, vec3(0.11, 0.19, 0.045), 0.84);
        } else if (kind == 2.0) {
            pigment *= vec3(0.55, 0.92, 0.86);
        }
    }
    ALBEDO = mix(dry, pigment, monsoon);
    ROUGHNESS = mix(.91, .62, monsoon);
}
