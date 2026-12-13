// The valley's walls and the peaks round it (#393), as today's game draws them (ValleyWalls): dark
// rock with a band of paler rock across the faces, ribs and flutings cut down the steep faces by
// avalanches, snow wherever the slope lies back, and the lower glacier's rubble below Base Camp.
// The mesh comes from today's game in world space; UV.x is how much of the glacier's rubble a
// point lies under (aDebris).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

uniform sampler2D noise : filter_linear_mipmap, repeat_enable;
uniform sampler2D cliff_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float cliff_metres = 40.0;

varying vec3 v_world;
varying vec3 v_normal;
varying float v_debris;

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_debris = UV.x;
}

vec3 unpack(vec4 texel) {
	vec2 xy = texel.rg * 2.0 - 1.0;
	return vec3(xy, sqrt(max(1.0 - dot(xy, xy), 0.0)));
}

void fragment() {
	vec3 p = v_world;
	vec3 normal = normalize(v_normal);
	vec4 broad = texture(noise, p.xz * 0.0011);
	vec4 fine = texture(noise, vec2(p.x + p.z, p.y) * 0.006);
	vec4 drift = texture(noise, p.xz * 0.0031 + 0.5);
	// Ribs and flutings: fine along a face and long down it, as avalanches cut them.
	bool sideways = abs(normal.x) > abs(normal.z);
	float along = sideways ? p.z : p.x;
	vec3 across_face = sideways ? vec3(0.0, 0.0, 1.0) : vec3(1.0, 0.0, 0.0);
	float steep = 1.0 - normal.y;
	vec4 ribs = texture(noise, vec2(along * 0.0042 + broad.b * 0.4, p.y * 0.0006));
	vec4 flutes = texture(noise, vec2(along * 0.019, p.y * 0.0016 + broad.b));
	float cut = ((ribs.b - 0.5) * 1.6 + (flutes.b - 0.5) * 0.8) * smoothstep(0.15, 0.5, steep);
	vec3 fluted = normalize(normal + across_face * ((ribs.r - 0.5) * 2.4 + (flutes.r - 0.5) * 1.5) * smoothstep(0.12, 0.45, steep));
	// The rock's own grain, a scanned cliff a few tens of metres across, off the face it's on.
	vec2 at_cliff = (sideways ? vec2(p.z, -p.y) : vec2(p.x, -p.y)) / cliff_metres;
	vec3 grain = unpack(texture(cliff_normal, at_cliff));
	vec3 cliff = texture(cliff_albedo, at_cliff).rgb;
	vec3 rough = normalize(fluted + vec3(fine.r - 0.5, 0.0, fine.g - 0.5) * 0.35 + vec3(broad.r - 0.5, 0.0, broad.g - 0.5) * 0.3 + across_face * grain.x * 0.4 + vec3(0.0, grain.y * 0.4, 0.0));
	float lying = normal.y + (broad.b - 0.5) * 0.36 + (fine.b - 0.5) * 0.2 + cut * 0.22;
	float snow = smoothstep(0.6, 0.7, lying);
	// The lower glacier's rubble, snow lying on it in patches.
	snow *= 1.0 - v_debris * smoothstep(0.3, 0.55, fine.b * 0.6 + broad.b * 0.5);
	float strata = texture(noise, vec2(p.x * 0.0004, p.y * 0.004 + broad.b * 0.3)).b;
	vec3 rock = mix(vec3(0.06, 0.056, 0.058), vec3(0.23, 0.19, 0.16), strata * 0.7 + fine.b * 0.3);
	// A band of paler, yellower rock across the faces, as the Himalaya's have.
	rock = mix(rock, vec3(0.34, 0.28, 0.19), 0.6 * smoothstep(0.62, 0.72, strata) * (1.0 - smoothstep(0.78, 0.86, strata)));
	rock *= 0.7 + 0.6 * dot(cliff, vec3(0.333));
	vec3 colour = mix(rock, vec3(0.93, 0.95, 0.97) * (0.88 + 0.12 * drift.b), snow);
	vec3 surface = normalize(mix(rough, fluted + (drift.rgb - 0.5).xzy * vec3(0.25, 0.0, 0.25), snow));
	// A gully holds less of the sky than the rib beside it.
	float open = 1.0 - 0.45 * smoothstep(0.0, -0.5, cut) * smoothstep(0.15, 0.5, steep);
	ALBEDO = colour;
	ROUGHNESS = mix(0.85, 0.6, snow);
	SPECULAR = 0.4;
	NORMAL = normalize((VIEW_MATRIX * vec4(surface, 0.0)).xyz);
	AO = open;
	AO_LIGHT_AFFECT = 0.0;
}
