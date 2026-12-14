// What the hazards raise (#315): the ice dust off a serac's fall, the snow sloughing off its top, an
// avalanche's powder cloud, a snow bridge's snow. Each instance is a soft puff facing the eye, its
// middle where Hazards.cs has it (the instance's place), stood square to the ground under it and
// sized by its radius (the instance's up, as long as the radius), and how far above that ground it is,
// how much of it shows, its own seed and how white it is in INSTANCE_CUSTOM. Lit as the snow in the air is (snow_light.gdshaderinc),
// once a corner, with much of the light spread evenly through it as a cloud's many grains spread it;
// ice dust a little bluer and greyer than snow. A puff the eye is inside fades away, so a cloud the
// eye is in doesn't stack up dozens of layers in front of it: Hazards.cs whitens the view instead.
// Where a puff meets the ground it thins away, so a puff born on the snow shows no hard line where
// the snow cuts it: the ground under its middle taken as a plane (PuffGround.cs), not the scene's
// depth, which once read costs the Mobile renderer a depth resolve every frame for good.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform;

#include "res://shaders/snow_light.gdshaderinc"

// A tiling noise (Noise.cs), for the puffs' billows.
uniform sampler2D noise : filter_linear_mipmap, repeat_enable;
// How much of the light the puffs send on through towards the eye, as fine powder does.
uniform float through = 0.4;
// The farthest a puff is drawn, in metres from the eye, fading from three quarters of it.
uniform float farthest = 900.0;
// How bright a thick cloud of it is lit, over one grain's light: many grains, each lighting the
// next, send back about what a snowfield does, its sunlit side as bright.
uniform float bright = 1.7;
varying vec3 puff_colour;
varying float seen;
varying vec2 billow;
varying float spin;
varying float size;
// The ground under the puff, a plane in the view's space: which way it faces, and its offset.
varying flat vec4 ground;

void vertex() {
	vec3 middle = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	float radius = length(MODEL_MATRIX[1].xyz);
	vec3 up = MODEL_MATRIX[1].xyz / max(radius, 1e-4);
	float above = INSTANCE_CUSTOM.x;
	float shows = INSTANCE_CUSTOM.y;
	float seed = INSTANCE_CUSTOM.z;
	float snow = INSTANCE_CUSTOM.w;
	vec3 eye = INV_VIEW_MATRIX[3].xyz;
	vec3 to_eye = eye - middle;
	float distance = length(to_eye);
	to_eye /= max(distance, 1e-4);
	// Turned by its seed, so no two show the same billows.
	float turn = seed * 6.2831853;
	vec2 corner = VERTEX.xy * 2.0;
	corner = vec2(corner.x * cos(turn) - corner.y * sin(turn), corner.x * sin(turn) + corner.y * cos(turn));
	vec3 centre = (VIEW_MATRIX * vec4(middle, 1.0)).xyz;
	VERTEX = centre + vec3(corner * radius, 0.0);
	NORMAL = vec3(0.0, 0.0, 1.0);
	vec3 facing = (VIEW_MATRIX * vec4(up, 0.0)).xyz;
	vec3 under = (VIEW_MATRIX * vec4(middle - vec3(0.0, above, 0.0), 1.0)).xyz;
	ground = vec4(facing, -dot(facing, under));
	// Inside it, or nearly, it fades: the view is whitened instead.
	float inside = smoothstep(0.35 * radius, 1.1 * radius, distance);
	float far = 1.0 - smoothstep(0.75 * farthest, farthest, distance);
	seen = shows * inside * far;
	// Lighter on its top and its sunny side, darker under it, a corner at a time: the billows' own
	// shading across the puff.
	vec3 reach = (INV_VIEW_MATRIX * vec4(corner * radius, 0.0, 0.0)).xyz / max(radius, 1e-3);
	float shading = 0.82 + 0.18 * reach.y + 0.12 * dot(reach, sun_direction);
	vec3 light = grain_light(middle, to_eye, through) * bright * shading;
	vec3 dust = vec3(0.86, 0.92, 0.98);
	puff_colour = light * mix(dust, vec3(1.0), snow);
	billow = UV + vec2(seed * 7.31, seed * 3.17);
	spin = seed;
	size = radius;
}

void fragment() {
	vec2 at = UV * 2.0 - 1.0;
	float r = length(at);
	// A soft ball, its edge torn by the noise's billows, drifting slowly.
	float n = texture(noise, billow * 0.45 + vec2(TIME * 0.015, spin)).r;
	float m = texture(noise, billow * 1.3 - vec2(spin, TIME * 0.03)).r;
	float edge = 1.0 - smoothstep(0.25 + 0.35 * n, 1.0, r + 0.25 * (m - 0.5));
	float body = edge * (0.75 + 0.5 * n);
	// How far the eye's ray goes on past this pixel of the puff before it meets the ground, in
	// metres, over half the puff's size: none under the ground, and as far as you like where the ray
	// rises off it.
	float over = dot(ground.xyz, VERTEX) + ground.w;
	float falls = -dot(ground.xyz, normalize(VERTEX));
	float apart = over <= 0.0 ? 0.0 : (falls > 1e-4 ? over / falls : 1e4);
	float soft = clamp(apart / max(0.5 * size, 0.05), 0.0, 1.0);
	ALBEDO = puff_colour * (0.9 + 0.2 * m);
	ALPHA = clamp(body * seen * soft, 0.0, 1.0);
}
