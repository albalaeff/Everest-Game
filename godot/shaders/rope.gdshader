// The fixed ropes and the anchors' knots (#393, #453), as today's game draws them (RopeMaterial):
// each point of a rope lies on its line (VERTEX) and is put out round it (CUSTOM0.xyz) by the rope's
// radius (CUSTOM1.w), or by enough to keep a rope a pixel and a half across however far off it is,
// so a rope never breaks up into dashes in the distance. Close to, the sheath's yarns are seen (the
// braid, RopeBraid): wound round the core, their tracers a light and a dark colour, their grooves in
// shade; seen from far off, where the rope is drawn wider than it is, the braid fades into the
// rope's colour (COLOR, linear).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx, cull_back;

// The sheath's pattern once round the rope (x) and as far along it (y): the slopes of the yarn on
// top in red and green, the tracers in blue, the yarn's height in alpha.
uniform sampler2D braid : repeat_enable, filter_linear_mipmap;

// A pixel and a half at the thinnest: a little more than today's 1.3, for the 3D drawn at 75 %
// and scaled up.
const float LEAST_PIXELS = 1.5;
// How long the braid is along the rope, once round it, in metres (RopeBraid.Metres).
const float BRAID_METRES = 0.028;

varying vec3 v_ahead;
varying vec2 v_braid;
varying float v_sharp;

void vertex() {
	vec3 across = normalize(CUSTOM0.xyz);
	float own = CUSTOM1.w;
	float radius = own;
	// Only for an eye that sees in perspective: the sun's shadow map looks square on (orthographic),
	// from far off, and widening the rope by its pixels there cast a shadow metres wide.
	if (PROJECTION_MATRIX[3][3] < 0.5) {
		vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		float far = length(CAMERA_POSITION_WORLD - world);
		// How wide a pixel is at that distance, in metres. The projection's height scale is
		// negative here (Godot flips the picture for Vulkan).
		float pixel = 2.0 * far / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
		radius = max(radius, pixel * LEAST_PIXELS * 0.5);
	}
	v_sharp = own / max(radius, 1e-6);
	VERTEX += across * radius;
	NORMAL = across;
	v_ahead = mat3(MODELVIEW_MATRIX) * CUSTOM1.xyz;
	v_braid = vec2(CUSTOM2.x, CUSTOM0.w / BRAID_METRES);
}

void fragment() {
	vec3 normal = normalize(NORMAL);
	vec3 ahead = normalize(v_ahead - normal * dot(v_ahead, normal) + vec3(1e-6, 0.0, 0.0));
	vec3 aside = cross(normal, ahead);
	vec4 yarn = texture(braid, v_braid);
	// The yarn's slopes tip the normal along the rope and round it.
	float sharp = smoothstep(0.25, 0.9, v_sharp);
	NORMAL = normalize(normal + (ahead * (yarn.r - 0.5) + aside * (yarn.g - 0.5)) * 1.6 * sharp);
	vec3 colour = COLOR.rgb;
	vec3 tracer = yarn.b > 0.75 ? colour * 0.18 : mix(colour, vec3(0.92, 0.92, 0.88), 0.75);
	colour = mix(colour, tracer, step(0.25, yarn.b) * sharp);
	colour *= mix(1.0, 0.55 + 0.45 * yarn.a, sharp);
	ALBEDO = colour;
	ROUGHNESS = 0.8;
	SPECULAR = 0.35;
	BACKLIGHT = colour * 0.1;
}
