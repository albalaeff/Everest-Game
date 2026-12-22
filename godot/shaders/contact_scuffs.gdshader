shader_type spatial;
render_mode cull_disabled, depth_draw_never;

// One extra pass on the exterior only. Object-space streaks wrap around the
// bumper corners and follow the real coachwork, with no projected geometry.
uniform vec4 marks[4];
varying vec3 panel;

void vertex() {
    panel = VERTEX;
}

float grain(vec2 cell) {
    vec3 p = fract(cell.xyx * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

void fragment() {
    // Fade subpixel grit into a broader rubbed patch as the camera moves away.
    float fine = 1.0 - smoothstep(0.003, 0.014, fwidth(panel.y));
    float wear = 0.0;
    float steel = 0.0;
    for (int i = 0; i < 4; i++) {
        vec4 mark = marks[i];
        if (mark.w < 0.5) { continue; }
        vec3 d = panel - mark.xyz;
        float hard = step(1.5, mark.w);
        vec2 radius = mix(vec2(0.35, 0.065), vec2(0.49, 0.17), hard);
        float r = length(vec2(length(d.xz), d.y) / radius);
        if (r >= 1.0) { continue; }

        // Break up the trailing ends of the scrape, with a shorter area of exposed metal.
        vec2 tangent = normalize(vec2(-mark.z * 0.25, mark.x) + vec2(0.001));
        float along = dot(d.xz, tangent);
        // Separated hits on the same spot expose a different set of scratches.
        float slope = 0.087 - 0.052 * float(i);
        vec2 uv = vec2(along, d.y + along * (slope - 0.31 * d.y));
        vec2 seed = floor(mark.xz * 19.0) + vec2(23.0, 7.0) * float(i);
        float nick = grain(floor(uv * vec2(87.0, 342.0)) + seed);
        float chip = grain(floor(uv * vec2(34.0, 133.0)) + seed);
        float streak = grain(floor(uv * vec2(8.0, 205.0)) + seed);
        float torn = 0.42 * streak + 0.35 * chip + 0.23 * nick;
        float edge = 1.0 - smoothstep(0.52, 1.0, r);
        float scratch = smoothstep(0.21, 0.52, torn - 0.35 * r + 0.06 * hard);
        float bright = smoothstep(0.51, 0.72, torn + 0.08 * nick - 0.16 * r);
        scratch = mix(0.53 - 0.35 * r, scratch, fine);
        bright = mix(0.19 - 0.14 * r, bright, fine);
        wear = max(wear, edge * (0.12 + 0.88 * scratch));
        steel = max(steel, edge * bright);
    }
    ALBEDO = mix(vec3(0.018, 0.017, 0.016), vec3(0.67, 0.65, 0.59), steel);
    ROUGHNESS = mix(0.9, 0.56, steel);
    METALLIC = 0.32 * steel;
    ALPHA = wear * 0.95;
}
