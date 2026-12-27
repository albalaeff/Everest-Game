shader_type spatial;
render_mode diffuse_burley;
#include "beast.gdshaderinc"
// A dog's or a cow's skin: nose, eyes, mouth, teeth, horns and claws, and, from further off, its coat as well.
uniform bool cow = false;
uniform bool cavalier = false;
varying vec3 v_bind;
varying flat vec4 v_own;
varying flat vec2 v_what; // kind, furred
varying vec3 v_comb;
varying float v_light;

void vertex() {
	int row = int(INSTANCE_CUSTOM.x + .5);
	mat4 m = pose_of(ivec4(CUSTOM0 * 255. + .5), CUSTOM1, row);
	v_bind = VERTEX;
	v_own = texelFetch(bones, ivec2(own_at, row), 0);
	v_what = vec2(UV2.x, INSTANCE_CUSTOM.z);
	VERTEX = (vec4(VERTEX, 1.) * m).xyz;
	NORMAL = normalize((vec4(NORMAL, 0.) * m).xyz + 1e-9);
	v_comb = (vec4(TANGENT.xyz, 0.) * m).xyz;
	v_light = light_of(VERTEX, NORMAL, length((vec4(0., 1., 0., 0.) * m).xyz), row, stands);
	TANGENT = vec3(1., 0., 0.);
	BINORMAL = vec3(0., 1., 0.);
}

// Turns the light as if the surface rose and fell by so many metres.
vec3 raised(vec3 n, vec3 at, float height) {
	vec3 across = dFdx(at), down = dFdy(at);
	vec3 a = cross(down, n), b = cross(n, across);
	float whole = dot(across, a);
	vec3 slope = sign(whole) * (dFdx(height) * a + dFdy(height) * b);
	return normalize(abs(whole) * n - slope);
}

// Wet, pebbled leather: cells a millimetre or two across with creases between them.
float pebbles(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	float a = 9., b = 9.;
	for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) {
		vec3 c = vec3(float(x), float(y), float(z));
		vec3 d = c + .15 + .7 * hash33(i + c) - f;
		float far = dot(d, d);
		if (far < a) { b = a; a = far; } else if (far < b) b = far;
	}
	return smoothstep(.02, .30, sqrt(b) - sqrt(a));
}

