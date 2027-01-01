shader_type spatial;
render_mode cull_back, diffuse_burley;
#include "square_light.gdshaderinc"
#include "fired_clay.gdshaderinc"
#include "res://shaders/city_weather.gdshaderinc"

// Kathmandu's houses (src/Kathmandu/Houses). A part is modelled once in fractions of its size plus
// metres that never stretch (CUSTOM0). COLOR is the first tint and, in alpha, the index of the second.
// INSTANCE_CUSTOM is the pavement's height, a seed, how open to the sky it is, and the surface it was given.
// UV2 is the surface (+ 32 times where its colour comes from) and its own shade.
#include "res://shaders/cloth_scan.gdshaderinc"
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform sampler2D brick : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D plaster : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D shutter : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D slate : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D windows : source_color, repeat_disable, filter_linear_mipmap;
uniform sampler2D boards : source_color, repeat_disable, filter_linear_mipmap_anisotropic;
uniform sampler2D notices : source_color, repeat_disable, filter_linear_mipmap;
uniform sampler2D cracks : repeat_enable, filter_linear_mipmap;
uniform vec3 accents[64];
uniform float dusk = 0.;
uniform float outage = 0.;
uniform float rainfall = 0.;
uniform float facade_range = 165.;
uniform vec2 square_middle = vec2(619., -400.);

const vec3 TABLE[14] = vec3[](
    vec3(.90, .87, .80), vec3(.17, .17, .18), vec3(.57, .54, .49), vec3(.33, .20, .13), vec3(.68, .70, .71),
    vec3(.42, .25, .17), vec3(.65, .34, .23), vec3(.27, .37, .16), vec3(.80, .22, .44), vec3(.07, .07, .08),
    vec3(.86, .60, .20), vec3(.27, .40, .52), vec3(.80, .74, .60), vec3(.60, .24, .18));

varying vec3 world;
varying vec2 uv;      // metres on the face, v down
varying vec2 pane;    // 0 to 1 over the modelled face
varying vec2 cell;    // storeys and bays, on a far-off shell
varying float high;   // above the pavement
varying float shade;
varying flat float kind;
varying flat vec3 tint;
varying flat vec3 other;
varying flat float seed;
varying flat float luck; // of this one piece, whole boards are lit or dark by it
varying flat vec3 shell; // windows on this face, storeys' start, where the painted ones take over
varying vec2 below;   // metres under the top of this piece of wall, and in from its nearer end

