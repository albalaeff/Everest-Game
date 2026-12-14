// The ring on the ice where the next pick would go (#456), while the coach teaches a face climbed by
// hand: its colour how the pick would bite there (green soundly, amber poorly, red not at all), a dot
// at its middle, and a soft glow round it, breathing a little so it reads against the ice.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

uniform vec4 colour : source_color = vec4(0.49, 0.89, 0.6, 1.0);
uniform float now = 0.0;

void fragment() {
	vec2 at = UV * 2.0 - 1.0;
	float r = length(at);
	float breath = 0.5 + 0.5 * sin(now * 4.0);
	float ring = smoothstep(0.56, 0.64, r) * (1.0 - smoothstep(0.78, 0.86, r));
	float dot_ = 1.0 - smoothstep(0.12, 0.2, r);
	float glow = (1.0 - smoothstep(0.4, 1.0, r)) * (0.16 + 0.1 * breath);
	ALBEDO = colour.rgb;
	ALPHA = clamp(max(max(ring, dot_), glow), 0.0, 1.0) * colour.a;
}
