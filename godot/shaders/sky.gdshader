// The sky over the Icefall (#393), as today's game draws it (SceneLight): deep blue overhead at
// 5,400 m, paler down to the horizon, the sun's disc and the glow round it, stars at night; and
// under the horizon the valley's snow, throwing the sun's light back up. Godot lights the scene's
// shade from the sky it works out for its light (the cubemap pass): there the sky is today's sky
// light (SceneLight's uSkyColor), a little brighter low down, so what the sun doesn't reach is lit
// as in today's game, by night too, where the sky overhead is far bluer than its light.
//
// And by the weather (#450, Daylight.cs, SkyLight.cs): high cirrus streaking the blue on a clear
// day and streaming in the jet stream on a windy one; a deck of cloud drifting over, grey with gaps
// in cloud, closed and low in snow, dark and close in a storm, lit by the sun through its thin
// parts and from the side at dawn and dusk, the sun a pale disc through it or gone, no stars
// behind it; and the haze the weather brings, into which the sky closes in the cloud. The cloud's
// shapes are one square of noise that repeats (CloudNoise.cs): Daylight reads the deck from it at
// the sun as this shader does, to dim the sun as the deck drifts over it.
//
// The drift and the deck's height come through global uniforms: Godot works the sky's light out
// again whenever this material changes, but not for a global, so the cloud can drift every frame
// for nothing; the weather and the hour change the light, and come as this material's own. Nor does
// it read the scene's lights (LIGHT0_*): the sun's light flickering as the cloud goes over it
// would work the sky's light out again every frame.
shader_type sky;

global uniform vec3 sun_direction;
// The deck: x its base's height over the eyes, y how far across its swirls repeat, both in metres,
// zw how far it has drifted, in squares of the noise. The cirrus the same, its drift in z down
// its streaks.
global uniform vec4 sky_deck;
global uniform vec4 sky_wisps;

uniform vec3 zenith = vec3(0.05, 0.13, 0.42);
uniform vec3 horizon = vec3(0.36, 0.55, 0.86);
uniform vec3 bounce = vec3(0.65, 0.74, 0.88);
uniform vec3 sky_light = vec3(0.216, 0.317, 0.533);
uniform float disc = 1.0;
uniform float stars = 0.0;
// The clear day's sun, or the moon: its colour times its energy, as it lights the cloud's tops.
uniform vec3 sun_light = vec3(2.3, 2.2, 2.0);
// How much of it reaches the ground, on average, for the sky's light.
uniform float sun_share = 1.0;
// The deck's base where it's even, and the haze's colour.
uniform vec3 deck_light = vec3(0.4);
uniform vec3 haze = vec3(0.4, 0.5, 0.7);
// The weather: how much of the sky the deck covers, how thick the cirrus is, how much of the sun
// comes straight through the deck's cloud, how dark its base is, how far the eyes are in the cloud,
// and how much thicker the weather's haze is than a clear day's, per metre.
uniform float cover = 0.0;
uniform float wisps = 0.0;
uniform float sun_through = 1.0;
uniform float dark = 0.0;
uniform float lying = 0.0;
uniform float murk = 0.0;
uniform sampler2D cloud_noise : filter_linear_mipmap, repeat_enable;

// As CloudNoise.cs has them.
const float SOFT = 0.12;
const float BILLOWING = 0.3;
const float BILLOW_SCALE = 4.0;
const vec2 BILLOW_OFFSET = vec2(0.37, 0.61);
// The lowest a ray's rise is taken as, where it meets a deck: past it the deck is far off in the haze.
const float LOWEST_RISE = 0.03;
// How far the haze is looked through at the horizon, in metres.
const float HORIZON_REACH = 20000.0;
// The way the jet stream draws the cirrus out, over the ground: out of the west, up the valley
// (−z), a little across it; and across it.
const vec2 WISPS_ALONG = vec2(0.43, -0.9);
const vec2 WISPS_ACROSS = vec2(0.9, 0.43);

float star_hash(vec3 cell) {
	cell = fract(cell * vec3(443.897, 441.423, 437.195));
	cell += dot(cell, cell.yzx + 19.19);
	return fract((cell.x + cell.y) * cell.z);
}

