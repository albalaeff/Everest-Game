// The real walls and peaks round the glacier (#319): their mesh is the real ground a seventh its size
// (src/Core/Peaks), so the patterns here are worked out on the real map's metres, as the mountains
// have them: snow wherever it holds, steeper faces higher up; flutings cut down the steep faces,
// read off the face itself, never laid from above; dark schist and paler granite in bands; the
// lower glacier's rubble and the dry slopes round Base Camp below the spring's snow line.
// UV.x is the real height a point stands for, in metres over the sea; UV.y how far off it counts.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

uniform sampler2D noise : filter_linear_mipmap, repeat_enable;
uniform sampler2D cliff_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_rough : hint_roughness_r, filter_linear_mipmap, repeat_enable;
// The same scans read far off, where they're seldom seen at a slant: without the anisotropic
// filter's extra reads.
uniform sampler2D cliff_albedo_far : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D cliff_normal_far : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rubble_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rubble_rough : hint_roughness_r, filter_linear_mipmap, repeat_enable;
// The game's metres to the map's: the walls are a seventh their real size.
uniform float real = 7.0;
// The rock's scan, in the game's metres, near and, five times bigger and turned a quarter, far off,
// taking over from `cliff_far` to three times as far (#459's lesson: a small scan far off hatches).
uniform float cliff_metres = 24.0;
uniform float cliff_far = 300.0;
uniform float rubble_metres = 9.0;
uniform vec3 snow_tint : source_color = vec3(0.94, 0.955, 0.985);
// How much higher the far peaks stand seen from where the eye is (PeakFit.Lift), in metres.
uniform float lift = 0.0;
// Off, the faces are drawn without their flutings, strata and rock scans: for timing (peaks_detail).
uniform bool detail = true;

// Less than this of a plane in a two-plane blend isn't read at all: with the eighth power below,
// a face within 33 degrees of a plane's axis is read off that plane alone.
const float PLANE_MIN = 0.03;
// The rock's scans blend off the two planes only where the lesser shows more than this (from 38 to
// 52 degrees off a plane's axis).
const float ROCK_PLANE_MIN = 0.12;
// The fine flutings fade out between these distances, in the game's metres, and aren't read beyond.
const vec2 FINE_FADE = vec2(1500.0, 2500.0);

varying vec3 v_world;
varying vec3 v_normal;
varying float v_altitude;

void vertex() {
	// The far peaks lifted by where the eye is on the route (PeakFit.Lift), as much as each point
	// counts as far off (UV.y).
	VERTEX.y += lift * UV.y;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_altitude = UV.x;
}

vec2 slope(vec4 texel) {
	return texel.rg * 2.0 - 1.0;
}

// The far scan uses (-v, u). OpenGL green is towards decreasing v, so
// its red points up the face and green runs against the near scan's red.
vec2 turned_slope(vec4 texel) {
	vec2 xy = slope(texel);
	return vec2(-xy.y, xy.x);
}

