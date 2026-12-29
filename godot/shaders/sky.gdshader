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
//
// And the real night sky (#525, Heavens.cs): the stars to magnitude 7 where they stand over
// Base Camp at the hour, each a point of its true brightness and colour, dimmed and reddened by the
// air near the horizon; the Milky Way's glow; the planets; the Moon at its phase. They're in the
// stars' own frame (ICRS), which sky_turn turns the world's ways into, a global, so the sky turning
// with the clock costs nothing; the cubemap pass leaves them out, their light being nothing to the
// scene's.
shader_type sky;

global uniform vec3 sun_direction;
// The deck: x its base's height over the eyes, y how far across its swirls repeat, both in metres,
// zw how far it has drifted, in squares of the noise. The cirrus the same, its drift in z down
// its streaks.
global uniform vec4 sky_deck;
global uniform vec4 sky_wisps;
// The turn from the world's ways to the stars' (ICRS), at the hour.
global uniform mat3 sky_turn;

uniform vec3 zenith = vec3(0.05, 0.13, 0.42);
uniform vec3 horizon = vec3(0.36, 0.55, 0.86);
uniform vec3 bounce = vec3(0.65, 0.74, 0.88);
uniform vec3 sky_light = vec3(0.216, 0.317, 0.533);
uniform float disc = 1.0;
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
// Zero on the climb, whose CPU shadow model samples the original single sheet.
uniform int valley_slices = 0;
uniform float valley_humidity = 0.0;
uniform sampler2D cloud_noise : filter_linear_mipmap, repeat_enable;

// The stars by their cell of the sky (StarCells.cs): for each cell where its list starts and how
// many it holds; and the list, two texels a star, its way and V magnitude, then its colour.
uniform sampler2D star_cells : filter_nearest;
uniform sampler2D star_list : filter_nearest;
// A star of V 0's light, its radiance times the solid angle it covers; and the magnitudes over which
// the faintest fade out, as the eye loses them: wholly shown brighter than x, gone fainter than y.
uniform float star_light = 0.0;
uniform vec2 star_fade = vec2(6.2, 7.0);
// The Milky Way's faint stars, in ICRS's right ascension and declination, and the radiance its 1.0 is.
uniform sampler2D milky_way : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float milky_light = 0.0;
// The planets, Mercury to Uranus: their ways in ICRS and V magnitudes, and their colours.
uniform vec4 planets[6];
uniform vec3 planet_colours[6];
// The Moon: its way in ICRS and its half-width in radians; the way the Sun lights it from and how
// bright its lit face is; the brightest a pixel of it is drawn; and its dark part's light, the Earth's.
uniform vec4 moon_way = vec4(0.0, 0.0, 1.0, 0.0);
uniform vec4 moon_sun = vec4(0.0);
uniform float moon_most = 1.0;
uniform float moon_earth = 0.0;
// 1 when the scene's light is the Moon's (sun_light, from sun_direction): the air round it glows.
uniform float moon_glow = 0.0;

// One step of the Mobile renderer's screen buffer: ten bits a channel over a range of two.
const float BUFFER_STEP = 2.0 / 1023.0;

// As StarCells.cs has them.
const int STAR_SIDE = 48;
const int STAR_LIST_WIDTH = 1024;
// How wide a point of light is drawn, its glow's standard deviation in pixels.
const float POINT_SPREAD = 0.7;
// How much the air dims a star overhead, red, green and blue (StarLight.Extinction), in nepers:
// magnitudes times 0.4 ln 10.
const vec3 EXTINCTION = vec3(0.06, 0.10, 0.17) * 0.921034;
// How bright a point of light is drawn at its middle before it spreads wider instead, as the eye
// sees the brightest stars bigger: a radiance; and the widest it spreads, its glow's standard
// deviation in radians, a quarter of the margin a star's cell has round it (StarCells.Margin).
const float POINT_FULL = 4.0;
const float WIDEST_POINT = 0.0026;
// The brightest a point of light is drawn: Venus and Sirius glare, but not as a sun.
const float BRIGHTEST_POINT = 40.0;
// How much of the Milky Way's colour shows.
const float MILKY_COLOUR = 0.5;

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

// The cell of the sky a way in ICRS falls in, as StarCells.Cell finds it.
int star_along(float tangent) {
	return clamp(int(floor((atan(tangent) * 4.0 / PI + 1.0) * 0.5 * float(STAR_SIDE))), 0, STAR_SIDE - 1);
}

