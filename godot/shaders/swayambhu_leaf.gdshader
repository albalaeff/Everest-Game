// The hill's leaf atlas also carries the ferns. Chir and pipal use the valley's individual sprigs.
// Normals round off each crown. COLOR tints, its alpha is how open a spray is to the sky.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx, alpha_to_coverage;

uniform sampler2D sprigs : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float rain = 0.;
uniform bool atlas = true;

void vertex() {
	vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
	// A fixed woody junction, a bending shoot, then a small delayed flutter at its tips.
	float tip = smoothstep(.02, .98, atlas ? 1. - fract(2. * UV.y) : UV.y);
	float wind = TIME * 1.2 - dot(at.xz, vec2(.078, .036));
	float gust = sin(wind) + .27 * sin(wind * 2.6);
	float flutter = sin(4.2 * wind + at.y * 1.7 - .32) * tip;
	float bend = (.12 + .88 * smoothstep(.2, 7., VERTEX.y)) * tip * (1. + .38 * rain);
	// All instances, including rotated ones, follow the same world-space gust.
	vec3 offset = vec3(.86, 0., .42) * (.055 * gust + .009 * flutter);
	offset.y = .006 * flutter;
	VERTEX += transpose(mat3(MODEL_MATRIX)) * offset * bend;
}

void fragment() {
	vec4 s = texture(sprigs, UV);
	// Far off the cut-out grows, so that crowns don't thin away with the mipmaps.
	float level = textureQueryLod(sprigs, UV).x;
	ALPHA = clamp(s.a * (1. + level * .28), 0., 1.);
	ALPHA_SCISSOR_THRESHOLD = atlas ? .42 : .32;
	ALPHA_ANTIALIASING_EDGE = .3;
	ALPHA_TEXTURE_COORDINATE = UV * vec2(textureSize(sprigs, 0));
	// paint.py extends colour under the atlas edges. Only the separate sprigs have black margins.
	vec3 c = s.rgb / (atlas ? 1. : max(s.a, .32)) * pow(COLOR.rgb, vec3(2.2));
	ALBEDO = c * mix(.42, 1., COLOR.a) * mix(1., .7, rain);
	BACKLIGHT = c * vec3(.75, .9, .3) * .55 * COLOR.a;
	ROUGHNESS = mix(.62, .3, rain);
	SPECULAR = .28;
	AO = mix(.4, 1., COLOR.a);
	AO_LIGHT_AFFECT = .3;
}
