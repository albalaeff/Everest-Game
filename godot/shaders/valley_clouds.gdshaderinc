// Kathmandu only. Project onto a curved cap: the distance is bounded and
// changes smoothly all the way down to the hills, even when looking level.
float valley_range(float up) {
	return 2.05 / (up + sqrt(up * up + 0.1025));
}

// Use the 256 px weather texture's filtered levels at grazing angles.
// Pixel width is measured before divergent sky / cloud branches.
float valley_lod(float reach, float scale, float pixel) {
	return log2(max(1.0, 256.0 * pixel * scale * reach * reach));
}

// Every rotation below maps 16 tiles to whole repeats in both axes. A gust
// carries all scales together through the wrap in ValleySky. No screen noise,
// camera translation or second clock is involved.
vec2 crosswind(vec2 p) {
	return mat2(vec2(13.0, 9.0), vec2(-9.0, 13.0)) * (p / 16.0);
}

// High ice fans out into hooks, with soft clumps at the heads of the trails.
// Only the finest fibres use the texture's strongly directional blue channel.
vec4 valley_ice(vec3 eye, float reach, float pixel, float cosine) {
	float scale = sky_wisps.x / sky_wisps.y;
	vec2 sheet = eye.xz * (scale * reach);
	vec2 p = vec2(dot(sheet, WISPS_ALONG) - sky_wisps.z, dot(sheet, WISPS_ACROSS));
	float lod = valley_lod(reach, scale, pixel);
	vec2 flow = vec2(7.0 * p.x - 3.0 * p.y, 3.0 * p.x + 7.0 * p.y) / 16.0;
	vec4 wind = textureLod(cloud_noise, flow + vec2(0.44, 0.23), lod);
	vec2 bent = p + vec2(0.13, 0.085) * (wind.ga - 0.5);
	vec4 knots = textureLod(cloud_noise, crosswind(bent) + vec2(0.61, 0.14), lod);
	vec4 veil = textureLod(cloud_noise, bent + vec2(0.0, 0.032 * (knots.a - 0.5)), lod);
	float patches = smoothstep(0.46, 0.86, 0.66 * wind.r + 0.34 * knots.r);
	float ice = smoothstep(0.38, 0.81, 0.54 * knots.a + 0.27 * veil.b + 0.19 * veil.g);
	float tuft = smoothstep(0.58, 0.85, 0.60 * knots.g + 0.40 * veil.r);
	float opacity = patches * (0.56 * ice + 0.39 * tuft) * wisps * smoothstep(0.035, 0.28, eye.y);
	float scatter = forward(min(cosine, 1.0), 0.58);
	vec3 lit = sky_light * 1.16 + bounce * 0.16 + sun_light * (0.21 + 0.38 * scatter);
	return vec4(lit, opacity);
}

// A broad, asymmetric updraft bends the bank. Sample the bank once per
// sightline: projecting a stack of identical sheets drew a row of copies
// of every cloud edge. Smaller lobes eat into its boundary independently.
vec2 valley_mass(vec2 p, float lod, out vec2 centre) {
	vec2 large = vec2(6.0 * p.x + 5.0 * p.y, 6.0 * p.y - 5.0 * p.x) / 16.0;
	vec4 air = textureLod(cloud_noise, large + vec2(0.27, 0.58), lod);
	centre = p + vec2(0.056, 0.094) * (air.ga - 0.5);
	vec4 bank = textureLod(cloud_noise, centre, lod);
	vec2 roll = crosswind(centre) * 3.0 + vec2(0.32, 0.71) + (bank.ga - 0.5) * 0.043;
	vec4 lobes = textureLod(cloud_noise, roll, lod + 0.7);
	float mass = 0.72 * bank.r + 0.28 * air.r;
	float shape = 0.5 + 1.22 * (mass - 0.5) + 0.24 * (bank.g - 0.5)
		+ 0.18 * (lobes.r - 0.5) + 0.10 * (lobes.g - 0.5);
	return vec2(shape, mass);
}

// Integrate extinction toward the light, with closer samples for the
// scalloped rims. Quality changes the shadow resolution, never the outline.
float valley_transmission(vec2 centre, float lod, float depth) {
	vec2 beam = sun_direction.xz * mix(0.116, 0.043, max(sun_direction.y, 0.0));
	float shadow = 0.0;
	for (int i = 0; i < 6; i++) {
		if (i >= valley_light_steps) break;
		float t = (float(i) + 0.5) / float(valley_light_steps);
		vec4 ahead = textureLod(cloud_noise, centre + beam * (t * t), lod + t * 2.0);
		shadow += smoothstep(0.92 - cover, 1.24 - cover, ahead.r + 0.22 * (ahead.g - 0.5));
	}
	return exp(-1.55 * depth - 2.4 * shadow / float(valley_light_steps));
}

vec4 valley_bank(vec3 eye, float reach, float pixel, float cosine, bool reflection) {
	float scale = sky_deck.x / sky_deck.y;
	float lod = valley_lod(reach, scale, pixel);
	vec2 centre;
	vec2 field = valley_mass(eye.xz * (scale * reach) + sky_deck.zw, lod, centre);
	float storm = smoothstep(0.55, 1.0, cover);
	float depth = smoothstep(0.86 - cover, 1.46 - cover, field.x);
	float column = 1.0 - exp(-depth * (2.8 + 1.8 * storm) * sqrt(reach));
	float opacity = mix(column, 1.0, smoothstep(0.84, 1.0, cover)) * smoothstep(0.0, 0.09, cover);
	// Rain closes the gaps, but relief remains in the low, wet underside.
	float thick = mix(depth, field.y, 0.28 + 0.58 * storm);
	float beam = 1.0 - thick;
	if (!reflection && opacity > 0.001 && storm < 1.0) {
		beam = valley_transmission(centre, lod, depth);
	}
	float edge = (1.0 - depth) * (0.3 + 0.7 * beam);
	float glow = forward(min(cosine, 1.0), 0.68);
	vec3 underside = deck_light * mix(vec3(1.48, 1.52, 1.58), vec3(0.52, 0.61, 0.74), thick);
	underside *= (0.86 + 0.28 * eye.y) * (1.0 - 0.36 * storm);
	vec3 lit = sun_light * (0.24 * beam + edge * (0.21 + 0.46 * glow)) * (1.0 - storm);
	vec3 bank = underside + lit;
	// The far banks share the haze colour of the ridgeline. Keep the solar
	// disc hidden through a closed front even when it is low over the hills.
	float near_bank = smoothstep(0.0, 0.26, eye.y);
	return vec4(mix(haze, bank, 0.13 + 0.87 * near_bank), mix(cover, opacity, near_bank));
}

vec4 valley_sky(vec3 background, vec3 eye, float cosine, float pixel, bool reflection) {
	float reach = valley_range(eye.y);
	float hidden = 0.0;
	vec3 colour = background;
	if (wisps > 0.0) {
		vec4 high = valley_ice(eye, reach, pixel, cosine);
		colour = mix(colour, high.rgb, high.a);
		hidden = high.a;
	}
	if (cover > 0.0) {
		vec4 low = valley_bank(eye, reach, pixel, cosine, reflection);
		colour = mix(colour, low.rgb, low.a);
		hidden += (1.0 - hidden) * low.a;
	}
	return vec4(colour, hidden);
}
