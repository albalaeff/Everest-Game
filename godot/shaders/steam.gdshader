shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://shaders/city_weather.gdshaderinc"
// Rising puffs. INSTANCE_CUSTOM: phase, size, kind (0 steam, 1 smoke), seed.
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform float light = .85;
varying flat vec4 v_puff;
varying float v_age;

void vertex() {
	float seed = INSTANCE_CUSTOM.w, size = INSTANCE_CUSTOM.y, smoke = INSTANCE_CUSTOM.z;
	float life = mix(2.6, 4.4, smoke) * (.85 + .3 * seed);
	float age = fract(TIME / life + INSTANCE_CUSTOM.x);
	vec3 base = MODEL_MATRIX[3].xyz;
	float rise = mix(1.25, 1.5, smoke) * size * 1.6 * age * (1.4 - .4 * age);
	vec3 at = base + vec3(0., rise, 0.);
	// The lane's slow air bends every column the same way, and each puff wanders a little.
	// Sample the origin, not each corner of the billboard. A sheltered
	// brazier still draws in a little air from the opening.
	vec2 drift = city_weather.zw * mix(.028, .115, city_exposure(base));
	at.xz += drift * size * age * age * 1.6 + vec2(sin(TIME * .7 + age * 5. + seed * 40.), cos(TIME * .6 + age * 4. + seed * 23.)) * .07 * age;
	float r = size * mix(.28, .95, sqrt(age)) * mix(1., .55, smoke);
	float a = seed * 6.28 + age * (seed - .5) * 2.;
	vec2 q = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * VERTEX.xy * r;
	VERTEX = (VIEW_MATRIX * vec4(at, 1.)).xyz + vec3(q, 0.);
	MODELVIEW_MATRIX = mat4(1.);
	POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.);
	float near = smoothstep(.4, 1.6, -VERTEX.z) * (1. - smoothstep(30., 45., -VERTEX.z));
	v_puff = vec4(seed, smoke, near, 0.);
	v_age = age;
}

void fragment() {
	vec2 p = UV - .5;
	float n = texture(grain, UV * .16 + v_puff.x * 7.).g * .6 + texture(grain, UV * .4 + v_puff.x * 3.).r * .4;
	float body = smoothstep(.5, .06, length(p) + (n - .5) * .5);
	float a = body * smoothstep(0., .14, v_age) * pow(1. - v_age, 1.4) * v_puff.z;
	ALBEDO = mix(vec3(.93, .92, .9), vec3(.62, .62, .66), v_puff.y) * light;
	ALPHA = a * mix(.34, .17, v_puff.y);
}
