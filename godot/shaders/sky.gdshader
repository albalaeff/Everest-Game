// The sky over the Icefall (#393), as today's game draws it (SceneLight): deep blue overhead at
// 5,400 m, paler down to the horizon, the sun's disc and the glow round it, stars at night; and
// under the horizon the valley's snow, throwing the sun's light back up. Godot lights the scene's
// shade from the sky it works out for its light (the cubemap pass): there the sky is today's sky
// light (SceneLight's uSkyColor), a little brighter low down, so what the sun doesn't reach is lit
// as in today's game, by night too, where the sky overhead is far bluer than its light.
shader_type sky;

uniform vec3 zenith = vec3(0.05, 0.13, 0.42);
uniform vec3 horizon = vec3(0.36, 0.55, 0.86);
uniform vec3 bounce = vec3(0.65, 0.74, 0.88);
uniform vec3 sky_light = vec3(0.216, 0.317, 0.533);
uniform float disc = 1.0;
uniform float stars = 0.0;

float star_hash(vec3 cell) {
	cell = fract(cell * vec3(443.897, 441.423, 437.195));
	cell += dot(cell, cell.yzx + 19.19);
	return fract((cell.x + cell.y) * cell.z);
}

void sky() {
	vec3 eye = normalize(EYEDIR);
	float up = eye.y;
	vec3 colour = mix(horizon, zenith, pow(clamp(up, 0.0, 1.0), 0.5));
	if (AT_CUBEMAP_PASS) {
		// The sky's light as a whole: averaged over the sky as a surface facing up sees it, today's.
		colour = sky_light * (0.85 + 0.45 * (1.0 - clamp(up, 0.0, 1.0)));
	}
	// Below the horizon the snow of the valley's floor, as bright as the sun makes it.
	colour = mix(colour, bounce, smoothstep(0.0, -0.25, up));
	if (LIGHT0_ENABLED) {
		float towards = max(dot(eye, LIGHT0_DIRECTION), 0.0);
		vec3 light = LIGHT0_COLOR * LIGHT0_ENERGY;
		// The glow round the sun: the air's haze, thin up here.
		colour += light * (pow(towards, 12.0) * 0.08 + pow(towards, 200.0) * 0.5) * disc * step(-0.02, up);
		if (!AT_CUBEMAP_PASS) {
			// The disc, half a degree across.
			float edge = smoothstep(0.999955, 0.999968, towards);
			colour += light * edge * 40.0 * disc;
		}
	}
	if (stars > 0.0 && up > 0.0 && !AT_CUBEMAP_PASS) {
		vec3 cell = floor(eye * 900.0);
		float star = star_hash(cell);
		float shine = smoothstep(0.9975, 1.0, star) * (0.5 + 0.5 * star_hash(cell + 7.0));
		colour += vec3(0.8, 0.85, 1.0) * shine * stars * 0.12 * smoothstep(0.0, 0.15, up);
	}
	COLOR = colour;
}
