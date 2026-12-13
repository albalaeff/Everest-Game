// The climbers' kit along the route (#393): the ladders, the anchors, the ropes and the tents, in
// the colours today's game gives them (COLOR), metal shining where it shines (UV2.x).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx, cull_disabled;

uniform float metal = 1.0;
uniform float cloth = 0.0;

void fragment() {
	float shine = clamp(UV2.x, 0.0, 1.0);
	ALBEDO = COLOR.rgb;
	METALLIC = shine * metal;
	ROUGHNESS = mix(mix(0.75, 0.9, cloth), 0.3, shine);
	SPECULAR = 0.5;
	// A tent's fabric glows a little with the light through it.
	BACKLIGHT = COLOR.rgb * 0.35 * cloth;
}
