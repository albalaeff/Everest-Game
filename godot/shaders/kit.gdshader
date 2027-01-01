// The climbers' kit along the route (#393): the ladders, the anchors, the ropes and the tents, in
// the colours today's game gives them (COLOR), metal shining where it shines (UV2.x).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx, cull_disabled;

#include "res://shaders/cloth_scan.gdshaderinc"
varying vec3 local_pos;
varying vec3 local_normal;

void vertex() {
	local_pos = VERTEX;
	local_normal = NORMAL;
}

uniform float metal = 1.0;
uniform float cloth = 0.0;

void fragment() {
	float shine = clamp(UV2.x, 0.0, 1.0);
	ALBEDO = COLOR.rgb;
	METALLIC = shine * metal;
	ROUGHNESS = mix(mix(0.75, 0.9, cloth), 0.3, shine);
	// Object coordinates keep the weave and scuffs attached to moving kit.
	vec3 n = abs(local_normal);
	vec2 p = n.y > max(n.x, n.z) ? local_pos.xz : (n.x > n.z ? local_pos.zy : local_pos.xy);
	float width = max(length(dFdx(p)), length(dFdy(p)));
	float close = 1.0 - smoothstep(.002, .011, width);
	if (shine < .5) {
		vec3 sling = scanned_fabric(p, 2);
		ALBEDO *= 1.0 + .72 * sling.b;
		ROUGHNESS -= .12 * sling.b;
	} else {
		// Brushing and broken abrasion lines on the light alloy, along the extrusion.
		float run = p.y * 28.0;
		float grain = p.x * 1850.0 + .73 * sin(run);
		float polish = .5 + .5 * sin(run * .67 + 2.3 * sin(p.x * 75.0));
		float brush = sin(grain) * sin(grain * .37 + run) * (1.0 - smoothstep(.0005, .0017, width));
		float wear = close * (polish - .5);
		ALBEDO *= 1.0 + .09 * brush + .15 * wear;
		ROUGHNESS += .075 * brush - .18 * wear;
	}
	SPECULAR = 0.5;
	// A tent's fabric glows a little with the light through it.
	BACKLIGHT = COLOR.rgb * 0.35 * cloth;
}
