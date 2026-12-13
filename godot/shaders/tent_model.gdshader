// A model by the camps (#454, today's ModelMaterial): a photoscanned rock by a tent's guy line, the
// pack in a tent. Its own colour tinted and greyed as today's game does, its relief from its
// normal map; inside a tent the sky's light doesn't reach it, what comes through the fly does.
shader_type spatial;

#include "res://shaders/tent.gdshaderinc"

uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rough_map : hint_roughness_g, filter_linear_mipmap, repeat_enable;
uniform bool has_normal = false;
uniform bool has_rough = false;
uniform vec3 tint = vec3(1.0);
uniform float grey = 0.0;
uniform float indoors = 0.0;
uniform vec3 shelter = vec3(0.1, 0.08, 0.05);

void fragment() {
	vec3 colour = texture(albedo_map, UV).rgb;
	float luma = dot(colour, vec3(0.2126, 0.7152, 0.0722));
	colour = mix(colour, vec3(luma), grey) * tint;
	ALBEDO = colour;
	if (has_normal) {
		NORMAL_MAP = texture(normal_map, UV).rgb;
	}
	ROUGHNESS = has_rough ? texture(rough_map, UV).g : 0.85;
	SPECULAR = 0.4;
	AO = 1.0 - 0.9 * indoors;
	vec3 up = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	EMISSION = colour * shelter * (0.62 + 0.38 * up.y) * indoors;
}
