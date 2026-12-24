shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_back;

// What the traffic policeman wears over his uniform (tools/people/officer.py). COLOR is its colour, and in its
// alpha what it is made of. UV is the place on the piece in metres.
const int CLOTH = 0;
const int VINYL = 1;
const int GILT = 2;
const int PATENT = 3;
const int PLASTIC = 4;
const int FILM = 5;

uniform float wet : hint_range(0., 1.) = 0.;
// How much light comes back from the silver of the waistcoat: lamps are on.
uniform float lamps : hint_range(0., 1.) = 0.;
// Threads to the metre: a glove's knit is coarser than a tie.
uniform float threads = 1900.;

varying flat int stuff;

void vertex() {
	stuff = int(COLOR.a * 5. + .5);
}

float roll(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

float cloud(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3. - 2. * f);
	return mix(mix(roll(i), roll(i + vec2(1, 0)), f.x), mix(roll(i + vec2(0, 1)), roll(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
	vec3 colour = COLOR.rgb;
	float dull = .82, shine = .25, metal = 0., height = 0.;
	if (stuff == CLOTH) {
		vec2 t = UV * threads * 3.14159;
		float near = smoothstep(2.6, .6, length(fwidth(t)));
		float knit = sin(t.x) * sin(t.y);
		colour *= 1. + .09 * knit * near + .05 * (cloud(UV * 90.) - .5);
		height = knit * near * .000018;
	} else if (stuff == VINYL) {
		dull = .46 + .1 * cloud(UV * 160.);
		shine = .45;
		// Handled and worn outdoors.
		colour *= .93 + .07 * smoothstep(.2, .8, cloud(UV * 26.));
	} else if (stuff == GILT) {
		metal = .92;
		dull = .28 + .14 * cloud(UV * 300.);
		shine = .5;
	} else if (stuff == PATENT) {
		dull = .11 + .05 * cloud(UV * 40.);
		shine = .55;
	} else if (stuff == PLASTIC) {
		dull = .52;
		shine = .4;
	} else {
		// Two silver bands round the waistcoat and one over each shoulder.
		float round_ = max(step(abs(UV.y - 1.125), .025), step(abs(UV.y - 1.275), .025));
		float over = step(abs(abs(UV.x) - .112 * (1. - .9 * step(.235, abs(UV.x)))), .02) * step(1.3, UV.y);
		float back = step(abs(.47 - abs(UV.x) - .112), .02) * step(1.3, UV.y);
		float band = clamp(round_ + max(over, back), 0., 1.);
		vec2 net = UV * 620. * 3.14159;
		float near = smoothstep(2.6, .6, length(fwidth(net)));
		colour *= 1. - .25 * near * step(.55, sin(net.x) * sin(net.y));
		colour = mix(colour, vec3(.62, .64, .66), band);
		dull = mix(.78, .3, band);
		EMISSION = mix(colour * .05, vec3(.75, .8, .85), band) * lamps * .55;
	}
	ALBEDO = colour * mix(1., .7, wet * float(stuff == CLOTH));
	ROUGHNESS = mix(dull, dull * .6, wet);
	SPECULAR = shine;
	METALLIC = metal;
	if (height != 0.) {
		vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX), r1 = cross(dy, NORMAL), r2 = cross(NORMAL, dx);
		float det = dot(dx, r1);
		vec3 slope = sign(det) * (dFdx(height) * r1 + dFdy(height) * r2);
		NORMAL = normalize(abs(det) * NORMAL - slope);
	}
}
