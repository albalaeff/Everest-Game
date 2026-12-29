shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://shaders/city_weather.gdshaderinc"

// The traffic policeman's shirt, trousers and shoes (tools/people/paint.py), with the weave that shows close by.
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D rough : hint_default_white, filter_linear_mipmap;
uniform sampler2D yarn : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float wet : hint_range(0., 1.) = 0.;

void fragment() {
	vec3 colour = texture(picture, UV).rgb;
	float dull = texture(rough, UV).r;
	// Preserve insignia, rank stripes and the original 1.24 m pattern sheet.
	vec4 thread = texture(yarn, UV * (1.24 / .064));
	float fabric = smoothstep(.48, .78, dull);
	// The sheet already carries the pocket, seam and pressed trouser folds.
	// Lift the exposed crests and keep water longer in the recesses.
	float crest = (thread.a - .5) * fabric;
	float damp = max(Wetness, .4 * wet) * clamp(1. - .45 * crest, .7, 1.);
	if (damp > 0. && length(VERTEX) < 32.) damp *= city_exposure((INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz);
	float grazing = 1. - clamp(abs(dot(VIEW, NORMAL)), 0., 1.);
	vec3 cotton = mix(colour, vec3(.46, .44, .41), .031 * grazing * grazing * fabric * (1. - damp));
	ALBEDO = cotton * (1. + .68 * crest) * mix(1., .62, damp);
	vec3 normal = texture(relief, UV).rgb;
	vec2 xy = normal.xy * 2. - 1. + (thread.xy * 2. - 1.) * fabric * .82;
	// Keep the perturbed slope in the unit disc when the atlas already has a steep seam.
	xy *= inversesqrt(max(1., dot(xy, xy) * 1.05));
	normal.xy = xy * .5 + .5;
	NORMAL_MAP = normal;
	NORMAL_MAP_DEPTH = 1.1;
	ROUGHNESS = mix(dull, thread.b, fabric * .58) * mix(1., .55, damp);
	SPECULAR = mix(.5, .28 + .055 * damp, step(.5, dull));
}
