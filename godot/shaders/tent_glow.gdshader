// What gives its own light in a tent (#454, today's GlowMaterial): the stove's flame and the
// lantern's globe, each point its colour (COLOR, sRGB), as bright as `strength` makes it: no
// brighter by day than what's round it once the eye is used to it, and dazzling at night.
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

#include "res://shaders/tent.gdshaderinc"

uniform float strength = 1.6;

void fragment() {
	ALBEDO = tent_linear(COLOR.rgb) * strength;
}
