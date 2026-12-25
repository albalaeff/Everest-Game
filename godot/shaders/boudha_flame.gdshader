shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

// The flames of butter lamps, each a small upright card turned to the eye, with a halo after dark.
// INSTANCE_CUSTOM: its own time, its size, 1 when it burns only after dark.
uniform float seconds = 0.0;
uniform float dusk = 0.0;
varying flat vec3 flame;

void vertex() {
    float own = INSTANCE_CUSTOM.x * 61., size = INSTANCE_CUSTOM.y;
    float lit = mix(1., smoothstep(.15, .5, dusk), INSTANCE_CUSTOM.z);
    vec3 at = (MODEL_MATRIX * vec4(0., 0., 0., 1.)).xyz;
    vec3 eye = (VIEW_MATRIX * vec4(at, 1.)).xyz;
    // The card is 12 cm wide by day and as wide as its halo by night. Far off it stays a speck of light.
    float wide = size * mix(.10, .24, dusk) * lit;
    wide = max(wide, -eye.z * .0032 * dusk * lit);
    VERTEX = eye + vec3(VERTEX.xy * wide + vec2(0., .016 * size), .02);
    MODELVIEW_MATRIX = mat4(1.);
    POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.);
    float t = seconds + own;
    float flicker = .86 + .09 * sin(t * 9.7) + .07 * sin(t * 15.3 + own) + .06 * sin(t * 27.);
    flame = vec3(flicker, sin(t * 3.1) * .09 + sin(t * 7.7) * .05, wide / size);
}

void fragment() {
    vec2 p = vec2(UV.x - .5, .5 - UV.y) * flame.z; // Metres from the wick's middle.
    p.y += .016;
    float h = p.y / (.036 * flame.x);
    float lean = flame.y * .02 * h * h;
    float half_ = .0062 * sqrt(clamp(h, 0., 1.)) * (1. - clamp(h, 0., 1.)) * 2.9 + .0004;
    float body = (1. - smoothstep(half_ * .5, half_ * 1.25, abs(p.x - lean))) * step(0., h) * (1. - smoothstep(.8, 1.02, h));
    float r = length(p - vec2(0., .016)) / (flame.z * .5);
    float halo = pow(clamp(1. - r, 0., 1.), 2.6);
    vec3 core = mix(vec3(1., .42, .09), vec3(1., .86, .52), smoothstep(.0, .5, h) * (1. - smoothstep(.6, 1.1, h)));
    ALBEDO = core * body * mix(1.5, 3.4, dusk) + vec3(1., .47, .13) * halo * .38 * dusk * flame.x;
    ALPHA = 1.;
}
