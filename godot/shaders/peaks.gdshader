// The real walls and peaks round the glacier (#319): their mesh is the real ground a seventh its size
// (src/Core/Peaks), so the patterns here are worked out on the real map's metres, as the mountains
// have them: snow wherever it holds, steeper faces higher up; flutings cut down the steep faces,
// read off the face itself, never laid from above; dark schist and paler granite in bands; the
// lower glacier's rubble and the dry slopes round Base Camp below the spring's snow line.
// UV.x is the real height a point stands for, in metres over the sea.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

uniform sampler2D noise : filter_linear_mipmap, repeat_enable;
uniform sampler2D cliff_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rubble_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
// The game's metres to the map's: the walls are a seventh their real size.
uniform float real = 7.0;
// The rock's scan, in the game's metres, near and, five times bigger and turned a quarter, far off,
// taking over from `cliff_far` to three times as far (#459's lesson: a small scan far off hatches).
uniform float cliff_metres = 24.0;
uniform float cliff_far = 300.0;
uniform float rubble_metres = 9.0;
uniform vec3 snow_tint : source_color = vec3(0.94, 0.955, 0.985);

// Less than this of a plane in a two-plane blend isn't read at all.
const float PLANE_MIN = 0.02;

varying vec3 v_world;
varying vec3 v_normal;
varying float v_altitude;

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_altitude = UV.x;
}

