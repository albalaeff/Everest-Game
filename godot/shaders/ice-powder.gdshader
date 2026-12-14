// The powder a pick knocks off the ice (#456, today's IceStrikes puffs): fine ice in the air, a soft
// round puff facing the eyes, lit by the sky, the sun and the headlamp through it; growing as it
// spreads and fading out. Each puff's place and size in its transform; how much of it is seen in
// INSTANCE_CUSTOM.x.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_lambert_wrap, specular_disabled, shadows_disabled;

varying float v_alpha;

void vertex() {
	float size = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * size, INV_VIEW_MATRIX[1] * size, INV_VIEW_MATRIX[2] * size, MODEL_MATRIX[3]);
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
	v_alpha = INSTANCE_CUSTOM.x;
}

void fragment() {
	float far = length(UV - 0.5) * 2.0;
	float alpha = v_alpha * (1.0 - smoothstep(0.2, 1.0, far));
	if (alpha < 0.004) {
		discard;
	}
	ALBEDO = vec3(0.9, 0.94, 0.98);
	NORMAL = normalize(VIEW);
	ALPHA = alpha;
}
