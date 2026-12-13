// A sheet over the climb (#406): frosted glass. What's behind it, blurred by the screen's own
// mipmaps (Godot blurs each level as it makes it), darkened to the night's blue, and faded in over
// the sheet's left edge so it has no hard edge against the mountain.
shader_type canvas_item;

uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(0.016, 0.027, 0.055, 0.8);
uniform float blur = 4.0;
uniform float fade = 0.2;

void fragment() {
	vec3 behind = textureLod(screen, SCREEN_UV, blur).rgb;
	vec3 glass = mix(behind, tint.rgb, tint.a);
	float edge = smoothstep(0.0, fade, UV.x);
	COLOR = vec4(glass, edge * edge * (3.0 - 2.0 * edge));
}