ivec2 star_cell(vec3 way) {
	vec3 a = abs(way);
	int face;
	vec2 st;
	if (a.x >= a.y && a.x >= a.z) {
		face = way.x > 0.0 ? 0 : 1;
		st = way.yz / a.x;
	} else if (a.y >= a.z) {
		face = way.y > 0.0 ? 2 : 3;
		st = way.xz / a.y;
	} else {
		face = way.z > 0.0 ? 4 : 5;
		st = way.xy / a.z;
	}
	return ivec2(face * STAR_SIDE + star_along(st.x), star_along(st.y));
}

// How much of a point of light shows, by its V magnitude, as the eye loses the faintest.
float shown(float magnitude) {
	return exp(-0.921034 * magnitude) * (1.0 - smoothstep(star_fade.x, star_fade.y, magnitude));
}

// A point of light of V `magnitude` and `colour` at `point`, its light at `way`, `spread2` the
// squared spread of a faint star's glow: a pixel or so. One brighter than POINT_FULL in the middle
// spreads a little wider with the same light, as the eye sees the brightest bigger, not only
// brighter: Venus a few pixels across, Sirius a little less, the faint stars points.
vec3 point_light(vec3 way, vec3 point, float magnitude, vec3 colour, float spread2) {
	vec3 off = cross(way, point);
	float off2 = dot(off, off);
	if (dot(way, point) < 0.0) {
		return vec3(0.0);
	}
	float peak = star_light * shown(magnitude) / (2.0 * PI * spread2);
	float wide2 = min(spread2 * pow(max(peak / POINT_FULL, 1.0), 0.2), WIDEST_POINT * WIDEST_POINT);
	wide2 = max(wide2, spread2);
	if (off2 > 16.0 * wide2) {
		return vec3(0.0);
	}
	return colour * min(peak * spread2 / wide2, BRIGHTEST_POINT) * exp(-off2 / (2.0 * wide2));
}

// The stars and the planets near a way in ICRS, a pixel `pixel` radians across: their light.
vec3 points(vec3 way, float pixel) {
	float spread2 = POINT_SPREAD * POINT_SPREAD * pixel * pixel;
	vec3 light = vec3(0.0);
	vec2 cell = texelFetch(star_cells, star_cell(way), 0).rg;
	int first = int(cell.x);
	int count = int(cell.y);
	for (int k = 0; k < count; k++) {
		int texel = (first + k) * 2;
		ivec2 at = ivec2(texel % STAR_LIST_WIDTH, texel / STAR_LIST_WIDTH);
		vec4 star = texelFetch(star_list, at, 0);
		// Each cell lists its brightest first: past the faintest shown, none of the rest shows.
		if (star.w > star_fade.y) {
			break;
		}
		light += point_light(way, star.xyz, star.w, texelFetch(star_list, at + ivec2(1, 0), 0).rgb, spread2);
	}
	for (int k = 0; k < 6; k++) {
		light += point_light(way, planets[k].xyz, planets[k].w, planet_colours[k], spread2);
	}
	return light;
}

// The Milky Way's glow at a way in ICRS, from its map in right ascension and declination: the
// gradients taken where the map's right ascension doesn't wrap round, so its seam draws no line.
vec3 milky(vec3 way, vec2 along_x, vec2 along_y) {
	vec2 at = vec2(fract(atan(way.y, way.x) / TAU), 0.5 - asin(clamp(way.z, -1.0, 1.0)) / PI);
	vec3 band = textureGrad(milky_way, at, along_x, along_y).rgb;
	// Half its colour, as photographs show it: to the eye it's nearly grey.
	return mix(vec3(dot(band, vec3(0.2126, 0.7152, 0.0722))), band, MILKY_COLOUR) * milky_light;
}

