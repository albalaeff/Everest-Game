// Dry stems among the darker roots. Stagger and turn each tuft separately.
// Both the high valley and the ground between plots use the same metre scale.
float stubble(vec2 ground, float span) {
    vec2 p = ground * vec2(11., 8.);
    vec2 id = floor(p);
    vec3 seed = fract(id.xyx * vec3(.1031,.1030,.0973));
    seed += dot(seed, seed.yzx + 33.33);
    vec2 rnd = fract((seed.xx + seed.yz) * seed.zy);
    vec2 d = fract(p) - .5 + .20 * (rnd - .5);
    d.x += (rnd.y - .5) * d.y * .91 + .32 * d.y * d.y;
    float envelope = 1. - smoothstep(.22,.4,length(d));
    float thread = abs(fract(d.x * 5. + d.y * rnd.x + rnd.y) - .5);
    float tip = .105 - d.y * .19;
    float feather = clamp(54. * span, .018, .36);
    return envelope * (1. - smoothstep(tip - feather, tip + feather, thread)) * (.35 + .65 * rnd.x);
}

vec3 field_cover(vec3 grass, vec2 p, float span, float moisture) {
    float weight = 1. - smoothstep(.002, .014, span);
    if (weight <= 0.) return grass;
    float blades = stubble(p, span) + .72 * stubble(mat2(vec2(.6, .8),vec2(-.8,.6)) * p, span);
    vec3 straw = mix(vec3(.43, .31, .115), vec3(.126,.215,.047), moisture);
    return mix(grass * (1. - .095 * weight), straw, .61 * blades * weight);
}
