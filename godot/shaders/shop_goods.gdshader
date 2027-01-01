shader_type spatial;
render_mode diffuse_burley;
#include "res://shaders/shop_goods.gdshaderinc"
#include "res://shaders/interior_surface.gdshaderinc"

uniform sampler2D prints : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D walls : source_color, filter_linear_mipmap_anisotropic, repeat_disable;

varying vec3 local;
varying flat vec4 own;
varying flat vec2 kind;
varying flat vec3 dye;

#include "res://shaders/shop_edge.gdshaderinc"

void vertex() {
    shop_fade = front_fade(MAIN_CAM_INV_VIEW_MATRIX[3].xyz);
    local = VERTEX;
    own = INSTANCE_CUSTOM;
    kind = UV2;
    dye = mod(floor(vec3(own.z, own.z / 256., own.z / 65536.)), 256.) / 255.;
}

vec3 raised(vec3 n, vec3 v, float h) {
    vec3 dx = dFdx(v), dy = dFdy(v);
    vec3 a = cross(dy, n), b = cross(n, dx);
    float det = dot(dx, a);
    return normalize(abs(det) * n - sign(det) * (dFdx(h) * a + dFdy(h) * b));
}

void fragment() {
    if (beyond_front(FRAGCOORD.xy)) discard;
    // The mesh keeps these numbers in 16 bits, so they come back a hair off.
    int stuff = int(kind.x + .1);
    bool dyed = fract(kind.x + .1) > .3;
    float number = max(0., -kind.y);
    vec3 c = COLOR.rgb;
    float open = COLOR.a;
    vec3 seed = vec3(own.w * 91.7, own.w * 37.1, own.w * 63.3);
    vec3 p = local + seed;
    float px = max(length(dFdx(local)), length(dFdy(local)));
    float rough = .5, metal = 0., gloss = .5, h = 0., sheen = 0.;
    bool printed = kind.y > .5;
    if (printed) {
        int family = int(kind.y - .5);
        vec4 ink = print_at(prints, walls, family, int(own.x + .5), UV);
        // A cloth print is its dye's lightness, then where pale and gold threads show.
        if (family == PRINT_CLOTH) {
            vec3 ground = (dyed ? dye : c) * ink.r * 2.;
            c = mix(mix(ground, vec3(.93, .89, .79), ink.g), vec3(.79, .6, .24), ink.b);
        } else if (family >= PRINT_CELL.length() + WALL_CELL.length()) {
            // The card stock is dyed. Its printed faces already carry their full ink colour.
            c = ink.rgb;
        } else c = dyed ? ink.rgb * dye : ink.rgb;
    } else if (dyed) c *= dye;
    c = pow(max(c, vec3(.0005)), vec3(2.2));
    // The cloth print repeats every 20 cm (goods/textiles.py and wear.py).
    // Leave labels, artwork and the UV used to read their ink untouched.
    bool cloth_print = printed && int(kind.y - .5) == PRINT_CLOTH;
    bool fabric = (!printed || cloth_print) && (stuff == CLOTH || stuff == NYLON ||
        stuff == LEATHER || stuff == KNIT || stuff == JUTE);
    vec2 metres = UV * (cloth_print ? .20 : 1.);
    if (stuff == CLOTH && number > 0.) metres *= number / 700.;
    // Nothing leaves a factory or a hand all one colour.
    float drift = value(p * 23.) - .5, fine = value(p * 160.) - .5;
    if (stuff == PLASTIC) {
        rough = number > 0. ? number : .32;
        c *= 1. + .06 * drift;
    } else if (stuff == PAPER) {
        rough = printed ? .52 : .82;
        float fibre = value(p * vec3(420., 90., 420.)) - .5;
        c *= 1. + .06 * drift + .07 * fibre * smoothstep(.004, .0008, px);
        h = fibre * .00004;
    } else if (stuff == FILM) {
        // Crimped, crinkled wrapping that throws small bright folds.
        float a = value(p * vec3(70., 42., 70.)), b = value(p * vec3(150., 200., 150.) + 9.);
        h = (abs(a - .5) * .0042 + abs(b - .5) * .0011) * smoothstep(.006, .001, px);
        rough = .2 + .1 * b;
        gloss = .62;
    } else if (stuff == ENAMEL) {
        rough = .3 + .1 * value(p * 60.);
        float chip = smoothstep(.8, .83, value(p * 140.) * .55 + value(p * 31.) * .5) * smoothstep(.75, .4, open) * step(.002, .003);
        c = mix(c * (1. + .08 * drift), vec3(.05, .04, .035), chip * .7);
    } else if (stuff == STEEL || stuff == CHROME) {
        metal = 1.;
        float brushed = value(vec3(length(local.xz) * 900., local.y * 1400., 3.)) - .5;
        rough = stuff == CHROME ? .07 : .23 + .12 * value(p * 34.) + .07 * brushed;
        c = mix(c, vec3(dot(c, vec3(.33))), .25) * (1. + .1 * drift);
        h = stuff == CHROME ? 0. : brushed * .000012 * smoothstep(.003, .0006, px);
    } else if (stuff == BRASS) {
        metal = 1.;
        // Beaten by hand: shallow facets that each catch the light their own way.
        vec2 beat = cells(p * (number > 0. ? 1. / number : 90.));
        h = number > 0. ? beat.x * beat.x * number * .055 * smoothstep(number * .7, number * .15, px) : 0.;
        float tarnish = smoothstep(.95, .45, open) * .7 + .28 * smoothstep(.45, .8, value(p * 14.));
        c = mix(c, c * vec3(.42, .3, .2), clamp(tarnish, 0., 1.));
        rough = .17 + .22 * tarnish + .08 * value(p * 80.);
    } else if (stuff == CLOTH) {
        c *= 1. + .09 * drift + .07 * fine;
        rough = .93;
        sheen = .35;
        gloss = .2;
    } else if (stuff == NYLON) {
        // Ripstop reinforcement is part of the nylon scan.
        float crease = abs(value(p * vec3(60., 95., 60.)) - .5) + .5 * abs(value(p * 190.) - .5);
        h = crease * .0011 * (1. - smoothstep(.001, .005, px));
        c *= 1. + .06 * drift;
        rough = .42 + .1 * value(p * 40.);
        sheen = .25;
    } else if (stuff == LEATHER) {
        h = value(p * 75.) * .0006;
        c *= .9 + .2 * value(p * 19.);
        rough = .55 - .12 * open;
    } else if (stuff == RUBBER) {
        rough = .74;
        c *= 1. + .12 * drift;
        gloss = .35;
    } else if (stuff == GLAZE) {
        rough = .1 + .05 * value(p * 45.);
        c *= 1. + .05 * drift;
        gloss = .55;
    } else if (stuff == WOOD) {
        vec2 g = number > 1.5 ? UV.yx : UV;
        float ring = value(vec3(g.x * 95. + seed.x, g.y * 5., seed.y)), pore = value(vec3(g.x * 900., g.y * 34., 2.));
        float grain = interior_timber(g + fract(seed.xy));
        float near = 1. - smoothstep(.0004, .0025, px);
        c *= .78 + .38 * ring + .16 * (pore - .5) * near + grain;
        h = pore * .00008 * near + .0005 * grain;
        rough = .5 + .15 * pore - .12 * grain;
    } else if (stuff == FOOD) {
        // Crumb or dough. The number says how moist it is.
        float crumb = value(p * 260.) * .6 + value(p * 620.) * .4;
        h = crumb * .0007 * (1.1 - number) * smoothstep(.0025, .0004, px);
        c *= .9 + .2 * value(p * 48.) + .16 * (crumb - .5) * (1.2 - number);
        rough = mix(.85, .2, number);
        sheen = .12;
    } else if (stuff == GRAIN) {
        // Each grain is a cell: rounded, a little lighter or darker than the next.
        vec2 g = cells(p / max(number, .0006) * vec3(1., 1.35, 1.));
        float near = smoothstep(number * .95, number * .3, px);
        c *= mix(1., (.62 + .62 * g.y) * mix(1.12, .42, smoothstep(.25, .75, g.x)), near) * (.93 + .14 * value(p * 30.));
        h = -g.x * g.x * number * .8 * near;
        rough = .62;
    } else if (stuff == LIQUID) {
        rough = .05;
        gloss = .6;
    } else if (stuff == SCREEN) {
        rough = .07;
        EMISSION = c * .85 * supply;
        c *= .1;
    } else if (stuff == KNIT) {
        float t = number > 0. ? number : 260.;
        vec2 w = UV * t;
        float stitch = abs(sin(w.x * 3.1416 + .8 * sin(w.y * 3.1416)));
        float near = 1. - smoothstep(.4 / t, 1.6 / t, px);
        h = stitch * .5 / t * near;
        c *= mix(1., .68 + .42 * stitch, near) * (1. + .1 * fine);
        rough = .96;
        sheen = .5;
        gloss = .15;
    } else if (stuff == JUTE) {
        vec2 w = UV * 330.;
        float weave = sin(w.x * 3.1416) * sin(w.y * 3.1416);
        float slub = value(vec3(w * vec2(.09, 1.), 1.)) + value(vec3(w * vec2(1., .09), 4.)) - 1.;
        float near = 1. - smoothstep(.0009, .004, px);
        c *= 1. + (.3 * weave + .3 * slub) * near + .16 * drift;
        h = (weave * .0004 + slub * .0003) * near;
        rough = .95;
        gloss = .15;
    } else if (stuff == MEAT) {
        float fat = smoothstep(.55, .9, value(p * vec3(60., 190., 90.) + 2.4 * value(p * 45.)));
        c = mix(c * (.8 + .4 * value(p * 130.)), vec3(.62, .47, .38), fat * number);
        h = value(p * vec3(150., 380., 200.)) * .0007 * smoothstep(.003, .0005, px);
        rough = .24 + .2 * fat;
        gloss = .6;
    } else if (stuff == FOIL) {
        metal = 1.;
        float a = value(p * vec3(110., 80., 110.));
        h = abs(a - .5) * .004 * smoothstep(.005, .001, px);
        rough = .24;
    }
    if (fabric) {
        int layer = stuff == NYLON ? 0 : (stuff == LEATHER ? 3 : (stuff == CLOTH ? 1 : 2));
        vec3 yarn = scanned_fabric(metres + fract(seed.xy), layer);
        float depth = stuff == JUTE ? 1.25 : (stuff == NYLON ? .48 : .82);
        c *= 1. + yarn.z * (cloth_print ? .29 : .52);
        rough = clamp(rough - .085*yarn.z, .12, .99);
        NORMAL = interior_normal(NORMAL, VERTEX, metres, yarn.xy*depth, h);
    } else if (h != 0.) NORMAL = raised(NORMAL, VERTEX, h);
    // Dust settles where nobody wipes.
    float up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).y;
    c = mix(c, vec3(.27, .24, .2), (.05 + .1 * fract(own.w * 7.7)) * smoothstep(.35, .95, up) * (.6 + .4 * value(p * 90.)) * (1. - metal * .4));
    float shade = own.y * mix(.3, 1., open);
    ALBEDO = c * (metal > .5 ? mix(.55, 1., open) * own.y : shade);
    AO = shade;
    AO_LIGHT_AFFECT = .55;
    ROUGHNESS = rough;
    METALLIC = metal;
    SPECULAR = gloss;
    if (sheen > 0.) {
        RIM = sheen;
        RIM_TINT = .7;
    }
    vec3 away = (INV_VIEW_MATRIX * vec4(reflect(-VIEW, NORMAL), 0.)).xyz;
    float s = sin(room_yaw), k = cos(room_yaw);
    away = vec3(k * away.x - s * away.z, away.y, s * away.x + k * away.z);
    RADIANCE = vec4(room_seen(away, rough) * mix(.25, 1., open) * own.y, 1.);
}
