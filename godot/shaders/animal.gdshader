shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The dogs and cows of the streets. COLOR holds how much of the dark back, the points and the white lie at a
// place, and how open it is. UV and UV2.x are the place itself in the standing animal, in metres: z, y and x.
// UV2.y is what it is made of, and in its fraction how long the hair is there. See tools/animals/beast.py.
uniform vec3 coat : source_color = vec3(.5, .32, .17);
uniform vec3 dark : source_color = vec3(.16, .1, .06);
uniform vec3 points : source_color = vec3(.07, .05, .04);
uniform vec3 white : source_color = vec3(.82, .78, .7);
uniform float back : hint_range(0., 1.) = .6;
uniform float pointed : hint_range(0., 1.) = .7;
uniform float bleached : hint_range(0., 1.) = .8;
// How much of it is patched with white, and which patches it was born with.
uniform float patched : hint_range(0., 1.) = 0.;
uniform float birth = 0.;
// Hairs to the metre, across them, and patches to the metre.
uniform float hairs = 260.;
uniform float spots = 5.;
uniform float dust : hint_range(0., 1.) = .35;

const int SKIN = 1;
const int HORN = 2;
const int NOSE = 3;
const int EYE = 4;

float roll(vec3 p) {
	p = fract(p * .1031);
	p += dot(p, p.zyx + 31.32);
	return fract((p.x + p.y) * p.z);
}

float cloud(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3. - 2. * f);
	return mix(mix(mix(roll(i), roll(i + vec3(1, 0, 0)), f.x), mix(roll(i + vec3(0, 1, 0)), roll(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(roll(i + vec3(0, 0, 1)), roll(i + vec3(1, 0, 1)), f.x), mix(roll(i + vec3(0, 1, 1)), roll(i + vec3(1)), f.x), f.y), f.z);
}

void fragment() {
	vec3 q = vec3(UV2.x, UV.y, UV.x);
	int stuff = int(floor(UV2.y + .001));
	float length_ = clamp(fract(UV2.y + .001) / .98, 0., 1.);
	float open = COLOR.a;
	float wild = cloud(q * spots * 3.7 + birth) - .5;

	vec3 colour = mix(coat, dark, COLOR.r * back);
	float patch_ = cloud(vec3(abs(q.x) * .6 + q.x * .4, q.yz) * spots + birth * 7.13) + wild * .22;
	colour = mix(colour, white, (1. - smoothstep(patched - .015, patched + .015, patch_)) * step(.01, patched));
	colour = mix(colour, points, COLOR.g * pointed);
	colour = mix(colour, white, clamp(COLOR.b * (1. + wild) * bleached, 0., 1.));

	// Hair lies back along the trunk and down the legs. It is told apart only from close by.
	vec3 along = normalize(vec3(0., -.55, .85));
	float far = length(fwidth(q)) * hairs;
	vec3 across = q - along * dot(q, along) * mix(.9, .955, length_);
	float strands = cloud(across * hairs + wild * 3.) - .5, tufts = cloud(across * hairs * .23 + 9.) - .5;
	strands *= smoothstep(1.4, .35, far);
	tufts *= smoothstep(1.4, .35, far * .23);
	float shade = 1. + strands * .42 + tufts * mix(.16, .34, length_);
	float rough = .82, shine = .22;
	float grime = dust * smoothstep(.35, 0., q.y * spots * .2) * (.6 + wild);

	if (stuff == SKIN) {
		colour = mix(vec3(.42, .25, .21), points, .25);
		shade = 1. + tufts * .2;
	} else if (stuff == HORN) {
		// Rings of growth, paler at the root.
		colour = mix(vec3(.17, .15, .13), vec3(.055, .05, .045), smoothstep(.0, 1., cloud(q * 24.)));
		shade = 1.;
		rough = .5;
		shine = .4;
		grime *= .7;
	} else if (stuff == NOSE) {
		colour = mix(vec3(.022, .02, .021), points, .3);
		shade = 1. + (cloud(q * 520.) - .5) * .5 * smoothstep(1.2, .3, length(fwidth(q)) * 520.);
		rough = .34;
		shine = .5;
		grime = 0.;
	} else if (stuff == EYE) {
		colour = vec3(.017, .009, .005);
		shade = 1.;
		rough = .07;
		shine = .7;
		grime = 0.;
		open = 1.;
	}
	colour = mix(colour * shade, vec3(.33, .29, .24), clamp(grime, 0., .55));
	ALBEDO = colour * mix(.55, 1., open);
	AO = open;
	AO_LIGHT_AFFECT = .25;
	ROUGHNESS = rough;
	SPECULAR = shine;
	if (stuff == 0) {
		float height = strands * .0011 + tufts * mix(.0016, .0045, length_);
		vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX), r1 = cross(dy, NORMAL), r2 = cross(NORMAL, dx);
		float det = dot(dx, r1);
		vec3 slope = sign(det) * (dFdx(height) * r1 + dFdy(height) * r2);
		NORMAL = normalize(abs(det) * NORMAL - slope);
	}
}
