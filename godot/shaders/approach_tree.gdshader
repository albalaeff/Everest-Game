shader_type spatial;
render_mode world_vertex_coords, cull_disabled, diffuse_lambert_wrap;
#include "res://shaders/city_weather.gdshaderinc"

// ApproachTree.gd grows a single trunk mesh with two batches of instanced shoots.
uniform int species;
uniform float tree_height;
uniform bool spray;
varying vec3 rest;
varying vec3 upper;

void vertex() {
    rest = VERTEX;
    upper = mat3(VIEW_MATRIX) * NORMAL;
    // A shoot's model origin is its attachment on the bough. Restore its
    // height above the local pavement so both sides of the joint bend together.
    vec3 offset = rest - MODEL_MATRIX[3].xyz;
    float h = offset.y + (spray ? INSTANCE_CUSTOM.x : 0.);
    float gust = TIME * 1.2 - dot(rest.xz, vec2(.078, .036));
    float bend = sin(gust) + .27 * sin(gust * 2.6);
    float sway = .043 * smoothstep(2.3, tree_height, h) * bend;
    if (spray) {
        float free = smoothstep(.0, .6, length(offset));
        float flick = sin(gust - .32) + .33 * sin(4.2 * gust + rest.y * 1.7);
        sway += .014 * flick * free;
        VERTEX.y += .006 * sin(5.1 * TIME + dot(rest, vec3(1.4, 2.8, .6))) * free;
    }
    vec2 flow = city_weather.zw;
    float speed = length(flow);
    VERTEX.xz += flow * (sway * (.78 + .11 * min(10., speed)) / max(1., speed));
}

float fleck(vec2 p) {
    vec3 a = fract(p.xyx * vec3(.1031, .103, .0973));
    a += dot(a, a.yzx + 33.33);
    return fract((a.x + a.y) * a.z);
}

float grain(vec2 p) {
    vec2 k = floor(p);
    vec2 t = smoothstep(vec2(0.), vec2(1.), fract(p));
    return mix(mix(fleck(k), fleck(k + vec2(1., 0.)), t.x),
               mix(fleck(k + vec2(0., 1.)), fleck(k + vec2(1.)), t.x), t.y);
}

void fragment() {
    vec3 c = pow(COLOR.rgb, vec3(2.2));
    ROUGHNESS = .94;
    SPECULAR = .2;
    if (!spray) {
        // The fine fissures meander across larger plates of grey-brown bark.
        float detail = 1. - smoothstep(.003, .026, length(fwidth(rest)));
        vec2 p = vec2(rest.x + .79 * rest.z, rest.y);
        float plate = grain(p * vec2(13., 4.));
        float rift = grain(p * vec2(86., 12.) + vec2(plate * 2.7, 0.));
        float crack = 1. - smoothstep(.09, .37, rift);
        c *= mix(1., .73 + .36 * plate + .27 * rift - .39 * crack, detail);
    } else if (UV.x >= 0.) {
        // Mirrored halves share a midrib. Keep the same upper surface on
        // both halves even when Godot flips a two-sided triangle's normal.
        NORMAL = normalize(upper);
        float across = abs(2. * UV.x - 1.);
        float along = UV.y;
        float span = length(fwidth(UV));
        float detail = 1. - smoothstep(.06, .23, span);
        if (species != 0) {
            // Tiny paired leaflets on jacaranda and longer, deeply cleft
            // lobes on silky oak. Merge to one intact pinna before aliasing.
            float count = species == 1 ? 10. : 4.;
            float sweep = species == 1 ? .11 : .25;
            float phase = count * (along - across * sweep);
            float gap = abs(fract(phase) - .5) * 2.;
            float cut = species == 1 ? .10 : .35;
            float visible = 1. - smoothstep(.2, .65, fwidth(phase));
            if ((gap + .34 * across) * visible > .94 && across > cut) {
                discard;
            }
            c *= 1. - .15 * gap * visible;
        }
        float rib = 1. - smoothstep(.012, .056, across);
        float veins = 1. - smoothstep(.0, .065, abs(fract((along - .29 * across) * 4.) - .5));
        c *= 1. + detail * (.34 * rib + .14 * veins - .14 * across);
        float underside = smoothstep(-.1, .25, -dot(upper, VIEW));
        vec3 silver = species == 2 ? vec3(.24, .32, .23) : vec3(.16, .24, .11);
        c = mix(c, silver, underside * (species == 2 ? .36 : .13));
        BACKLIGHT = c * vec3(.42, .49, .17);
        ROUGHNESS = species == 0 ? .49 : .72;
    }
    ALBEDO = c * (1. - .14 * Wetness);
    ROUGHNESS *= 1. - .27 * Wetness;
}
