// A climber's figure (#403), as today's game draws it (FigureMaterial): the sculpted body and its
// gear in one mesh, bent by its bones (skin.gdshaderinc). Each point has two colours and two stuffs
// that meet along a straight edge through its triangle (COLOR, CUSTOM0, the edge's side in
// CUSTOM1), and how much of the sky it sees (COLOR.a). The light knows what it falls on: a down
// suit's nylon has a sheen at its edges, a softshell and webbing show their weave, a helmet's
// plastic and steel shine, a lens mirrors the sky, skin lets a little light through. Creases and
// wear come from a baked pattern (`fabric`, Fabric.Bake), the threads from scanned fabrics
// (`cloth`): both laid on the rest pose, so they move with the cloth, their relief leaning the way
// the bones have turned it.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

#include "res://shaders/skin.gdshaderinc"

uniform sampler2D fabric : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray cloth : filter_linear_mipmap_anisotropic, repeat_enable;
// Each scanned layer's relief was scaled up by its gain to fill eight bits; each repeats so many
// times a metre (nylon, softshell, cordura, leather).
uniform vec4 cloth_gain = vec4(2.513, 3.002, 6.626, 2.728);
uniform vec4 cloth_repeat = vec4(3.7879, 3.9370, 3.6900, 2.5);

varying vec3 v_own;
varying vec3 v_own_normal;
varying vec3 v_colour;
varying vec3 v_colour2;
varying flat int v_kinds;
varying float v_side;
varying float v_open;
varying float v_bend;
// The rest pose's three directions, as the bones have turned them here, in view space.
varying vec3 v_across;
varying vec3 v_up;
varying vec3 v_depth;
// For the light: how far it wraps round the stuff, its sheen at the edges, and whether it's skin.
varying float v_wrap;
varying float v_sheen;
varying float v_skin;

void vertex() {
	vec4 x, y, z;
	bent_rows(CUSTOM2, CUSTOM3, x, y, z);
	v_own = VERTEX;
	v_own_normal = NORMAL;
	mat3 turn = turned(x, y, z);
	VERTEX = bent(VERTEX, x, y, z);
	NORMAL = normalize(turn * NORMAL);
	v_across = (MODELVIEW_MATRIX * vec4(turn[0], 0.0)).xyz;
	v_up = (MODELVIEW_MATRIX * vec4(turn[1], 0.0)).xyz;
	v_depth = (MODELVIEW_MATRIX * vec4(turn[2], 0.0)).xyz;
	v_colour = linear_of(COLOR.rgb);
	v_open = COLOR.a;
	v_colour2 = linear_of(CUSTOM0.rgb);
	v_kinds = int(round(CUSTOM0.a * 255.0));
	v_side = CUSTOM1.x;
	// How much a point is shared between bones: cloth creases where a body bends.
	v_bend = 1.0 - max(max(CUSTOM3.x, CUSTOM3.y), max(CUSTOM3.z, CUSTOM3.w));
}

// Where a point is on a side of the rest pose (0 facing across, 1 up, 2 forward or back).
vec2 on_side(int side, vec3 at) {
	return side == 0 ? at.zy : (side == 1 ? at.xz : at.xy);
}

