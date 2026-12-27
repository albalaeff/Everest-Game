// What the large birds share (src/Core/Kathmandu/Birds): their bones and how a feather is drawn. INSTANCE_CUSTOM: the
// bird's row in the bone texture, the load that bends its open feathers, how far its lids are shut, and a seed.
uniform sampler2D bones : filter_nearest, repeat_disable;
uniform sampler2D plumage : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float wet = 0.;
// How far the ends of the wing's feathers bend, in metres.
uniform float bend = .05;

varying flat vec3 v_coat; // which coat, number, seed
varying vec4 v_zone;      // along the bird, up from its belly, across a tract, open to the light
varying float v_lid;
varying vec3 v_across;

mat4 bone(int b, int row) {
	return mat4(texelFetch(bones, ivec2(b * 3, row), 0), texelFetch(bones, ivec2(b * 3 + 1, row), 0), texelFetch(bones, ivec2(b * 3 + 2, row), 0), vec4(0., 0., 0., 1.));
}

void vertex() {
	int row = int(INSTANCE_CUSTOM.x + .5), kind = int(UV2.x + .5);
	ivec4 b = ivec4(CUSTOM0 * 255. + .5);
	mat4 m = bone(b.x, row);
	if (CUSTOM0.z > .003) m = m * (1. - CUSTOM0.z) + CUSTOM0.z * bone(b.y, row);
	vec4 p = vec4(VERTEX, 1.);
	// Air bends the long vanes, most at their ends.
	if (kind == 7 || kind == 8) p.y += INSTANCE_CUSTOM.y * UV.y * UV.y * bend * (kind == 7 ? .6 + .8 * UV2.y : .35);
	v_across = normalize((vec4(1., 0., 0., 0.) * m).xyz + 1e-6);
	VERTEX = (p * m).xyz;
	NORMAL = normalize((vec4(NORMAL, 0.) * m).xyz + 1e-9);
	v_coat = vec3(float(kind), UV2.y, INSTANCE_CUSTOM.w);
	v_zone = COLOR;
	v_lid = INSTANCE_CUSTOM.z;
}

float hash(float n) { return fract(sin(n * 91.345 + 3.1) * 47453.5453); }

// The sky's light comes from above; from below only what the ground or the water gives back. The city's sky is one
// colour all round and would leave a bird in the shade flat.
float sky(vec3 up) { return 1. - .62 * (.5 - .5 * up.y); }

// The same rhythm of dark and light across a feather, softened where the bars grow thinner than a pixel.
float bars(float at, float blur) { return mix(.5 + .5 * sin(at * TAU), .5, smoothstep(.2, .7, blur)); }

// The colours of a feather's barbs and quill, and how far its light falls away from the quill.
struct Vane {
	float along, out_, shade, quill, roll, clear;
};

Vane vane(vec2 uv, float number, float fine, float quill) {
	Vane v;
	float side = uv.x * 2. - 1.;
	v.along = uv.y;
	v.out_ = abs(side);
	float lines = sin((v.along * 5.2 - v.out_ * 1.1) * 60. + number * 40.);
	// Here and there the barbs part.
	float split = smoothstep(.93, 1., sin((v.along * 5.2 - v.out_ * 1.1) * 7. + number * 91.)) * smoothstep(.45, 1., v.out_);
	v.clear = 1. - smoothstep(.012, .045, fine);
	v.shade = 1. + (.12 * lines - .30 * split) * v.clear;
	v.quill = (1. - smoothstep(.02, .035 + fine, v.out_)) * (1. - v.along) * quill;
	v.roll = side + lines * .12 * v.clear;
	return v;
}
