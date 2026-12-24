// The valley's floor and ridges, seen from the hill: fields and gardens between the houses, woods on the slopes.
shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

uniform sampler2D cloudy : repeat_enable, filter_linear_mipmap;
uniform float dusk = 0.;
varying vec3 at;
varying vec3 up;

void vertex() {
	at = VERTEX;
	up = NORMAL;
}

void fragment() {
	vec4 broad = texture(cloudy, at.xz * .00031);
	vec4 patches = texture(cloudy, at.xz * .0043 + broad.rg * .3);
	vec4 fine = texture(cloudy, at.xz * .031);
	vec3 field = mix(vec3(.105, .098, .045), vec3(.052, .078, .022), smoothstep(.35, .65, patches.r));
	field = mix(field, vec3(.15, .115, .075), smoothstep(.55, .72, patches.g) * .8);
	vec3 wood = mix(vec3(.020, .036, .013), vec3(.040, .056, .021), fine.r) * (.7 + .6 * patches.b);
	float woods = clamp(smoothstep(.10, .24, 1. - up.y + .10 * (broad.g - .5)) + smoothstep(20., 160., at.y) + smoothstep(.62, .7, patches.b), 0., 1.);
	ALBEDO = mix(field, wood, woods) * (.8 + .4 * fine.g);
	vec3 lean = vec3(fine.r - .5, 0., fine.g - .5) * mix(.25, .9, woods);
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(up + lean), 0.)).xyz);
	ROUGHNESS = 1.;
}
