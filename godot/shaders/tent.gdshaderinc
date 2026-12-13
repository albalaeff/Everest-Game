// What the camps' shaders share (#454): colours kept as sRGB in eight bits, the ripstop's weave
// and the creases of cloth pulled over poles, and the light the gold fly lets through.

// sRGB's numbers, as a point's colours are kept, in linear light.
vec3 tent_linear(vec3 srgb) {
	return mix(srgb / 12.92, pow((srgb + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), srgb));
}

// Ripstop's grid of heavier threads, about 6 mm square, faded out where it would shimmer.
float tent_ripstop(vec2 on) {
	vec2 cells = on * 160.0;
	vec2 line = abs(fract(cells) - 0.5);
	float thread = smoothstep(0.40, 0.5, max(line.x, line.y));
	float blur = length(fwidth(cells));
	return thread * (1.0 - smoothstep(0.25, 0.7, blur));
}

// The colour the gold fly passes, of the light through it.
const vec3 TENT_THROUGH_FLY = vec3(1.0, 0.76, 0.36);
