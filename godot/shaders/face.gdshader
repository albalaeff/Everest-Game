// A climber's real face (#403), as today's game draws it (FaceMaterial), bent with the figure's
// bones (skin.gdshaderinc): its skin's colour, the detail of its pores, wrinkles and stubble from
// the normal map, and its oil's shine where the specular map says. Skin lets light into it: its
// lit side wraps round into the shade, and where light turns to shadow it reddens, as light that
// has crossed skin does. A face weathered by weeks at altitude is tinted (`tint`). The maps were
// made for a texture turned upside down (three.js's): they're read with v the other way.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

#include "res://shaders/skin.gdshaderinc"

uniform sampler2D skin : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D oil : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 tint = vec3(1.0);

void vertex() {
	vec4 x, y, z;
	bent_rows(CUSTOM2, CUSTOM3, x, y, z);
	VERTEX = bent(VERTEX, x, y, z);
	NORMAL = normalize(turned(x, y, z) * NORMAL);
}

void fragment() {
	vec2 at = vec2(UV.x, 1.0 - UV.y);
	vec3 surface = normalize(NORMAL);
	vec3 normal = relief_on(surface, mapped_normal(texture(relief, at)), VERTEX, UV);
	float shine = texture(oil, at).r;
	ALBEDO = texture(skin, at).rgb * tint;
	NORMAL = normal;
	// Oily skin shines a little, tightly; dry skin hardly.
	ROUGHNESS = mix(0.62, 0.36, shine);
	SPECULAR = 0.3 + 0.3 * shine;
	AO = 0.55 + 0.45 * smoothstep(-0.6, 0.6, dot(surface, normal));
	AO_LIGHT_AFFECT = 0.0;
}

void light() {
	float cosine = dot(NORMAL, LIGHT);
	// Light into the skin: the lit side wraps round, and the edge of the shadow goes red.
	float wrapped = max((cosine + 0.3) / 1.3, 0.0);
	float edge = max(1.0 - abs(cosine + 0.05) * 3.0, 0.0);
	DIFFUSE_LIGHT += LIGHT_COLOR * ATTENUATION * (wrapped + vec3(0.55, 0.16, 0.08) * edge * 0.6) / PI;
	SPECULAR_LIGHT += LIGHT_COLOR * ATTENUATION * highlight(NORMAL, LIGHT, VIEW, ROUGHNESS, vec3(0.16 * SPECULAR_AMOUNT * SPECULAR_AMOUNT));
}