// How thick a deck covering `cover` of the sky is where its masses and billows add up to `sum`
// (CloudNoise.Density).
float deck_density(float sum) {
	float edge = 1.0 - cover;
	float density = smoothstep(edge - SOFT, edge + SOFT, sum);
	density += (1.0 - density) * smoothstep(0.9, 1.0, cover);
	return density * smoothstep(0.0, 0.05, cover);
}

// The deck's masses and billows added up at a point of it, in squares of the noise.
float deck_sum(vec2 at) {
	float masses = texture(cloud_noise, at).r;
	float billows = texture(cloud_noise, at * BILLOW_SCALE + BILLOW_OFFSET).g;
	return masses + BILLOWING * (billows - 0.5);
}

// Where a ray going `way` meets a level sheet `height` metres over the eyes, in squares of a noise
// `scale` metres across, drifted by `drift`.
vec2 on_sheet(vec3 way, float height, float scale, vec2 drift) {
	return way.xz * (height / max(way.y, LOWEST_RISE)) / scale + drift;
}

// How much light a thin cloud sends on `cosine` from the way it came: Henyey-Greenstein's.
float forward(float cosine, float g) {
	return (1.0 - g * g) / (4.0 * PI * pow(1.0 + g * g - 2.0 * g * cosine, 1.5));
}

// The sky as the eye sees it, cloud and all.
vec3 visible(vec3 eye, float up, float above, float cosine, float towards, float below, float wash) {
	vec3 colour = mix(horizon, zenith, pow(above, 0.5));
	// The glow round the sun and its disc, half a degree across.
	vec3 glow = sun_light * (pow(towards, 12.0) * 0.08 + pow(towards, 200.0) * 0.5) * disc * step(-0.02, up);
	vec3 sun_disc = sun_light * smoothstep(0.999955, 0.999968, towards) * 40.0 * disc;
	colour += glow + sun_disc;
	float hidden = 0.0;
	if (wisps > 0.001 && up > 0.0) {
		// Cirrus, drawn out down the wind: the noise's long streaks laid along the jet stream, in
		// patches and bands of it, fibres broken up.
		vec2 sheet = on_sheet(eye, sky_wisps.x, sky_wisps.y, vec2(0.0));
		vec2 at = vec2(dot(sheet, WISPS_ALONG) - sky_wisps.z, dot(sheet, WISPS_ACROSS));
		float streaks = texture(cloud_noise, at).b;
		float breaks = texture(cloud_noise, at * vec2(1.7, 3.1) + vec2(0.13, 0.77)).a;
		float patches = smoothstep(0.8 - 0.45 * wisps, 1.05 - 0.4 * wisps, texture(cloud_noise, at * 0.31 + vec2(0.5, 0.2)).r);
		float far = exp(-sky_wisps.x / max(up, LOWEST_RISE) / 60000.0);
		float wisp = smoothstep(0.5, 0.92, streaks * 0.75 + breaks * 0.45) * patches * smoothstep(0.0, 0.08, up) * far;
		wisp *= 0.5 + 0.35 * wisps;
		// Fine ice: the sun shines through it toward the eye, white overhead and gold low down.
		vec3 lit = sun_light * (0.05 + 0.3 * forward(cosine, 0.6)) + sky_light * 0.8 + bounce * 0.15;
		colour = mix(colour, lit, wisp);
		hidden = wisp;
	}
	if (cover > 0.001 && up > -0.05) {
		vec2 at = on_sheet(eye, sky_deck.x, sky_deck.y, sky_deck.zw);
		float sum = deck_sum(at);
		float far = exp(-sky_deck.x / max(up, LOWEST_RISE) / 15000.0);
		// Far off, toward the horizon, the deck runs together into its average.
		float d = mix(cover, deck_density(sum), far);
		float thick = mix(0.5, smoothstep(1.0 - cover, 1.0 - cover + 0.6, sum), far);
		// How much cloud the sun's light has crossed to get here: a little way along the deck toward it.
		vec2 sunward = normalize(sun_direction.xz + vec2(1e-5)) * 0.03;
		float shaded = deck_density(deck_sum(at + sunward));
		float reaches = 1.0 - 0.7 * shaded;
		// The base from below: brighter overhead, darker where it's thick, a storm's mottled.
		vec3 base = deck_light * (1.0 + 2.0 * above) * (3.0 / 7.0);
		base *= mix(1.3, 0.72, thick) * (1.0 - dark * 0.5 * (thick - 0.5));
		// Its thin parts shine with the sun behind them, silver near it.
		float thin = (1.0 - thick) * smoothstep(0.0, 0.4, d);
		base += sun_light * thin * reaches * (0.03 + 0.35 * forward(cosine, 0.75));
		// Low, the sun lights the deck's base from the side: gold at dawn and dusk.
		float low = 1.0 - smoothstep(0.0, 0.3, sun_direction.y);
		base += sun_light * low * reaches * (0.04 + 0.12 * pow(towards, 3.0)) * step(-0.1, sun_direction.y);
		// The sun itself through the cloud: dimmed, its glow spread wide by the thin cloud.
		vec3 through = (glow + sun_disc) * sun_through + sun_light * pow(towards, 24.0) * 0.3 * sun_through * disc;
		// The blue in the gaps through a thin veil of the same cloud, paler with it.
		colour = mix(colour, deck_light * (3.0 / 7.0) * (1.0 + 2.0 * above), 0.2 * cover);
		colour = mix(colour, base + through, d);
		hidden = max(hidden, d);
	}
	if (stars > 0.0 && up > 0.0) {
		vec3 cell = floor(eye * 900.0);
		float star = star_hash(cell);
		float shine = smoothstep(0.9975, 1.0, star) * (0.5 + 0.5 * star_hash(cell + 7.0));
		colour += vec3(0.8, 0.85, 1.0) * shine * stars * 0.12 * smoothstep(0.0, 0.15, up) * (1.0 - hidden) * (1.0 - lying);
	}
	// Falling snow under the deck: the deck seen through as much of it as lies between, the sky
	// low down all snow, as the far peaks lost in it are, so no edge of theirs shows against it.
	float falling = 1.0 - exp(-murk * min(sky_deck.x / max(up, 0.001), HORIZON_REACH));
	float fogged = 1.0 - (1.0 - wash) * (1.0 - lying) * (1.0 - falling * smoothstep(0.0, 0.3, lying));
	colour = mix(colour, haze * (1.0 + 0.15 * above * above * lying), fogged);
	// Below the horizon the snow of the valley's floor, or the haze it's lost in.
	return mix(colour, mix(bounce, haze, max(lying, 1.0 - exp(-murk * HORIZON_REACH))), below);
}

