// Integrate only the part of the view ray inside the inversion, stopping at opaque
// surfaces. This keeps distant streets misty without washing out the room you're in.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, fog_disabled, skip_vertex_transform;

uniform sampler2D depth_map : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D cloud_noise : filter_linear, repeat_enable;
uniform vec3 haze;
uniform float density;
uniform float ground = 0.0;
uniform float farthest = 1900.0;
uniform float spray;
uniform float steam;
uniform float paving_height;
uniform vec2 drift;

void vertex() {
    POSITION = vec4(VERTEX.xy, 0.0, 1.0);
}

void fragment() {
    float z = textureLod(depth_map, SCREEN_UV, 0.0).r;
    vec4 p = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
    vec3 ray = mat3(INV_VIEW_MATRIX) * normalize(p.xyz);
    float reach = min(length(p.xyz) / max(p.w, .000001), farthest);
    vec3 eye = INV_VIEW_MATRIX[3].xyz - vec3(0.0, ground, 0.0);
    float slope = ray.y >= 0.0 ? max(ray.y, .0001) : min(ray.y, -.0001);
    vec2 ends = (vec2(-8.0, 36.0) - eye.y) / slope;
    float a = max(min(ends.x, ends.y), 30.0);
    float b = min(max(ends.x, ends.y), reach);
    float path = max(b - a, 0.0);
    float veil = 0.0;
    if (path > 0.0) {
        vec3 middle = eye + ray * (.5 * (a + b));
        vec2 uv = middle.xz * .00044 + vec2(TIME * .00036, 0.0);
        float patchiness = textureLod(cloud_noise, uv, 0.0).r;
        float weight = 1.0 - smoothstep(0.0, 36.0, middle.y);
        veil = (1.0 - exp(-density * path)) * weight * (.20 + .36 * patchiness);
    }
    // A second, shallow layer follows the local road grade. Only count ray
    // length before the first opaque surface. Cap the path and optical depth
    // independently so an alley or shop cannot fill with a white screen.
    if (spray + steam > 0.001 && reach > 1.8) {
        vec2 limits = (vec2(-0.16, 1.52) + paving_height - eye.y - ground) / slope;
        float start = max(min(limits.x, limits.y), 1.8);
        float finish = min(max(limits.x, limits.y), min(reach, 64.0));
        if (finish > start) {
            vec3 middle = eye + ray * (0.5 * (start + finish));
            float height = clamp(middle.y + ground - paving_height, 0.0, 1.52);
            vec2 uv = middle.xz * 0.026 + drift * 22.0;
            float fine = textureLod(cloud_noise, uv, 0.0).g;
            float layer = spray * 0.0042 * (0.5 + fine);
            if (steam > 0.001) {
                vec2 plume = uv * 2.0 + vec2(fine * 0.12, height * 0.12 - TIME * 0.043);
                float vapour = textureLod(cloud_noise, plume, 0.0).r;
                // Vapour rises from the lowest visible part of this segment.
                // Its midpoint can be knee-high even when the ray ends on wet stone.
                float low = max(0.0, height - 0.5 * abs(ray.y) * (finish - start));
                layer += steam * 0.015 * smoothstep(0.52, 0.84, vapour) * exp(-low * 2.0);
            }
            float amount = min(0.13, layer * (finish - start) * (1.0 - smoothstep(0.0, 1.52, height)));
            veil += amount * (1.0 - veil);
        }
    }
    ALBEDO = haze;
    ALPHA = veil;
}
