// A tent's fly and its door, a far team's tent, Base Camp's dome (#454, today's FlyMaterial):
// seen from outside lit as cloth is, by the sun, the sky and the snow's light, with a soft sheen,
// the creases of cloth pulled over poles and ripstop's weave; the sun on its far side shows through
// it a little. Seen from inside it's lit by what comes through it: the sun on its outside, where
// the sun's shadows say it is, and the sky's light, in its own colour, which makes the gold of a
// tent's day inside; inside, the sky's own light doesn't reach it. At night a tent lit inside glows
// through its fly, brightest round where the lantern hangs. The cloth well between the poles
// shivers on the gust.
// TENT_FAR: another team's tent, shut, only ever seen from outside, and still in the wind;
// TENT_PLAIN: one seen from afar, without the creases and the ripstop it's too far to show.
#ifdef TENT_FAR
render_mode cull_back, depth_draw_opaque;
#else
render_mode cull_disabled, depth_draw_opaque;
#endif

#include "res://shaders/tent.gdshaderinc"
#ifndef TENT_PLAIN
#include "res://shaders/cloth_scan.gdshaderinc"
#endif

// How much of the light on it passes through.
uniform float through = 0.36;
// How lit it is inside, 0 to 1 (the lantern, times how dark it is), and where the lantern hangs
// in its own frame; each of many tents drawn at once says for itself whether it's lit.
uniform float glow = 0.0;
uniform vec3 lamp_own = vec3(0.0, 0.6, -2.0);
uniform bool glow_each = false;
uniform vec3 glow_colour = vec3(2.6, 1.976, 1.092);
// The gust on it now, 0 still to 1 the full gust.
uniform float gust = 0.0;
// The sky's light and the snow's thrown back, as the inside of the cloth sees them through it.
uniform vec3 sky_light = vec3(0.3, 0.4, 0.6);
uniform vec3 bounce_light = vec3(0.2, 0.22, 0.26);
// Creases, as a normal map; the cloth's own places (aOn) or, for a dome, its own frame.
uniform sampler2D creases : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool by_own = false;

varying vec3 v_own;
varying vec2 v_on;
varying float v_glow;
varying float v_side;
varying vec3 v_outward;

void vertex() {
	v_own = VERTEX;
	v_on = CUSTOM0.xy;
	float slack = CUSTOM0.z;
#ifndef TENT_FAR
	// The cloth between the poles shivers on the gust, the most well between them.
	float shiver = sin(TIME * 7.0 + VERTEX.x * 4.0 + VERTEX.z * 2.3) * 0.65
		+ sin(TIME * 12.5 + VERTEX.z * 7.0 + VERTEX.y * 5.0) * 0.35;
	VERTEX += NORMAL * gust * 0.03 * slack * shiver;
#endif
	v_glow = glow * (glow_each ? INSTANCE_CUSTOM.x : 1.0);
	v_outward = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 colour = tent_linear(COLOR.rgb);
#ifndef TENT_PLAIN
	vec2 cloth = by_own ? v_own.xz + vec2(v_own.y * 0.7) : vec2(v_on.x, v_on.y * 1.7);
	vec4 crease = texture(creases, cloth * 0.53 + 0.13);
	// The scan includes the reinforced grid. Do not draw another grid on top.
	vec3 nylon = scanned_fabric(cloth, 0);
	colour *= 0.988 - 0.07 * (1.0 - crease.b) + 0.55 * nylon.b;
	NORMAL_MAP = vec3(clamp(crease.rg + nylon.xy * 0.32, vec2(0.01), vec2(0.99)), 1.0);
	NORMAL_MAP_DEPTH = 0.55;
#else
	// The creases' and the weave's darkening, as it averages out from afar.
	colour *= 0.985;
#endif
	ALBEDO = colour;
	ROUGHNESS = 0.68;
	SPECULAR = 0.3;
#ifdef TENT_FAR
	v_side = 1.0;
	{
#else
	v_side = FRONT_FACING ? 1.0 : -1.0;
	if (FRONT_FACING) {
#endif
		// A lantern inside shows through the cloth, brightest where it hangs.
		vec3 from_lamp = v_own - lamp_own;
		float near_lamp = 1.0 / (1.0 + dot(from_lamp, from_lamp) * 1.4);
		EMISSION = colour * glow_colour * v_glow * near_lamp * through;
	}
#ifndef TENT_FAR
	else {
		// Inside: no sky but what comes through the cloth.
		AO = 0.0;
		AO_LIGHT_AFFECT = 0.0;
		vec3 sky = sky_light * (0.5 + 0.3 * v_outward.y) + bounce_light * 0.35;
		EMISSION = colour * sky * through;
	}
#endif
}

void light() {
	float facing = dot(NORMAL, LIGHT);
	vec3 lit = ATTENUATION * LIGHT_COLOR / PI;
#ifdef TENT_FAR
	DIFFUSE_LIGHT += lit * max(facing, 0.0);
	if (LIGHT_IS_DIRECTIONAL) {
		// The sun on its far side shows through it, as light does through a fly.
		DIFFUSE_LIGHT += lit * max(-facing, 0.0) * 0.2 * through;
		vec3 half_way = normalize(VIEW + LIGHT);
		SPECULAR_LIGHT += lit * pow(max(dot(NORMAL, half_way), 0.0), 22.0) * 0.14 * max(facing, 0.0);
	}
#else
	if (v_side > 0.0) {
		DIFFUSE_LIGHT += lit * max(facing, 0.0);
		if (LIGHT_IS_DIRECTIONAL) {
			// The sun on its far side shows through it, as light does through a fly.
			DIFFUSE_LIGHT += lit * max(-facing, 0.0) * 0.2 * through;
			vec3 half_way = normalize(VIEW + LIGHT);
			SPECULAR_LIGHT += lit * pow(max(dot(NORMAL, half_way), 0.0), 22.0) * 0.14 * max(facing, 0.0);
		}
	} else if (LIGHT_IS_DIRECTIONAL) {
		// Inside: the sun on the cloth's outside, through it.
		DIFFUSE_LIGHT += lit * max(-facing, 0.0) * 0.9 * through;
	} else {
		// A lantern hung inside lights the cloth's inside.
		DIFFUSE_LIGHT += lit * max(facing, 0.0);
	}
#endif
}
