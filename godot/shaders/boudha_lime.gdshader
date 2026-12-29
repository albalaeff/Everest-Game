shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "square_light.gdshaderinc"
#include "res://shaders/city_weather.gdshaderinc"

// The stupa's lime, paving, stone and paint (tools/boudha/shape.py). COLOR is the tint and how open to the sky the
// piece is, UV metres along and up, UV2 the kind of surface and a number of its own: on walls 1 for the wheels' wall and
// 2 for a shrine's.
uniform sampler2D relief : repeat_enable, filter_linear_mipmap;
uniform sampler2D stains : repeat_enable, filter_linear_mipmap;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform float dusk = 0.0;
uniform float rain = 0.0;
// From one row of wheels to the next, a ninth of a side of BoudhaPlan's wall.
const float BAY = 2.104;
varying vec3 local;
varying vec3 facing;
varying vec3 world;
varying flat float kind;
varying float form;
// Butter lamps are drawn as copies, and past vertex() MODEL_MATRIX no longer says how each is turned.
varying flat mat3 turned;
// Shifts the stains, so that no two niches or sides of the wall have the same ones. The dome has its own picture.
varying flat float own;

float hash(vec2 p) {
    vec3 h = fract(p.xyx * vec3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return fract((h.x + h.y) * h.z);
}

void vertex() {
    local = VERTEX;
    facing = NORMAL;
    world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
    kind = round(UV2.x);
    form = UV2.y;
    turned = mat3(MODEL_MATRIX);
    own = kind == 1. ? 0. : hash(floor(MODEL_MATRIX[3].xz * 8.));
}

void fragment() {
    vec3 tint = pow(COLOR.rgb, vec3(2.2));
    float open = COLOR.a;
    vec3 up = normalize(facing);
    vec3 along = abs(up.y) > .92 ? vec3(1., 0., 0.) : normalize(cross(vec3(0., 1., 0.), up));
    vec3 rise = cross(up, along);
    float far = length(VERTEX);
    vec2 slope = vec2(0.);
    vec3 base = tint;
    float rough = .9;
    float shine = .25;
    float metal = 0.;
    float bounce = .5;
    vec3 glow = vec3(0.);
    vec3 wide = texture(grain, vec2(world.x + world.z * .7, world.y + world.z * .4) * .0031).rgb;

    // Use the original sky view before the diffuse bounce brightens recesses.
    float damp = Wetness * smoothstep(.34, .85, open) * smoothstep(-.55, -.03, up.y);
    if (damp > 0. && far < 38.) {
        damp *= mix(city_exposure(world), 1., smoothstep(30., 38., far));
    }
    if (kind < 1.5) { // Lime: the walls and the dome
        vec2 uv = abs(up.y) > .92 ? local.xz : UV;
        float top = 0.;
        if (kind == 1.) {
            uv = vec2(UV.x * 108., local.y);
            top = smoothstep(.62, .82, up.y);
        }
        vec3 r = texture(relief, uv * .31).rgb;
        vec3 low = texture(relief, uv * .083 + .37).rgb;
        if (top > 0.) {
            r = mix(r, texture(relief, local.xz * .31).rgb, top);
            low = mix(low, texture(relief, local.xz * .083 + .37).rgb, top);
        }
        slope = kind == 1. ? (r.rg - .5) * .9 + (low.rg - .5) * .8 : (r.rg - .5) * 1.5 + (low.rg - .5) * 1.1;
        float tone = r.b * .65 + low.b * .35;
        // The dome is washed white every year: its lime is even, and wears only a little thin.
        base *= kind == 1. ? mix(.80, 1.0, tone) : mix(.60, 1.0, tone);
        // Soot and moss come down with the rain, from every ledge.
        float run = texture(grain, vec2(uv.x * .037 + own, uv.y * .0037 + wide.r * .02)).g;
        float fine = texture(grain, vec2(uv.x * .13 + own, uv.y * .009)).r;
        // Follow the existing stain channels down the dome's meridians. Leave
        // the crown diffuse even in a downpour and never tint the eye artwork.
        float track = smoothstep(.52, .81, run * .68 + fine * .32);
        float runoff = (1. - abs(up.y)) * track;
        damp *= .42 + .35 * max(up.y, 0.) + .45 * runoff;
        base *= 1. - .075 * damp * runoff;
        if (kind == 1.) {
            vec3 mark = texture(stains, vec2(UV.x, 1. - UV.y)).rgb;
            float gold = mark.r * (.80 + .7 * (fine - .5));
            base = mix(base, base * vec3(.70, .71, .64), clamp(mark.g * .55, 0., 1.));
            base = mix(base, vec3(.80, .80, .765), mark.b * .45);
            // Thin saffron water on white: a stain, not a coat.
            base *= mix(vec3(1.), vec3(.95, .68, .28), clamp(gold * 1.25, 0., .9));
        } else {
            float wet = smoothstep(.50, .78, run * .7 + fine * .3) * .40;
            base = mix(base, base * vec3(.56, .55, .47), wet * (1. - .5 * abs(up.y)));
            base = mix(base, base * vec3(.62, .57, .46), smoothstep(.62, .25, open) * .5);
            // Rain throws the dust of the path up its foot, and shoes scuff it there.
            float mud = 1. - smoothstep(.02, .46, local.y + .30 * (fine - .5) + .22 * (run - .5));
            base = mix(base, base * vec3(.60, .50, .39), mud * .72 * (1. - .7 * abs(up.y)));
            if (form > 1.5) {
                // Vermilion: everyone who has prayed here has wiped a finger off on it, most of them beside the opening.
                float often = exp(-pow(length(vec2(local.x * 1.05, (local.y - 1.28) * .9)) / .60, 6.));
                often = max(often, .55 * exp(-pow((local.y - .92) / .16, 2.)));
                often *= smoothstep(.46, .70, texture(grain, vec2(local.x + local.z, local.y) * .021 + .6 + own).b);
                // A fingertip is put on and drawn down: the powder stays on what stands out of the lime, and thins below.
                vec2 on = vec2(local.x + local.z * 1.7, local.y), at = on / vec2(.044, .062) + floor(own * 97.);
                float tooth = texture(grain, on * 1.3).r * .6 + texture(grain, on * vec2(5.1, 2.3)).g * .4 - .5;
                float red = 0.;
                for (int i = 0; i < 2; i++) {
                    vec2 q = at * (i == 0 ? 1. : .73) + float(i) * vec2(.37, .61), id = floor(q);
                    q = fract(q) - .5 - .5 * (vec2(hash(id + 3.1), hash(id + 7.7)) - .5) - vec2(0., .10);
                    q.x += q.y * 1.1 * (hash(id + 2.3) - .5);
                    float drawn = max(-q.y, 0.) * (.75 - .60 * hash(id + 1.9));
                    float dab = 1. - smoothstep(.09, .22, length(vec2(q.x * 1.3, q.y > 0. ? q.y * 1.1 : q.y + drawn)) + .34 * tooth);
                    red = max(red, dab * step(1. - often * .62, hash(id + 11.3)) * (.35 + .60 * hash(id + 5.3)) * (1. - 1.6 * max(-q.y, 0.)));
                }
                red = max(red, .42 * often * smoothstep(.30, .75, texture(grain, vec2(local.x + local.z, local.y * .5) * .11 + own).g));
                base = mix(base, vec3(.40, .048, .026) * mix(.6, 1.2, fine), red * .85);
            } else if (form > .5) {
                // The hands of everyone who goes by, along the ledge and beside the wheels.
                float along_ = local.x / BAY, off = (fract(along_) - .5) * BAY;
                float lamp = hash(vec2(floor(along_), floor(dot(turned[2].xz, vec2(17.3, 41.9)))));
                float hands = exp(-pow((local.y - .84) / .13, 2.)) + .75 * exp(-pow((local.y - 1.30) / .24, 2.));
                hands *= smoothstep(.30, .66, texture(grain, vec2(world.x + world.z, local.y * .6) * .043).g);
                base = mix(base, base * vec3(.74, .63, .49), min(hands, 1.) * .55);
                // The smoke of the lamp in each niche goes up the wall over it.
                float lean = off + .05 * (fine - .5) * local.y - .05 * (lamp - .5);
                float plume = 1. - smoothstep(.015, .055 + .22 * max(local.y - 1.18, 0.), abs(lean));
                plume *= smoothstep(1.20, 1.27, local.y) * (1. - smoothstep(1.32, 1.50 + .45 * lamp, local.y + .12 * (run - .5)));
                base *= mix(vec3(1.), vec3(.20, .165, .14), plume * (.35 + .6 * lamp));
            }
            // What keeps the sky off a wall here is a frame or a ledge a hand deep: its shade is slight.
            open = mix(open, 1., .5);
        }
        rough = .93;
        bounce = .62;
    } else if (kind == 2.) { // The terraces: clay tiles, lime washed off the wall behind them
        vec2 q = local.xz / vec2(.30, .30);
        q.x += .5 * mod(floor(q.y), 2.);
        vec2 id = floor(q), c = abs(fract(q) - .5);
        float aa = max(fwidth(q.x), fwidth(q.y));
        float joint = smoothstep(.465 - aa * .5, .485 + aa * .5, max(c.x, c.y)) * (1. - smoothstep(.25, .7, aa));
        base *= .74 + .42 * hash(id) * (1. - smoothstep(.3, .8, aa)) + .16 * smoothstep(.3, .8, aa);
        vec3 n = texture(grain, local.xz * .0113).rgb;
        base = mix(base, vec3(.30, .27, .23), joint * .55);
        base = mix(base, vec3(.36, .31, .26), smoothstep(.45, .75, n.g) * .45);
        // It runs further out here than there, and its edge is as ragged as the tiles are uneven.
        float along_ = texture(grain, vec2(UV.x * .0032, .3)).g * .6 + texture(grain, vec2(UV.x * .011, .7)).r * .4;
        float reach = .7 + 3.6 * smoothstep(.36, .74, along_);
        float ragged = (texture(grain, local.xz * .0083).r - .5) * 1.5 + (texture(grain, local.xz * .031).g - .5) * .8 + (texture(grain, local.xz * .13).b - .5) * .3;
        float splash = (1. - smoothstep(reach * .2, reach, UV.y + ragged)) * (.62 + .5 * n.r);
        splash = max(splash, smoothstep(.62, .95, texture(grain, local.xz * .047).r * .7 + texture(grain, local.xz * .31).g * .3) * .45);
        base = mix(base, vec3(.72, .71, .66), clamp(splash, 0., 1.) * .86 * (1. - .5 * joint));
        slope = (texture(relief, local.xz * .31).rg - .5) * .8;
        rough = .88;
    } else if (kind == 3.) { // Stone
        vec3 n = texture(grain, UV * .033 + form * .2).rgb;
        float grit = texture(grain, UV * .61).r;
        // The tooth of the chisel and the grains of the stone, for whoever leans on a sill.
        vec3 fine = texture(grain, UV * 2.7).rgb;
        base *= (.66 + .46 * n.g + .22 * grit) * (.78 + .26 * fine.g + .20 * fine.b);
        slope = (texture(relief, UV * .6).rg - .5) * .9 + (texture(relief, UV * 2.3).rg - .5) * .7;
        rough = .84 + .12 * (fine.b - .5);
    } else if (kind == 4.) { // The frieze of cut twigs
        float aa = fwidth(UV.x) * 40.;
        float dots = hash(floor(UV * vec2(40., 40.) + hash(floor(UV.yy * 40.)) * 3.));
        base *= mix(.95, .62 + .7 * dots, 1. - smoothstep(.4, 1.2, aa));
        rough = 1.;
    } else if (kind == 5.) { // Painted wood and iron
        vec3 n = texture(grain, UV * vec2(.1, .0078)).rgb;
        float grit = texture(grain, UV * .39).r;
        base *= .72 + .34 * n.g + .16 * grit;
        rough = form + .12 * (n.r - .5);
        shine = .4;
    } else { // Window panes, some lit after dark
        float lit = step(form, .62) * dusk;
        glow = tint * lit * (1.6 + .5 * wide.g);
        base = mix(vec3(.05, .045, .04), tint * .4, .2 + .5 * lit);
        rough = .22;
        shine = .5;
    }
    // Under a ledge the light only grazes: there each grain would be a spark.
    slope *= mix(.2, 1., smoothstep(-.8, -.15, up.y));
    vec3 wall = normalize(up - along * slope.x - rise * slope.y);
    wall = normalize(turned * wall);
    if ((kind == 2. || kind == 3.) && wall.y > .8 && damp > 0. && city_weather.x > .01 && far < 12.) {
        vec2 rings = city_ripples(world.xz) * smoothstep(.8, .99, wall.y) * damp * (1. - smoothstep(7., 12., far));
        wall = normalize(wall + vec3(rings.x, 0., rings.y));
    }
    NORMAL = (VIEW_MATRIX * vec4(wall, 0.)).xyz;
    // White walls hand each other light, so a corner of lime is warm, never black.
    vec3 shade = mix(vec3(bounce, bounce * .93, bounce * .82), vec3(1.), open);
    ALBEDO = base * shade * mix(1., kind < 1.5 ? .87 : .78, damp * (1. - metal));
    AO = mix(.34, 1., open);
    AO_LIGHT_AFFECT = .25;
    ROUGHNESS = rough * (1. - damp * (kind < 1.5 ? .22 : .33));
    METALLIC = metal;
    SPECULAR = (shine + .055 * damp) * mix(.3, 1., open);
    EMISSION = glow + thrown_back(ALBEDO, 0., wall, vec3(0., -1., 0.)) * mix(.45, 1., open);
}