vec3 unpack(vec4 texel) {
	vec2 xy = texel.rg * 2.0 - 1.0;
	return vec3(xy, sqrt(max(1.0 - dot(xy, xy), 0.0)));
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
	vec2 facing = pow(abs(n.xz) + 0.001, vec2(4.0));
	facing /= facing.x + facing.y;
	bool x_shows = facing.x > PLANE_MIN;
	bool z_shows = facing.y > PLANE_MIN;

	// Patterns wider than any scan, on the map's metres: the snow's patches over a few hundred
	// metres and a few kilometres.
	vec4 broad = texture(noise, r.xz * 0.00012);
	vec4 patch = texture(noise, r.xz * 0.0007 + vec2(0.31, 0.57));

	// Flutings and ribs: tens of metres across a face, hundreds long down it, as the avalanches
	// and the spindrift cut them; and the strata, long across the face, a few tens high.
	vec4 flutes = vec4(0.5);
	vec4 fine_flutes = vec4(0.5);
	vec4 strata = vec4(0.5);
	if (x_shows) {
		flutes += (texture(noise, vec2(r.z * 0.004, r.y * 0.00045 + broad.b)) - 0.5) * facing.x;
		fine_flutes += (texture(noise, vec2(r.z * 0.013, r.y * 0.0016 + patch.b)) - 0.5) * facing.x;
		strata += (texture(noise, vec2(r.z * 0.00035, r.y * 0.0045 + broad.g * 0.6)) - 0.5) * facing.x;
	}
	if (z_shows) {
		flutes += (texture(noise, vec2(r.x * 0.004, r.y * 0.00045 + broad.b)) - 0.5) * facing.y;
		fine_flutes += (texture(noise, vec2(r.x * 0.013, r.y * 0.0016 + patch.b)) - 0.5) * facing.y;
		strata += (texture(noise, vec2(r.x * 0.00035, r.y * 0.0045 + broad.g * 0.6)) - 0.5) * facing.y;
	}
	float faced = smoothstep(0.18, 0.55, steep);
	float cut = ((flutes.b - 0.5) * 1.4 + (fine_flutes.b - 0.5) * 0.9) * faced;

	// The snow: on what lies back, holding to steeper faces the higher they stand; down the steep
	// faces along the flutings' ribs and out of their gullies; patchy and then gone below the
	// spring's snow line, which wanders round Base Camp's height.
	float holds = mix(0.68, 0.46, smoothstep(5700.0, 7300.0, altitude));
	float lying = n.y + (patch.b - 0.5) * 0.24 + (broad.b - 0.5) * 0.16 + cut * 0.3;
	float snow = smoothstep(holds - 0.05, holds + 0.05, lying);
	float line = altitude + (patch.g - 0.5) * 420.0 + (broad.r - 0.5) * 300.0;
	snow *= smoothstep(5280.0, 5700.0, line);
	// Rubble on what lies back low down: the lower glacier's and the moraines'.
	float rubble = (1.0 - snow) * smoothstep(0.72, 0.86, n.y) * (1.0 - smoothstep(5450.0, 5750.0, line));

	// The rock: dark schist, paler granite in bands and in the high cliffs, the scanned rock's grain
	// near and its bigger version far off.
	float far_share = smoothstep(cliff_far, cliff_far * 3.0, eye);
	vec3 grain_colour = vec3(0.5);
	vec3 grain = vec3(0.0, 0.0, 1.0);
	float rock_shows = 1.0 - snow - rubble;
	if (rock_shows + fwidth(rock_shows) > 0.001) {
		vec2 at_x = vec2(p.z, -p.y) / cliff_metres;
		vec2 at_z = vec2(p.x, -p.y) / cliff_metres;
		vec2 far_x = vec2(-at_x.y, at_x.x) * 0.2 + vec2(0.73, 0.59);
		vec2 far_z = vec2(-at_z.y, at_z.x) * 0.2 + vec2(0.73, 0.59);
		vec3 colour = vec3(0.0);
		vec3 bump = vec3(0.0);
		if (x_shows) {
			vec3 near_colour = texture(cliff_albedo, at_x).rgb;
			vec3 far_colour = texture(cliff_albedo, far_x).rgb;
			colour += mix(near_colour, far_colour, far_share) * facing.x;
			bump += mix(unpack(texture(cliff_normal, at_x)), unpack(texture(cliff_normal, far_x)), far_share) * facing.x;
		}
		if (z_shows) {
			vec3 near_colour = texture(cliff_albedo, at_z).rgb;
			vec3 far_colour = texture(cliff_albedo, far_z).rgb;
			colour += mix(near_colour, far_colour, far_share) * facing.y;
			bump += mix(unpack(texture(cliff_normal, at_z)), unpack(texture(cliff_normal, far_z)), far_share) * facing.y;
		}
		grain_colour = colour;
		grain = normalize(bump);
	}
	float granite = smoothstep(0.55, 0.68, strata.b + smoothstep(6300.0, 7400.0, altitude) * 0.25);
	vec3 rock = mix(vec3(0.075, 0.068, 0.066), vec3(0.2, 0.17, 0.145), strata.r * 0.7 + fine_flutes.g * 0.3);
	rock = mix(rock, vec3(0.38, 0.33, 0.27), 0.75 * granite);
	rock *= 0.65 + 0.7 * dot(grain_colour, vec3(0.333));

	vec3 rubble_colour = vec3(0.0);
	if (rubble + fwidth(rubble) > 0.001) {
		rubble_colour = texture(rubble_albedo, p.xz / rubble_metres).rgb * vec3(0.95, 0.92, 0.88) * (0.85 + 0.3 * patch.r);
	}

	// The shape: the ribs across the face, the rock's grain on it, the snow's own smooth lie.
	vec3 across = normalize(vec3(facing.y * sign(n.z) + 0.001, 0.0, -facing.x * sign(n.x)));
	vec3 ribbed = normalize(n + across * ((flutes.r - 0.5) * 1.6 + (fine_flutes.r - 0.5) * 1.0) * faced);
	vec3 up_face = normalize(cross(across, n));
	vec3 rocky = normalize(ribbed + (across * grain.x + up_face * grain.y) * 0.45);
	vec3 snowy = normalize(ribbed + vec3(patch.r - 0.5, 0.0, patch.g - 0.5) * 0.12);
	vec3 shape = normalize(mix(mix(rocky, n, rubble), snowy, snow));

	vec3 snow_colour = snow_tint * (0.9 + 0.1 * patch.a) * (1.0 - 0.05 * faced);
	vec3 colour = rock * rock_shows + rubble_colour * rubble + snow_colour * snow;
	// A gully holds less of the sky than the rib beside it.
	float open = 1.0 - 0.4 * smoothstep(0.0, -0.45, cut);
	ALBEDO = colour;
	ROUGHNESS = mix(0.88, 0.62, snow);
	SPECULAR = mix(0.35, 0.5, snow);
	NORMAL = normalize((VIEW_MATRIX * vec4(shape, 0.0)).xyz);
	AO = open;
	AO_LIGHT_AFFECT = 0.0;
}
