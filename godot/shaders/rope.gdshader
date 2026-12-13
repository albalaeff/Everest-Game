// The fixed ropes and the climbers' ropes (#393), as today's game draws them (RopeMaterial): each
// point of a rope lies on its line and is put out round it by the rope's radius (UV2.y), or by
// enough to keep a rope a pixel and a bit across however far off it is, so a rope never breaks up
// into dashes in the distance; in the colour the game gives it (COLOR).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx, cull_disabled;

// Two and a half pixels at the thinnest: thinner, a rope drawn under scaled-up 3D with 2x MSAA
// comes and goes in dashes.
const float LEAST_PIXELS = 2.6;

void vertex() {
	float radius = UV2.y;
	// Only for an eye that sees in perspective: the sun's shadow map looks square on (orthographic),
	// from far off, and widening the rope by its pixels there cast a shadow metres wide.
	if (PROJECTION_MATRIX[3][3] < 0.5) {
		vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		float far = length(CAMERA_POSITION_WORLD - world);
		// How wide a pixel is at that distance, in metres.
		float pixel = 2.0 * far / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
		radius = max(radius, pixel * LEAST_PIXELS * 0.5);
	}
	VERTEX += NORMAL * radius;
}

void fragment() {
	ALBEDO = COLOR.rgb;
	ROUGHNESS = 0.8;
	SPECULAR = 0.35;
	BACKLIGHT = COLOR.rgb * 0.1;
}