// The Moon at a way in ICRS, a pixel `pixel` radians across: its light, and how much of what's
// behind it it hides. Its face is worked out at nine points across the pixel, and its light in the
// pixel is drawn no brighter than moon_most: so its edge is smooth, and a crescent thinner than a
// pixel shows as the bright sliver the eye sees, not dimmed by the dark sky beside it in the pixel.
vec4 moon(vec3 way, float pixel) {
	vec3 centre = moon_way.xyz;
	if (dot(way, centre) < cos(moon_way.w + 2.0 * pixel)) {
		return vec4(0.0);
	}
	float sine = sin(moon_way.w);
	vec3 u = normalize(cross(centre, abs(centre.z) < 0.9 ? vec3(0.0, 0.0, 1.0) : vec3(1.0, 0.0, 0.0)));
	vec3 v = cross(centre, u);
	float lit = 0.0;
	float covered = 0.0;
	for (int i = -1; i <= 1; i++) {
		for (int j = -1; j <= 1; j++) {
			vec3 at = way + (u * float(i) + v * float(j)) * (pixel / 3.0);
			vec3 across = (at - centre * dot(at, centre)) / sine;
			float out2 = dot(across, across);
			if (out2 < 1.0) {
				covered += 1.0 / 9.0;
				vec3 normal = across - centre * sqrt(1.0 - out2);
				lit += step(0.0, dot(normal, moon_sun.xyz)) / 9.0;
			}
		}
	}
	vec3 face = vec3(1.0, 0.97, 0.92) * (min(moon_sun.w * lit, moon_most) + moon_earth * (covered - lit));
	return vec4(face, covered);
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

// Single scattering through a finite optical column. Rayleigh optical depths
// follow wavelength^-4. Water in the lower air raises the grey aerosol term.
// Keep the existing ephemeris, horizon colour and twilight / night solution.
vec3 basin_scatter(vec3 background, float above, float cosine) {
	vec3 rayleigh = vec3(0.051, 0.115, 0.256);
	float mie = mix(0.024, 0.096, valley_humidity);
	float mass = inversesqrt(above * above + 0.012);
	vec3 extinction = rayleigh + vec3(mie);
	vec3 scattered = (1.0 - exp(-mass * extinction)) / extinction;
	float molecular = (3.0 / (16.0 * PI)) * (1.0 + cosine * cosine);
	float aerosol = forward(min(cosine, 1.0), 0.73);
	vec3 incident = sun_light * (rayleigh * molecular + vec3(mie * aerosol));
	vec3 air = scattered * (incident * 4.3 + sky_light * extinction * 0.55);
	return mix(background, air, 0.61 * disc * smoothstep(0.0, 0.22, above));
}

// Follow the ray up through the moving deck. Each slice samples a sheared,
// vertically eroded cloud field and a second point toward the light. Integrate
// opacity front to back, stopping early inside a thick core. No temporal jitter.
vec3 basin_cloud(vec3 eye, float distant, vec2 sunward) {
	float rise = max(eye.y, 0.12);
	float step_y = 290.0 / float(valley_slices);
	float opacity = 0.0;
	float core = 0.0;
	float lighting = 0.0;
	for (int i = 0; i < 6; i++) {
		if (i >= valley_slices || opacity > 0.985) break;
		float h = (float(i) + 0.5) / float(valley_slices);
		vec2 at = eye.xz * ((sky_deck.x + 290.0 * h) / (rise * sky_deck.y)) + sky_deck.zw;
		vec2 shear = vec2(0.025, -0.009) * h;
		vec2 detail = at * BILLOW_SCALE + BILLOW_OFFSET + vec2(0.17, 0.09) * h;
		float shape = textureLod(cloud_noise, at + shear, 0.0).r;
		float billow = textureLod(cloud_noise, detail, 0.0).g;
		float field = shape + BILLOWING * (billow - 0.5) - 0.42 * (h - 0.48) * (h - 0.48);
		float density = deck_density(field);
		float depth = density * step_y * (0.011 + 0.012 * cover) / rise;
		float weight = (1.0 - opacity) * (1.0 - exp(-depth));
		float over = textureLod(cloud_noise, at + shear + sunward * (1.0 - h), 0.5).r;
		float shadow = deck_density(over) * (1.0 - h);
		core += weight * smoothstep(1.0 - cover, 1.62 - cover, field);
		lighting += weight * exp(-2.1 * shadow);
		opacity += weight;
	}
	vec3 integrated = vec3(opacity, vec2(core, lighting) / max(0.001, opacity));
	return mix(vec3(cover, 0.5, 0.45), integrated, distant * smoothstep(0.035, 0.22, eye.y));
}

// The sky as the eye sees it, cloud and all.
vec3 visible(vec3 eye, float up, float above, float cosine, float towards, float below, float wash, float pixel, vec4 along) {
	vec3 colour = mix(horizon, zenith, pow(above, 0.5));
	if (valley_slices > 0 && disc > 0.0) colour = basin_scatter(colour, above, cosine);
	// The glow round the sun and its disc, half a degree across.
	vec3 glow = sun_light * (pow(towards, 12.0) * 0.08 + pow(towards, 200.0) * 0.5) * disc * step(-0.02, up);
	vec3 sun_disc = sun_light * smoothstep(0.999955, 0.999968, towards) * 40.0 * disc;
	// The Moon's glow, when the light's its: as the sun's, from as much light as it gives.
	glow += sun_light * (pow(towards, 12.0) * 0.08 + pow(towards, 200.0) * 0.5) * moon_glow * step(-0.02, up);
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
		float far = exp(-sky_deck.x / max(up, LOWEST_RISE) / 15000.0);
		vec2 sunward = normalize(sun_direction.xz + vec2(1e-5)) * 0.03;
		float d;
		float thick;
		float reaches;
		if (valley_slices > 0) {
			vec3 volume = basin_cloud(eye, far, sunward * (1.8 - sun_direction.y));
			d = volume.x;
			thick = volume.y;
			reaches = volume.z;
		} else {
			vec2 at = on_sheet(eye, sky_deck.x, sky_deck.y, sky_deck.zw);
			float sum = deck_sum(at);
			d = mix(cover, deck_density(sum), far);
			thick = mix(0.5, smoothstep(1.0 - cover, 1.0 - cover + 0.6, sum), far);
			reaches = 1.0 - 0.7 * deck_density(deck_sum(at + sunward));
		}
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
	if (up > -0.01 && hidden < 0.999 && lying < 0.999) {
		// The real sky behind the air's own light, through as much air as lies that way, and the
		// cloud: the Moon, and the stars, planets and Milky Way it doesn't hide.
		vec3 way = sky_turn * eye;
		vec3 behind = vec3(0.0);
		if (star_light > 0.0) {
			behind += points(way, pixel);
		}
		if (milky_light > 0.0) {
			behind += milky(way, along.xy, along.zw);
		}
		vec4 moon_seen = moon(way, pixel);
		behind = behind * (1.0 - moon_seen.a) + moon_seen.rgb;
		float h = max(degrees(asin(up)), -1.0);
		float air = 1.0 / (max(up, 0.0) + 0.50572 * pow(h + 6.07995, -1.6364));
		colour += behind * exp(-EXTINCTION * air) * (1.0 - hidden) * (1.0 - lying);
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
		if (valley_slices > 0 && above > 0.0) {
			// Broad cloud masses in the small incremental radiance map. Reserve
			// the full volume for sky pixels on screen.
			vec2 uv = on_sheet(eye, sky_deck.x, sky_deck.y, sky_deck.zw);
			float bank = deck_density(textureLod(cloud_noise, uv, 1.0).r);
			colour = mix(basin_scatter(colour, above, cosine), deck_light * shape, bank);
		}
		float falling = 1.0 - exp(-murk * min(sky_deck.x / max(up, 0.001), HORIZON_REACH));
		colour = mix(colour, haze, 1.0 - (1.0 - wash) * (1.0 - lying) * (1.0 - falling * smoothstep(0.0, 0.3, lying)));
		// The glow round the sun: the air's haze, thin up here, as much as comes through the cloud.
		colour += sun_light * (pow(towards, 12.0) * 0.08 + pow(towards, 200.0) * 0.5) * disc * sun_share * step(-0.02, up);
		// Below the horizon the snow of the valley's floor, as bright as the light makes it.
		colour = mix(colour, bounce, below);
	} else {
		// A pixel's width, as an angle, and how the Milky Way's map moves across it: taken here,
		// where every pixel runs alike, as derivatives must be. Right ascension's are taken from
		// whichever of it and it turned half round doesn't wrap between the pixels.
		float pixel = sqrt(length(dFdx(eye)) * length(dFdy(eye)));
		vec3 way = sky_turn * eye;
		vec2 at = vec2(atan(way.y, way.x) / TAU, 0.5 - asin(clamp(way.z, -1.0, 1.0)) / PI);
		vec2 dx = dFdx(at);
		vec2 dy = dFdy(at);
		vec2 turned = vec2(dFdx(fract(at.x + 0.5)), dFdy(fract(at.x + 0.5)));
		vec2 plain = vec2(dFdx(fract(at.x)), dFdy(fract(at.x)));
		dx.x = abs(plain.x) < abs(turned.x) ? plain.x : turned.x;
		dy.x = abs(plain.y) < abs(turned.y) ? plain.y : turned.y;
		colour = visible(eye, up, above, cosine, towards, below, wash, pixel, vec4(dx, dy));
		// The screen's buffer keeps ten bits a channel (twice the range of one), and the night's
		// exposure opens it four times over: a dark sky's gradients, the Moon's glow most, would
		// step in rings. Half a step's noise either way, a different one each channel, turns the
		// steps into a fine grain, as the scene's own shaders do with use_debanding.
		vec3 grain = fract(vec3(dot(vec2(171.0, 231.0), FRAGCOORD.xy)) / vec3(103.0, 71.0, 97.0)) - 0.5;
		colour = max(colour + grain * BUFFER_STEP, vec3(0.0));
	}
	COLOR = colour;
}
