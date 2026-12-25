// What the macaques' skin and fur share (src/Swayambhu/Pelts.cs). INSTANCE_CUSTOM: the monkey's row in the bone texture, how
// high in the fur this layer is, whether it is furred at all. The last two texels of a row are the monkey's own: seed,
// shade of the coat, redness of the face, age.
uniform sampler2D bones : filter_nearest, repeat_disable;
uniform float wet = 0.;

mat4 pose_of(ivec4 id, vec4 share, int row) {
	mat4 m = mat4(0.);
	for (int i = 0; i < 4; i++) {
		if (share[i] < .002) continue;
		int x = id[i] * 3;
		m += share[i] * mat4(texelFetch(bones, ivec2(x, row), 0), texelFetch(bones, ivec2(x + 1, row), 0), texelFetch(bones, ivec2(x + 2, row), 0), vec4(0., 0., 0., 1.));
	}
	return m;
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

// Every coat is its own: greyer or more golden, darker or paler, and an infant's is dark all over.
vec3 coat_of(vec3 c, vec3 at, vec4 own) {
	float grey = dot(c, vec3(.3, .59, .11));
	c = mix(c, vec3(grey) * vec3(1.02, 1., .96), clamp(.30 - own.y * .22, 0., .6)) * vec3(.70, .685, .665);
	c *= 1. + own.y * .10 + (soft_noise(at * 23. + own.x) - .5) * .22;
	return mix(vec3(.045, .034, .026) + c * .20, c, smoothstep(.0, .32, own.w));
}

// Turns the light as if the surface rose and fell by so many metres.
vec3 raised(vec3 n, vec3 at, float height) {
	vec3 across = dFdx(at), down = dFdy(at);
	vec3 a = cross(down, n), b = cross(n, across);
	float whole = dot(across, a);
	vec3 slope = sign(whole) * (dFdx(height) * a + dFdy(height) * b);
	return normalize(abs(whole) * n - slope);
}