void fragment() {
	vec3 p = v_world;
	vec3 r = p * real;
	vec3 n = normalize(v_normal);
	float altitude = v_altitude;
	float eye = length(VERTEX);
	float steep = 1.0 - n.y;

	// A face is read off the two upright planes, each as much as the face looks along it: x faces
	// off the x plane, z faces off the z plane.
	vec2 facing = abs(n.xz) + 0.001;
	facing *= facing;
	facing *= facing;
	facing *= facing;
	facing /= facing.x + facing.y;
	bool x_shows = facing.x > PLANE_MIN;
	bool z_shows = facing.y > PLANE_MIN;

	// Patterns wider than any scan, on the map's metres: the snow's patches over a few hundred
	// metres and a few kilometres.
	vec4 broad = texture(noise, r.xz * 0.00012);
	vec4 patch = texture(noise, r.xz * 0.0007 + vec2(0.31, 0.57));

	// Flutings and ribs: tens of metres across a face, hundreds long down it, as the avalanches
	// and the spindrift cut them; and the strata, long across the face, a few tens high.
	// None of them shows on what lies back (nothing below `faced`'s start), and the fine ones not
	// far off: there they aren't read.
	bool patterned = detail && steep + fwidth(steep) > 0.1;
	float fine = 1.0 - smoothstep(FINE_FADE.x, FINE_FADE.y, eye);
	bool fine_shows = patterned && fine > 0.0;
	vec4 flutes = vec4(0.5);
	vec4 fine_flutes = vec4(0.5);
	vec4 strata = vec4(0.5);
	if (patterned && x_shows) {
		flutes += (texture(noise, vec2(r.z * 0.004, r.y * 0.00045 + broad.b)) - 0.5) * facing.x;
		strata += (texture(noise, vec2(r.z * 0.0007, r.y * 0.0038 + broad.g * 1.3 + flutes.g * 0.45 + patch.a * 0.3)) - 0.5) * facing.x;
		if (fine_shows) {
			fine_flutes += (texture(noise, vec2(r.z * 0.013, r.y * 0.0016 + patch.b)) - 0.5) * (facing.x * fine);
		}
	}
	if (patterned && z_shows) {
		flutes += (texture(noise, vec2(r.x * 0.004, r.y * 0.00045 + broad.b)) - 0.5) * facing.y;
		strata += (texture(noise, vec2(r.x * 0.0007, r.y * 0.0038 + broad.g * 1.3 + flutes.g * 0.45 + patch.a * 0.3)) - 0.5) * facing.y;
		if (fine_shows) {
			fine_flutes += (texture(noise, vec2(r.x * 0.013, r.y * 0.0016 + patch.b)) - 0.5) * (facing.y * fine);
		}
	}
	float faced = smoothstep(0.12, 0.5, steep);
	float cut = ((flutes.b - 0.5) * 1.4 + (fine_flutes.b - 0.5) * 0.9) * faced;

	// The snow: on what lies back, holding to steeper faces the higher they stand; down the steep
	// faces along the flutings' ribs and out of their gullies; patchy and then gone below the
	// spring's snow line, which wanders round Base Camp's height.
	float holds = mix(0.66, 0.42, smoothstep(5600.0, 7000.0, altitude));
	// On a rock face the snow lies on the ledges, along the strata; high on a steep snow face the
	// rock breaks through in bands and ribs (Lhotse's face, its Yellow Band), where the strata say.
	float ledges = (strata.g - 0.5) * 0.3 * smoothstep(0.3, 0.6, steep);
	// Low down, where the slopes are the moraines' gravel, the snow doesn't keep to ribs.
	float ribs = cut * 0.22 * mix(0.25, 1.0, smoothstep(5500.0, 6000.0, altitude));
	float lying = n.y + (patch.b - 0.5) * 0.14 + (broad.b - 0.5) * 0.1 + ribs + ledges;
	float snow = smoothstep(holds - 0.05, holds + 0.05, lying);
	float bands = smoothstep(0.62, 0.72, strata.b + (fine_flutes.b - 0.5) * 0.35 + (patch.r - 0.5) * 0.2);
	snow *= 1.0 - bands * smoothstep(0.16, 0.3, steep) * smoothstep(6400.0, 7000.0, altitude) * 0.9;
	float line = altitude + (patch.g - 0.5) * 420.0 + (broad.r - 0.5) * 300.0;
	snow *= smoothstep(5280.0, 5700.0, line);
	// Rubble on what lies back low down: the lower glacier's and the moraines'.
	float rubble = (1.0 - snow) * smoothstep(0.72, 0.86, n.y) * (1.0 - smoothstep(5450.0, 5750.0, line));

	// The rock: dark schist, paler granite in bands and in the high cliffs, the scanned rock's grain
	// near and its bigger version far off.
	float far_share = smoothstep(cliff_far, cliff_far * 3.0, eye);
	vec3 grain_colour = vec3(0.5);
	vec3 grain = vec3(0.0);
	// Only the near projections need roughness maps. Keep the broad response
	// on distant faces and under any snow.
	float cliff_roughness = 0.88;
	float rubble_roughness = 0.88;
	float rock_shows = 1.0 - snow - rubble;
	if (detail && rock_shows + fwidth(rock_shows) > 0.001) {
		vec2 at_x = vec2(p.z, -p.y) / cliff_metres;
		vec2 at_z = vec2(p.x, -p.y) / cliff_metres;
		vec2 far_x = vec2(-at_x.y, at_x.x) * 0.2 + vec2(0.73, 0.59);
		vec2 far_z = vec2(-at_z.y, at_z.x) * 0.2 + vec2(0.73, 0.59);
		// The near scan isn't read where only the far one shows, nor the far one near; and the
		// grain is read off both planes only where the face looks within a few degrees of halfway
		// between them.
		bool near_shows = far_share < 1.0;
		bool far_shows = far_share > 0.0;
		vec2 grained = max(facing - ROCK_PLANE_MIN, 0.0);
		grained /= grained.x + grained.y;
		vec3 colour = vec3(0.0);
		// The x-facing projection reads (z, -y), the z-facing one (x, -y).
		// Combine the slopes in world space, where green points up on both.
		vec2 slope_x = vec2(0.0);
		vec2 slope_z = vec2(0.0);
		if (grained.x > 0.0) {
			if (near_shows) {
				colour += texture(cliff_albedo, at_x).rgb * (grained.x * (1.0 - far_share));
				slope_x += slope(texture(cliff_normal, at_x)) * (grained.x * (1.0 - far_share));
				cliff_roughness += (texture(cliff_rough, at_x).r - 0.88) * (0.35 * grained.x * (1.0 - far_share));
			}
			if (far_shows) {
				colour += texture(cliff_albedo_far, far_x).rgb * (grained.x * far_share);
				slope_x += turned_slope(texture(cliff_normal_far, far_x)) * (grained.x * far_share);
			}
		}
		if (grained.y > 0.0) {
			if (near_shows) {
				colour += texture(cliff_albedo, at_z).rgb * (grained.y * (1.0 - far_share));
				slope_z += slope(texture(cliff_normal, at_z)) * (grained.y * (1.0 - far_share));
				cliff_roughness += (texture(cliff_rough, at_z).r - 0.88) * (0.35 * grained.y * (1.0 - far_share));
			}
			if (far_shows) {
				colour += texture(cliff_albedo_far, far_z).rgb * (grained.y * far_share);
				slope_z += turned_slope(texture(cliff_normal_far, far_z)) * (grained.y * far_share);
			}
		}
		grain_colour = colour;
		grain = vec3(slope_z.x, slope_x.y + slope_z.y, slope_x.x);
		grain -= n * dot(n, grain);
	}
	float granite = smoothstep(0.5, 0.78, strata.b + smoothstep(6300.0, 7400.0, altitude) * 0.2);
	vec3 rock = mix(vec3(0.075, 0.068, 0.066), vec3(0.18, 0.155, 0.135), strata.r * 0.3 + fine_flutes.g * 0.35 + broad.a * 0.2 + patch.g * 0.15);
	rock = mix(rock, vec3(0.32, 0.285, 0.24), 0.4 * granite);
	rock *= 0.65 + 0.7 * dot(grain_colour, vec3(0.333));

	vec3 rubble_colour = vec3(0.0);
	if (rubble + fwidth(rubble) > 0.001) {
		vec2 at_rubble = p.xz / rubble_metres;
		rubble_colour = texture(rubble_albedo, at_rubble).rgb * vec3(0.95, 0.92, 0.88) * (0.85 + 0.3 * patch.r);
		if (detail && far_share < 1.0) {
			rubble_roughness = mix(0.88, texture(rubble_rough, at_rubble).r, 0.35 * (1.0 - far_share));
		}
	}

	// The shape: the ribs across the face, the rock's grain on it, the snow's own smooth lie.
	vec3 across = normalize(vec3(facing.y * sign(n.z) + 0.001, 0.0, -facing.x * sign(n.x)));
	vec3 ribbed = normalize(n + across * ((flutes.r - 0.5) * 1.6 + (fine_flutes.r - 0.5) * 1.0) * faced);
	vec3 rocky = normalize(ribbed + grain * 0.45);
	vec3 snowy = normalize(ribbed + vec3(patch.r - 0.5, 0.0, patch.g - 0.5) * 0.12);
	vec3 shape = normalize(mix(mix(rocky, n, rubble), snowy, snow));

	// On the steep faces the snow is wind-packed firn and ice, greyer and bluer, streaked down the
	// flutings: Lhotse's face, Nuptse's.
	vec3 snow_colour = snow_tint * (0.9 + 0.1 * patch.a);
	snow_colour = mix(snow_colour, vec3(0.62, 0.7, 0.8), faced * (0.3 + 0.4 * fine_flutes.a + 0.25 * flutes.a));
	vec3 colour = rock * rock_shows + rubble_colour * rubble + snow_colour * snow;
	// A gully holds less of the sky than the rib beside it.
	float open = 1.0 - 0.4 * smoothstep(0.0, -0.45, cut);
	ALBEDO = colour;
	ROUGHNESS = cliff_roughness * rock_shows + rubble_roughness * rubble + 0.62 * snow;
	SPECULAR = mix(0.35, 0.5, snow);
	NORMAL = normalize((VIEW_MATRIX * vec4(shape, 0.0)).xyz);
	AO = open;
	AO_LIGHT_AFFECT = 0.0;
}
