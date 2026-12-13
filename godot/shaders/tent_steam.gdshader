// The steam off a pot on the stove (#454, today's Steam): soft puffs that rise from its rim,
// spread and thin out as they go, drifting on the tent's air, lit by the light inside the tent.
// Each puff (an instance, its seed in INSTANCE_CUSTOM.x, its start where the instance stands)
// runs its own way up again and again, out of step with the others. `amount` is how much there
// is, 0 none to 1 a full boil.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform float amount = 0.0;
uniform vec3 light_colour = vec3(0.3);

varying float v_alpha;

void vertex() {
	float seed = INSTANCE_CUSTOM.x;
	float life = fract(TIME / 2.6 + seed);
	vec3 centre = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	centre.y += life * 0.42;
	centre.x += sin(seed * 31.0 + life * 3.0) * 0.04 * life;
	centre.z += cos(seed * 17.0 + life * 2.4) * 0.04 * life;
	float size = mix(0.05, 0.16, life);
	vec3 world = centre + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * size;
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(world, 1.0));
	v_alpha = amount * smoothstep(0.0, 0.15, life) * (1.0 - smoothstep(0.45, 1.0, life)) * 0.5;
	UV = VERTEX.xy + 0.5;
}

void fragment() {
	float far = length(UV - 0.5) * 2.0;
	ALPHA = v_alpha * (1.0 - smoothstep(0.15, 1.0, far));
	ALBEDO = vec3(0.92, 0.94, 0.96) * light_colour;
}
