shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D noise_tex : repeat_enable, filter_linear_mipmap;
varying vec3 world;
uniform float storm;

// The birds on it (src/Kathmandu/Birds/Ripples.cs). Rings: x, z, seconds since the water was struck, how hard.
// Bodies: x, height over the water, z, size. Heads the same. Wakes: the way it goes in x and z, and its speed.
const int RINGS = 20, SWIMMERS = 4;
uniform vec4 stirred = vec4(1., 1., -1., -1.);
uniform vec4 rings[RINGS];
uniform vec4 bodies[SWIMMERS];
uniform vec4 heads[SWIMMERS];
uniform vec4 wakes[SWIMMERS];

// How they tilt the surface.
vec2 stir(vec2 p) {
    vec2 tilt = vec2(0.);
    for (int i = 0; i < RINGS; i++) {
        float age = rings[i].z;
        if (age <= 0.) continue;
        vec2 off = p - rings[i].xy;
        float r = length(off), front = r - .04 - .40 * age, wide = .05 + .05 * age;
        tilt += off / max(r, .01) * rings[i].w * .30 * exp(-front * front / (wide * wide) - age * 1.1) * sin(front * TAU / (.075 + .03 * age));
    }
    for (int i = 0; i < SWIMMERS; i++) {
        float v = wakes[i].z;
        if (bodies[i].w <= 0. || bodies[i].y > .2) continue;
        vec2 way = wakes[i].xy, q = p - bodies[i].xz, aside = vec2(way.y, -way.x);
        float back = -dot(q, way), side = dot(q, aside), s = abs(side);
        // Small rings round one that lies still and breathes.
        float r = length(vec2(back * .55, side)), calm = exp(-r * 6.) * smoothstep(.05, .10, r);
        tilt += normalize(q + 1e-4) * .06 * calm * sin(r * TAU / .055 - TIME * 5.);
        if (v < .06 || back < -.35 || back > 3.6) continue;
        // Two arms of short waves that run off to the sides, and longer ones across between them.
        float tail = max(back + .16, 0.), arm = s - .075 - .33 * tail, wide = .045 + .055 * tail, strong = min(v * 2., 1.2);
        float fade = smoothstep(-.32, -.02, back) * exp(-.8 * tail);
        float ridge = exp(-arm * arm / (wide * wide)) * cos((s * .58 + back * .82) * TAU / (.085 + .10 * v));
        tilt += (aside * sign(side) * .6 - way * .8) * ridge * fade * strong * .26;
        float between = smoothstep(.02, -.10, arm) * smoothstep(.12, .3, back);
        tilt -= way * between * fade * strong * .10 * cos(back * TAU / max(.10, .60 * v * v));
    }
    return tilt;
}

// How much of a ball, squashed and turned, a ray from the water meets.
float meets(vec3 from, vec3 ray, vec3 at, vec2 way, vec3 size) {
    vec3 o = from - at;
    o = vec3(o.x * way.y - o.z * way.x, o.y, o.x * way.x + o.z * way.y) / size;
    vec3 d = vec3(ray.x * way.y - ray.z * way.x, ray.y, ray.x * way.x + ray.z * way.y) / size;
    float near = -dot(o, d) / dot(d, d);
    return near > 0. ? smoothstep(1.40, .62, length(o + d * near)) : 0.;
}

// The birds the surface mirrors.
vec4 mirror(vec2 p, vec3 ray) {
    vec4 seen = vec4(0.);
    vec3 from = vec3(p.x, 0., p.y);
    for (int i = 0; i < SWIMMERS; i++) {
        float size = bodies[i].w;
        if (size <= 0.) continue;
        vec2 way = wakes[i].xy;
        vec3 at = bodies[i].xyz, head = heads[i].xyz, root = at + vec3(way.x, .28, way.y) * .10;
        float trunk = meets(from, ray, at + vec3(0., .012, 0.), way, vec3(.080, .068, .175) * size);
        float tail = meets(from, ray, at + vec3(-way.x * .20, .030, -way.y * .20), way, vec3(.040, .018, .080) * size);
        float neck = max(meets(from, ray, mix(root, head, .25), way, vec3(.032, .042, .034) * size), max(meets(from, ray, mix(root, head, .55), way, vec3(.026, .036, .026) * size), meets(from, ray, mix(root, head, .82), way, vec3(.022, .032, .024) * size)));
        float face = head.y > 0. ? meets(from, ray, head, way, vec3(.024, .025, .040) * size) : 0.;
        vec3 c = mix(vec3(.02), vec3(.25, .078, .020), trunk);
        c = mix(c, vec3(.33, .19, .085), max(neck * .8, face));
        float all = max(max(trunk, tail), max(neck, face));
        seen = mix(seen, vec4(c, 1.), all);
    }
    return seen;
}

void vertex() {
    world = VERTEX;
}

void fragment() {
    float depth = mix(-UV.x, 9.5 - abs(UV.x), UV.y);
    float shallow = 1.-smoothstep(.0, 4.2, depth);
    vec2 p = world.xz;
    // Crossfade two advected samples so curved flow never stretches the ripples.
    vec2 speed = UV2 * (.32 - .19 * shallow);
    float a = fract(TIME / 6.);
    float b = fract(a + .5);
    float blend = abs(a * 2. - 1.);
    vec2 first = p - 6. * a * speed;
    vec2 second = p - 6. * b * speed;
    vec2 swell = mix(texture(noise_tex, first * vec2(.006,.003)).rg,
                     texture(noise_tex, second * vec2(.006,.003)).rg, blend) - .5;
    vec2 ripples = mix(texture(noise_tex, first * vec2(.014,.028)).rg,
                       texture(noise_tex, second * vec2(.014,.028)).rg, blend) - .5;
    vec2 slope = (.075 * swell + .058 * ripples) * (1. + storm * .75);
    vec4 birds = vec4(0.);
    if (p.x > stirred.x && p.y > stirred.y && p.x < stirred.z && p.y < stirred.w) {
        slope -= stir(p) * smoothstep(48., 26., length(VERTEX));
        vec3 up = normalize(vec3(slope.x * .8, 1., slope.y * .8));
        vec3 ray = reflect(-(INV_VIEW_MATRIX * vec4(VIEW, 0.)).xyz, up);
        birds = mirror(p, vec3(ray.x, max(ray.y, .01), ray.z));
    }
    NORMAL = normalize((VIEW_MATRIX * vec4(slope.x,1.,slope.y,0.)).xyz);
    float glint = pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),4.);
    vec3 silt = mix(vec3(.039,.112,.115),vec3(.133,.161,.108),shallow);
    ALBEDO = silt * (.9 + .2 * swell.r) + vec3(.06,.09,.13) * glint;
    ROUGHNESS = .19 + .11 * shallow + .024*ripples.x;
    // Where a bird is mirrored the sky isn't.
    float sheen = .05 + .95 * pow(1. - clamp(dot(NORMAL, VIEW), 0., 1.), 5.);
    birds.a *= .85;
    ALBEDO = mix(ALBEDO, silt * .8 + birds.rgb * min(1., sheen * 1.7), birds.a);
    SPECULAR = .54 * (1. - birds.a * .9);
}
