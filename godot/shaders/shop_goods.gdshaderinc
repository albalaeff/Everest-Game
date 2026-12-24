// What Kathmandu's shop goods are made of, shared by the solid and the glass parts.
// COLOR: the authored colour, and how open the point lies. UV2.x: the stuff (tools/goods/form.py),
// with .5 added where the piece's own dye takes part. UV2.y: one more than the printed family, or
// less than zero, a number of the stuff's own. INSTANCE_CUSTOM: which print, the light on its place
// on the shelf, its dye as one number (r + 256 g + 65536 b, each 0 to 255), a seed.
#include "res://shaders/shop_sheets.gdshaderinc"

const int PLASTIC = 0, PAPER = 1, FILM = 2, ENAMEL = 3, STEEL = 4, BRASS = 5, CLOTH = 6, NYLON = 7, LEATHER = 8, RUBBER = 9,
    GLAZE = 10, WOOD = 11, FOOD = 12, GRAIN = 13, LIQUID = 14, SCREEN = 15, KNIT = 16, JUTE = 17, MEAT = 18, CHROME = 19, FOIL = 20;

instance uniform float room_yaw = 0.;
instance uniform float supply = 1.;
instance uniform float daylight = 1.;

float hash(vec3 p) {
    p = fract(p * vec3(.1031, .1030, .0973));
    p += dot(p, p.yxz + 33.33);
    return fract((p.x + p.y) * p.z);
}

float value(vec3 p) {
    vec3 i = floor(p), f = fract(p);
    f = f * f * (3. - 2. * f);
    return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
        mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

// Nearest cell of a jittered lattice: distance, and that cell's own number.
vec2 cells(vec3 p) {
    vec3 i = floor(p), f = fract(p);
    vec2 best = vec2(9., 0.);
    for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) {
        vec3 o = vec3(float(x), float(y), float(z));
        float h = hash(i + o + 7.1);
        vec3 q = o + vec3(h, fract(h * 57.3), fract(h * 113.7)) * .8 + .1 - f;
        float d = dot(q, q);
        if (d < best.x) best = vec2(d, h);
    }
    return vec2(sqrt(best.x), best.y);
}

// The room as a shiny thing sees it: two tubes under a pale ceiling, the bright street behind the
// shopper, dark shelves to the sides and the floor. way.z points to the street.
vec3 room_seen(vec3 way, float rough) {
    float soft = .05 + rough * 1.5;
    float up = max(way.y, .02);
    vec2 over = way.xz / up * 1.15;
    float tube = (1. - smoothstep(.0, soft + .09, abs(abs(over.x) - .85))) * (1. - smoothstep(.7, 1.1 + soft, abs(over.y)));
    vec3 c = mix(vec3(.075, .055, .042), vec3(.17, .145, .115), smoothstep(-.5 - rough, .35, way.y));
    c = mix(c, vec3(.31, .28, .235) * (.35 + .65 * supply), smoothstep(.2 - rough * .5, .75 + rough * .2, way.y));
    c += vec3(3.3, 3., 2.55) * tube * supply * step(0., way.y) / (1. + rough * 9.);
    float window = smoothstep(.25 - soft * .5, .6 + soft * .3, way.z) * (1. - smoothstep(.34, .5 + soft * .6, abs(way.y - .06)))
        * mix(smoothstep(.05, .05 + soft * .3 + .02, abs(way.x)), 1., .35);
    return c + vec3(.86, .98, 1.12) * window * daylight / (1. + rough * 2.2);
}