void fragment() {
	vec3 normal = normalize(NORMAL);
	// Which of the two looks met here this point is: a straight edge through the triangle.
	float second = smoothstep(-0.0012, 0.0012, v_side);
	vec3 colour = mix(v_colour, v_colour2, second);
	int kind = second < 0.5 ? v_kinds / 16 : v_kinds % 16;
	// What the light makes of each stuff (Sculpt's Kind): how rough and how shiny, metal or not,
	// its sheen at the edges, light wrapping round it; how creased; which scanned cloth it is, how
	// much finer than scanned, and how strong its weave and its own light and dark.
	float roughness = 0.6;
	float specular = 0.35;
	float metal = 0.0;
	float sheen = 0.0;
	float wrap = 0.12;
	float creased = 0.0;
	float weave = 0.0;
	float grain = 0.0;
	int layer = 0;
	float finer = 1.0;
	if (kind == 0) { roughness = 0.5; specular = 0.45; sheen = 0.4; creased = 0.14; weave = 0.45; grain = 0.6; }
	else if (kind == 1) { roughness = 0.68; specular = 0.3; sheen = 0.18; creased = 0.25; layer = 1; finer = 1.5; weave = 1.0; grain = 0.2; }
	else if (kind == 2) { roughness = 0.66; specular = 0.3; creased = 0.1; layer = 1; finer = 0.6; weave = 1.2; grain = 0.3; }
	else if (kind == 3) { roughness = 0.2; specular = 0.6; }
	else if (kind == 4) { roughness = 0.3; specular = 0.5; metal = 1.0; }
	else if (kind == 5) { roughness = 0.04; specular = 0.6; }
	else if (kind == 6) { roughness = 0.5; specular = 0.35; wrap = 0.5; creased = 0.08; }
	else if (kind == 7) { roughness = 0.75; specular = 0.25; creased = 0.25; }
	else if (kind == 8) { roughness = 0.75; specular = 0.25; creased = 0.3; layer = 1; finer = 0.4; weave = 1.0; grain = 0.3; }
	else if (kind == 9) { roughness = 0.65; specular = 0.35; sheen = 0.12; creased = 0.18; layer = 2; weave = 1.4; grain = 0.6; }
	else { roughness = 0.45; specular = 0.45; sheen = 0.1; creased = 0.3; layer = 3; finer = 2.0; weave = 1.0; grain = 0.7; }

	// The cloth's creases and threads, looked up in its rest pose on the two sides it faces most
	// there, blended where they meet so that no seam shows; each side's relief leans along its two
	// directions, as the bones have turned them.
	vec3 facing = abs(v_own_normal);
	int first = facing.y > max(facing.x, facing.z) ? 1 : (facing.x > facing.z ? 0 : 2);
	int other = first == 1 ? (facing.x > facing.z ? 0 : 2) : (first == 0 ? (facing.y > facing.z ? 1 : 2) : (facing.x > facing.y ? 0 : 1));
	float most = pow(facing[first], 16.0);
	float next = pow(facing[other], 16.0);
	float share = next / (most + next);
	// Steel, plastic, a lens or skin have no threads to read.
	bool woven = weave > 0.0 || grain > 0.0;
	vec3 own_x = dFdx(v_own);
	vec3 own_y = dFdy(v_own);
	creased *= 0.6 + 4.0 * v_bend;
	float repeat = cloth_repeat[layer] * finer;
	vec3 lean = vec3(0.0);
	float wear = 0.0;
	float shade = 0.0;
	for (int pass = 0; pass < 2; pass++) {
		int side = pass == 0 ? first : other;
		float weight = pass == 0 ? 1.0 - share : share;
		// Most points face one side clearly: one look-up does.
		if (weight < 0.004) {
			continue;
		}
		vec2 on = on_side(side, v_own);
		vec2 dx = on_side(side, own_x);
		vec2 dy = on_side(side, own_y);
		vec3 along_u = side == 0 ? v_depth : v_across;
		vec3 along_v = side == 1 ? v_depth : v_up;
		vec3 towards_u = normalize(along_u - normal * dot(normal, along_u) + vec3(1e-5, 0.0, 0.0));
		vec3 towards_v = normalize(along_v - normal * dot(normal, along_v) + vec3(0.0, 1e-5, 0.0));
		vec4 folds = textureGrad(fabric, on * 1.3 + 0.13, dx * 1.3, dy * 1.3);
		vec4 threads = woven ? textureGrad(cloth, vec3(on * repeat + 0.37, float(layer)), dx * repeat, dy * repeat) : vec4(0.5, 0.5, 0.5, 1.0);
		vec2 tilt = (folds.rg - 0.5) * creased + (threads.rg * 2.0 - 1.0) / cloth_gain[layer] * weave;
		lean += (towards_u * tilt.x + towards_v * tilt.y) * weight;
		wear += folds.a * weight;
		shade += threads.b * weight;
	}
	normal = normalize(normal + lean);
	colour *= mix(1.0, shade * 2.0, grain);

	// Wear: grime and scuffs low on the legs, blotchy; snow caked on the boots and crampons.
	bool shiny = kind == 3 || kind == 4 || kind == 5;
	float low = 1.0 - smoothstep(0.12, 0.75, v_own.y);
	float grime = low * smoothstep(0.35, 0.8, wear) * (shiny ? 0.3 : 1.0);
	colour = mix(colour, colour * vec3(0.6, 0.57, 0.53) + vec3(0.012, 0.01, 0.008), grime * 0.6);
	float upward = (INV_VIEW_MATRIX * vec4(normal, 0.0)).y;
	float caked = (1.0 - smoothstep(0.0, 0.05, v_own.y)) * smoothstep(0.3, 0.8, upward) * smoothstep(0.5, 0.7, wear);
	colour = mix(colour, vec3(0.78, 0.82, 0.88), caked * 0.7);

	// Metal mirrors in its own colour.
	ALBEDO = metal > 0.5 ? clamp(colour * 1.6, 0.0, 1.0) : colour;
	METALLIC = metal;
	ROUGHNESS = mix(roughness, 0.8, caked * 0.7);
	SPECULAR = specular;
	NORMAL = normal;
	// The shade of the figure's own hollows, worked out when it was sculpted: the sky's light.
	AO = 0.25 + 0.75 * v_open;
	AO_LIGHT_AFFECT = 0.0;
	v_wrap = wrap;
	v_sheen = sheen * v_open;
	v_skin = kind == 6 ? 1.0 : 0.0;
}

void light() {
	float cosine = dot(NORMAL, LIGHT);
	// The hollows take a little of the sun's light too.
	float shade = ATTENUATION * (0.75 + 0.25 * v_open);
	float wrapped = max((cosine + v_wrap) / (1.0 + v_wrap), 0.0);
	DIFFUSE_LIGHT += LIGHT_COLOR * shade * wrapped / PI;
	// Light through the edge of an ear or a cheek, warm.
	DIFFUSE_LIGHT += LIGHT_COLOR * ATTENUATION * vec3(0.9, 0.35, 0.22) * max(0.25 - cosine, 0.0) * 0.12 * v_skin / PI;
	vec3 f0 = mix(vec3(0.16 * SPECULAR_AMOUNT * SPECULAR_AMOUNT), ALBEDO, METALLIC);
	SPECULAR_LIGHT += LIGHT_COLOR * shade * highlight(NORMAL, LIGHT, VIEW, ROUGHNESS, f0);
	// Nylon's sheen at its edges, where it's seen edge-on and the light comes round it.
	float grazing = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	SPECULAR_LIGHT += LIGHT_COLOR * ATTENUATION * max(cosine + 0.35, 0.0) * 0.6 / PI * grazing * grazing * grazing * v_sheen * (ALBEDO + 0.15);
}
