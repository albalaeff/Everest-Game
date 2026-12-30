// kt_brick is a running bond of six bricks by twenty courses. Where the
// game lays individual bricks, take the fired face *inside* the photographed
// mortar. Another full running bond here would cut through the modelled joints.
// Use the screen footprint in metres, never gradients across unrelated cells.
vec3 clay_face(sampler2D scan, vec2 cell, float pick, float metres_per_pixel) {
    float index = floor(119.999 * pick);
    float row = floor(index / 6.);
    vec2 centre = vec2((mod(index, 6.) + .72 - .5 * mod(row, 2.)) / 6., (row + .5) / 20.);
    vec2 face = centre + (fract(cell) - .5) * vec2(.126, .027);
    float lod = clamp(log2(max(1., metres_per_pixel * 570.)), 0., 4.);
    return textureLod(scan, face, lod).rgb;
}

// Suppress the large-scale red cast on already tinted brick and roof tile.
// The same grain governs the diffuse pigment, pores and polished high spots.
float fired_grain(vec3 face) {
    return clamp(dot(face, vec3(1.05, 1.35, .8)) - .49, -.32, .38);
}
