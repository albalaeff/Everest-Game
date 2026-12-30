shader_type spatial;
render_mode cull_disabled, diffuse_burley;
#include "res://shaders/shop_edge.gdshaderinc"

// Asan's houses, temples, stalls and goods (src/Kathmandu/Asan/Craft.cs). COLOR is the tint and
// how open to the sky the piece is. UV is in metres. UV2 is the surface type and its pattern.
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform sampler2D brick : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D plaster : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D shutter : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D slate : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D signs : source_color, filter_linear_mipmap_anisotropic;
uniform float dusk = 0.0;
uniform float rain = 0.0;
varying vec3 world;
varying flat float kind;
varying flat float form;

float hash(vec2 p) {
    vec3 h = fract(p.xyx * vec3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return fract((h.x + h.y) * h.z);
}

// Distance to the nearest line of a grid turned by 45 degrees.
float lattice(vec2 p, float pitch) {
    vec2 q = vec2(p.x + p.y, p.y - p.x) / pitch;
    vec2 d = abs(fract(q) - .5);
    return min(d.x, d.y);
}

void vertex() {
    shop_fade = front_fade(MAIN_CAM_INV_VIEW_MATRIX[3].xyz);
    world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
    kind = round(UV2.x);
    form = round(UV2.y);
    // Hanging cloth stirs a little in the lane's draught.
    if (kind == 7. && form >= 20.) {
        float t = TIME * 1.3 + world.x * .9 + world.z * 1.3;
        VERTEX += NORMAL * .018 * (sin(t) + .5 * sin(t * 2.3 + 1.)) * clamp(UV.y, 0., 1.);
    }
}

void fragment() {
    // This material also draws loose fruit in the streamed shop windows.
    if (beyond_front(FRAGCOORD.xy)) discard;
    vec3 tint = pow(COLOR.rgb, vec3(2.2));
    // Soffits and undersides see little of the lane's strip of sky.
    float open = COLOR.a * mix(.6, 1., smoothstep(-.8, .4, (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).y));
    vec2 uv = UV;
    float far = length(VERTEX);
    float aa = max(fwidth(uv.x), fwidth(uv.y));
    vec3 wide = texture(grain, vec2(world.x + world.z, world.y) * .021).rgb;
    vec3 mid = texture(grain, uv * .19 + wide.xy * .1).rgb;
    float grit = texture(grain, uv * 1.7).r;
    vec3 base = tint;
    float rough = .84;
    float metal = 0.;
    float relief = 0.;
    float shine = .4;
    vec3 glow = vec3(0.);
    float dirt = 1.;
    if (kind == 0.) { // Timber, along v
        float run = texture(grain, uv * vec2(1.1, .043)).g;
        float fine = texture(grain, uv * vec2(3.9, .12)).r;
        base *= .55 + .55 * run + .3 * fine;
        relief = .003 * fine + .002 * run;
        rough = .7;
        if (form == 1. || form == 5.) { // Lattice screens, dark behind
            float d = lattice(uv, form == 1. ? .085 : .15);
            float open_work = smoothstep(.13, .24, d) * (1. - smoothstep(.02, .09, aa));
            base = mix(base, vec3(.007, .006, .005), open_work);
            relief = .008 * (1. - open_work);
            base *= mix(1., .45, smoothstep(.02, .09, aa));
        } else if (form == 2.) { // Carved band: petals and beads
            vec2 q = uv / vec2(.11, .16);
            vec2 c = vec2(fract(q.x) - .5, fract(q.y) - .5);
            float petal = 1. - smoothstep(.2, .47, length(c * vec2(1., .82 + .4 * c.y)));
            float vein = smoothstep(.04, .0, abs(c.x)) * petal;
            float bead = 1. - smoothstep(.12, .2, length(vec2(fract(q.x * 2.) - .5, (c.y - .42) * 3.)));
            float cut = clamp(petal - .5 * vein + bead, 0., 1.);
            relief = .014 * cut;
            base *= mix(1., .4 + .9 * cut, 1. - smoothstep(.02, .08, aa));
        } else if (form == 3.) { // Planks
            float edge = abs(fract(uv.x / .17) - .5);
            base *= (.78 + .4 * hash(vec2(floor(uv.x / .17), 3.))) * (1. - .75 * smoothstep(.46, .49, edge));
        }
    } else if (kind == 1.) { // Dachi brick, tint shifts each house
        vec3 b = texture(brick, vec2(uv.x, uv.y) / 1.72).rgb;
        base = b * (.35 + tint * 1.9);
        float fired = smoothstep(.048, .175, b.r - b.g);
        relief = .0035 * fired + .003 * b.r;
        base *= .72 + .45 * wide.g + .16 * mid.r;
        rough = .92 - .08 * fired + .22 * (.32 - b.r);
    } else if (kind == 2.) { // Lime or cement plaster, stained under every ledge
        vec3 lime = texture(plaster, uv / 3.4).rgb;
        base *= .5 + .95 * lime.g;
        float run = texture(grain, uv * vec2(.23, .012)).r;
        float stain = smoothstep(.5, .86, run * .62 + wide.r * .42) * (1. - smoothstep(.0, 2.4, uv.y) * .6);
        base = mix(base, base * vec3(.33, .3, .27), stain * .8);
        float flake = smoothstep(.70, .74, wide.b * .5 + mid.g * .5);
        base = mix(base, texture(brick, uv / 1.72).rgb * .62, flake * .85);
        relief = .006 * lime.g - .006 * flake;
        rough = .92 - .18 * (lime.g - .38) - .06 * flake;
    } else if (kind == 3.) { // Stone
        vec3 s = texture(slate, uv / 2.1).rgb;
        base *= .45 + 1.3 * s;
        base *= .8 + .4 * mid.g;
        relief = .01 * s.g;
        rough = .8;
        if (form > 0.) {
            vec2 size = vec2(.62, .27);
            vec2 q = uv / size;
            q.x += mod(floor(q.y), 2.) * .5;
            vec2 d = (.5 - abs(fract(q) - .5)) * size;
            float joint = 1. - smoothstep(.004, .012 + aa, min(d.x, d.y));
            base *= (.8 + .4 * hash(floor(q))) * (1. - .7 * joint);
            relief -= .01 * joint;
        }
    } else if (kind == 4.) { // Small overlapping jhingati tiles, v down the slope
        vec2 size = vec2(.105, .15);
        vec2 q = uv / size;
        q.x += mod(floor(q.y), 2.) * .5;
        vec2 f = fract(q);
        float id = hash(floor(q));
        float near = 1. - smoothstep(.03, .12, aa);
        float lap = f.y;
        float gap = smoothstep(.40, .49, abs(f.x - .5));
        base *= mix(.8, (.62 + .62 * id) * (.45 + .62 * smoothstep(0., .3, lap)) * (1. - .6 * gap), near);
        relief = near * (.017 * lap - .012 * gap);
        float moss = smoothstep(.42, .74, wide.r * .55 + mid.b * .45);
        base = mix(base, vec3(.055, .062, .022) * (.6 + grit), moss * .72);
        rough = .9;
    } else if (kind == 5.) { // Brass, copper, steel by tint
        float dull = smoothstep(.35, .8, mid.r * .6 + wide.g * .4);
        base *= .8 + .35 * mid.g;
        if (form == 1.) relief = .002 * texture(grain, uv * 2.3).g; // Hammered
        if (form == 2.) { // Embossed gilt repousse
            vec2 c = fract(uv / .17) - .5;
            float boss = 1. - smoothstep(.1, .42, length(c));
            relief = .016 * boss;
            base *= .55 + .7 * boss;
        }
        metal = .92 - .35 * dull;
        rough = .26 + .3 * dull;
        base = mix(base, base * vec3(.5, .44, .38), dull * .55);
        shine = .6;
    } else if (kind == 6.) { // Seamed metal roof
        float d = abs(fract(uv.x / .24) - .5);
        float seam = 1. - smoothstep(.05, .13, d);
        relief = .02 * seam;
        float lap = smoothstep(.96, 1., fract(uv.y / 1.1));
        base *= (.7 + .4 * wide.g + .25 * mid.r) * (1. - .45 * lap) * (.86 + .34 * seam);
        base = mix(base, vec3(.045, .036, .028), .55 * smoothstep(.45, .8, wide.b * .6 + mid.b * .4));
        metal = .55;
        rough = .5;
    } else if (kind == 7.) { // Cloth
        float f = mod(form, 20.);
        float weave = .5 + .5 * sin(uv.x * 1900.) * sin(uv.y * 1900.);
        base *= .82 + .22 * mid.g + .08 * weave * (1. - smoothstep(.0004, .002, aa));
        vec3 pale = mix(tint, vec3(.84, .70, .42), .72);
        vec3 deep = tint * .28;
        float soft = clamp(1. - aa * 26., 0., 1.);
        if (f == 1.) { // Block print
            vec2 q = uv / .085;
            q.x += mod(floor(q.y), 2.) * .5;
            vec2 c = fract(q) - .5;
            float a = atan(c.y, c.x);
            float bud = 1. - smoothstep(.2, .25, length(c) * (1. + .3 * cos(5. * a)));
            base = mix(base, pale, bud * .8 * soft);
        } else if (f == 2.) { // Zari border at the hem and a sprinkle of gold
            float hem = step(uv.y, .115);
            vec2 c = fract(uv / vec2(.042, .057)) - .5;
            float key = step(abs(c.x) + abs(c.y), .36);
            base = mix(base, mix(vec3(.56, .33, .06), deep, key * soft), hem);
            vec2 d = fract(uv / .12) - .5;
            base = mix(base, vec3(.6, .38, .09), (1. - hem) * soft * (1. - smoothstep(.07, .1, length(d))));
            metal = .25 * hem;
            rough = .55;
        } else if (f == 3.) { // Dhaka weave
            vec2 q = uv / vec2(.06, .045);
            vec2 id = floor(q);
            float h = hash(vec2(id.x * .5, mod(id.y, 9.)));
            vec2 c = abs(fract(q) - .5);
            float step_form = step(c.x + c.y, .3 + .25 * h);
            vec3 other = h < .3 ? vec3(.02, .02, .03) : h < .6 ? vec3(.72, .66, .52) : vec3(.55, .17, .02);
            base = mix(base, other, step_form * soft * .85);
        } else if (f == 4.) { // Awning stripes
            base = mix(base, vec3(.72, .68, .58) * (.8 + .3 * mid.g), step(.5, fract(uv.x / .32)));
        } else if (f == 5.) { // Rainbow umbrella panels
            float s = floor(uv.x * 8.);
            vec3 c = .5 + .5 * cos(6.2832 * (s * .37 + vec3(0., .33, .67)));
            base = c * c * (.55 + .2 * mid.g);
        } else if (f == 6.) { // Checked shawl
            vec2 c = abs(fract(uv / .13) - .5);
            base = mix(base, deep, .6 * step(.36, c.x));
            base = mix(base, pale, .5 * step(.38, c.y));
        } else if (f == 7.) { // Tarpaulin: laminated, creased, sun-bleached
            base *= .8 + .5 * wide.r;
            rough = .42;
            relief = .012 * texture(grain, uv * .37).g;
        }
        relief += .0012 * weave;
        rough = max(rough, f == 7. ? .42 : .8);
        // Thin cloth lets some daylight through.
        glow = base * .10 * open * (1. - dusk);
    } else if (kind == 8.) { // Paint and plastic
        base *= .84 + .24 * mid.g;
        base = mix(base, vec3(.10, .075, .05), .35 * smoothstep(.6, .85, wide.g * .5 + grit * .5));
        rough = .48;
    } else if (kind == 9.) { // Woven sack
        vec2 q = uv / (form == 1. ? .006 : .009);
        float w = sin(q.x * 3.1416) * sin(q.y * 3.1416);
        float near = 1. - smoothstep(.002, .008, aa);
        base *= .78 + .3 * mid.g + .3 * w * near;
        relief = .002 * w * near;
        rough = form == 1. ? .55 : .95;
        if (form == 1.) base = mix(base, vec3(.05, .13, .4), .7 * step(abs(uv.y - .32), .05) * step(.3, hash(floor(uv * vec2(18., 12.)))));
    } else if (kind == 10.) { // Produce
        base *= .74 + .36 * mid.r + .24 * grit;
        if (form == 1.) { // Leaves: ribs and a pale stalk
            float rib = abs(fract(uv.x * 9.) - .5);
            base = mix(base, base * 1.7 + vec3(.03, .05, .01), .5 * smoothstep(.4, .5, rib));
            glow = base * .06 * open * (1. - dusk);
        }
        if (form == 2.) base = mix(base, vec3(.46, .45, .33), .55 * smoothstep(.45, .7, mid.b)); // Cauliflower
        rough = form == 3. ? .26 : .55;
        shine = form == 5. ? .32 : .2; // Little, or every rim would mirror the sky
        // Skins, seen from near. Beyond a few metres the painted colour carries them.
        float fine = 1. - smoothstep(.0008, .004, aa);
        if (form == 4.) { // Citrus: oil pits in a waxy rind
            vec2 q = uv * 620.;
            q.x += .5 * mod(floor(q.y), 2.);
            float pit = 1. - smoothstep(.12, .42, length(fract(q) - .5 + .25 * (hash(floor(q)) - .5)));
            base *= 1. - .16 * pit * fine;
            relief = -.00035 * pit * fine;
            rough = .38;
        } else if (form == 5.) { // Apples and bananas: a polished skin, flecked
            float fleck = step(.965, hash(floor(uv * 480.)));
            base = mix(base, base * .4 + vec3(.24, .2, .1), fleck * fine * .6);
            rough = .27;
        } else if (form == 6.) { // Onion: papery, veined from root to neck
            float vein = abs(fract(uv.x * 118. + .7 * mid.g) - .5);
            base *= mix(1., .68 + .5 * smoothstep(.03, .22, vein), fine);
            base += vec3(.05, .025, .02) * smoothstep(.55, .75, mid.b);
            rough = .34;
        } else if (form == 7.) { // Earthy skins: potato, ginger
            float soil = texture(grain, uv * 6.3).g;
            base *= mix(.95, .6 + .65 * soil, fine);
            base = mix(base, vec3(.07, .045, .024), .5 * smoothstep(.5, .72, mid.r));
            relief = .0009 * soil * fine;
            rough = .88;
        } else if (form == 8.) { // Roots and gourds: fine rings across
            float ring = texture(grain, uv * vec2(1.4, 24.)).r;
            base *= mix(1., .8 + .3 * ring, fine);
            rough = .46;
        } else if (form == 9.) { // Leaves and petals: a midrib and veins off it, light through them
            float side_vein = abs(fract((uv.y + abs(fract(uv.x * 20.) - .5) * .03) * 95.) - .5);
            base *= mix(1., .84 + .3 * smoothstep(.02, .2, side_vein), fine);
            rough = .5;
            glow = base * .09 * open * (1. - dusk);
        }
    } else if (kind == 11.) { // Glass
        vec3 ray = reflect(-VIEW, NORMAL);
        float up = (INV_VIEW_MATRIX * vec4(ray, 0.)).y;
        base = tint * .5 + vec3(.05, .07, .09) * smoothstep(-.1, .8, up);
        rough = .12;
        glow = vec3(1., .55, .22) * dusk * .5 * step(.5, hash(floor(world.xz * .4) + floor(world.y * .4)));
    } else if (kind == 12.) { // Rolled steel shutter
        vec2 roll = uv / vec2(2.1, 32. * .085);
        vec3 enamel = texture(shutter, roll).rgb;
        float rib = -cos(roll.y * 32. * TAU) * (1. - smoothstep(.02, .06, aa));
        base = (tint * 1.9 + .1) * enamel;
        relief = .0038 * rib + .002 * enamel.g;
        rough = .54 - .24 * (enamel.g - .3) - .055 * rib;
    } else if (kind == 13.) { // Painted boards and price cards
        base = texture(signs, UV).rgb * tint;
        base *= .82 + .3 * wide.g;
        rough = .55;
        glow = base * dusk * .5;
        dirt = .4;
    } else if (kind == 14.) { // Lamp, flame or bulb
        glow = tint * (form == 1. ? 3.4 + .8 * sin(TIME * 11. + world.x * 40.) : .35 + 3. * dusk);
        rough = .5;
    } else if (kind == 15.) { // Slatted plastic crate
        vec2 c = abs(fract(uv / vec2(.062, .05)) - .5);
        float hole = step(c.x, .33) * step(c.y, .28) * (1. - smoothstep(.015, .04, aa));
        base = mix(base * (.8 + .3 * mid.g), base * .1, hole);
        rough = .45;
    } else if (kind == 16.) { // Card and paper
        base *= .85 + .2 * mid.g;
        if (form == 2.) { // Handbills: a headline, a faded picture, lines of small print, torn corners
            vec2 q = uv * vec2(1., 1.);
            float id = hash(floor(world.xz * 3.) + floor(world.y * 2.));
            float lines = step(.45, fract(q.y * 46.)) * step(hash(vec2(floor(q.y * 46.), floor(q.x * 60.))), .75);
            vec3 ink = mix(vec3(.35, .03, .03), vec3(.03, .06, .2), step(.5, id));
            float head = step(fract(q.y * 1.9 + id), .16), picture = step(.55, fract(q.y * 1.9 + id));
            base = mix(base, ink, head * step(.3, hash(floor(q * vec2(38., 24.)))));
            base = mix(base, mix(ink, vec3(.5, .34, .2), wide.r) * (.5 + mid.g), picture * .7);
            base = mix(base, base * .35, (1. - head) * (1. - picture) * lines * (1. - smoothstep(.004, .02, aa)));
            base *= .6 + .6 * wide.g;
        }
        if (form == 1.) { // Stacked packets
            vec2 q = floor(uv / vec2(.12, .16));
            vec2 c = abs(fract(uv / vec2(.12, .16)) - .5);
            vec3 hue = .5 + .5 * cos(6.2832 * (hash(q) + vec3(0., .33, .67)));
            base = mix(hue * hue * .6, vec3(.7), step(abs(c.y - .1), .07) * .7) * (.25 + .75 * smoothstep(.49, .45, max(c.x, c.y)));
            rough = .4;
        }
    } else if (kind == 17.) { // Heaped grain, seeds, powder
        float size = form == 0. ? 90. : form == 1. ? 170. : 420.;
        vec2 q = world.xz * size + world.y * 60.;
        q.x += .5 * mod(floor(q.y), 2.);
        vec2 id = floor(q);
        vec2 c = fract(q) - .5;
        float near = 1. - smoothstep(.35, 1.1, fwidth(q.x) + fwidth(q.y));
        base *= mix(.92, .55 + .65 * hash(id) - .5 * smoothstep(.25, .5, length(c)), near);
        relief = form == 2. ? .0 : .004 * near * (1. - length(c));
        rough = .8;
    }
    vec3 dx = dFdx(VERTEX);
    vec3 dy = dFdy(VERTEX);
    vec3 r1 = cross(dy, NORMAL);
    vec3 r2 = cross(NORMAL, dx);
    float det = dot(dx, r1);
    vec3 slope = (dFdx(relief) * r1 + dFdy(relief) * r2) * sign(det) / max(.0000001, abs(det));
    slope *= 1. - smoothstep(9., 34., far);
    NORMAL = normalize(NORMAL - clamp(slope, vec3(-.5), vec3(.5)));
    // Soot and splashed mud, thickest where nobody sweeps.
    base *= mix(1., .7 + .34 * wide.r + .1 * grit, dirt);
    ALBEDO = base * mix(.16, 1., open);
    AO = mix(.25, 1., open);
    AO_LIGHT_AFFECT = .35;
    ROUGHNESS = rough;
    METALLIC = metal;
    SPECULAR = shine * mix(.3, 1., open);
    EMISSION = glow;
}
