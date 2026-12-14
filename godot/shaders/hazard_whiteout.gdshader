// The view whitened inside an avalanche's powder cloud (#315): a veil over the whole picture, in the
// cloud's own light, as thick as the powder round the eye is, the far thicker than the near so what's
// within arm's reach still shows a little. One quad before the camera, drawn last.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, fog_disabled, skip_vertex_transform;

uniform vec3 colour = vec3(0.9);
uniform float thick = 0.0;

void vertex() {
	// Over the whole screen, whatever the camera.
	POSITION = vec4(VERTEX.xy * 2.0, 0.0, 1.0);
}

void fragment() {
	vec2 at = SCREEN_UV * 2.0 - 1.0;
	// A little thinner in the middle of the view, where the eye looks through the nearest powder.
	float veil = thick * (0.85 + 0.15 * dot(at, at));
	ALBEDO = colour;
	ALPHA = clamp(veil, 0.0, 0.97);
}
