shader_type spatial;
render_mode diffuse_burley, cull_disabled, alpha_to_coverage;
#include "beast.gdshaderinc"
// As on the macaques, tufts of the spaniel's coat that stand off the rest: strips along the lie of the hair, cut into hairs that thin out to a
// point. COLOR.r is how far along a strip a place is, COLOR.b how far across; UV is where its root is on the coat.
varying vec3 v_bind;
varying vec3 v_nap;
varying vec3 v_across;
varying float v_light;
varying flat vec4 v_own;
varying flat float v_which;
varying flat float v_whisker;

void vertex() {
	int row = 0;
	mat4 m = pose_of(ivec4(CUSTOM0 * 255. + .5), CUSTOM1, row);
	v_bind = VERTEX;
	v_whisker = UV2.x;
	v_own = texelFetch(bones, ivec2(own_at, row), 0);
	v_which = fract(dot(UV, vec2(127.1, 311.7)) * 43.7);
	NORMAL = normalize((vec4(NORMAL, 0.) * m).xyz + 1e-9);
	v_nap = normalize((vec4(TANGENT.xyz, 0.) * m).xyz + 1e-9);
	v_across = cross(NORMAL, v_nap);
	vec3 at = (vec4(VERTEX, 1.) * m).xyz;
	float size = length((vec4(0., 1., 0., 0.) * m).xyz);
	// Tips hang; wet, all of it does.
	at.y -= COLOR.r * COLOR.r * size * mix(.0035, .009, wet);
	VERTEX = at;
	v_light = light_of(at, NORMAL, size, row, stands);
	TANGENT = vec3(1., 0., 0.);
	BINORMAL = vec3(0., 1., 0.);
}

void fragment() {
	float along = COLOR.r, across = COLOR.b * 5. + v_which * 31.;
	// Hairs side by side, each a little bent, of its own length.
	across += sin(along * 4. + v_which * 40.) * .35;
	float i = floor(across), number = hash13(vec3(i, v_which * 91., 3.)), tall = .55 + .45 * hash13(vec3(i, v_which * 57., 9.));
	float left = 1. - along / tall, off = abs(fract(across) - .5) * 2.;
	float hair = left <= 0. ? 0. : smoothstep(1., .55, off / (.95 * pow(left, .5) + .02));
	float blur = smoothstep(.35, 1.1, fwidth(COLOR.b) * 5.);
	// From far off, only the outline of a pointed tuft.
	float tuft = 1. - smoothstep(.58, 1., abs(COLOR.b * 2. - 1.) + along * .62);
	float strand = mix(number, .5, blur);
	float body = mix(hair, tuft, .19 + .72 * blur) * smoothstep(0., .06, along);
	body *= mix(.70 + .30 * strand, 1., blur);
	ALPHA = v_whisker > .5 ? 1. - smoothstep(.71, 1., along) : body;
	ALPHA_SCISSOR_THRESHOLD = .36;
	ALPHA_ANTIALIASING_EDGE = .25;
	ALPHA_TEXTURE_COORDINATE = v_bind.xz * 800.;
	vec3 c = own_coat(texture(coats, vec3(UV, v_own.x)).rgb, v_bind, v_own);
	float grey = grey_of(c);
	c = mix(c, vec3(grey) * vec3(1.22, 1., .79), .14 * along);
	c *= (.86 + .28 * strand) * mix(.87, 1.12, smoothstep(0., .9, along)) * mix(1., .52, wet);
	if (v_whisker > .5) c = vec3(.96, .89, .78);
	ALBEDO = c * mix(.5, 1., COLOR.g);
	AO = v_light * mix(COLOR.g, 1., .5 * along) * mix(.72, 1., along);
	AO_LIGHT_AFFECT = .3;
	ROUGHNESS = mix(.60, .36, wet);
	SPECULAR = .13;
	BACKLIGHT = c * .18 * along;
	RIM = .047;
	RIM_TINT = .8;
	vec3 n = FRONT_FACING ? NORMAL : -NORMAL;
	NORMAL = normalize(n + (VIEW_MATRIX * vec4(v_across, 0.)).xyz * (fract(across) - .5) * .36 * (1. - blur));
}
