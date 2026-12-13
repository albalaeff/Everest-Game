// A climber's real jacket and trousers (#403), as today's game draws them (GarmentMaterial), bent
// with the figure's bones (skin.gdshaderinc): the jacket in the outfit's colour, its nylon with a
// sheen at its edges and its quilting's stitches from its normal map, its lining darker, its cuffs
// and hem a dark rib knit; the trousers in their own worn colours turned to the outfit's, their
// creases from their normal map. Each point says which part of a garment it is (CUSTOM0.x) and how
// much of the sky it sees (CUSTOM0.y). Seen from either side.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx, cull_disabled;

#include "res://shaders/skin.gdshaderinc"

uniform sampler2D jacket_relief : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D trouser_colour : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D trouser_relief : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
// The outfit's colours, in linear light.
uniform vec3 shell = vec3(0.5);
uniform vec3 lining = vec3(0.3);
uniform vec3 rib = vec3(0.02);
uniform vec3 zip = vec3(0.02);
uniform vec3 trouser_tint = vec3(1.0);
uniform vec3 strap = vec3(0.01);
uniform vec3 belt = vec3(0.01);
// The rest pose's chest and pelvis: where the pack's straps lie over the jacket.
uniform vec3 chest = vec3(0.0, 1.35, 0.0);
uniform vec3 pelvis = vec3(0.0, 0.99, 0.0);

varying vec3 v_own;
varying flat int v_role;
varying float v_open;
varying float v_wrap;
varying float v_sheen;

void vertex() {
	vec4 x, y, z;
	bent_rows(CUSTOM2, CUSTOM3, x, y, z);
	v_own = VERTEX;
	VERTEX = bent(VERTEX, x, y, z);
	NORMAL = normalize(turned(x, y, z) * NORMAL);
	v_role = int(round(CUSTOM0.x));
	v_open = CUSTOM0.y;
}

// How far inside the pack's straps a point of the rest pose is, in metres (below nought: outside),
// and which: 0 the shoulder straps and the chest strap, 1 the hip belt.
float strapped(vec3 p, out int which) {
	float shoulders = -max(abs(abs(p.x) - 0.098) - 0.027, abs(p.y - (chest.y + 0.06)) - 0.18);
	float sternum = p.z < chest.z - 0.08 ? -max(abs(p.y - (chest.y + 0.085)) - 0.009, abs(p.x) - 0.1) : -1.0;
	// Round the hips only: in the rest pose the sleeves hang well clear of them.
	float hips = -max(abs(p.y - (pelvis.y + 0.082)) - 0.022, abs(p.x) - 0.26);
	which = hips > max(shoulders, sternum) ? 1 : 0;
	return max(max(shoulders, sternum), hips);
}

void fragment() {
	vec3 surface = normalize(NORMAL);
	vec3 colour;
	vec3 mapped;
	float roughness;
	float specular;
	float sheen;
	float wrap = 0.15;
	if (v_role == 4) {
		colour = texture(trouser_colour, UV).rgb * trouser_tint;
		mapped = mapped_normal(texture(trouser_relief, UV));
		roughness = 0.66; specular = 0.3; sheen = 0.14;
	} else {
		mapped = mapped_normal(texture(jacket_relief, UV));
		if (v_role == 0 || v_role == 5) { colour = shell; roughness = 0.52; specular = 0.45; sheen = 0.42; }
		else if (v_role == 1) { colour = lining; roughness = 0.5; specular = 0.4; sheen = 0.2; }
		else if (v_role == 2) { colour = rib; roughness = 0.75; specular = 0.25; sheen = 0.1; wrap = 0.3; }
		else { colour = zip; roughness = 0.65; specular = 0.3; sheen = 0.1; }
	}
	vec3 normal = relief_on(surface, mapped, VERTEX, UV);
	// The pack's straps over the jacket: dark webbing, flat, their edges a little darker.
	if (v_role == 0 || v_role == 3) {
		int which;
		float inside = strapped(v_own, which);
		float edge = max(fwidth(inside), 1e-5);
		float covered = smoothstep(-edge, edge, inside);
		if (covered > 0.0) {
			vec3 webbing = (which == 1 ? belt : strap) * (0.75 + 0.25 * smoothstep(0.0, 0.004, inside));
			colour = mix(colour, webbing, covered);
			normal = normalize(mix(normal, surface, covered));
			roughness = mix(roughness, 0.75, covered);
			specular = mix(specular, 0.25, covered);
			sheen = mix(sheen, 0.08, covered);
		}
	}
	// Grime low on the legs, from the snow and the moraine.
	float low = 1.0 - smoothstep(0.12, 0.6, v_own.y);
	colour = mix(colour, colour * vec3(0.72, 0.69, 0.66), low * 0.5);
	ALBEDO = colour;
	ROUGHNESS = roughness;
	SPECULAR = specular;
	NORMAL = normal;
	// The cloth's folds, the pack and its straps hide some of the sky; the stitches' grooves a
	// little more.
	float open = v_open * (0.7 + 0.3 * smoothstep(-0.4, 0.8, dot(surface, normal)));
	AO = 0.25 + 0.75 * open;
	AO_LIGHT_AFFECT = 0.0;
	v_wrap = wrap;
	v_sheen = sheen * v_open;
}

void light() {
	float cosine = dot(NORMAL, LIGHT);
	float shade = ATTENUATION * (0.75 + 0.25 * v_open);
	DIFFUSE_LIGHT += LIGHT_COLOR * shade * max((cosine + v_wrap) / (1.0 + v_wrap), 0.0) / PI;
	SPECULAR_LIGHT += LIGHT_COLOR * shade * highlight(NORMAL, LIGHT, VIEW, ROUGHNESS, vec3(0.16 * SPECULAR_AMOUNT * SPECULAR_AMOUNT));
	float grazing = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	SPECULAR_LIGHT += LIGHT_COLOR * ATTENUATION * max(cosine + 0.35, 0.0) * 0.6 / PI * grazing * grazing * grazing * v_sheen * (ALBEDO + 0.15);
}
