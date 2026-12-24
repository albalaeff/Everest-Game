shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The stupa's lime, paving, stone and paint (tools/boudha/shape.py). COLOR is the tint and how open to the sky the
// piece is, UV metres along and up, UV2 the kind of surface and a number of its own.
uniform sampler2D relief : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D stains : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform float dusk = 0.0;
uniform float rain = 0.0;
varying vec3 local;
varying vec3 facing;
varying vec3 world;
varying flat float kind;
varying float form;

void vertex() {
    local = VERTEX;
    facing = NORMAL;
    world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
    kind = round(UV2.x);
    form = UV2.y;
}

float hash(vec2 p) {
    vec3 h = fract(p.xyx * vec3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return fract((h.x + h.y) * h.z);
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
        slope = (r.rg - .5) * 1.5 + (low.rg - .5) * (kind == 1. ? 2.2 : 1.1);
        float tone = r.b * .65 + low.b * .35;
        base *= mix(.60, 1.0, tone);
        // Soot and moss come down with the rain, from every ledge.
        float run = texture(grain, vec2(uv.x * .037, uv.y * .0037 + wide.r * .02)).g;
        float fine = texture(grain, vec2(uv.x * .13, uv.y * .009)).r;
        if (kind == 1.) {
            vec3 mark = texture(stains, vec2(UV.x, 1. - UV.y)).rgb;
            float gold = mark.r * (.72 + .5 * (fine - .5));
            base = mix(base, base * vec3(.60, .62, .52), clamp(mark.g * .62, 0., 1.));
            base = mix(base, vec3(.83, .83, .78), mark.b * .40);
            base = mix(base, vec3(.74, .40, .075) * mix(.75, 1.1, tone), clamp(gold * .92, 0., .9));
        } else {
            float wet = smoothstep(.50, .78, run * .7 + fine * .3) * .40;
            base = mix(base, base * vec3(.56, .55, .47), wet * (1. - .5 * abs(up.y)));
            base = mix(base, base * vec3(.62, .57, .46), smoothstep(.62, .25, open) * .5);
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
        base *= .66 + .46 * n.g + .22 * grit;
        slope = (texture(relief, UV * .6).rg - .5) * .9;
        rough = .84;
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
    vec3 wall = normalize(up - along * slope.x - rise * slope.y);
    NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(wall, 0.)).xyz);
    // White walls hand each other light, so a corner of lime is warm, never black.
    vec3 shade = mix(vec3(bounce, bounce * .93, bounce * .82), vec3(1.), open);
    ALBEDO = base * shade * mix(1., .74, rain * (1. - metal));
    AO = mix(.34, 1., open);
    AO_LIGHT_AFFECT = .25;
    ROUGHNESS = mix(rough, rough * .55, rain * clamp(up.y, 0., 1.));
    METALLIC = metal;
    SPECULAR = shine * mix(.3, 1., open);
    EMISSION = glow;
}
