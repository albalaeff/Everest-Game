shader_type spatial;
render_mode diffuse_burley;
#include "macaque.gdshaderinc"
// A macaque's skin, face, eyes and teeth, and, from far off, its coat as well.
varying vec3 v_bind;
varying flat vec4 v_own;
varying flat vec2 v_what; // kind, furred
varying vec3 v_comb;

void vertex() {
	int row = int(INSTANCE_CUSTOM.x + .5);
	mat4 m = pose_of(ivec4(CUSTOM0 * 255. + .5), CUSTOM1, row);
	v_bind = VERTEX;
	v_own = texelFetch(bones, ivec2(126, row), 0);
	v_what = vec2(UV2.x, INSTANCE_CUSTOM.z);
	VERTEX = (vec4(VERTEX, 1.) * m).xyz;
	NORMAL = normalize((vec4(NORMAL, 0.) * m).xyz + 1e-9);
	v_comb = (vec4(TANGENT.xyz, 0.) * m).xyz;
	TANGENT = vec3(1., 0., 0.);
	BINORMAL = vec3(0., 1., 0.);
}

void fragment() {
	int kind = int(v_what.x + .5);
	vec3 c = pow(COLOR.rgb, vec3(2.2));
	float rough = .78, shine = .3, open = UV.x;
	if (kind == 1) {
		// A brown iris, a dark ring round it, hardly any white.
		float r = length(UV * 2. - 1.), turn = atan(UV.y - .5, UV.x - .5);
		float ray = .5 + .5 * sin(turn * 37. + 3. * sin(turn * 11.));
		vec3 iris = mix(vec3(.29, .115, .024), vec3(.13, .046, .011), smoothstep(.30, .74, r) * .8 + .2 * ray);
		iris = mix(iris, vec3(.16, .13, .12), .6 * (1. - smoothstep(0., .3, v_own.w)));
		c = mix(vec3(.003), iris, smoothstep(.29, .345, r));
		c = mix(c, vec3(.020, .010, .007), smoothstep(.68, .80, r));
		c = mix(c, vec3(.16, .10, .08), smoothstep(.93, 1., r) * .5);
		// The lids' shadow on the ball.
		c *= mix(.35, 1., smoothstep(.98, .55, UV.y));
		open = 1.;
		rough = .08;
		shine = .32;
	} else if (kind == 2) {
		c *= .62;
		rough = .32;
		shine = .5;
	} else if (kind == 3) {
		c *= .55;
		rough = .35;
		open *= .5;
	} else {
		float skin = kind == 4 ? 1. : UV.y, fur = COLOR.a;
		vec3 coat = coat_of(c, v_bind, v_own);
		if (v_what.y > .5) coat *= mix(.52 + .2 * soft_noise(v_bind * 900.), .78, smoothstep(.0015, .005, fwidth(v_bind.x) + fwidth(v_bind.y) + fwidth(v_bind.z)));
		else {
			// Too far for hairs: only their grain along the comb.
			float fine = 1. - smoothstep(.0008, .006, fwidth(v_bind.x) + fwidth(v_bind.y) + fwidth(v_bind.z));
			coat *= mix(1., .74 + .52 * soft_noise(v_bind * vec3(620., 300., 300.)), fine) * .86;
		}
		// Skin: creased, freckled, flushed in the grown and pale in the small, with a down of short hairs.
		vec3 q = v_bind;
		float crease = soft_noise(q * vec3(360., 1500., 620.)), pore = soft_noise(q * 2300.), blotch = soft_noise(q * 90. + v_own.x), fold = soft_noise(q * vec3(150., 620., 260.) + 9.);
		vec3 tan_ = mix(c, vec3(.375, .235, .180), .55), pale = vec3(.46, .325, .265);
		vec3 bare = mix(pale, tan_, smoothstep(.02, .35, v_own.z));
		bare = mix(bare, tan_ * vec3(1.04, .74, .70), smoothstep(.4, 1., v_own.z) * smoothstep(.15, .85, blotch + .25));
		bare *= .74 + .20 * crease + .16 * fold + .10 * pore;
		bare = mix(bare, vec3(dot(bare, vec3(.3, .6, .1))) * vec3(.95, .82, .72), .35 * smoothstep(.55, .85, soft_noise(q * 260. + 3.)));
		float hands = 1. - smoothstep(.10, .20, v_bind.y);
		bare = mix(bare, c * (.7 + .5 * crease), hands);
		c = mix(coat, bare, skin);
		rough = mix(.92, .60 + .20 * pore, skin);
		shine = mix(.12, .30, skin);
		BACKLIGHT = c * vec3(.22, .07, .045) * skin;
		NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(v_comb, 0.)).xyz * (soft_noise(v_bind * vec3(500., 260., 260.)) - .5) * .5 * (1. - skin));
		float close = 1. - smoothstep(.0004, .0016, length(fwidth(v_bind)));
		NORMAL = raised(NORMAL, VERTEX, skin * close * (crease * .00035 + fold * .0008 + pore * .00012));
	}
	c *= mix(1., .58, wet * (kind == 0 ? 1. - .6 * UV.y : 0.));
	ALBEDO = c * mix(.45, 1., open);
	AO = open;
	AO_LIGHT_AFFECT = .35;
	ROUGHNESS = mix(rough, rough * .55, wet);
	SPECULAR = shine;
}
