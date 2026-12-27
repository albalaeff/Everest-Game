shader_type spatial;
render_mode diffuse_burley, cull_back, alpha_to_coverage;
#include "macaque.gdshaderinc"
// A macaque's fur: the skin drawn again and again, each time a little further out and along the lie of the hair, and cut
// away everywhere but where a hair passes through.
const float LONG = .1; // COLOR.r of 1, in metres
const float CELL = .00085;
varying vec3 v_bind;
varying vec3 v_nap;
varying float v_light;
varying flat vec4 v_own;
varying flat float v_high;

void vertex() {
	int row = int(INSTANCE_CUSTOM.x + .5);
	mat4 m = pose_of(ivec4(CUSTOM0 * 255. + .5), CUSTOM1, row);
	v_bind = VERTEX;
	v_own = texelFetch(bones, ivec2(own_at, row), 0);
	v_high = INSTANCE_CUSTOM.y;
	vec3 out_ = normalize((vec4(NORMAL, 0.) * m).xyz + 1e-9), nap = normalize((vec4(TANGENT.xyz, 0.) * m).xyz + 1e-9);
	vec3 at = (vec4(aged(VERTEX, v_own.w), 1.) * m).xyz;
	float size = length((vec4(0., 1., 0., 0.) * m).xyz);
	// Each hair stands up from its root and bends over; wet, it lies flat. A child's is down, and stands off it.
	float h = v_high, tall = COLOR.r * LONG * mix(size, 1., .25);
	vec3 lean = nap * (h * (.40 + .70 * h)) * mix(1. - .3 * v_own.w, 1.25, wet);
	lean += vec3(0., -1., 0.) * h * h * .16;
	at += (out_ * h * mix(.44 + .16 * v_own.w, .18, wet) + lean) * tall;
	VERTEX = at;
	NORMAL = normalize(out_ + nap * .40 * h);
	v_nap = nap;
	v_light = light_of(at, out_, size, row, stands);
	TANGENT = vec3(1., 0., 0.);
	BINORMAL = vec3(0., 1., 0.);
}

// How much of a hair of one grid is here: its number for the colour comes out as well.
float hairs(vec3 p, vec3 n, float cell, float high, out float number) {
	vec3 q = p / cell, i = floor(q), j = hash33(i);
	vec3 d = q - i - (.28 + .44 * j);
	d -= n * dot(d, n);
	number = j.x;
	float tall = .45 + .55 * j.y;
	float left = 1. - high / tall;
	return left <= 0. ? 0. : smoothstep(1., .55, length(d) / (.56 * pow(left, .42) + .02));
}

void fragment() {
	vec3 n = normalize(cross(dFdx(v_bind), dFdy(v_bind)) + 1e-12);
	// Hairs lean together in locks towards their tips.
	vec3 lock_ = vec3(soft_noise(v_bind * 190.), soft_noise(v_bind * 190. + 17.), soft_noise(v_bind * 190. + 41.)) - .5;
	vec3 p = v_bind + lock_ * .17 * LONG * v_high * COLOR.r;
	// Hairs finer than a pixel are drawn thicker and fewer; further off still they are a soft edge and no more, so that
	// they never sparkle.
	float wide = length(dFdx(v_bind)), tall = length(dFdy(v_bind)), pixel = max(min(min(wide, tall) * 1.5, (wide + tall) * .5), 1e-6);
	float lod = clamp(log2(pixel * 1.25 / CELL), 0., 5.), low = floor(lod), part = smoothstep(.15, .85, lod - low);
	float blur = smoothstep(.9, 2.6, lod);
	float number, other;
	float a = hairs(p, n, CELL * exp2(low), v_high, number);
	if (part > .01) {
		a = mix(a, hairs(p, n, CELL * exp2(low + 1.), v_high, other), part);
		number = mix(number, other, part);
	}
	number = mix(number, .5, blur);
	a = mix(a, clamp(1. - 1.1 * v_high, 0., 1.), blur);
	// Thinner where the skin shows through.
	a *= smoothstep(.95, .40, COLOR.b + .35 * v_high * COLOR.b);
	if (COLOR.r * LONG < .0012) a = 0.;
	ALPHA = a;
	ALPHA_SCISSOR_THRESHOLD = .40;
	ALPHA_ANTIALIASING_EDGE = .25;
	ALPHA_TEXTURE_COORDINATE = v_bind.xz * 800.;
	vec3 c = monkey_coat(texture(coats, vec3(UV, v_own.x)).rgb, v_bind, v_own);
	// Grey at the root, then banded, golden towards the tip.
	float grey = grey_of(c);
	c = mix(vec3(grey) * vec3(.74, .70, .67), c * vec3(1.12, 1.05, .94), smoothstep(.05, .75, v_high));
	c *= 1. - .30 * smoothstep(.10, .0, abs(v_high + .12 * number - .66)) * (1. - blur) * smoothstep(.35, .12, grey);
	c *= (.80 + .40 * number) * mix(mix(.58, .80, blur), mix(1.16, .96, blur), smoothstep(0., .85, v_high));
	c *= mix(1., .52, wet);
	ALBEDO = c * mix(.5, 1., COLOR.g);
	AO = v_light * COLOR.g * mix(mix(.55, .9, blur), 1., v_high);
	AO_LIGHT_AFFECT = .3;
	ROUGHNESS = mix(.64, .36, wet);
	SPECULAR = .20;
	// Light comes through the tips.
	BACKLIGHT = c * .40 * v_high * (1. - .6 * blur);
	RIM = .14 * (1. - blur);
	RIM_TINT = .8;
	// Every hair has a side turned to the light and one away from it.
	vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).xyz;
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(cross(v_nap, up), 0.)).xyz * (number - .5) * .4);
}
