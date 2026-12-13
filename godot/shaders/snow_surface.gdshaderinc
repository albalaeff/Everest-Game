// The glacier's top surface round the ice towers (#407), as TopSurface bakes it: R32F heights a
// cell, row by row up the z axis, nothing (-1e4) where nothing was laid. The drift rides it, and
// the soft puffs fade out where they'd go into it, so a puff's card never shows a hard edge where
// it meets the snow or a tower's wall.
uniform sampler2D surface : filter_nearest, repeat_disable;
uniform vec2 surface_origin;
uniform float surface_cell = 0.5;
uniform ivec2 surface_size = ivec2(0);

float surface_at(ivec2 cell) {
	if (cell.x < 0 || cell.y < 0 || cell.x >= surface_size.x || cell.y >= surface_size.y) {
		return -1e4;
	}
	return texelFetch(surface, cell, 0).r;
}

// The surface's height under a point, between its four nearest cells' centres.
float ground_at(vec2 xz) {
	vec2 cell = (xz - surface_origin) / surface_cell - 0.5;
	ivec2 c0 = ivec2(floor(cell));
	vec2 f = cell - vec2(c0);
	float a = surface_at(c0);
	float b = surface_at(c0 + ivec2(1, 0));
	float c = surface_at(c0 + ivec2(0, 1));
	float d = surface_at(c0 + ivec2(1, 1));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// How high a point of a puff's card is over the surface, worked out at its corners: a card is flat,
// and so, near enough, is the snow it meets, so between them it goes as the corners' heights do.
float card_over_surface(vec3 view_point, mat4 inverse_view) {
	vec3 world = (inverse_view * vec4(view_point, 1.0)).xyz;
	return world.y - ground_at(world.xz);
}
