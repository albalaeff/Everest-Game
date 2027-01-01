// The glacier's ground and its ice towers (#393): scanned snow where the ground lies back, bare ice
// where it stands up, bluer and darker the deeper into a crevasse, rubble on the moraine and rock
// where the valley's walls come down, as today's game decides them (GroundMaterial), lit by Godot:
// the sun's shadows, the sky's light and its reflections, and the snow's rounded drifts.
//
// The snow down the trail is pressed down by boots for real: a map of how deep each centimetre is
// pressed (SnowPrints) is read here, the eye sees down into each print and across its floor, its
// walls take their slopes from the map, and the sun is shaded by the wall on its side.
//
// The meshes are made when the level loads, in world space, from the C# core's Icefall as today's
// game makes them (src/World/Glacier.cs, #452), with its numbers packed where the glTF importer
// kept the exported ones': UV = (depth into a crevasse, metres; side of the trail, metres), UV2 =
// (kind: bare ice > 0, trodden < 0; stone: rubble to 1, bedrock to 2), COLOR.a = how much of the
// sky the point sees.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

uniform sampler2D snow_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D snow_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D snow_rough : hint_roughness_r, filter_linear_mipmap, repeat_enable;
uniform sampler2D drift_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D drift_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D drift_rough : hint_roughness_r, filter_linear_mipmap, repeat_enable;
uniform sampler2D ice_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D ice_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D ice_rough : hint_roughness_r, filter_linear_mipmap, repeat_enable;
uniform sampler2D rubble_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rubble_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rubble_rough : hint_roughness_r, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_rough : hint_roughness_r, filter_linear_mipmap, repeat_enable;
// A tiling noise for patterns wider than any texture: where the drifts lie, old snow and new.
uniform sampler2D noise : filter_linear_mipmap, repeat_enable;
// The ice's relief (Relief.cs): the scallops' slopes in red and green, the swells' in blue and alpha.
uniform sampler2D relief : filter_linear_mipmap_anisotropic, repeat_enable;
// The drift tile (Relief.Snow): negative slopes in red and green, height in blue.
uniform sampler2D drifts : filter_linear_mipmap, repeat_enable;

// The prints' map: a layer for each 5.12 m up the valley, 2.56 m to each side of the trail's
// centre, a centimetre a texel; how deep the snow is pressed, 1 for 10 cm.
uniform sampler2DArray prints : filter_linear_mipmap, repeat_disable;
uniform bool prints_on = false;
uniform float prints_from = 0.0;
uniform float prints_layers = 1.0;
// Off the trail's own map (#338): the patches pressed anywhere on the glacier, as big as its
// layers, and which is where, a patch's width across and a layer up the valley a texel, its slot
// and 1 (0 for none), print_columns of them to each side of the trail's own.
uniform sampler2DArray print_patches : filter_linear_mipmap, repeat_disable;
uniform sampler2D print_index : filter_nearest, repeat_disable;
uniform float print_columns = 0.0;
// How far the route runs across the physics' plane, for the trail's bends (TrailShape).
uniform float trail_span = 281.0;
// Where the sun is, towards it: its shade down in the prints.
global uniform vec3 sun_direction;
// The light gone into the ice that comes back out of it, by the hour (Daylight.SetHour).
global uniform vec3 ice_glow;
// From how far off, metres, the ground is drawn without its finest detail (Graphics.Far): 0 never.
global uniform float ground_far;

// Each texture's size on the ground, metres.
uniform float snow_metres = 2.5;
uniform float drift_metres = 3.2;
uniform float ice_metres = 3.0;
uniform float rubble_metres = 1.6;
uniform float rock_metres = 3.5;
// 1 paints the packed numbers instead (red: depth / 3 m; green: snow; blue: how much the ground lies back).
uniform int debug_view = 0;
uniform vec3 snow_tint : source_color = vec3(0.96, 0.97, 1.0);
uniform vec3 ice_weathered : source_color = vec3(0.82, 0.91, 0.94);
// Clear ice, as today's game has it: bluer on a flat than down a wall.
uniform vec3 ice_clear_wall : source_color = vec3(0.46, 0.76, 0.86);
uniform vec3 ice_clear_flat : source_color = vec3(0.36, 0.64, 0.8);
uniform vec3 ice_deep : source_color = vec3(0.05, 0.27, 0.45);