float hash(vec2 p) {
    vec3 h = fract(p.xyx * vec3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return fract((h.x + h.y) * h.z);
}

float lattice(vec2 p, float pitch) {
    vec2 q = vec2(p.x + p.y, p.y - p.x) / pitch;
    vec2 d = abs(fract(q) - .5);
    return min(d.x, d.y);
}

void vertex() {
    vec3 size = max(vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz)), vec3(.0001));
    below = (.5 - VERTEX.yx) * size.yx;
    VERTEX += CUSTOM0.xyz / size;
    vec3 n = normalize(NORMAL);
    NORMAL = normalize(n / size);
    world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
    vec3 right = MODEL_MATRIX[0].xyz / size.x, ahead = MODEL_MATRIX[2].xyz / size.z;
    high = world.y - INSTANCE_CUSTOM.r;
    vec3 a = abs(n);
    uv = a.y > .6 ? vec2(dot(world, right), dot(world, ahead)) : vec2(dot(world, a.x > a.z ? ahead : right), -high);
    pane = UV;
    cell = vec2(0.);
    float role = floor(UV2.x / 32.);
    kind = UV2.x - role * 32.;
    seed = INSTANCE_CUSTOM.g;
    luck = hash(MODEL_MATRIX[3].xz);
    if (kind == 27.) uv = UV * size.xy * vec2(1.3, 1.); // Woven into the cloth, it goes in and out with the pleats.
    shell = vec3(0.);
    float painted = facade_range * (INSTANCE_CUSTOM.b < .95 ? .52 : 1.) - 72.;
    if (kind > 30.5) {
        // A whole storeyed body: bays on its front, sides and back, drawn only from afar.
        float code = floor(INSTANCE_CUSTOM.a / 32.);
        float faces = floor(code / 8.);
        bool wanted = a.x > .5 ? mod(floor(faces / 2.), 2.) > .5 : n.z > .5 ? mod(faces, 2.) > .5 : n.z < -.5 && faces > 3.5;
        shell = vec3(a.y < .5 && wanted ? mod(code, 8.) * (a.x > .5 ? max(.5, size.z / size.x) : 1.) : 0., 3.18, painted);
        shell.x = shell.x > 0. ? max(1., round(shell.x)) : 0.;
        cell = vec2(((a.x > .5 ? VERTEX.z : VERTEX.x) + .5) * shell.x, (high - shell.y) / max(.5, seed));
        seed = fract(dot(floor(MODEL_MATRIX[3].xz), vec2(.137, .731)));
    }
    if (kind > 29.5) kind = mod(INSTANCE_CUSTOM.a, 32.);
    vec3 first = pow(COLOR.rgb, vec3(2.2));
    other = pow(accents[int(COLOR.a * 64. + .5)], vec3(2.2));
    tint = role < .5 ? first : role < 1.5 ? other : pow(TABLE[int(role + .5) - 2], vec3(2.2));
    float s = INSTANCE_CUSTOM.b, t = clamp(VERTEX.y + .5, 0., 1.);
    shade = UV2.y * (s <= 1. ? s : s <= 2. ? mix(1., s - 1., t) : mix(s - 2., 1., t));
    if (kind == 12. && INSTANCE_CUSTOM.a < 0.) {
        // Fittings.Cable: x runs from exactly 0 to 1, z across the span.
        // Its parabolic sag is unchanged at the pins. Short drops flex less.
        float span = 4. * VERTEX.x * (1. - VERTEX.x);
        float phase = TIME * 1.6 + luck * TAU + size.y * 3.2 + MODEL_MATRIX[3].y;
        float push = dot(city_weather.zw, ahead.xz) * (.007 + .003 * sin(phase));
        VERTEX.z += span * push * smoothstep(.02, .8, size.y) / size.z;
    }
    if (kind == 25. || kind == 26.) { // Garden trees in the lee of the houses
        float phase = TIME * 1.2 - dot(world.xz, vec2(.078, .036));
        float bend = (sin(phase) + .27 * sin(phase * 2.6)) * t * t * (.033 + .004 * length(city_weather.zw));
        if (kind == 26.)
            bend += .011 * UV.y * (sin(phase - .32) + .4 * sin(4.2 * phase + world.y * 2.));
        // The same small crook runs through the leader and all its attachments.
        float yaw = seed * 37. + t * 8.;
        VERTEX.xz += vec2(sin(yaw), cos(yaw * .77)) * (.072 * t * t) / size.xz;
        vec2 wind = city_weather.zw * (bend / max(1., length(city_weather.zw)));
        VERTEX.xz += vec2(dot(right.xz, wind), dot(ahead.xz, wind)) / size.xz;
    }
    if (kind == 13.) { // Washing and stock stir a little.
        float w = TIME * 1.4 + world.x * .9 + world.z * 1.3;
        vec2 axis = normalize((mat3(MODEL_MATRIX) * NORMAL).xyz).xz;
        float pressure = .012 + .0022 * abs(dot(city_weather.zw, axis));
        VERTEX += NORMAL / size * pressure * (sin(w) + .5 * sin(w * 2.3)) * UV.y;
    }
}

