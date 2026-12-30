// What the camps' shaders share (#454): colours kept as sRGB in eight bits, the light the gold fly lets through.

// sRGB's numbers, as a point's colours are kept, in linear light.
vec3 tent_linear(vec3 srgb) {
	return mix(srgb / 12.92, pow((srgb + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), srgb));
}

// The colour the gold fly passes, of the light through it.
const vec3 TENT_THROUGH_FLY = vec3(1.0, 0.76, 0.36);
