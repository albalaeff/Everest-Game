// Leaves of the hill's trees: cards cut out of the four sprigs of tools/swayambhu/paint.py. Their normals point out from the
// crown's middle, so that a crown is lit as one round thing. COLOR tints; its alpha is how deep in the crown a card is.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx, alpha_to_coverage;

uniform sampler2D sprigs : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float rain = 0.;
varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
	float gust = sin(TIME * .9 - at.x * .11 - at.z * .05) * .6 + sin(TIME * 2.3 + at.z * .31) * .25;
	float flutter = sin(TIME * 5.1 + at.x * 2.3 + at.y * 1.7) * .3;
	float free = smoothstep(.2, 7., VERTEX.y);
	VERTEX.xz += vec2(.86, .42) * (gust * .07 + flutter * .022) * free;
	VERTEX.y += flutter * .012 * free;
}

void fragment() {
	vec4 s = texture(sprigs, UV);
	// Far off the cut-out grows, so that crowns don't thin away with the mipmaps.
	float level = textureQueryLod(sprigs, UV).x;
	ALPHA = clamp(s.a * (1. + level * .28), 0., 1.);
	ALPHA_SCISSOR_THRESHOLD = .42;
	ALPHA_ANTIALIASING_EDGE = .3;
	ALPHA_TEXTURE_COORDINATE = UV * vec2(textureSize(sprigs, 0));
	vec3 c = s.rgb / max(s.a, .35) * pow(COLOR.rgb, vec3(2.2));
	ALBEDO = c * mix(.42, 1., COLOR.a) * mix(1., .7, rain);
	BACKLIGHT = c * vec3(.75, .9, .3) * .55 * COLOR.a;
	ROUGHNESS = mix(.62, .3, rain);
	SPECULAR = .28;
	AO = mix(.4, 1., COLOR.a);
	AO_LIGHT_AFFECT = .3;
}
