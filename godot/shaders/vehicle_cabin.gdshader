shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The Blender parts use linear vertex colours. U selects a finish per solid.
// The swept dash uses the game's sRGB swatches, the torus its own local axes.
uniform bool dash = false;
uniform bool grip = false;
varying vec3 rest;
varying flat float finish_id;

void vertex() {
    rest = VERTEX;
    finish_id = UV.x;
    if (dash) {
        COLOR.rgb = mix(COLOR.rgb / 12.92, pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)),
                        step(vec3(0.04045), COLOR.rgb));
        finish_id = 0.0;
    }
}

float grain(vec3 p) {
    vec3 f = fract(floor(p) * vec3(0.1031, 0.1030, 0.0973));
    f += dot(f, f.yzx + 33.33);
    return fract((f.x + f.y) * f.z) - 0.5;
}

void fragment() {
    vec3 c = COLOR.rgb;
    float rough = 0.67;
    float metal = 0.0;
    vec3 glow = vec3(0.0);
    // Keep fine patterns attached to the part. Fade out before subpixel detail
    // starts to crawl across the screen while the wheel turns.
    float pixel = max(length(dFdx(rest)), length(dFdy(rest)));
    float fleck = grain(rest * 510.0) * (1.0 - smoothstep(0.0007, 0.0026, pixel));
    if (grip) {
        float side = smoothstep(0.115, 0.123, abs(rest.x));
        c = mix(vec3(0.032, 0.038, 0.046), vec3(0.017, 0.021, 0.026), side);
        float centre = abs(rest.x);
        if (rest.z < 0.0) {
            float stripe = 1.0 - smoothstep(0.009, 0.009 + pixel, centre);
            c = mix(c, vec3(0.95, 0.41, 0.055), stripe);
        }
        // The break between the two leather wraps runs across the section.
        float join = abs(abs(atan(rest.x, abs(rest.z))) - 0.73);
        c *= 0.5 + 0.5 * smoothstep(0.006, 0.02 + pixel * 4.0, join);
        c *= 1.0 + 0.43 * fleck;
        rough = 0.46 + fleck * 0.19;
    } else if (finish_id < 1.5) {
        c *= 1.0 + 0.32 * fleck;
        rough = (finish_id > 0.5 ? 0.51 : 0.68) + fleck * 0.2;
        if (dash) {
            // Contact shading at the base of the screen and gauge cowl.
            vec2 d = (rest.xz - vec2(0.39, -0.65)) / vec2(0.25, 0.26);
            float shadow = (1.0 - smoothstep(0.9, 1.34, length(d))) *
                           (1.0 - smoothstep(0.38, 0.46, rest.y));
            c *= 1.0 - 0.33 * shadow;
        }
    } else if (finish_id < 2.5) {
        vec2 weave = sin(vec2(rest.x, rest.y + rest.z) * 1120.0);
        c *= 1.0 + 0.28 * weave.x * weave.y * (1.0 - smoothstep(0.001, 0.003, pixel));
        rough = 0.87;
    } else if (finish_id < 3.5) {
        rough = 0.32 + fleck * 0.1;
        metal = 0.69;
    } else if (finish_id < 4.5) {
        vec2 p = vec2(abs(rest.x) > 0.79 ? rest.y : rest.x, rest.z) * 152.0;
        p.x += 0.5 * mod(floor(p.y), 2.0);
        float rim = smoothstep(0.22, 0.43, length(fract(p) - 0.5));
        c *= mix(1.7, 0.24 + 3.1 * rim, 1.0 - smoothstep(0.001, 0.0035, pixel));
    } else {
        glow = c * 0.54;
    }
    ALBEDO = c;
    ROUGHNESS = rough;
    METALLIC = metal;
    EMISSION = glow;
}
