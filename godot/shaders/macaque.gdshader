shader_type spatial;
render_mode diffuse_burley;
#include "macaque.gdshaderinc"
// A macaque's skin: face, hands, feet and ears, eyes, teeth and nails, and, from far off, its coat as well.
const float RELIEF = .0012; // metres from the lowest to the highest of the relief, as macaque_coats.py paints it
uniform sampler2D relief : filter_linear_mipmap_anisotropic, repeat_disable, hint_default_white;
varying vec3 v_bind;
varying flat vec4 v_own;
varying flat vec4 v_more;
varying flat vec2 v_what; // kind, furred
varying vec3 v_comb;
varying float v_light;

void vertex() {
	int row = int(INSTANCE_CUSTOM.x + .5);
	mat4 m = pose_of(ivec4(CUSTOM0 * 255. + .5), CUSTOM1, row);
	v_bind = VERTEX;
	v_own = texelFetch(bones, ivec2(own_at, row), 0);
	v_more = texelFetch(bones, ivec2(own_at + 1, row), 0);
	v_what = vec2(UV2.x, INSTANCE_CUSTOM.z);
	VERTEX = (vec4(aged(VERTEX, v_own.w), 1.) * m).xyz;
	NORMAL = normalize((vec4(NORMAL, 0.) * m).xyz + 1e-9);
	v_comb = (vec4(TANGENT.xyz, 0.) * m).xyz;
	v_light = shade_of(VERTEX, NORMAL, length((vec4(0., 1., 0., 0.) * m).xyz), row);
	TANGENT = vec3(1., 0., 0.);
	BINORMAL = vec3(0., 1., 0.);
}

// Turns the light as the surface rises and falls: by how many metres to the right and downwards on the picture.
vec3 raised(vec3 n, vec3 at, vec2 rise) {
	vec3 across = dFdx(at), down = dFdy(at);
	vec3 a = cross(down, n), b = cross(n, across);
	float whole = dot(across, a);
	return normalize(abs(whole) * n - sign(whole) * (rise.x * a + rise.y * b));
}

void fragment() {
	int kind = int(v_what.x + .5);
	float rough = .7, shine = .3, open = COLOR.g, bare = COLOR.b, fine = length(fwidth(v_bind)), old = 1. - v_own.w;
	vec3 c = vec3(.5);
	if (kind == 1) {
		// A hazel iris, a dark ring round it, hardly any white; a child's is greyer.
		vec2 e = UV * 2. - 1.;
		float r = length(e), turn = atan(e.y, e.x);
		float ray = .5 + .5 * sin(turn * 47. + 3. * sin(turn * 11.)), fleck = soft_noise(vec3(e * 26., v_own.y * 9.));
		vec3 iris = mix(vec3(.240, .108, .022), vec3(.130, .070, .020), fract(v_own.y * 5.7));
		iris = mix(iris * 1.2, iris * .40, smoothstep(.30, .70, r)) * (.72 + .34 * ray + .30 * fleck);
		iris = mix(iris, vec3(.10, .085, .07), .55 * smoothstep(.5, 1., v_own.w));
		c = mix(vec3(.0022), iris, smoothstep(.20, .245, r));
		c = mix(c, vec3(.011, .006, .005), smoothstep(.62, .72, r));
		c = mix(c, vec3(.115, .070, .055), smoothstep(.86, .97, r));
		// The lids' shadow on the ball, and the wet line where it meets the lower one.
		c *= mix(.28, 1., smoothstep(.98, .56, UV.y));
		open = 1.;
		rough = .06;
		shine = .32;
	} else if (kind == 3) {
		// Lips' insides, gums, tongue and palate, wet.
		float blotch = soft_noise(v_bind * 150. + v_own.y * 9.), bud = soft_noise(v_bind * 2100.);
		c = mix(vec3(.40, .125, .110), vec3(.25, .075, .075), blotch) * (.84 + .3 * bud);
		rough = .46 + .12 * bud;
		shine = .22;
		open = max(open * .8, .16);
	} else if (kind == 4) {
		// Yellower towards the gum.
		c = mix(vec3(.46, .39, .28), vec3(.30, .21, .10), smoothstep(.35, .8, soft_noise(v_bind * 340.)) * .6 * old);
		rough = .24;
		shine = .5;
	} else if (kind == 5) {
		// Nails: dark, drawn out along the finger, with a duller root.
		c = mix(vec3(.034, .026, .022), vec3(.115, .082, .066), .55 * v_own.w) * (.75 + .5 * soft_noise(v_bind * vec3(1500., 500., 160.)));
		rough = .36;
		shine = .45;
	} else {
		vec3 tex = texture(coats, vec3(UV, v_own.x)).rgb, coat = monkey_coat(tex, v_bind, v_own);
		float high = texture(relief, UV).r, close = 1. - smoothstep(.0006, .0030, fine);
		vec2 rise = (vec2(texture(relief, UV + dFdx(UV)).r, texture(relief, UV + dFdy(UV)).r) - high) * RELIEF * close;
		// Under fur the skin lies in its shade; without, the painted hairs are all there is.
		if (v_what.y > .5) coat *= mix(.70 + .2 * soft_noise(v_bind * 900.), .95, smoothstep(.0015, .005, fine));
		vec3 skin = tex;
		// Blood shows about the eyes and the brow, in some far more than in others.
		float flush = smoothstep(.030, .010, length((vec2(abs(v_bind.x), v_bind.y) - vec2(.0157, LEVEL)) / vec2(1.3, 1.))) * smoothstep(-.235, -.262, v_bind.z);
		skin *= mix(vec3(1.), vec3(1.10, .72, .68), clamp(v_more.y - .45, 0., 1.) * flush * 1.2);
		float pore = soft_noise(v_bind * 2600.), oil = soft_noise(v_bind * 85. + v_own.y * 17.);
		skin *= .93 + .14 * pore * close;
		c = mix(coat, skin, bare);
		rough = mix(.74, .50 + .14 * oil + .10 * pore, bare);
		shine = mix(.14, .36, bare);
		// Light goes through thin skin: the ears glow against the sun.
		float ear = bare * smoothstep(.040, .046, abs(v_bind.x)) * smoothstep(.436, .446, v_bind.y);
		BACKLIGHT = tex * mix(vec3(.10, .050, .036), vec3(.30, .125, .085), ear) * bare;
		vec3 lie = (VIEW_MATRIX * vec4(v_comb, 0.)).xyz * (soft_noise(v_bind * 420.) - .5) * .35 * (1. - bare);
		NORMAL = raised(normalize(NORMAL + lie), VERTEX, rise * mix(.9, 1. - .55 * v_own.w, bare));
	}
	c *= mix(1., .55, wet * (kind == 0 ? 1. - .6 * bare : 0.));
	ALBEDO = c * mix(.45, 1., open);
	AO = open * v_light;
	AO_LIGHT_AFFECT = .35;
	ROUGHNESS = mix(rough, rough * .55, wet);
	SPECULAR = shine;
}
