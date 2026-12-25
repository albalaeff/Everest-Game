// Thousands of far houses, one box each. INSTANCE_CUSTOM is a random number and the box's size in metres.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

uniform float dusk = 0.;
varying flat vec4 own;
varying vec3 at;
varying vec3 facing;

void vertex() {
	own = INSTANCE_CUSTOM;
	at = VERTEX * own.yzw;
	facing = NORMAL;
}

float roll(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * .1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

void fragment() {
	vec3 c = pow(COLOR.rgb, vec3(2.2)) * .72;
	float light = 0.;
	if (facing.y > .5) {
		// Flat roofs: grey concrete, a stair's hood or a tank here and there.
		c = mix(vec3(.23, .22, .205), vec3(.27, .13, .085), step(.72, own.x));
		vec2 q = floor(at.xz / 2.4);
		c *= .72 + .5 * roll(q + own.x * 57.);
	} else {
		float along = abs(facing.x) > .5 ? at.z : at.x;
		vec2 cell = vec2(along / 2.7 + own.x * 9., (at.y + own.z * .5) / 3.05);
		vec2 f = fract(cell);
		vec2 w = fwidth(cell);
		float here = smoothstep(.22 - w.x, .22 + w.x, f.x) * smoothstep(.80 + w.x, .80 - w.x, f.x) * smoothstep(.24 - w.y, .24 + w.y, f.y) * smoothstep(.76 + w.y, .76 - w.y, f.y);
		// Too far to tell the windows apart, a wall is simply darker.
		here = mix(here, .28, smoothstep(.35, .9, max(w.x, w.y)));
		float n = roll(floor(cell) + own.x * 91.);
		c = mix(c, vec3(.045, .055, .065), here * .85);
		c *= mix(1., .74, smoothstep(.92, .97, f.y) * step(max(w.x, w.y), .4));
		light = here * step(.62, n) * dusk;
	}
	ALBEDO = c;
	EMISSION = vec3(1., .66, .33) * light * 1.6;
	ROUGHNESS = .9;
	SPECULAR = .2;
}
