shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Metre-scale detail on the Durbar shrine only. All three maps are shared
// with Kathmandu's existing street material.
uniform sampler2D brick : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D plaster : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
varying vec3 local;
varying vec3 face;
varying flat float kind;

void vertex() {
    local = VERTEX;
    face = abs(NORMAL);
    kind = round(COLOR.a * 8.0);
}

float variation(vec2 cell) {
    vec3 n = fract(cell.xyx * vec3(0.1031, 0.1030, 0.0973));
    n += dot(n, n.yzx + 33.33);
    return fract((n.x + n.y) * n.z);
}

void fragment() {
    vec2 wall = vec2(face.x > face.z ? local.z : local.x, -local.y);
    vec2 p = face.y > 0.68 ? local.xz : wall;
    vec3 colour = pow(COLOR.rgb, vec3(2.15));
    vec3 noise = texture(grain, p * 0.071).rgb;
    float age = texture(grain, p * 0.017).g;
    vec2 detail = 1.0 - smoothstep(vec2(0.031, 0.048), vec2(0.118, 0.184), fwidth(p));
    float rough = 0.86;
    float metal = 0.0;
    float occ = 1.0;
    if (kind == 1.0) {
        vec3 bond = texture(brick, wall / vec2(1.86, 1.48)).rgb;
        colour = bond * (vec3(0.47) + 1.58 * colour);
        float shade = smoothstep(2.6, 5.85, local.y);
        occ = (0.73 + 0.27 * smoothstep(0.0, 0.27, local.y - 1.48)) * (1.0 - shade * 0.64);
    } else if (kind == 2.0) {
        vec3 patina = texture(plaster, p / 1.48).rgb;
        colour *= 0.49 + 1.15 * patina;
        colour *= 0.78 + 0.32 * noise.x;
        rough = 0.88 - 0.22 * face.y;
    } else if (kind == 3.0) {
        // Overlapping rows of fired clay and rolled vertical joints.
        vec2 tiles = p / vec2(0.139, 0.215);
        vec2 f = fract(tiles);
        float rolled = pow(0.5 + 0.5 * cos(f.x * 6.28318), 6.0);
        float lap = smoothstep(0.0, 0.18, f.y);
        float fired = variation(floor(tiles));
        float shade = mix(0.92, 0.58 + 0.68 * fired, detail.x * detail.y);
        shade *= mix(0.95, 0.58 + 0.42 * lap, detail.y);
        colour *= shade * mix(0.97, 0.78 + rolled * 0.72, detail.x);
        rough = 0.79;
    } else if (kind == 4.0) {
        metal = 0.52;
        rough = 0.26 + 0.34 * noise.g;
        colour *= mix(vec3(0.35, 0.63, 0.53), vec3(1.26), smoothstep(0.09, 0.35, age));
    } else if (kind == 5.0) {
        colour *= 0.72 + 0.4 * age;
    } else {
        vec2 fibre = UV * vec2(0.76, 0.039);
        fibre.x += 0.009 * sin(7.5 * UV.y + 3.0 * UV.x);
        vec3 timber = texture(grain, fibre).rgb;
        colour *= 0.59 + 0.62 * timber.g + 0.32 * noise.r;
        if (local.y > 4.3 && local.y < 6.9)
            occ = 0.62 + 0.38 * smoothstep(3.55, 6.1, max(abs(local.x), abs(local.z)));
        rough = 0.57 + 0.25 * timber.b;
    }
    colour *= 0.88 + 0.2 * age + 0.085 * noise.b;
    colour *= mix(0.53, 1.0, smoothstep(0.0, 0.66, local.y));
    ALBEDO = colour * occ;
    ROUGHNESS = rough;
    METALLIC = metal;
}
