// The player's own hands in their liner gloves (#403), as today's game draws the scanned hand
// (ModelMaterial): its fleece's colour, the knit and the creases from its normal map, laid along the
// texture's places as they run over the screen (it has no tangents), and a fleece's soft, broad
// sheen. Both faces drawn: where the scan's fingers touched, they were cut apart, and the glove's
// inside shows there as a crease between them. Its skin is laid once on the CPU (OwnHands): it is
// drawn where its node is, not bent here.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_schlick_ggx;

#include "res://shaders/skin.gdshaderinc"

uniform sampler2D colour : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform float roughness = 0.92;

void fragment() {
	vec3 surface = normalize(NORMAL);
	vec3 normal = relief_on(surface, mapped_normal(texture(relief, UV)), VERTEX, UV);
	ALBEDO = texture(colour, UV).rgb;
	NORMAL = normal;
	ROUGHNESS = roughness;
	SPECULAR = 0.3;
	// The creases a little in their own shade.
	AO = 0.6 + 0.4 * smoothstep(-0.5, 0.7, dot(surface, normal));
	AO_LIGHT_AFFECT = 0.0;
}

void light() {
	// Fleece: the light wraps a little round it, and its fibres catch it at the edges.
	float cosine = dot(NORMAL, LIGHT);
	float wrapped = max((cosine + 0.2) / 1.2, 0.0);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0) * max(cosine + 0.4, 0.0) * 0.25;
	DIFFUSE_LIGHT += LIGHT_COLOR * ATTENUATION * (wrapped + rim) / PI;
	SPECULAR_LIGHT += LIGHT_COLOR * ATTENUATION * highlight(NORMAL, LIGHT, VIEW, ROUGHNESS, vec3(0.16 * SPECULAR_AMOUNT * SPECULAR_AMOUNT));
}