const float PRINT_REACH = 2.56;
const float PRINT_LAYER = 5.12;
const float PRINT_DEEPEST = 0.1;
// How far from the eye the eye sees down into the prints; past it they're only their shading.
const float PRINT_NEAR = 24.0;
// How much stronger than the scan the ice's relief is: the scan is of a flat sample, a serac's
// face is rougher; and how much gentler the wind's ripples are than theirs.
const float ICE_RELIEF = 1.8;
const float RIPPLES = 0.6;
// The snow scans' roughness on average, for the snow too far off to read it (#398).
const float SNOW_ROUGH = 0.51;
const float DRIFT_ROUGH = 0.71;
// Less than this of a plane in a triplanar blend isn't read at all (#398).
const float PLANE_MIN = 0.002;
// The rock's scan far off: read five times bigger, taking over from 30 to 90 m (#459).
const float ROCK_FAR = 0.2;
const float ROCK_FAR_FROM = 30.0;
const float ROCK_FAR_TO = 90.0;

varying vec3 v_world;
varying vec3 v_normal;
varying vec2 v_depth_side;
varying vec2 v_kind_stone;
varying float v_open;
// How much of the sun reaches a point down in a print, past its walls (fragment to light).
varying float v_sunlit;

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_depth_side = UV;
	v_kind_stone = UV2;
	v_open = COLOR.a;
}

vec3 unpack(vec4 texel) {
	vec2 xy = texel.rg * 2.0 - 1.0;
	return vec3(xy, sqrt(max(1.0 - dot(xy, xy), 0.0)));
}

// A normal map's normal with its slopes made `strength` times as steep.
vec3 unpack_scaled(vec4 texel, float strength) {
	vec3 t = unpack(texel);
	return normalize(vec3(t.xy * strength, t.z));
}

float axis_sign(float value) {
	return value < 0.0 ? -1.0 : 1.0;
}

// A normal map's normal read off the plane facing up, at (x, -z), turned into the world
// (whiteout blend): its red is +x, its green +z.
vec3 from_above(vec3 t, vec3 n) {
	t.z *= axis_sign(n.y);
	vec3 blended = vec3(t.xy + n.xz, abs(t.z) * n.y);
	return normalize(blended.xzy);
}

// Normals read off all three planes, at (z, -y), (x, -z) and (x, -y), blended by how much the
// surface faces each (Golus' whiteout triplanar).
vec3 triplanar(vec3 tx, vec3 ty, vec3 tz, vec3 n, vec3 facing) {
	tx.z *= axis_sign(n.x);
	ty.z *= axis_sign(n.y);
	tz.z *= axis_sign(n.z);
	tx = vec3(tx.xy + n.zy, abs(tx.z) * n.x);
	ty = vec3(ty.xy + n.xz, abs(ty.z) * n.y);
	tz = vec3(tz.xy + n.xy, abs(tz.z) * n.z);
	return normalize(tx.zyx * facing.x + ty.xzy * facing.y + tz.xyz * facing.z);
}

// A colour read off all three planes and blended by how much the surface faces each, each plane
// read only where it shows (#398): most surfaces face one way, and the others then cost nothing.
vec3 triplanar_colour(sampler2D tex, vec2 ax, vec2 ay, vec2 az, vec3 facing, bvec3 shows) {
	vec3 sum = vec3(0.0);
	if (shows.x) {
		sum += texture(tex, ax).rgb * facing.x;
	}
	if (shows.y) {
		sum += texture(tex, ay).rgb * facing.y;
	}
	if (shows.z) {
		sum += texture(tex, az).rgb * facing.z;
	}
	return sum;
}

// Godot specializes each sampler argument for one hint and filter. The
// linear roughness channel cannot use the source-colour sampler above.
float triplanar_roughness(sampler2D tex, vec2 ax, vec2 ay, vec2 az, vec3 facing, bvec3 shows) {
	float sum = 0.0;
	if (shows.x) sum += texture(tex, ax).r * facing.x;
	if (shows.y) sum += texture(tex, ay).r * facing.y;
	if (shows.z) sum += texture(tex, az).r * facing.z;
	return sum;
}

// A normal map's normals read off the three planes, each only where it shows, flat elsewhere,
// made `strength` times as steep, and blended (whiteout triplanar).
vec3 triplanar_normal(sampler2D tex, vec2 ax, vec2 ay, vec2 az, vec3 n, vec3 facing, bvec3 shows, float strength, bool turned) {
	vec3 tx = vec3(0.0, 0.0, 1.0);
	vec3 ty = vec3(0.0, 0.0, 1.0);
	vec3 tz = vec3(0.0, 0.0, 1.0);
	if (shows.x) {
		tx = unpack_scaled(texture(tex, ax), strength);
	}
	if (shows.y) {
		ty = unpack_scaled(texture(tex, ay), strength);
	}
	if (shows.z) {
		tz = unpack_scaled(texture(tex, az), strength);
	}
	// Far rock uses (-v, u). In an OpenGL scan green runs towards decreasing v,
	// so red points along the old green axis and green against the old red.
	if (turned) {
		tx = vec3(-tx.y, tx.x, tx.z);
		ty = vec3(-ty.y, ty.x, ty.z);
		tz = vec3(-tz.y, tz.x, tz.z);
	}
	return triplanar(tx, ty, tz, n, facing);
}

