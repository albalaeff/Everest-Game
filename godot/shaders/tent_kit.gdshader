// What's in and round a camp's tent (#454): the kit inside, the guy lines, stones, stakes and snow
// banks outside, in the colours today's game gives them (COLOR, sRGB), metal shining. Inside, the
// sky's light doesn't reach it: what comes through the fly and the inner tent from all round
// above lights it instead, gold, with the lantern's.
shader_type spatial;
render_mode cull_disabled;

#include "res://shaders/tent.gdshaderinc"

uniform float metal = 0.0;
// 1 for what's inside the tent, 0 for what's out in the open.
uniform float indoors = 0.0;
uniform vec3 shelter = vec3(0.1, 0.08, 0.05);

void fragment() {
	vec3 colour = tent_linear(COLOR.rgb);
	ALBEDO = colour;
	METALLIC = metal;
	ROUGHNESS = mix(0.82, 0.32, metal);
	SPECULAR = 0.5;
	AO = 1.0 - 0.9 * indoors;
	vec3 up = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	EMISSION = colour * shelter * (0.62 + 0.38 * up.y) * indoors;
}
