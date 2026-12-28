shader_type spatial;
render_mode blend_mix, unshaded, shadows_disabled, fog_disabled, depth_draw_never, cull_disabled;

// The dark round the foot of what stands on a board, a ledge or the paving (Shrine/Shades.cs). INSTANCE_CUSTOM is half its
// width and half its depth in metres, how far out from it the dark reaches, and how dark it is close to it. COLOR is how
// round its foot is, and whether lamps light it after dark.
uniform float far = 16.0;
uniform float dusk = 0.0;
varying vec2 at;
varying flat vec4 foot;
varying flat float seen;

void vertex() {
    foot = INSTANCE_CUSTOM;
    at = VERTEX.xz * (foot.xy + foot.z);
    seen = smoothstep(far, far * .65, length((MODELVIEW_MATRIX * vec4(0., 0., 0., 1.)).xyz));
}

void fragment() {
    float corner = min(foot.x, foot.y) * COLOR.r;
    vec2 past = abs(at) - foot.xy + corner;
    float away = length(max(past, vec2(0.))) + min(max(past.x, past.y), 0.) - corner;
    float near = clamp(1. - away / foot.z, 0., 1.);
    // On a dark cloth it would end in rings, one for every step the picture's ten bits can tell apart: a little noise hides
    // them. At night, away from the lamps, there are only a few steps left, and it takes more.
    float grain = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(.06711056, .00583715)))) - .5;
    float night = dusk * (1. - COLOR.g);
    ALBEDO = vec3(0.);
    ALPHA = clamp(foot.w * (1. - .4 * night) * near * near + mix(.06, .7, night) * grain * smoothstep(0., mix(.15, .6, night), near), 0., 1.) * seen;
}
