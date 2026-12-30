#include "res://shaders/cloth_scan.gdshaderinc"

// Slabs come from different cuts of the same rock. Keep derivatives independent
// of the cut offset so filtering never washes out one edge of a joint.
vec4 interior_stone(sampler2D colour_map, sampler2D bump_map, sampler2D rough_map,
        vec2 metres, vec2 slab) {
    vec2 uv = metres / 2.1;
    vec2 dx = dFdx(uv), dy = dFdy(uv);
    uv += fract(slab * mat2(vec2(.347,.617), vec2(.781,.263)));
    vec3 rock = textureGrad(colour_map, uv, dx, dy).rgb;
    vec2 slope = textureGrad(bump_map, uv, dx, dy).rg * 2. - 1.;
    float rough = textureGrad(rough_map, uv, dx, dy).r;
    // OpenGL normals point up the image. Here the second axis runs down it.
    float tone = dot(rock, vec3(.3,.59,.11));
    return vec4(slope * vec2(1.,-1.), clamp(tone - .26, -.25, .4), rough);
}

// Across and along a sawn board. Growth lines bend around a pin knot.
// Fade the finer lines first when looking along a counter.
float interior_timber(vec2 cut) {
    vec2 cell = cut / vec2(.34,.83);
    vec2 centre = .25 + .5 * fract(floor(cell) * mat2(vec2(.72,.53),vec2(.31,.79)) + .37);
    vec2 d = (fract(cell) - centre) * vec2(.34,.53);
    float knot = 1. - smoothstep(.003, .053, length(d));
    float x = cut.x + .003 * sin(13. * cut.y + 9. * cut.x) + .017 * knot;
    float phase = 392. * x + 2.8 * sin(57. * x + 3. * cut.y);
    float span = fwidth(phase);
    float latewood = cos(phase) * (1. - smoothstep(1., 3., span));
    float fibre = cos(phase * 3.7 + 5. * sin(phase * .19)) * (1. - smoothstep(.25,.73,span));
    return .105 * latewood + .057 * fibre - .38 * knot * knot;
}

// Batches have no common tangent frame. Transform the scan slopes and any
// recessed joint or raised grain through the same screen-space derivatives.
vec3 interior_normal(vec3 n, vec3 view_pos, vec2 metres, vec2 slope, float height) {
    vec3 dx = dFdx(view_pos), dy = dFdy(view_pos);
    vec3 a = cross(dy, n), b = cross(n, dx);
    float det = dot(dx, a);
    float u = dot(slope, dFdx(metres)) - dFdx(height);
    float v = dot(slope, dFdy(metres)) - dFdy(height);
    vec3 delta = (u * a + v * b) * sign(det) / max(abs(det), 1e-12);
    return normalize(n + delta / max(1., 2. * length(delta)));
}
