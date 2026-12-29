shader_type spatial;
render_mode world_vertex_coords, cull_disabled, diffuse_lambert_wrap, specular_disabled;
#include "res://shaders/city_weather.gdshaderinc"

// Prayer flags and the lines they hang on. A flag swings from its top edge with the gusts that come across the square;
// UV.y is how far down it a point is. COLOR is the dye, its alpha the flag's age. INSTANCE_CUSTOM: the line's phase,
// the print, 1 for the long flags on the poles or else a number of the flag's own up to .45, the place along the line. A rope has 100 + phase in UV2.x, its place in UV2.y.
uniform sampler2D print : filter_linear_mipmap, repeat_disable;
uniform float seconds = 0.0;
uniform float rain = 0.0;
// Whoever hangs from a line by the hands: where, and how far the flags have slid apart there (0 to 1); half its width.
uniform vec4 guests[4];
uniform float girths[4];
varying vec4 dye;
varying float cell;
varying float cloth;

float gust(vec3 p, float late) {
    float t = (seconds - late) * .9 - dot(p.xz, vec2(.082, .038));
    // The last is an eddy some metres wide.
    return .5 + .25 * sin(t) + .15 * sin(t * 2.7 + 1.1) + .10 * sin(t * .31) + .10 * sin(t * 3.9 + dot(p, vec3(.9, 1.2, -.7)));
}

// The line lies still in the hands that hold it.
float held(vec3 p) {
    float still = 0.;
    for (int i = 0; i < 4; i++) {
        vec3 d = p - guests[i].xyz;
        still = max(still, smoothstep(0., 1., guests[i].w) * exp(-dot(d, d) * .2));
    }
    return 1. - still;
}

// A flag beside such a guest gathers in folds along the line, away from the body: how far along it this point goes, and how deep its fold is.
vec2 gathered(vec3 middle, vec3 x, float u) {
    for (int i = 0; i < 4; i++) {
        float open = smoothstep(0., 1., guests[i].w), gap = girths[i];
        vec3 d = middle - guests[i].xyz;
        float c = dot(d, x);
        if (open <= 0. || abs(c) > gap + .18 || length(d - x * c) > .3) continue;
        float way = c < 0. ? -1. : 1., near = max(abs(c) - .18, gap), far = max(abs(c) + .18, near + .05);
        float to = way * mix(near, far, .5 + way * (u - .5)) - c, from = (u - .5) * .36;
        float part = mix(.36, far - near, open) * .25;
        return vec2((to - from) * open, .5 * sqrt(max(.0081 - part * part, 0.)) * cos(u * 12.5664));
    }
    return vec2(0.);
}

void vertex() {
    bool rope = UV2.x > 50.;
    float phase = rope ? UV2.x - 100. : INSTANCE_CUSTOM.x;
    float place = rope ? UV2.y : INSTANCE_CUSTOM.w;
    bool pole = !rope && INSTANCE_CUSTOM.z > .5;
    dye = COLOR;
    cell = INSTANCE_CUSTOM.y;
    cloth = rope ? 0. : 1.;
    vec2 flow = city_weather.zw;
    float speed = length(flow);
    vec3 wind = speed > .01 ? vec3(flow.x, 0., flow.y) / speed : vec3(.908, 0., .419);
    float force = .78 + .065 * min(10., speed);
    float blow = gust(VERTEX, 0.) * (1. - .45 * rain) * force;
    // The line itself sways as a whole; its ends are tied.
    if (!pole) {
        vec3 on = VERTEX;
        if (!rope) {
            vec3 x = normalize(MODEL_MATRIX[0].xyz);
            vec2 aside = gathered(MODEL_MATRIX[3].xyz, x, UV.x);
            VERTEX += x * aside.x + normalize(MODEL_MATRIX[2].xyz) * aside.y * smoothstep(0., .15, UV.y);
            on = VERTEX + MODEL_MATRIX[1].xyz * UV.y * .44;
        }
        float sway = held(on) * 4. * place * (1. - place) * (.16 * sin(seconds * .83 + phase) + .22 * (blow - .5));
        VERTEX += wind * sway + vec3(0., .06 * abs(sway), 0.);
    }
    if (!rope) {
        vec3 x = normalize(MODEL_MATRIX[0].xyz), y = MODEL_MATRIX[1].xyz, z = normalize(MODEL_MATRIX[2].xyz);
        float size = length(y);
        y /= size;
        float down = UV.y * .44 * size;
        vec3 top = VERTEX + y * down;
        float across = dot(wind, z), along = dot(wind, x);
        float mine = INSTANCE_CUSTOM.z / .45;
        float own = fract(phase * 3.7 + mine * 17.31) * 6.2832;
        float swing, ripple, beat;
        if (pole) {
            swing = .10 * sin(seconds * 1.7 + top.y * .4) * UV.y;
            ripple = .10 * UV.y;
            beat = seconds * 6.5 + phase;
        } else {
            // No two are cut from the same cloth: one lifts at a breath, the next hangs heavy, and each answers a gust in its own time.
            float thin = mix(.5, 1.35, fract(mine * 7.13));
            blow = gust(top, (mine - .5) * 1.8) * (1. - .45 * rain) * force;
            // Across the wind a flag lifts off its line, along it it only shivers and folds.
            swing = across * (.16 + 1.15 * blow * thin) + .15 * sin(seconds * (1.4 + 1.5 * fract(mine * 3.71)) + own) * (.4 + blow);
            ripple = (.010 + .042 * blow) * mix(.8, thin, .7);
            beat = seconds * (4.4 + 4.6 * fract(mine * 5.37)) + own;
            // Now and then one is wound round its line, or has let go at a corner.
            float wound = step(.95, mine), loose = step(mine, .055);
            down *= 1. - .62 * wound;
            swing *= 1. - .7 * wound;
            top -= (vec3(0., .17, 0.) + x * .05) * loose * smoothstep(.1, 1., UV.x);
        }
        float bend = clamp(swing, -1.6, 1.6) * (.55 + .45 * UV.y);
        vec3 hang = -y * cos(bend) + z * sin(bend);
        vec3 off = z * cos(bend) + y * sin(bend);
        float wave = sin(UV.y * 5.2 - beat + UV.x * 1.9) * UV.y + .5 * sin(UV.x * 7. + beat * .7) * UV.y;
        VERTEX = top + hang * down + off * wave * ripple + x * along * blow * .12 * UV.y * UV.y;
        float lean = cos(UV.y * 5.2 - beat + UV.x * 1.9) * 5.2 * ripple * UV.y / (.44 * size);
        NORMAL = normalize(off - hang * lean);
    }
}

void fragment() {
    vec3 colour = pow(dye.rgb, vec3(2.2));
    if (cloth > .5) {
        // Years of sun: paler, greyer, the hem frayed.
        float age = dye.a;
        float grey = dot(colour, vec3(.3, .55, .15));
        colour = mix(colour, vec3(grey) * 1.15 + .10, age * .52);
        float ink = texture(print, vec2(cell - .125 + UV.x * .25, UV.y)).r;
        colour = mix(colour, colour * .22 + vec3(.006, .005, .004), ink * (.85 - .45 * age));
        float hem = step(.985, UV.y + .02 * sin(UV.x * 60. + cell * 40.) * age);
        colour *= 1. - .25 * hem;
        BACKLIGHT = colour * .55;
    }
    ALBEDO = colour * mix(1., .76, Wetness);
    ROUGHNESS = .95 - .20 * Wetness;
}
