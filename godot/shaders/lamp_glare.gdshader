shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// The glare round a lit lamp, turned to the eye and only as strong as the lamp points at it.
// The instance's z axis is where the lamp shines, as long as the glare is wide.
varying flat vec3 shine;

void vertex() {
    vec3 here = MODEL_MATRIX[3].xyz;
    float size = length(MODEL_MATRIX[2].xyz);
    vec3 eye = CAMERA_POSITION_WORLD - here;
    float far = length(eye);
    float facing = max(dot(eye, MODEL_MATRIX[2].xyz) / (far * size), 0.0);
    shine = INSTANCE_CUSTOM.rgb * (0.12 * facing + 0.88 * facing * facing * facing * facing) * (1.0 - smoothstep(130.0, 200.0, far));
    // A far lamp stays a point of light, a near one keeps to its size.
    size *= 1.0 + 0.022 * far;
    vec4 centre = VIEW_MATRIX * vec4(here, 1.0);
    centre.xyz *= 1.0 - min(0.3 / far, 0.5); // Out from behind its own cover.
    MODELVIEW_MATRIX = mat4(vec4(size, 0.0, 0.0, 0.0), vec4(0.0, size, 0.0, 0.0), vec4(0.0, 0.0, 1.0, 0.0), centre);
}

void fragment() {
    float r = length(UV - 0.5) * 2.0;
    float halo = max(1.0 - r, 0.0);
    ALBEDO = shine * (exp(-r * r * 60.0) + 0.22 * exp(-r * r * 9.0) * halo + 0.05 * halo * halo);
}