// The tiling noise read off all three planes and blended by how much the surface faces each, for
// patterns down a steep face: read from above alone, a pattern on a wall is drawn out down its
// whole height in streaks. The blend's contrast is kept up where two planes share a pixel.
vec4 triplanar_noise(vec2 ax, vec2 ay, vec2 az, vec3 facing, bvec3 shows) {
	vec4 sum = vec4(0.0);
	if (shows.x) {
		sum += texture(noise, ax) * facing.x;
	}
	if (shows.y) {
		sum += texture(noise, ay) * facing.y;
	}
	if (shows.z) {
		sum += texture(noise, az) * facing.z;
	}
	return (sum - 0.5) * inversesqrt(dot(facing, facing)) + 0.5;
}

// How far to the right of the valley's axis the trail's centre is, x metres up it (TrailShape).
float trail_aside(float x) {
	float aside = 10.0 * sin(6.2831853 * x / 210.0 + 3.1) + 1.1 * sin(6.2831853 * x / 47.0 + 2.3);
	float share = clamp(min(x, trail_span - x) / 40.0, 0.0, 1.0);
	return aside * share * share * (3.0 - 2.0 * share);
}

// How deep the snow is pressed at a point of the prints' map, metres: on the trail's own, or on
// the patch beside it where one is laid (#338).
float pressed(vec2 at, float lod) {
	float along = (at.y - prints_from) / PRINT_LAYER;
	float layer = floor(along);
	float across = at.x / (2.0 * PRINT_REACH) + 0.5;
	float column = floor(across);
	if (layer < 0.0 || layer >= prints_layers || abs(column) > print_columns) {
		return 0.0;
	}
	if (column == 0.0) {
		return textureLod(prints, vec3(across, along - layer, layer), lod).r * PRINT_DEEPEST;
	}
	float slot = texelFetch(print_index, ivec2(int(column + print_columns), int(layer)), 0).r * 255.0;
	if (slot < 0.5) {
		return 0.0;
	}
	return textureLod(print_patches, vec3(across - column, along - layer, floor(slot + 0.5) - 1.0), lod).r * PRINT_DEEPEST;
}