void sky() {
	vec3 eye = normalize(EYEDIR);
	float up = eye.y;
	float above = clamp(up, 0.0, 1.0);
	float cosine = dot(eye, sun_direction);
	float towards = max(cosine, 0.0);
	float below = smoothstep(0.0, -0.25, up);
	// The weather's haze, washing the sky near the horizon.
	float wash = (1.0 - exp(-murk * HORIZON_REACH)) * pow(1.0 - above, 2.0);
	vec3 colour;
	if (AT_CUBEMAP_PASS) {
		// The sky's light as a whole: averaged over the sky as a surface facing up sees it, today's
		// on a clear day; a grey sky's is three times as bright overhead as at the horizon (the
		// CIE's overcast sky), and as bright on average.
		float shape = mix(0.85 + 0.45 * (1.0 - above), (1.0 + 2.0 * above) * (3.0 / 7.0), cover);
		colour = sky_light * shape;
		float falling = 1.0 - exp(-murk * min(sky_deck.x / max(up, 0.001), HORIZON_REACH));
		colour = mix(colour, haze, 1.0 - (1.0 - wash) * (1.0 - lying) * (1.0 - falling * smoothstep(0.0, 0.3, lying)));
		// The glow round the sun: the air's haze, thin up here, as much as comes through the cloud.
		colour += sun_light * (pow(towards, 12.0) * 0.08 + pow(towards, 200.0) * 0.5) * disc * sun_share * step(-0.02, up);
		// Below the horizon the snow of the valley's floor, as bright as the light makes it.
		colour = mix(colour, bounce, below);
	} else {
		colour = visible(eye, up, above, cosine, towards, below, wash);
	}
	COLOR = colour;
}