void fragment() {
    vec3 base = tint;
    float open = shade * mix(.55, 1., smoothstep(-.8, .35, (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).y));
    float far = length(VERTEX);
    float aa = max(fwidth(uv.x), fwidth(uv.y));
    vec3 wide = texture(grain, vec2(world.x + world.z, world.y) * .021).rgb;
    vec3 mid = texture(grain, uv * .19 + wide.xy * .025).rgb;
    float grit = texture(grain, uv * 1.7).r;
    float detail = 1. - smoothstep(.006, .038, aa);
    vec2 uv_dx = dFdx(uv), uv_dy = dFdy(uv);
    float power = dusk * (1. - outage);
    // The broad response survives the hand-off to distant shells. Resolve
    // shelter and fine runoff only where a player can see the differences.
    float damp = max(Wetness, .4 * rainfall);
    if (damp > 0. && far < 36.) damp *= mix(city_exposure(world), 1., smoothstep(28., 36., far));
    float age = fract(seed * 7.31);
    float rough = .84, metal = 0., relief = 0., shine = .4, dirt = 1.;
    vec3 glow = vec3(0.);
    bool masonry = false;
    if (kind == 0.) { // Painted cement render: chalked, streaked below each ledge, patched where it fell
        masonry = true;
        float lime = texture(plaster, uv / 3.4).g;
        base *= mix(.9 + .28 * (lime - .4), .52 + .92 * lime, .35 + .65 * age);
        float run = texture(grain, uv * vec2(.23, .012)).r;
        float stain = smoothstep(.60 - .13 * age, .92 - .08 * age, run * .62 + wide.r * .42);
        base = mix(base, base * vec3(.40, .37, .33), stain * (.24 + .46 * age));
        base = mix(base, base * 1.12 + .02, smoothstep(.55, .8, wide.g) * .4);
        float gone = smoothstep(.70, .79, wide.b * .55 + mid.g * .45) * step(.74, age);
        base = mix(base, mix(vec3(.23, .20, .165), texture(brick, uv / 1.72).rgb * .6, step(.86, age)), gone * .8);
        relief = .005 * lime - .006 * gone;
        rough = .9;
    } else if (kind == 1.) { // Common brick in thick grey mortar, never meant to be seen
        masonry = true;
        vec2 q = uv / vec2(.24, .082);
        q.x += .5 * mod(floor(q.y), 2.);
        vec2 d = (.5 - abs(fract(q) - .5)) * vec2(.24, .082);
        vec3 b = clay_face(brick, q, hash(floor(q)), aa);
        b = mix(vec3(.325, .105, .053), b, 1. - smoothstep(.02, .06, aa));
        base = b * (.42 + tint * 1.5);
        float joint = 1. - smoothstep(.007, .013 + aa, min(d.x, d.y));
        joint *= 1. - smoothstep(.02, .06, aa);
        float smear = smoothstep(.5, .75, mid.g * .6 + wide.r * .4);
        base = mix(base, vec3(.27, .245, .215) * (.75 + .4 * grit), clamp(joint * .85 + smear * .35, 0., 1.));
        relief = .004 * fired_grain(b) * (1. - joint) - .004 * joint;
        base *= .76 + .4 * wide.g;
        rough = .91 + .05 * joint - .17 * fired_grain(b);
    } else if (kind == 2.) { // Faced brick, laid neatly with raked or white joints
        masonry = true;
        vec2 size = vec2(.225, .072);
        vec2 q = uv / size;
        q.x += .5 * mod(floor(q.y), 2.);
        vec2 d = (.5 - abs(fract(q) - .5)) * size;
        float near = 1. - smoothstep(.018, .055, aa);
        float joint = (1. - smoothstep(.0035, .008 + aa * .5, min(d.x, d.y))) * near;
        float tone = hash(floor(q));
        float clay = fired_grain(clay_face(brick, q, tone, aa)) * near;
        base *= mix(.98, .83 + .34 * tone + .94 * clay, near) * (.8 + .34 * wide.g);
        base = mix(base, age > .55 ? vec3(.44, .40, .34) : base * .35, joint * .8);
        base = mix(base, base * vec3(.42, .38, .36), smoothstep(.56, .86, texture(grain, uv * vec2(.21, .013)).r * .6 + wide.r * .4) * .45);
        relief = .0035 * clay * (1. - joint) - .006 * joint;
        rough = .85 + .08 * joint - .21 * clay;
    } else if (kind == 3.) { // Bare concrete with the boards' marks in it
        masonry = true;
        float board = abs(fract(uv.y / .19) - .5);
        base *= .74 + .3 * mid.r + .24 * wide.g + .08 * grit;
        base *= 1. - .16 * smoothstep(.46, .5, board) * (1. - smoothstep(.02, .06, aa));
        float run = texture(grain, uv * vec2(.31, .015)).g;
        base = mix(base, base * vec3(.40, .38, .36), smoothstep(.52, .84, run * .6 + wide.b * .42) * .65);
        rough = .94;
        relief = .003 * mid.g;
    } else if (kind == 4.) { // Glazed facing tiles, or fired clay on a ridge
        masonry = true;
        vec2 size = age < .5 ? vec2(.2, .1) : vec2(.25, .33);
        vec2 q = uv / size;
        vec2 d = (.5 - abs(fract(q) - .5)) * size;
        float near = 1. - smoothstep(.03, .1, aa);
        float joint = (1. - smoothstep(.002, .005 + aa * .5, min(d.x, d.y))) * near;
        base *= mix(1., .86 + .22 * hash(floor(q)), near) * (.88 + .2 * wide.g);
        base = mix(base, base * .45, joint * .7);
        base *= 1. - .16 * smoothstep(.62, .95, texture(grain, uv * vec2(.25, .012)).r);
        rough = .32 + .25 * mid.g;
        relief = -.003 * joint;
    } else if (kind == 5.) { // Dressed stone
        masonry = true;
        vec3 s = texture(slate, uv / 2.1).rgb;
        vec2 size = vec2(.62, .27);
        vec2 q = uv / size;
        q.x += .5 * mod(floor(q.y), 2.);
        vec2 d = (.5 - abs(fract(q) - .5)) * size;
        float joint = 1. - smoothstep(.004, .012 + aa, min(d.x, d.y));
        base *= (.45 + 1.3 * s) * (.8 + .4 * mid.g) * (.82 + .36 * hash(floor(q))) * (1. - .65 * joint);
        relief = .01 * s.g - .01 * joint;
        rough = .82;
    } else if (kind == 6.) { // Roof tiles, courses across the slope
        vec2 size = vec2(.17, .24);
        vec2 q = uv / size;
        q.x += .5 * mod(floor(q.y), 2.);
        vec2 f = fract(q);
        float near = 1. - smoothstep(.05, .18, aa);
        float gap = smoothstep(.40, .49, abs(f.x - .5));
        base *= mix(.8, (.66 + .52 * hash(floor(q))) * (.5 + .56 * smoothstep(0., .3, f.y)) * (1. - .55 * gap), near);
        float fired = fired_grain(clay_face(brick, q.yx, hash(floor(q)), aa)) * near;
        base *= 1. + .79 * fired;
        relief = near * (.018 * f.y - .014 * gap) + .003 * fired;
        base = mix(base, vec3(.06, .065, .026) * (.6 + grit), smoothstep(.5, .8, wide.r * .55 + mid.b * .45) * (.25 + .5 * age));
        rough = .88;
    } else if (kind == 7.) { // Corrugated sheet, faded and rusting from its laps
        float wave = cos(uv.x * 6.2832 / .125);
        float near = 1. - smoothstep(.03, .09, aa);
        relief = .011 * wave * near;
        float lap = smoothstep(.95, 1., fract(uv.y / 1.9 + .3));
        base *= (.72 + .3 * wide.g + .16 * mid.r) * (1. + .16 * wave * near) * (1. - .4 * lap);
        base = mix(base, vec3(.17, .075, .035) * (.7 + .6 * mid.r), smoothstep(.55 - .1 * age, .85, wide.b * .55 + mid.g * .4 + .2 * lap) * (.35 + .5 * age));
        metal = .25;
        rough = .52;
    } else if (kind == 8. || kind == 9. || kind == 10.) { // Timber, its lattice screens, its carved bands
        // Slowly bend the fibres along each piece. Cut bands stay legible over the grain.
        vec2 timber = uv + vec2(.035 * (mid.g - .5) + .012 * (wide.r - .5), 0.);
        float run = texture(grain, timber * vec2(1.1, .043)).g;
        float fine = texture(grain, timber * vec2(3.9, .12)).r;
        float latewood = smoothstep(.57, .76, .7 * run + .3 * fine) * detail;
        base *= (.54 + .52 * run + .33 * fine) * (1. - vec3(.15, .22, .27) * latewood);
        relief = .0012 * fine + .0011 * run - .00047 * latewood;
        rough = .67 + .18 * (fine - .5) - .1 * latewood;
        if (kind == 9.) {
            float d = lattice(uv, .1), blur = smoothstep(.025, .10, aa);
            float hole = smoothstep(.13, .24, d) * (1. - blur);
            base = mix(base, vec3(.007, .006, .005), hole) * mix(1., .45, blur);
            relief = .008 * (1. - hole);
        } else if (kind == 10.) {
            vec2 q = uv / vec2(.11, .16), c = fract(q) - .5;
            float petal = 1. - smoothstep(.2, .47, length(c * vec2(1., .82 + .4 * c.y)));
            float vein = smoothstep(.04, .0, abs(c.x)) * petal;
            float cut = clamp(petal - .5 * vein, 0., 1.);
            relief = .014 * cut;
            base *= mix(1., .4 + .9 * cut, 1. - smoothstep(.02, .08, aa));
        }
    } else if (kind == 11.) { // Window glass: curtains, a dim room, the sky on it
        float id = hash(vec2(seed * 91., 3.)), drawn = hash(vec2(seed * 57., 9.)), dye = hash(vec2(seed * 33., 5.));
        float side = abs(pane.x - .5) * 2.;
        float cloth = id < .8 ? smoothstep(drawn * .95 - .02, drawn * .95 + .02, side) : step(pane.y, .25 + .5 * drawn);
        vec3 weave = (.42 + .3 * cos(6.2832 * (dye + vec3(0., .12, .3)))) * (.78 + .22 * sin(pane.x * 58. + 3. * sin(pane.x * 9.)));
        vec3 room = vec3(.018, .019, .02) + vec3(.05, .042, .03) * smoothstep(.9, .1, pane.y) * dye;
        base = mix(room, weave * .24, cloth);
        vec3 ray = (INV_VIEW_MATRIX * vec4(reflect(-VIEW, NORMAL), 0.)).xyz;
        float grazing = pow(1. - clamp(dot(VIEW, NORMAL), 0., 1.), 3.);
        base += mix(vec3(.022, .028, .03), vec3(.13, .20, .26), smoothstep(-.05, .8, ray.y)) * (.32 + .9 * grazing);
        base *= .82 + .3 * mid.g;
        rough = mix(.12, .07, damp);
        shine = .7;
        float lit = step(.52, hash(vec2(seed * 71., 1.))) * power;
        glow = mix(vec3(1., .56, .22), vec3(.72, .82, .88), step(.72, dye)) * lit * mix(.62, .26, cloth) * (.75 + .25 * pane.y);
        dirt = .3;
    } else if (kind == 12.) { // Enamel, steel, plastic
        base *= .84 + .24 * mid.g;
        base = mix(base, vec3(.13, .07, .04), smoothstep(.62, .84, wide.g * .5 + grit * .5) * (.12 + .35 * age));
        rough = .5;
        metal = .12;
    } else if (kind == 13.) { // Cloth
        base *= .84 + .2 * mid.g;
        vec2 c = abs(fract(uv / .11) - .5);
        base = mix(base, base * .5, .45 * step(.4, max(c.x, c.y)) * step(.5, fract(seed * 13.)) * (1. - smoothstep(.02, .06, aa)));
        glow = base * .08 * open * (1. - dusk);
        rough = .92;
    } else if (kind == 14.) { // Leaves and petals
        base *= .55 + .75 * hash(floor(world.xz * 9.) + floor(world.y * 7.)) + .2 * (1. - pane.y);
        glow = base * .10 * open * (1. - dusk);
        rough = .7;
    } else if (kind == 25.) { // Fissures and papery flakes over grey-brown bark
        vec2 p = vec2(world.x + .73 * world.z, world.y);
        float scale = texture(grain, p * vec2(.79, .23)).r;
        float ridge = texture(grain, vec2(p.x * 4. + .22 * scale, p.y * .37)).g;
        float shed = smoothstep(.49, .62, scale * .7 + .3 * grit);
        base = mix(vec3(.075, .052, .036), vec3(.226, .166, .106), shed);
        base *= .56 + .82 * ridge + .30 * grit;
        relief = .006 * ridge + .0025 * shed;
        rough = .91;
    } else if (kind == 26.) { // Midrib and curving pairs of veins
        float rib = abs(pane.x * 2. - 1.);
        float detail = 1. - smoothstep(.01, .08, aa);
        float lateral = 1. - smoothstep(.01, .13, abs(fract(7. * pane.y - rib * (.96 + .61 * rib)) - .5));
        base *= vec3(.91, 1.06, 1.) * (.87 + .19 * grit + .13 * pane.y);
        base *= 1. + detail * (.45 * (1. - smoothstep(.01, .062, rib)) + .16 * lateral - .17 * rib);
        glow = base * .16 * open * (1. - dusk);
        rough = mix(.69, .43, damp);
    } else if (kind == 15.) { // Rolled steel shutter, sometimes lettered
        // The scan contains 32 rolls. Keep the highlights on the raised face of each slat.
        vec2 roll = uv / vec2(2.1, 32. * .085);
        vec3 enamel = texture(shutter, roll).rgb;
        base = (tint * 1.9 + .06) * enamel * 1.15;
        float slat = -cos(roll.y * 32. * TAU);
        float near = 1. - smoothstep(.02, .06, aa);
        relief = (.0038 * slat + .002 * enamel.g) * near;
        base *= 1. + .12 * slat * near;
        base = mix(base, vec3(.12, .065, .035), smoothstep(.6, .85, wide.b * .5 + mid.g * .5) * .5 * age);
        rough = .54 - .24 * (enamel.g - .3) - .055 * slat * near;
        metal = .2;
    } else if (kind == 16.) { // A room seen into: painted walls, dark towards the back
        base *= .62 + .3 * mid.g;
        vec2 off = (pane - vec2(.5, .2)) * vec2(1.1, 1.5); // From a bulb under the ceiling
        glow = base * vec3(1., .78, .5) * power * (.08 + .66 / (1. + 9. * dot(off, off)));
        rough = .95;
    } else if (kind == 17.) { // Lamp
        glow = tint * (.32 + 3.2 * power);
        rough = .5;
    } else if (kind == 18.) { // An open shop from across the street: a photograph of it as it is set out
        float n = floor(seed + .5);
        vec2 at = vec2(mod(n, 24.), floor(n / 24.)) * vec2(128., 104.) + 2. + pane * vec2(124., 100.);
        base = texture(windows, at / vec2(3072., 2080.)).rgb;
        glow = base * power * .55;
        rough = .8;
    } else if (kind == 19.) { // Cement floors and terrace paving
        vec2 q = uv / .46;
        vec2 d = abs(fract(q) - .5);
        float joint = smoothstep(.47, .492, max(d.x, d.y)) * (1. - smoothstep(.05, .16, aa));
        base *= (.72 + .34 * wide.g + .2 * mid.r) * (1. - .3 * joint);
        base = mix(base, base * .5, smoothstep(.5, .8, wide.r * .5 + mid.g * .5) * .55);
        rough = .93;
    } else if (kind == 20. || kind == 21.) { // Shop boards and hanging signs, lit from behind after dark
        float columns = kind == 20. ? 4. : 16., n = floor(seed + .5);
        vec2 size = kind == 20. ? vec2(1024., 128.) : vec2(256.);
        vec2 at = vec2(mod(n, columns), floor(n / columns)) * size + 6. + pane * (size - 12.);
        if (kind == 21.) at.y += 1536.;
        base = texture(boards, at / vec2(4096., 2048.)).rgb * (.74 + .3 * wide.g);
        glow = base * power * step(.3, luck) * .9;
        rough = .55;
    } else if (kind == 22. || kind == 24.) { // The houses round the stupa: painted for the festivals or of bare brick, mended, bleached, rubbed by those who pass
        float body = 0.;
        if (kind == 22.) {
            float lime = texture(plaster, uv / 2.7).g, roll = texture(grain, uv * vec2(.9, .16) + seed).r;
            base *= .90 + .26 * (lime - .4) + .05 * (roll - .5) + .05 * grit;
            relief = .0035 * lime;
            body = lime;
        } else {
            // Laid by hand: every brick has its own shade, a few were burnt nearly black.
            vec2 one = vec2(.232, .067), q = uv / one;
            q.x += .5 * mod(floor(q.y), 2.) + .09 * hash(vec2(floor(q.y), 3.));
            vec2 id = floor(q), d = (.5 - abs(fract(q) - .5)) * one;
            float near = 1. - smoothstep(.016, .055, aa);
            float joint = (1. - smoothstep(.0025, .0065 + .6 * aa, min(d.x, d.y) + .004 * (grit - .5))) * near;
            base *= mix(1., .80 + .40 * hash(id), near) * (.84 + .30 * mid.g);
            base = mix(base, base * vec3(1.14, 1.10, 1.04), step(.8, hash(id + 5.)) * near);
            base = mix(base, base * vec3(.46, .47, .58), smoothstep(.93, .96, hash(id + 9.)) * near);
            base *= .90 + .20 * texture(grain, uv * vec2(1.1, 2.6)).g;
            base = mix(base, mix(base * .42, vec3(.40, .36, .30), step(.6, age) * .8), joint * .85);
            // Salts bloom white where the wall has been wet.
            float salt = smoothstep(.60, .80, wide.g * .62 + mid.b * .42) * (.6 + .8 * grit);
            base = mix(base, vec3(.46, .41, .36), clamp(salt, 0., 1.) * .30);
            relief = .003 * hash(id + 2.) * near - .006 * joint;
            body = 1. - joint;
        }
        // Thirty years of sun, and dust from every foot that went round.
        float grey = dot(base, vec3(.30, .56, .14));
        base = mix(base, grey * vec3(1.10, 1., .88) + vec3(.012, .010, .008), .17 + .11 * age);
        // Mended places: cut square, filled, and painted from another tin or laid with other bricks; low down some are left in grey cement.
        vec2 q = uv / vec2(1.9, 1.5) + seed * vec2(17., 31.), id = floor(q), f = fract(q) - .5;
        float pick = hash(id + 7.);
        vec2 half_size = vec2(.12 + .2 * hash(id + 1.), .1 + .16 * hash(id + 2.)), off = f - (vec2(hash(id + 3.), hash(id + 4.)) - .5) * .3;
        vec2 edge = abs(off) - half_size + .05 * (mid.xy - .5);
        float mend = (1. - smoothstep(-.012, .012 + aa, max(edge.x, edge.y))) * step(kind == 22. ? .60 : .74, pick);
        bool raw = pick > .90 && high < 3.4;
        base = mix(base, raw ? vec3(.33, .31, .275) * (.78 + .34 * mid.g) : base * mix(vec3(.86, .85, .83), vec3(1.16, 1.14, 1.12), step(.76, pick)), mend * .85);
        relief += .0025 * mend;
        // Every ledge and sill drips: long thin streaks under it, the longest from its ends.
        vec2 drip = texture(grain, vec2(uv.x * .37 + seed * 3.1, .009 * uv.y)).rg;
        float runs = smoothstep(.56, .82, drip.r) * exp(-mix(2.6, .55, drip.g) * below.x) + .34 * smoothstep(.64, .94, texture(grain, uv * vec2(.12, .010)).r * .60 + wide.r * .42);
        base = mix(base, base * vec3(.58, .54, .48), clamp(runs, 0., 1.) * (.42 + .38 * age));
        // Shoulders and baskets have darkened the wall as high as people reach. Along its foot older coats show where the paint has gone.
        float rubbed = smoothstep(1.9, 1., high) * smoothstep(.2, .8, high) * smoothstep(.3, .75, mid.r * .6 + wide.g * .5);
        base = mix(base, base * vec3(.80, .74, .66), rubbed * .5);
        if (kind == 22.) {
            // Hair cracks: on which side of one this lies, and how wide it gapes. They end where the wall was mended.
            vec2 crack = texture(cracks, uv / 4. + seed * vec2(3.7, 5.3)).ra * vec2(1., (1. - mend) * smoothstep(.40, .54, wide.g));
            float gape = .0022 * crack.y;
            float split = clamp(.5 + (gape - abs(crack.x - .5) * .04) / max(aa, .0005), 0., 1.) * min(1., 4. * gape / aa);
            base *= 1. - .66 * split - .14 * crack.y;
            float gone = smoothstep(.55, .66, mid.g * .34 + wide.b * .52 + .24 * smoothstep(1., .1, high)) * smoothstep(1.7, .5, high) * step(.35, age);
            base = mix(base, mix(base * 1.25, vec3(.40, .37, .32), .7) * (.86 + .24 * body), gone * .7);
            relief -= .002 * gone;
        }
        // Rain throws the dirt of the paving up the wall: solid at the foot, then in spatters, here a hand high and there to the knee.
        float splashed = smoothstep(-.08, .16, .06 + .62 * mid.b * mid.b + .34 * (grit - .5) - high);
        base = mix(base, base * vec3(.40, .36, .31) + vec3(.022, .018, .013), splashed * .72);
        base *= 1. - .5 * smoothstep(.11, 0., high);
        dirt = .5;
        rough = .9;
    } else if (kind == 23.) { // The square's own boards
        vec2 at = (vec2(mod(floor(seed + .5), 3.), floor(floor(seed + .5) / 3.)) + pane * vec2(.992, .97) + vec2(.004, .015)) / vec2(3., 12.);
        base = texture(notices, at).rgb * (.8 + .22 * wide.g);
        glow = base * power * step(.4, luck) * .8;
        rough = .55;
    } else if (kind == 27.) { // Brocade: a flower in a ring, row under row, woven in the second colour, and a border at the foot
        const float pitch = .105;
        vec2 q = uv / pitch;
        q.x += .5 * mod(floor(q.y), 2.);
        vec2 c = fract(q) - .5;
        float r = length(c), soft = clamp(aa / pitch, .02, .5);
        float petals = (1. - smoothstep(-soft, soft, r - .15 - .07 * cos(atan(c.y, c.x) * 8.))) * smoothstep(-soft, soft, r - .035);
        float ring = 1. - smoothstep(-soft, soft, abs(r - .37) - .02);
        float thread = clamp(petals + ring, 0., 1.) * (1. - smoothstep(.02, .06, aa));
        float hem = smoothstep(.86, .87, pane.y);
        base *= .80 + .26 * mid.g;
        base = mix(base, other * (.85 + .3 * grit), clamp(mix(thread * .72, 1. - smoothstep(.0, .012, abs(pane.y - .955) - .01), hem) + .9 * hem * step(pane.y, .885), 0., 1.));
        relief = .0006 * thread;
        glow = base * .06 * open * (1. - dusk);
        rough = .72;
        dirt = .5;
    }
    if (detail > 0. && (kind == 0. || kind == 3. || kind == 4.)) {
        // Fine lime pores cross formwork marks but stay faint under glazed tile.
        vec2 pore_uv = vec2(uv.y, -uv.x) * 1.23 + .23;
        float pore = textureGrad(plaster, pore_uv, vec2(uv_dx.y, -uv_dx.x) * 1.23,
                                vec2(uv_dy.y, -uv_dy.x) * 1.23).g;
        float chalk = clamp(pore - .38, -.25, .28) * detail * (kind == 4. ? .38 : 1.);
        base *= 1. + .63 * chalk;
        relief += .0024 * chalk;
        rough = clamp(rough - .24 * chalk, .22, .98);
    }
    if (detail > 0. && (kind == 13. || kind == 27.)) {
        vec3 weave = fabric_detail(uv, kind == 27. ? 1 : 2, uv_dx, uv_dy);
        float nap = .5 * weave.b * detail;
        base *= 1. + 1.35 * nap;
        relief += .0007 * nap;
        rough -= .13 * nap;
    }
    if (masonry) {
        // Damp climbs from the pavement, green where the sun never dries it.
        float wet = 1. - smoothstep(.1, 1.1 + .9 * wide.r, high);
        base = mix(base, base * vec3(.42, .39, .34), wet * (.35 + .5 * mid.g));
        base = mix(base, vec3(.055, .075, .032), wet * smoothstep(.55, .85, wide.g) * .55 * age);
        float vertical = 1. - abs((mat3(INV_VIEW_MATRIX) * NORMAL).y);
        float tracks = 0.;
        if (damp > 0. && far < 30. && vertical > .3) {
            vec2 falls = vec2(.085 * uv.x + .008 * wide.r, uv.y * .004);
            tracks = smoothstep(.55, .83, textureLod(grain, falls, 0.).g * .79 + wide.g * .21)
                   * (1. - smoothstep(15., 30., far));
        }
        float flow = damp * (.94 - vertical * (.56 - .56 * tracks));
        base *= 1. - flow * .18;
        rough *= 1. - flow * .29;
        shine += .065 * flow;
    } else if (kind == 6. || kind == 7. || kind == 13. || kind == 15. || kind == 27.) {
        bool cloth = kind == 13. || kind == 27.;
        base *= 1. - damp * (cloth ? .22 : .1);
        rough *= 1. - damp * (cloth ? .17 : .24);
    }
    if (shell.x > .5 && high > shell.y) {
        // Windows and floor lines painted on a body too far off for its real ones.
        float mask = smoothstep(shell.z, shell.z + 19., far);
        vec2 f = vec2(fract(cell.x), fract(cell.y));
        float soft = clamp(fwidth(cell.x) * .5, .004, .3), rise = clamp(fwidth(cell.y) * .5, .004, .3);
        // Keep the screen derivatives above the distance branch at the transition.
        // Close up, the real windows cover this wall and the painted layer contributes zero.
        if (mask > 0.) {
            float half_width = .27 + .09 * age;
            float hole = (1. - smoothstep(half_width - soft, half_width + soft, abs(f.x - .5)))
                * smoothstep(.27 - rise, .27 + rise, f.y) * (1. - smoothstep(.76 - rise, .76 + rise, f.y));
            float bar = 1. - smoothstep(.012, .03 + soft, abs(abs(f.x - .5) - half_width * .33));
            float room = hash(floor(cell) + floor(seed * 59.));
            vec3 dark = mix(vec3(.035, .05, .062) * (.6 + room), other * .7, bar * .5);
            dark += vec3(.05, .07, .09) * smoothstep(.2, .8, f.y);
            base = mix(base, dark, hole * mask);
            float ledge = 1. - smoothstep(.035, .06 + rise, abs(f.y - .035));
            base = mix(base, mix(vec3(.42, .39, .34), other, .3), ledge * mask * .75);
            base *= 1. - .35 * mask * smoothstep(.86, 1., f.y);
            glow += vec3(.55, .30, .11) * power * mask * hole * step(.6, room);
        }
    }
    vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX);
    vec3 r1 = cross(dy, NORMAL), r2 = cross(NORMAL, dx);
    float det = dot(dx, r1);
    vec3 slope = (dFdx(relief) * r1 + dFdy(relief) * r2) * sign(det) / max(.0000001, abs(det));
    slope *= 1. - smoothstep(12., 40., far);
    NORMAL = normalize(NORMAL - clamp(slope, vec3(-.4), vec3(.4)));
    base *= mix(1., .72 + .34 * wide.r + .1 * grit, dirt);
    ALBEDO = base * mix(.12, 1., open);
    AO = mix(.2, 1., open);
    AO_LIGHT_AFFECT = .35;
    ROUGHNESS = rough;
    METALLIC = metal;
    SPECULAR = shine * mix(.3, 1., open);
    // Only the houses round the stupa stand in the light its paving throws back.
    float round_stupa = 1. - smoothstep(66., 78., distance(world.xz, square_middle));
    if (round_stupa > 0.) glow += thrown_back(ALBEDO, metal, normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.)).xyz), normalize((INV_VIEW_MATRIX * vec4(-VIEW, 0.)).xyz)) * round_stupa;
    EMISSION = glow;
}
