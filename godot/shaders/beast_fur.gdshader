shader_type spatial;
render_mode diffuse_burley, cull_back, alpha_to_coverage;
#include "beast.gdshaderinc"
// A dog's or a cow's hair: the skin drawn again and again, each time a little further out and along the lie of the hair, and
// cut away everywhere but where a hair passes through.
const float LONG = .1; // COLOR.r of 1, in metres
const float CELL = .00095;
uniform bool cavalier = false;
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
	vec3 at = (vec4(VERTEX, 1.) * m).xyz;
	float size = length((vec4(0., 1., 0., 0.) * m).xyz);
	// Each hair stands up from its root and bends over; wet, it lies flat.
	float h = v_high, tall = COLOR.r * LONG * size;
	vec3 lean = nap * (h * (.45 + .75 * h)) * mix(.95, 1.25, wet);
	lean += vec3(0., -1., 0.) * h * h * .10;
	at += (out_ * h * mix(.34, .16, wet) + lean) * tall;
	VERTEX = at;
	NORMAL = normalize(out_ + nap * .35 * h);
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
	vec3 lock_ = vec3(soft_noise(v_bind * 170.), soft_noise(v_bind * 170. + 17.), soft_noise(v_bind * 170. + 41.)) - .5;
	vec3 p = v_bind + lock_ * .16 * LONG * v_high * COLOR.r;
	// Hairs finer than a pixel are drawn thicker and fewer; further off still they are a soft edge and no more, so that
	// they never sparkle.
	float wide = length(dFdx(v_bind)), tall = length(dFdy(v_bind)), pixel = max(min(min(wide, tall) * 1.5, (wide + tall) * .5), 1e-6);
	float lod = clamp(log2(pixel * 1.25 / CELL), 0., 5.), low = floor(lod), part = smoothstep(.15, .85, lod - low);
	float blur = smoothstep(.9, 2.6, lod);
	// Average the fine undercoat sooner on the spaniel. The longer
	// feathering and whiskers have their own silhouette mesh.
	if (cavalier) blur = max(blur, smoothstep(.00065, .0025, pixel) * .84);
	float number, other;
	float a = hairs(p, n, CELL * exp2(low), v_high, number);
	if (part > .01) {
		a = mix(a, hairs(p, n, CELL * exp2(low + 1.), v_high, other), part);
		number = mix(number, other, part);
	}
	if (cavalier) {
		a = mix(a, .93, .38 * (1. - v_high));
		number = mix(number, .5, .52);
	}
	number = mix(number, .5, blur);
	a = mix(a, clamp(1. - 1.1 * v_high, 0., 1.), blur);
	// Thinner where the skin shows through.
	a *= smoothstep(.95, .45, COLOR.b + .3 * v_high * COLOR.b);
	if (COLOR.r * LONG < .0012) a = 0.;
	ALPHA = a;
	ALPHA_SCISSOR_THRESHOLD = .40;
	ALPHA_ANTIALIASING_EDGE = .25;
	ALPHA_TEXTURE_COORDINATE = v_bind.xz * 800.;
	vec3 c = own_coat(texture(coats, vec3(UV, v_own.x)).rgb, v_bind, v_own);
	vec3 dyed = c;
	// Duller at the root, and every hair its own.
	c = mix(mix(vec3(grey_of(c)), c, .5) * .84, c * 1.05, smoothstep(.05, .7, v_high));
	c *= (.88 + .24 * number) * mix(mix(mix(.62, .82, smoothstep(.25, .6, grey_of(c))), .84, blur), mix(1.12, .97, blur), smoothstep(0., .85, v_high));
	if (cavalier) {
		c = mix(c, dyed * (.88 + .16 * v_high), .72);
	}
	c *= mix(1., .5, wet);
	ALBEDO = c * mix(.5, 1., COLOR.g);
	AO = v_light * COLOR.g * mix(mix(.6, .9, blur), 1., v_high);
	AO_LIGHT_AFFECT = .3;
	ROUGHNESS = mix(.62, .36, wet);
	SPECULAR = .22;
	// Light comes through the tips.
	BACKLIGHT = c * .30 * v_high * (1. - .6 * blur);
	RIM = (cavalier ? .07 : .12) * (1. - blur);
	RIM_TINT = .8;
	// Every hair has a side turned to the light and one away from it.
	vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).xyz;
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(cross(v_nap, up), 0.)).xyz * (number - .5) * .3);
}
