shader_type spatial;
#include "swayambhu.gdshaderinc"
// The white dome: lime wash renewed year after year, and over it the saffron water thrown from the top on feast days, in
// arcs like the petals of a lotus, running down. UV.x is round the dome in turns of a petal, UV2 not used.
uniform vec3 middle = vec3(0.);
uniform float crown = 10.2;
uniform float radius = 11.2;

void fragment() {
	vec3 up = normalize(facing_);
	vec2 q = where_.xz - middle.xz;
	float round_ = atan(q.x, q.y) / 6.2831853;
	float out_ = length(q);
	vec2 at = vec2(round_ * 60., where_.y - out_ * .8) / metres;
	vec3 r = texture(relief, at).rgb;
	vec4 far = texture(cloudy, vec2(round_ * 2., out_ * .03));
	vec4 near = texture(cloudy, vec2(round_ * 12., out_ * .16 + where_.y * .05));
	vec3 c = vec3(.80, .785, .74) * (.88 + .2 * far.r) * (.93 + .12 * near.g);
	// Old coats show through, and rain has greyed the shoulders.
	float run = texture(cloudy, vec2(round_ * 21., out_ * .012 + where_.y * .012)).b;
	c *= 1. - .30 * smoothstep(.52, .78, run) * smoothstep(3., 8., out_);
	// Two rows of petals: the thrown colour is thick at its upper rim and thins as it runs.
	float saffron = 0.;
	for (int k = 0; k < 2; k++) {
		float petals = 16., u = round_ * petals + .5 * float(k);
		float a = abs(fract(u) - .5) * 2.;                  // 0 in the middle of a petal, 1 between two
		float wob = texture(cloudy, vec2(u * .071 + float(k) * .3, .37)).r - .5;
		float rim = (k == 0 ? 4.9 : 7.4) + (k == 0 ? 1.5 : 1.7) * sqrt(max(0., 1. - a * a)) + wob * .7;
		float below = out_ - rim;                           // the dome's own way down
		float splash = texture(cloudy, vec2(u * .53, out_ * .07 + float(k) * .2)).g;
		float drip = texture(cloudy, vec2(u * 1.37, .11 + float(k) * .31)).b;
		float band = smoothstep(-.10, .02, below + (splash - .5) * .25) * smoothstep(.55, .12, below + (splash - .5) * .5);
		float trail = smoothstep(.02, .1, below) * smoothstep(3.2 * drip, .3, below) * smoothstep(.48, .66, drip) * .75;
		saffron = max(saffron, max(band, trail) * (.62 + .5 * splash));
	}
	c = mix(c, vec3(.78, .43, .045) * (.75 + .5 * near.r), clamp(saffron, 0., .92));
	float open = COLOR.a;
	c *= mix(.5, 1., open);
	vec3 n = leaned(up, (r.rg * 2. - 1.) * deep);
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.)).xyz);
	ALBEDO = c * mix(1., .8, rain);
	ROUGHNESS = .9 - .4 * rain;
	SPECULAR = .3;
	AO = mix(.4, 1., open);
	AO_LIGHT_AFFECT = .25;
}