void fragment() {
	vec3 n = normalize(v_normal);
	vec3 w = v_world;
	float distance_to_eye = length(CAMERA_POSITION_WORLD - w);
	float near = exp(-distance_to_eye / 30.0);
	vec3 facing = n * n;
	facing *= facing;
	facing /= facing.x + facing.y + facing.z;
	// The planes worth reading, judged with the neighbouring pixels' too, so that a pixel never
	// reads a plane its neighbours skip where it shows (#398).
	bvec3 shows = greaterThan(facing + fwidth(facing), vec3(PLANE_MIN));
	float depth = v_depth_side.x;
	float side = v_depth_side.y;
	float bare = clamp(v_kind_stone.x, 0.0, 1.0);
	float trodden = clamp(-v_kind_stone.x, 0.0, 1.0);
	float bedrock = clamp(v_kind_stone.y - 1.0, 0.0, 1.0);

	// The prints: where the snow is pressed down, the eye sees down into the hollow and across its
	// floor, the floor's and walls' slopes come from the map, and the wall on the sun's side shades
	// what's under it. Only on ground that lies back: the map is laid flat, and a wall of ice the
	// trail goes up took the trench's prints down its whole height, in a dark stripe.
	vec2 at_map = vec2(w.x - trail_aside(-w.z), -w.z);
	vec2 map_dx = dFdx(at_map);
	vec2 map_dy = dFdy(at_map);
	float print_lod = log2(max(max(length(map_dx), length(map_dy)) / 0.01, 1.0));
	vec3 print_normal = n;
	vec2 shift = vec2(0.0);
	float print_depth = 0.0;
	float print_hollow = 0.0;
	float sunlit = 1.0;
	if (prints_on && bare < 0.5 && v_kind_stone.y < 0.5 && depth < 0.3 && n.y > 0.5
			&& abs(at_map.x) < (2.0 * print_columns + 1.0) * PRINT_REACH) {
		float here = pressed(at_map, print_lod);
		if (here > 0.0004) {
			float drift = (trail_aside(-w.z + 0.25) - trail_aside(-w.z - 0.25)) * 2.0;
			float closeness = 1.0 - smoothstep(PRINT_NEAR * 0.6, PRINT_NEAR, distance_to_eye);
			vec2 at = at_map;
			float sunk = here;
			if (closeness > 0.0) {
				// Down the eye's ray into the snow, a step at a time, to where it meets the floor.
				vec3 into = normalize(w - CAMERA_POSITION_WORLD);
				float steep = max(-dot(into, n), 0.2);
				vec3 across = into + n * steep;
				vec2 per_metre = vec2(across.x + drift * across.z, -across.z) / steep;
				const int STEPS = 10;
				float step_down = 0.075 / float(STEPS);
				float ray_before = 0.0;
				float floor_before = here;
				float met = 0.075;
				for (int i = 1; i <= STEPS; i++) {
					float ray = step_down * float(i);
					float floor_here = pressed(at_map + per_metre * ray, print_lod);
					if (ray >= floor_here) {
						float above = floor_before - ray_before;
						float below = ray - floor_here;
						met = mix(ray_before, ray, above / max(above + below, 1e-6));
						break;
					}
					ray_before = ray;
					floor_before = floor_here;
				}
				sunk = mix(here, met, closeness);
				at = at_map + per_metre * met * closeness;
			}
			// The floor's and walls' slopes, from the map round the point the eye meets.
			const float e = 0.012;
			float lod = max(print_lod, 0.0);
			vec2 slope = vec2(
				pressed(at + vec2(e, 0.0), lod) - pressed(at - vec2(e, 0.0), lod),
				pressed(at + vec2(0.0, e), lod) - pressed(at - vec2(0.0, e), lod)) / (2.0 * e);
			// The map's u is the world's x less the trail's bend; its v is up the valley, -z.
			vec2 world_slope = vec2(slope.x, drift * slope.x - slope.y);
			print_normal = normalize(n + vec3(world_slope.x, 0.0, world_slope.y));
			// The sun from down in the print: the walls between it and the sun hide it.
			vec3 sun = normalize(sun_direction);
			float rise = dot(sun, n);
			if (rise > 0.0 && closeness > 0.0) {
				vec3 sun_across = sun - n * rise;
				vec2 per_rise = vec2(sun_across.x + drift * sun_across.z, -sun_across.z) / max(rise, 0.06);
				float lit = 1.0;
				for (int i = 1; i < 6; i++) {
					float up = sunk * float(i) / 6.0;
					lit = min(lit, 1.0 - smoothstep(0.0, 0.004, sunk - up - pressed(at + per_rise * up, lod)));
				}
				sunlit = mix(1.0, lit, closeness);
			}
			// A narrow hollow sees less of the sky than the snow round it.
			print_hollow = smoothstep(0.0, 0.03, sunk - pressed(at, lod + 3.0));
			print_depth = sunk;
			vec2 moved = at - at_map;
			shift = vec2(moved.x + drift * moved.y, -moved.y);
		}
	}
	v_sunlit = sunlit;

	// Patterns wider than a texture: the drifts' patches, old snow and new, clear ice and white.
	vec4 wide = texture(noise, w.xz * 0.011);
	vec4 patch = texture(noise, w.xz * 0.047 + vec2(0.37, 0.61));

	// Far off, the scans' bumps and the snow's grain are smaller than a pixel: past `ground_far`
	// the ground is drawn without them, fading out over the last fifth of the way (#398).
	float fine = ground_far > 0.0 ? 1.0 - smoothstep(ground_far * 0.8, ground_far, distance_to_eye) : 1.0;

	// What covers the ground, worked out before any scan is read, so that only those that show
	// are (#398): snow on what lies back, thinning down a crevasse's wall, in patches on bare ice;
	// rubble on the moraine; the valley's rock.
	float lying = n.y + (patch.g - 0.5) * 0.45 + (wide.b - 0.5) * 0.2;
	float snow = smoothstep(0.42, 0.7, lying) * (1.0 - smoothstep(0.3, 1.8, depth));
	snow *= 1.0 - 0.85 * bare * smoothstep(0.35, 0.6, patch.b + wide.g * 0.4);
	float stone = clamp(v_kind_stone.y, 0.0, 1.0) * (1.0 - bedrock) * smoothstep(0.5, 0.74, n.y);
	float kept = max(smoothstep(0.6, 0.75, patch.g * 0.5 + wide.b * 0.5 + (1.0 - stone) * 0.6), 1.0 - stone);
	float ice_share = (1.0 - snow) * kept * (1.0 - bedrock);
	// Snow on the valley's rock, where it lies back: in patches read off the face itself, so that
	// it lies on a ledge or a gentler slope as a patch; read from above, a patch was drawn out down
	// the whole wall in a long band (#459). Worked out first, so that bare rock reads no snow and
	// deep snow no rock.
	vec2 face_x = w.zy * 0.047 + vec2(0.37, 0.61);
	vec2 face_y = w.xz * 0.047 + vec2(0.37, 0.61);
	vec2 face_z = w.xy * 0.047 + vec2(0.37, 0.61);
	vec2 face_wide_x = w.zy * 0.011;
	vec2 face_wide_y = w.xz * 0.011;
	vec2 face_wide_z = w.xy * 0.011;
	float rock_lies = 0.0;
	if (bedrock + fwidth(bedrock) > 0.0) {
		vec4 face_patch = triplanar_noise(face_x, face_y, face_z, facing, shows);
		vec4 face_wide = triplanar_noise(face_wide_x, face_wide_y, face_wide_z, facing, shows);
		rock_lies = smoothstep(0.58, 0.74, n.y + (face_wide.g - 0.5) * 0.5 + (face_patch.r - 0.5) * 0.3);
	}
	float snow_share = snow * kept * (1.0 - bedrock) + bedrock * rock_lies;

	// Where each scan is read: worked out for every pixel, before the branches that read them,
	// so the graphics card's slopes between neighbouring pixels stay right (#398).
	// Bend the short repeats over the broad patches already sampled. All three
	// maps follow the same bend in metres. The prints keep their own coordinates.
	vec2 ground_xz = w.xz + (wide.rg - 0.5) * 0.55 + (patch.ba - 0.5) * 0.16;
	vec2 snow_xz = ground_xz + shift;
	vec2 at_snow = vec2(snow_xz.x, -snow_xz.y) / snow_metres;
	vec2 at_drift = vec2(-snow_xz.y, -snow_xz.x) / drift_metres;
	// Stretch the banks along the valley and turn the smaller ridges across them.
	vec2 bank_uv = w.xz / vec2(8.0, 13.0);
	mat2 turn = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
	vec2 ridge_uv = turn * w.xz / vec2(2.8, 4.2) + vec2(0.31, 0.67);
	vec2 at_x = vec2(w.z, -w.y) / ice_metres;
	vec2 at_y = vec2(w.x, -w.z) / ice_metres;
	vec2 at_z = vec2(w.x, -w.y) / ice_metres;
	vec2 at_chips_x = w.zy * 0.31;
	vec2 at_chips_z = w.xy * 0.31;
	vec2 at_swell_x = w.zy * 0.043 + 0.5;
	vec2 at_swell_z = w.xy * 0.043 + 0.5;
	vec2 at_glaze = w.xz * 0.25 + 0.21;
	vec2 at_layers = vec2((w.x + w.z) * 0.011, w.y * 0.23 + wide.r * 1.4 + patch.g * 0.5);
	vec2 at_rubble = vec2(ground_xz.x, -ground_xz.y) / rubble_metres;
	vec2 rx = vec2(w.z, -w.y) / rock_metres;
	vec2 ry = vec2(w.x, -w.z) / rock_metres;
	vec2 rz = vec2(w.x, -w.y) / rock_metres;
	// The rock's scan far off: bigger, and turned a quarter, so that where the two meet their
	// streaks don't run the same way.
	vec2 rx_far = vec2(-rx.y, rx.x) * ROCK_FAR + vec2(0.73, 0.59);
	vec2 ry_far = vec2(-ry.y, ry.x) * ROCK_FAR + vec2(0.73, 0.59);
	vec2 rz_far = vec2(-rz.y, rz.x) * ROCK_FAR + vec2(0.73, 0.59);

	// The snow, read from above: two scanned snows in patches, packed and wind-rippled; packed
	// down the trail. Snow pressed into a print is packed: greyer and smoother than round it.
	float lane = trodden * (1.0 - smoothstep(0.8, 1.4, abs(side)));
	float drifted = smoothstep(0.4, 0.6, wide.r + (patch.g - 0.5) * 0.3) * (1.0 - lane);
	float packed = smoothstep(0.004, 0.025, print_depth);
	// Most of the snow is one scan or the other: each is read only where it shows (#398).
	float drift_reach = fwidth(drifted);
	bool stamped_shows = drifted - drift_reach < 0.999;
	bool drift_shows = drifted + drift_reach > 0.001;
	vec3 snow_colour = snow_tint;
	vec3 snow_tangent = vec3(0.0, 0.0, 1.0);
	float snow_roughness = mix(SNOW_ROUGH, DRIFT_ROUGH, drifted);
	vec3 snow_shape = vec3(0.0);
	if (snow_share + fwidth(snow_share) > 0.001) {
		vec3 stamped_colour = vec3(0.0);
		vec3 drift_colour = vec3(0.0);
		if (stamped_shows) {
			stamped_colour = texture(snow_albedo, at_snow).rgb;
		}
		if (drift_shows) {
			drift_colour = texture(drift_albedo, at_drift).rgb;
		}
		snow_colour = mix(stamped_colour, drift_colour, drifted);
		snow_colour *= snow_tint * (0.92 + 0.12 * patch.b) * (1.0 - 0.08 * packed - 0.02 * lane);
		// The deeper the sole, the more blue skylight dominates in the hollow.
		// Use the local floor-to-rim difference so the packed lane stays bright.
		float compressed = print_hollow * smoothstep(0.008, 0.055, print_depth);
		snow_colour *= vec3(1.0) - compressed * vec3(0.31, 0.24, 0.16);
		// Shape the loose shoulders, tapering to the boot hollows and exposed surfaces.
		// Scale each gradient inversely to its stretch. In shade the troughs still read cool.
		float loose = smoothstep(0.55, 0.85, n.y) * (1.0 - bare) * (1.0 - stone)
			* (1.0 - bedrock) * (1.0 - 0.85 * lane) * (1.0 - packed);
		vec3 bank = texture(drifts, bank_uv).rgb;
		snow_shape.xz = (bank.rg - 0.5) * vec2(1.05, 0.65) * loose;
		float hollow = 1.0 - smoothstep(0.1, 0.85, bank.b);
		snow_colour *= vec3(1.0) + loose * (vec3(0.13, 0.11, 0.08) - hollow * vec3(0.29, 0.22, 0.13));
		// Leave room for sunlight on the brightest rippled scan without clipping the crests.
		snow_colour -= max(snow_colour - vec3(0.54), vec3(0.0)) * (0.48 * loose);
		if (fine > 0.0) {
			vec3 stamped_tangent = vec3(0.0, 0.0, 1.0);
			vec3 drift_tangent = vec3(0.0, 0.0, 1.0);
			float stamped_roughness = SNOW_ROUGH;
			float drift_roughness = DRIFT_ROUGH;
			if (stamped_shows) {
				stamped_tangent = unpack(texture(snow_normal, at_snow));
				stamped_roughness = texture(snow_rough, at_snow).r;
			}
			if (drift_shows) {
				drift_tangent = unpack_scaled(texture(drift_normal, at_drift), RIPPLES);
				// The drift's texture lies turned a quarter: its red runs down -z, its green along +x.
				drift_tangent = vec3(drift_tangent.y, -drift_tangent.x, drift_tangent.z);
				drift_roughness = texture(drift_rough, at_drift).r;
			}
			vec3 grain = normalize(mix(stamped_tangent, drift_tangent, drifted));
			grain = normalize(mix(grain, vec3(0.0, 0.0, 1.0), 0.45 * packed));
			snow_tangent = normalize(mix(snow_tangent, grain, fine));
			snow_roughness = mix(snow_roughness, mix(stamped_roughness, drift_roughness, drifted), fine);
			vec2 ridge = texture(drifts, ridge_uv).rg - 0.5;
			snow_shape.xz += transpose(turn) * (ridge * vec2(0.32, 0.21)) * loose * fine;
		}
	}

	// The ice, off all three planes: weathered white, clear and blue in patches, deep blue down a
	// crevasse and dark at its bottom.
	float deep = smoothstep(0.5, 9.0, depth);
	vec3 ice = ice_weathered;
	vec3 ice_tilt = n;
	float clear = 0.0;
	float frost = 0.0;
	// Let the scans break up nearby highlights, fading back to the bulk material
	// before the distant rock projection takes over, even on full detail.
	float gloss_detail = fine * (1.0 - smoothstep(24.0, 64.0, distance_to_eye));
	float ice_variation = 0.0;
	if (ice_share + fwidth(ice_share) > 0.001) {
		vec3 ice_texture = triplanar_colour(ice_albedo, at_x, at_y, at_z, facing, shows);
		float crackle = dot(ice_texture, vec3(0.3333));
		if (fine > 0.0) {
			if (gloss_detail > 0.0) {
				float scanned = triplanar_roughness(ice_rough, at_x, at_y, at_z, facing, shows);
				ice_variation = (scanned - 0.5) * 0.16 * gloss_detail;
			}
			vec3 tilt = triplanar_normal(ice_normal, at_x, at_y, at_z, n, facing, shows, ICE_RELIEF, false);
			// The ice's relief twice over: the scanned ice's own, and the same three times
			// bigger, for the swells a serac's face has between its cracks.
			vec3 swell = triplanar_normal(ice_normal, at_x * 0.31 + 0.37, at_y * 0.31 + 0.37, at_z * 0.31 + 0.37, n, facing, shows, ICE_RELIEF, false);
			ice_tilt = normalize(mix(n, normalize(tilt + swell - n), fine));
		}
		// The ice's own shape, as today's game gives it: scallops a face's sun and wind melt into
		// it, sharper near the eye, and the swells of a face between its cracks, which show from
		// far off; cups and fractures on ice that faces up.
		float scallops = 0.35 + 0.9 * near;
		vec2 tilt_x = vec2(0.0);
		vec2 tilt_z = vec2(0.0);
		vec4 glaze = vec4(0.5);
		if (shows.x) {
			tilt_x = (texture(relief, at_chips_x).rg - 0.5) * scallops + (texture(relief, at_swell_x).ba - 0.5) * 0.8;
		}
		if (shows.z) {
			tilt_z = (texture(relief, at_chips_z).rg - 0.5) * scallops + (texture(relief, at_swell_z).ba - 0.5) * 0.8;
		}
		if (shows.y) {
			glaze = texture(relief, at_glaze);
		}
		vec3 shape = facing.x * vec3(0.0, tilt_x.y, tilt_x.x) + facing.z * vec3(tilt_z.x, tilt_z.y, 0.0)
			+ facing.y * vec3(glaze.r - 0.5, 0.0, glaze.g - 0.5) * (0.5 + 1.2 * near);
		ice_tilt = normalize(ice_tilt + shape);
		// The ice's layers, laid down year on year: bands round a wall, level, wavering a little.
		float layers = texture(noise, at_layers).b;
		float upright = 1.0 - facing.y;
		// Old ice weathers white and grainy; where a block has broken off lately it is bare and
		// blue, a face at a time, and bare ice that faces up is clear and blue in patches (today's
		// game's ice).
		float wall_clear = smoothstep(0.42, 0.7, patch.r * 0.6 + layers * 0.25 + wide.g * 0.25 + (1.0 - n.y) * 0.12);
		float flat_clear = smoothstep(0.38, 0.72, patch.r * 0.7 + crackle * 0.25 + wide.g * 0.2);
		clear = mix(wall_clear, flat_clear, facing.y);
		ice = mix(ice_weathered, mix(ice_clear_wall, ice_clear_flat, facing.y), clear * mix(0.75, 0.9, facing.y)) * (0.9 + 0.2 * crackle);
		float band = smoothstep(0.50, 0.56, layers) * (1.0 - smoothstep(0.60, 0.68, layers));
		ice *= 1.0 - 0.1 * band * upright;
		// Frost and blown snow cling to a face in patches, more where it leans back.
		frost = smoothstep(0.5, 0.78, patch.b * 0.45 + layers * 0.2 + wide.r * 0.35 + n.y * 0.25) * upright * (1.0 - smoothstep(0.5, 3.0, depth));
		ice = mix(ice, vec3(0.92, 0.95, 0.97), frost * 0.55);
		ice = mix(ice, ice_deep, deep);
		ice = mix(ice, vec3(0.004, 0.03, 0.08), smoothstep(6.0, 24.0, depth));
	}

	vec3 albedo = mix(ice, snow_colour, snow);
	vec3 normal_world = normalize(mix(ice_tilt, from_above(snow_tangent, normalize(print_normal + snow_shape)), snow));
	float ice_roughness = mix(0.5, 0.22, clear) + 0.15 * frost + ice_variation * (1.0 - frost);
	float roughness = mix(ice_roughness, snow_roughness * 0.85 + 0.12, snow);
	float specular = mix(0.55, 0.4, snow);

	// Rubble on the moraine, where it lies back; snow in patches over it.
	if (stone > 0.0) {
		vec3 rubble = texture(rubble_albedo, at_rubble).rgb * vec3(0.85, 0.84, 0.86);
		albedo = mix(rubble, albedo, kept);
		vec3 rubble_tilt = n;
		if (fine > 0.0) {
			rubble_tilt = normalize(mix(n, from_above(unpack(texture(rubble_normal, at_rubble)), n), fine));
		}
		normal_world = normalize(mix(rubble_tilt, normal_world, kept));
		float rubble_roughness = 0.85;
		if (gloss_detail > 0.0 && kept < 1.0) {
			rubble_roughness = mix(0.85, texture(rubble_rough, at_rubble).r, 0.40 * gloss_detail);
		}
		roughness = mix(rubble_roughness, roughness, kept);
		specular = mix(0.3, specular, kept);
		snow *= kept;
	}
	// The rock of the valley's walls, under snow wherever it lies back. Its bumps stay however far
	// off it is: the walls are always far, and without them they looked smooth as plastic. Far off
	// the scan is read five times bigger: at its own 3.5 m, its streaks repeated every few pixels
	// across a wall a few hundred metres away, in a fine hatching (#459). Only where the rock shows.
	if (bedrock > 0.0) {
		float lies = rock_lies;
		float rock_far = smoothstep(ROCK_FAR_FROM, ROCK_FAR_TO, distance_to_eye);
		float far_reach = fwidth(rock_far);
		bool rock_shows = lies - fwidth(lies) < 0.999;
		vec3 rock = vec3(0.0);
		vec3 rock_tilt = n;
		float rock_roughness = 0.8;
		if (rock_shows && rock_far - far_reach < 1.0) {
			rock = triplanar_colour(rock_albedo, rx, ry, rz, facing, shows) * (1.0 - rock_far);
			rock_tilt = triplanar_normal(rock_normal, rx, ry, rz, n, facing, shows, 1.0, false);
			if (gloss_detail > 0.0) {
				float scanned = triplanar_roughness(rock_rough, rx, ry, rz, facing, shows);
				rock_roughness = mix(0.8, scanned, 0.40 * gloss_detail * (1.0 - rock_far));
			}
		}
		if (rock_shows && rock_far + far_reach > 0.0) {
			vec3 far_tilt = triplanar_normal(rock_normal, rx_far, ry_far, rz_far, n, facing, shows, 0.8, true);
			rock += triplanar_colour(rock_albedo, rx_far, ry_far, rz_far, facing, shows) * rock_far;
			rock_tilt = normalize(mix(rock_tilt, far_tilt, rock_far));
		}
		rock *= 0.9;
		albedo = mix(albedo, mix(rock, snow_colour, lies), bedrock);
		normal_world = normalize(mix(normal_world, mix(rock_tilt, from_above(snow_tangent, n), lies), bedrock));
		roughness = mix(roughness, mix(rock_roughness, snow_roughness, lies), bedrock);
		snow = mix(snow, lies, bedrock);
	}

	if (debug_view == 1) {
		albedo = vec3(clamp(depth / 3.0, 0.0, 1.0), snow, clamp(n.y, 0.0, 1.0));
	}
	ALBEDO = albedo;
	ROUGHNESS = roughness;
	// Down a crevasse its walls mirror each other, not the sky: Godot's mirror of the sky is
	// dimmed there (a low SPECULAR takes the shine at a glancing look away too), or the walls
	// shone grey.
	SPECULAR = specular * (1.0 - 0.9 * smoothstep(0.2, 3.0, depth));
	METALLIC = 0.0;
	NORMAL = normalize((VIEW_MATRIX * vec4(normal_world, 0.0)).xyz);
	// The sky a point sees, less far down a crevasse and down a print; the sun's own light comes
	// through the shadows.
	AO = clamp(mix(0.3, 1.0, v_open) * (1.0 - 0.65 * smoothstep(1.0, 9.0, depth)) * (1.0 - 0.35 * print_hollow), 0.0, 1.0);
	AO_LIGHT_AFFECT = 0.0;
	// Thin ice with the light behind it glows blue-green from inside, as the Khumbu's seracs do.
	BACKLIGHT = vec3(0.05, 0.32, 0.42) * ice_share * (1.0 - deep) * 0.6;
	// The light that has gone into a block of ice comes back out of its shaded faces blue-green,
	// never grey, as today's game adds it (#366): less down a crevasse, more from clear ice.
	EMISSION = ice_glow * ice_share * (1.0 - 0.7 * deep) * (0.35 + 0.65 * clear);
}

