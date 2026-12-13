// A sheet over the climb (#406): dark frosted glass down the right of the screen. What's behind it,
// blurred by the screen's own mipmaps (Godot blurs each level as it makes it) and darkened nearly to
// the night, so its words and pictures read over sunlit snow; a hairline of light down its left
// edge, and left of that a soft shadow on the mountain, `shadow` of the rect's width, so the sheet
// stands clear of the scene rather than fading into it.
shader_type canvas_item;

uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(0.027, 0.043, 0.078, 0.9);
uniform float blur = 4.5;
uniform float shadow = 0.05;
uniform float rim = 0.003;

void fragment() {
	if (UV.x < shadow) {
		float share = UV.x / shadow;
		COLOR = vec4(0.0, 0.0, 0.0, 0.42 * share * share);
	} else {
		vec3 behind = textureLod(screen, SCREEN_UV, blur).rgb;
		vec3 glass = mix(behind, tint.rgb, tint.a);
		float edge = 1.0 - smoothstep(0.0, rim, UV.x - shadow);
		COLOR = vec4(mix(glass, vec3(1.0), edge * 0.22), 1.0);
	}
}
