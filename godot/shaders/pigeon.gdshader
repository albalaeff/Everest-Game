shader_type spatial;
render_mode cull_disabled;
// Asan's pigeons. INSTANCE_CUSTOM: wings open, seconds in the air, pecking, seed.
void vertex() {
	float open = INSTANCE_CUSTOM.x, t = INSTANCE_CUSTOM.y, peck = INSTANCE_CUSTOM.z;
	float x = UV.x;
	if (x > 0.) {
		float beat = sin(t * 46. + INSTANCE_CUSTOM.w * 6.) * .85 + .15;
		float a = beat * (.75 + x * 1.2) * open;
		float root = .03 * UV.y;
		vec3 spread = vec3(root + UV.y * x * cos(a), VERTEX.y + x * sin(a), VERTEX.z);
		// Folded, the wing lies back along the body.
		vec3 fold = vec3(UV.y * (.05 - x * .1), .128 - x * .1, .045 - x * .72 + (VERTEX.z - .0) * .12);
		VERTEX = mix(fold, spread, open);
	} else if (VERTEX.z > .06) {
		float k = smoothstep(.06, .12, VERTEX.z) * peck, a = 1.7 * k;
		vec3 p = VERTEX - vec3(0., .12, .06);
		VERTEX = vec3(p.x, p.y * cos(a) - p.z * sin(a) + .12, p.y * sin(a) + p.z * cos(a) + .06);
	}
	float s = 1. + .12 * (INSTANCE_CUSTOM.w - .5);
	VERTEX *= s;
	COLOR.rgb *= mix(.7, 1.2, INSTANCE_CUSTOM.w);
}
void fragment() {
	ALBEDO = pow(COLOR.rgb, vec3(2.2));
	ROUGHNESS = .6;
	SPECULAR = .4;
}