// Godot's own light (Lambert's diffuse, Schlick-GGX's highlight), with the sun hidden down in a
// print by its walls.
void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? v_sunlit : 1.0);
	float cosine = dot(NORMAL, LIGHT);
	float facing_light = clamp(cosine, 0.0, 1.0);
	DIFFUSE_LIGHT += LIGHT_COLOR * shade * (facing_light + BACKLIGHT * clamp(-cosine, 0.0, 1.0)) / PI;
	vec3 halfway = normalize(VIEW + LIGHT);
	float nh = clamp(dot(NORMAL, halfway), 0.0, 1.0);
	float nv = clamp(dot(NORMAL, VIEW), 1e-4, 1.0);
	float lh = clamp(dot(LIGHT, halfway), 0.0, 1.0);
	float alpha = max(ROUGHNESS * ROUGHNESS, 0.002);
	float a2 = alpha * alpha;
	float d = nh * nh * (a2 - 1.0) + 1.0;
	float distribution = a2 / (PI * d * d);
	float k = alpha * 0.5;
	float visibility = 0.25 / ((facing_light * (1.0 - k) + k) * (nv * (1.0 - k) + k));
	float f0 = 0.16 * SPECULAR_AMOUNT * SPECULAR_AMOUNT;
	float fresnel = f0 + (1.0 - f0) * pow(1.0 - lh, 5.0);
	SPECULAR_LIGHT += LIGHT_COLOR * shade * facing_light * distribution * visibility * fresnel;
}
