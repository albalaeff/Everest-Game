// What the skin and the fur of the dogs and cows share (src/Kathmandu/Animals/Coats.cs). INSTANCE_CUSTOM: the animal's row in
// the bone texture, how high in the fur this layer is, whether it is furred at all. After an animal's bones
// come what is its own (which coat, a number of its own, paler or darker, how dusty) and how high the ground under it is.
// COLOR: hair (tenths of a metre), openness, bareness.
uniform sampler2D bones : filter_nearest, repeat_disable;
uniform sampler2DArray coats : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform int own_at = 159;
uniform float wet = 0.;
uniform float stands = .5; // how high its back is

mat4 pose_of(ivec4 id, vec4 share, int row) {
	mat4 m = mat4(0.);
	for (int i = 0; i < 4; i++) {
		if (share[i] < .002) continue;
		int x = id[i] * 3;
		m += share[i] * mat4(texelFetch(bones, ivec2(x, row), 0), texelFetch(bones, ivec2(x + 1, row), 0), texelFetch(bones, ivec2(x + 2, row), 0), vec4(0., 0., 0., 1.));
	}
	return m;
}

// How much of the sky's light comes to a place on its skin: from above all of it, from below what the road gives back, and the
// less the nearer to the road it is. The city's sky is one colour all round and would leave it flat.
float light_of(vec3 at, vec3 out_, float size, int row, float tall) {
	float high = clamp((at.y - texelFetch(bones, ivec2(own_at + 1, row), 0).x) / (tall * size), 0., 1.);
	float down = .5 - .5 * out_.y;
	return max(.1, 1. - down * mix(1.1, .66, high));
}

float hash13(vec3 p) {
	p = fract(p * .1031);
	p += dot(p, p.zyx + 31.32);
	return fract((p.x + p.y) * p.z);
}

vec3 hash33(vec3 p) {
	p = fract(p * vec3(.1031, .1030, .0973));
	p += dot(p, p.yxz + 33.33);
	return fract((p.xxy + p.yxx) * p.zyx);
}

float soft_noise(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3. - 2. * f);
	return mix(mix(mix(hash13(i), hash13(i + vec3(1, 0, 0)), f.x), mix(hash13(i + vec3(0, 1, 0)), hash13(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash13(i + vec3(0, 0, 1)), hash13(i + vec3(1, 0, 1)), f.x), mix(hash13(i + vec3(0, 1, 1)), hash13(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

float grey_of(vec3 c) {
	return dot(c, vec3(.3, .59, .11));
}

// No two of a coat are quite alike: warmer or greyer, darker or paler, and some have lain in the dust.
vec3 own_coat(vec3 c, vec3 at, vec4 own) {
	c = mix(vec3(grey_of(c)), c, .82 + .36 * fract(own.y * 7.3));
	c *= 1. + own.z * .22 + (soft_noise(at * 9. + own.y * 31.) - .5) * .16;
	float dust = own.w * smoothstep(.35, .8, soft_noise(at * 6. + own.y * 57.) * .7 + .3 * soft_noise(at * 31.));
	return mix(c, vec3(.19, .155, .12), dust * .5);
}
