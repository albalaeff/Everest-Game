shader_type canvas_item;

// The shade behind the screens' words (#406, docs/design/godot-interface.md): the night, darkest
// at the screen's left edge, still dark over the column of words, then gone well before the right
// edge, so the mountain shows whole beside the words; a little more along the bottom, behind the
// hints. Dithered, so a dark gradient over a bright sky shows no bands.

uniform vec2 size = vec2(1920.0, 1080.0);
uniform vec3 night = vec3(0.0157, 0.0275, 0.0549);
uniform float at_edge = 0.86;
uniform float at_words = 0.72;
// Where the shade over the words starts to fade, and where it's gone, in pixels from the left.
uniform float words_end = 820.0;
uniform float fade_end = 1320.0;
// How high the shade along the bottom reaches, in pixels, and how dark it is at the bottom edge.
uniform float bottom = 220.0;
uniform float at_bottom = 0.3;

void fragment() {
	vec2 at = UV * size;
	float across = at.x < words_end
		? mix(at_edge, at_words, smoothstep(0.0, words_end, at.x))
		: at_words * (1.0 - smoothstep(words_end, fade_end, at.x));
	float below = at_bottom * smoothstep(size.y - bottom, size.y, at.y);
	float shade = 1.0 - (1.0 - across) * (1.0 - below);
	float noise = fract(sin(dot(floor(at), vec2(12.9898, 78.233))) * 43758.5453);
	COLOR = vec4(night, clamp(shade + (noise - 0.5) / 255.0, 0.0, 1.0));
}
