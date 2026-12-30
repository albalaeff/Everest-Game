// A tent's inner tent, its door and its floor (#454, today's FlyMaterial under the fly): it hangs
// under the fly, which the sky doesn't reach through; outside it's lit by what comes through the
// fly from all round above and by the sun through the fly; inside by the sun and the sky through
// both, gold. It takes no shadows: the light on its inside comes through its own cloth, which the
// sun's shadow map would take for a shadow. The poles' shadows lie across it
// sharp, its bathtub floor's grey comes up its walls, and a lantern hung inside lights it.
shader_type spatial;
render_mode cull_disabled, depth_draw_opaque, shadows_disabled;

#include "res://shaders/tent.gdshaderinc"
#include "res://shaders/cloth_scan.gdshaderinc"

// How much of the light on it passes through it, and through the fly over it.
uniform float through = 0.42;
uniform float fly_through = 0.36;
// What comes through the fly onto what's under it, from all round above (today's shelter light),
// and the sky's light and the snow's, as the inside sees them through both layers.
uniform vec3 shelter = vec3(0.1, 0.08, 0.05);
uniform vec3 sky_light = vec3(0.3, 0.4, 0.6);
uniform vec3 bounce_light = vec3(0.2, 0.22, 0.26);
// The poles' shadows, baked over the room (red, 0 to 1), from where along it, how long, how dark.
uniform sampler2D poles : filter_linear, repeat_disable;
uniform vec3 poles_on = vec3(0.0, 1.0, 0.0);
// The bathtub floor's grey, and how high it comes up the walls.
uniform vec4 tub = vec4(0.04, 0.045, 0.055, 0.11);
uniform sampler2D creases : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 v_own;
varying vec2 v_on;
varying float v_side;
varying vec3 v_outward;

void vertex() {
	v_own = VERTEX;
	v_on = CUSTOM0.xy;
	v_outward = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 cloth = vec2(v_on.x, v_on.y * 1.7);
	vec4 crease = texture(creases, cloth * 0.53 + 0.13);
	vec3 nylon = scanned_fabric(cloth, 0);
	vec3 colour = tent_linear(COLOR.rgb);
	colour *= 0.993 - 0.07 * (1.0 - crease.b) + 0.38 * nylon.b;
	// The bathtub floor's grey up its walls, its edge clean however near the eye.
	colour = mix(tub.rgb, colour, smoothstep(tub.w - 0.006, tub.w + 0.006, v_own.y));
	// The poles over it, their shadows through the fly sharp however near the eye.
	float pole = texture(poles, vec2(v_on.y * 0.5 + 0.5, (v_on.x - poles_on.x) / poles_on.y)).r;
	colour *= 1.0 - poles_on.z * pole;
	ALBEDO = colour;
	// An inner tent hangs smooth from its clips: its creases are a fly's, softly.
	NORMAL_MAP = vec3(clamp(crease.rg + nylon.xy * 0.28, vec2(0.01), vec2(0.99)), 1.0);
	NORMAL_MAP_DEPTH = 0.18;
	ROUGHNESS = 0.8;
	SPECULAR = 0.2;
	AO = 0.0;
	AO_LIGHT_AFFECT = 0.0;
	v_side = FRONT_FACING ? 1.0 : -1.0;
	if (FRONT_FACING) {
		vec3 up = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
		EMISSION = colour * shelter * (0.62 + 0.38 * up.y);
	} else {
		vec3 sky = sky_light * (0.5 + 0.3 * v_outward.y) + bounce_light * 0.35;
		EMISSION = colour * sky * TENT_THROUGH_FLY * through;
	}
}

void light() {
	float facing = dot(NORMAL, LIGHT);
	vec3 lit = ATTENUATION * LIGHT_COLOR / PI;
	if (!LIGHT_IS_DIRECTIONAL) {
		DIFFUSE_LIGHT += lit * max(facing, 0.0);
	} else if (v_side > 0.0) {
		// Under the fly: the sun through it.
		DIFFUSE_LIGHT += lit * max(facing, 0.0) * TENT_THROUGH_FLY * fly_through;
	} else {
		// Inside: the sun through the fly and the inner tent both.
		DIFFUSE_LIGHT += lit * max(-facing, 0.0) * 0.9 * TENT_THROUGH_FLY * through;
	}
}