void fragment() {
	int kind = int(v_what.x + .5);
	float rough = .78, shine = .3, open = COLOR.g, bare = COLOR.b, fine = length(fwidth(v_bind));
	vec3 c = vec3(.5), up = vec3(0.);
	if (kind == 1) {
		vec2 e = UV * 2. - 1.;
		float r = length(e), turn = atan(e.y, e.x), ray = .5 + .5 * sin(turn * 41. + 3. * sin(turn * 13.));
		if (cow) {
			// Nearly black, the pupil a wide bar across it.
			vec3 iris = mix(vec3(.060, .026, .011), vec3(.022, .010, .006), smoothstep(.25, .8, r) * .8 + .2 * ray);
			c = mix(vec3(.0025), iris, smoothstep(.92, 1.10, length(e / vec2(.52, .27))));
			c = mix(c, vec3(.012, .007, .006), smoothstep(.72, .82, r));
			c = mix(c, vec3(.30, .22, .19), smoothstep(.86, .95, r));
		} else if (cavalier) {
			// Almost no sclera shows around a Cavalier's dark brown iris.
			vec3 brown = mix(vec3(.057, .023, .009), vec3(.142, .068, .024), ray * .58);
			c = mix(vec3(.003, .003, .005), brown, smoothstep(.46, .54, r));
			c = mix(c, vec3(.009, .005, .004), smoothstep(.69, .89, r));
			c = mix(c, vec3(.098, .079, .065), smoothstep(.96, 1., r) * .26);
			// The smooth cornea picks up the sky and a small highlight.
			// Follow the reflection as the gaze and the camera change.
			vec3 glint = reflect(-VIEW, NORMAL);
			float sky = smoothstep(.06, .85, glint.y);
			vec2 offset = glint.xy - vec2(-.35, .46);
			float spot = length(vec2(offset.x, offset.y + .24 * offset.x) / vec2(.228, .120));
			float glimmer = length((offset - vec2(.215, -.08)) / vec2(.059, .077));
			float reflected = (.78 * (1. - smoothstep(.4, 1.1, spot)) + .33 * (1. - smoothstep(.3, 1.1, glimmer))) * smoothstep(.40, .83, glint.z);
			// Faint, warm light carried round the lower iris. Keep the
			// pupil black and break up the edge with the radial fibres.
			float amber = smoothstep(.45, .61, r) * (1. - smoothstep(.66, .85, r));
			amber *= (.64 + .36 * ray) * (1. - smoothstep(-.6, .38, e.y));
			EMISSION = vec3(.035, .012, .004) * amber + vec3(.68, .84, 1.) * (.007 * sky + reflected + .023 * exp(-.44 * spot * spot) * max(glint.z, 0.));
		} else {
			// Amber to dark brown, with a dark ring round it and the white only at the corners.
			vec3 pale = mix(vec3(.23, .095, .018), vec3(.075, .026, .008), smoothstep(.25, .75, fract(v_own.y * 5.7)));
			vec3 iris = mix(pale, pale * .42, smoothstep(.40, .80, r) * .8 + .2 * ray);
			c = mix(vec3(.0025), iris, smoothstep(.33, .39, r));
			c = mix(c, vec3(.010, .006, .005), smoothstep(.72, .82, r));
			c = mix(c, vec3(.24, .18, .15), smoothstep(.90, .97, r));
		}
		// The lids' shadow on the ball.
		c *= mix(.30, 1., smoothstep(1., .52, UV.y));
		open = 1.;
		rough = cavalier ? .10 : .05;
		shine = cavalier ? .15 : .55;
	} else if (kind == 2) {
		c = own_coat(texture(coats, vec3(UV, v_own.x)).rgb, v_bind, v_own);
		float cell = pebbles(v_bind * (cow ? 210. : 640.)), far = smoothstep(cow ? .0014 : .0005, cow ? .0040 : .0014, fine);
		c *= mix(.72 + .42 * cell, 1., far);
		NORMAL = raised(NORMAL, VERTEX, cell * (cow ? .00028 : .00016) * (1. - far));
		rough = mix(.30, .42, far);
		shine = .55;
		if (cavalier) {
			vec2 q = vec2(abs(v_bind.x), v_bind.y) * 1000. - vec2(12.5, 671.);
			float opening = length(vec2(q.x + .21 * q.y, q.y) / vec2(5.8, 6.4));
			float slit = abs(q.y + 3.9 - .12 * q.x) / 1.85 + abs(q.x - 6.) / 10.;
			float groove = abs(v_bind.x) * 950. + smoothstep(.665, .679, v_bind.y);
			float depth = min(min(opening, slit), groove);
			float recess = 1. - smoothstep(.64, 1.19, depth);
			float grain = soft_noise(v_bind * 525.);
			c = mix(vec3(.030, .024, .025) * (.67 + .72 * grain), vec3(.0015, .001, .002), recess);
			shine = (.25 + .22 * grain) * (1. - recess);
			rough = .38 + .13 * grain + .25 * recess;
		}
	} else if (kind == 3) {
		// Gums, tongue and palate, wet.
		float blotch = soft_noise(v_bind * 120. + v_own.y * 9.), bud = soft_noise(v_bind * 1900.);
		c = mix(vec3(.42, .115, .10), vec3(.30, .075, .075), blotch) * (.82 + .3 * bud);
		c = mix(c, vec3(.52, .17, .155) * (.85 + .25 * bud), bare);
		if (cow) c = mix(c, vec3(.16, .12, .13), .35 + .4 * blotch);
		rough = .30;
		shine = .5;
		open = mix(max(open, .35), 1., bare);
	} else if (kind == 4) {
		c = mix(vec3(.62, .54, .40), vec3(.40, .29, .15), smoothstep(.3, .8, soft_noise(v_bind * 300.)) * .7);
		rough = .28;
		shine = .5;
	} else if (kind == 5) {
		// Horn, hoof and claw: drawn out along their length, ringed near the root.
		c = own_coat(texture(coats, vec3(UV, v_own.x)).rgb, v_bind, v_own);
		if (!cow) c = vec3(.052, .044, .038);
		c *= .78 + .44 * soft_noise(v_bind * vec3(420., 90., 420.));
		rough = .46;
		shine = .4;
	} else {
		vec3 tex = texture(coats, vec3(UV, v_own.x)).rgb, coat = own_coat(tex, v_bind, v_own);
		// The streaks painted into the coat stand up as hairs do.
		float relief = grey_of(tex) / (grey_of(textureLod(coats, vec3(UV, v_own.x), 3.5).rgb) + .01) - 1., close = 1. - smoothstep(.0010, .0045, fine);
		if (v_what.y > .5) coat *= mix(.62 + .2 * soft_noise(v_bind * 900.), .90, smoothstep(.0015, .005, fine));
		vec3 q = v_bind;
		float crease = soft_noise(q * vec3(420., 900., 420.)), pore = soft_noise(q * 2300.);
		vec3 skin = tex * (.80 + .22 * crease + .16 * pore);
		c = mix(coat, skin, bare);
		rough = mix(.72, .56, bare);
		shine = mix(.16, .30, bare);
		if (cavalier) {
			// A thin tear line catches the light just inside the lower lid.
			vec3 orbit = vec3(abs(v_bind.x) - .048, v_bind.y - .705, v_bind.z + .365);
			float rim = bare * (1. - smoothstep(.021, .032, length(orbit))) * smoothstep(0., .006, -orbit.y);
			rough = mix(rough, .16, rim);
			shine = mix(shine, .54, rim);
		}
		BACKLIGHT = c * vec3(.30, .09, .06) * bare;
		up = (VIEW_MATRIX * vec4(v_comb, 0.)).xyz * (soft_noise(v_bind * 420.) - .5) * .35 * (1. - bare);
		NORMAL = raised(normalize(NORMAL + up), VERTEX, close * mix(clamp(relief, -.6, .6) * .0011, crease * .0004 + pore * .0001, bare));
	}
	c *= mix(1., .52, wet * (kind == 0 ? 1. - .6 * bare : 0.));
	ALBEDO = c * mix(.5, 1., open);
	AO = open * v_light;
	AO_LIGHT_AFFECT = .35;
	ROUGHNESS = mix(rough, rough * .55, wet);
	SPECULAR = shine;
}
