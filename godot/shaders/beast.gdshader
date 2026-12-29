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
			// Rudi's eyes show a rim of warm brown around the dark pupil.
			// Keep both tied to the eye UVs through glances and blinks.
			float fibre = mix(ray, .5, smoothstep(.001, .003, fine));
			float lower = 1. - smoothstep(-.52, .25, e.y);
			// Seen from just above his paws, only a few pixels separate
			// the pupil from the lid. Keep a band of chestnut in shade.
			float above = smoothstep(.62, .94, (INV_VIEW_MATRIX * vec4(VIEW, 0.)).y);
			float near_eye = above * (1. - smoothstep(1., 1.6, length(VERTEX)));
			float iris = smoothstep(.43, .53, r + .095 * near_eye + .029 * (fibre - .5)) * (1. - smoothstep(.68, .86, r));
			vec3 brown = mix(vec3(.021, .009, .006), vec3(.078, .031, .014), lower);
			brown *= 1. + .55 * near_eye;
			c = mix(vec3(.002, .0018, .003), brown * (.79 + .42 * fibre), iris);
			c = mix(c, vec3(.032, .017, .015), smoothstep(.89, 1., r));
			// A sharp, broken catchlight under the brow. Keep the sky dim
			// so it doesn't wash out the pupil in the shadow of the terminal.
			vec3 glint = reflect(-VIEW, NORMAL);
			float sky = smoothstep(.09, .60, (INV_VIEW_MATRIX * vec4(glint, 0.)).y);
			float exposed = 1. - smoothstep(.72, .98, r);
			vec2 offset = glint.xy - vec2(-.33, .42);
			// Broaden the reflection just enough to survive a subpixel shift.
			float spread = near_eye * smoothstep(.001, .006, fine);
			vec2 size = vec2(.223, .118) + vec2(.07, .12) * spread;
			float spot = length(vec2(offset.x, offset.y + .18 * offset.x) / size);
			float edge = length((offset - vec2(.214, -.11)) / vec2(.066, .089));
			float window = (.88 * (1. - smoothstep(.36, 1.1, spot)) + .29 * (1. - smoothstep(.24, 1.1, edge))) * smoothstep(.22, .76, glint.z);
			vec3 bounce = vec3(.013, .005, .002) * lower + vec3(.027, .010, .003) * near_eye * (.4 + .6 * lower);
			EMISSION = bounce * iris + exposed *
				(vec3(.003, .005, .009) * sky + vec3(.75, .90, 1.) * window * (1. - .25 * spread));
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
		rough = cavalier ? .085 : .05;
		shine = cavalier ? .105 : .55;
	} else if (kind == 2) {
		c = own_coat(texture(coats, vec3(UV, v_own.x)).rgb, v_bind, v_own);
		float cell = pebbles(v_bind * (cow ? 210. : (cavalier ? 545. : 640.)));
		float far = cavalier ? smoothstep(.0008, .0023, fine) : smoothstep(cow ? .0014 : .0005, cow ? .0040 : .0014, fine);
		c *= mix(.72 + .42 * cell, 1., far);
		NORMAL = raised(NORMAL, VERTEX, cell * (cow ? .00028 : .00016) * (1. - far));
		rough = mix(.30, .42, far);
		shine = .55;
		if (cavalier) {
			vec2 q = vec2(abs(v_bind.x), v_bind.y) * 1000. - vec2(12.4, 661.);
			float opening = length(vec2(q.x + .21 * q.y, q.y) / vec2(6.1, 6.4));
			// The vent becomes shallower where it curves into the wing.
			float slit = abs(q.y + 4.6 - .031 * q.x * q.x) / 2.0 + abs(q.x - 5.) / 10.;
			float wing = (1. - smoothstep(.2, 1.3, slit)) * (1. - smoothstep(4., 12., q.x));
			float groove = abs(v_bind.x) * 940. + smoothstep(.652, .669, v_bind.y);
			float recess = 1. - smoothstep(.64, 1.19, opening);
			recess = max(recess, max(.72 * wing, .75 * (1. - smoothstep(.1, 1.5, groove))));
			// The tops of the pebbles are smoother and wetter than the
			// creases. Keep that relief in the colour as well as the normals.
			float grain = mix(cell, .5, far);
			float mottling = .79 + .42 * soft_noise(v_bind * 210.);
			c = mix(vec3(.044, .038, .039) * mottling * (.68 + .64 * grain), vec3(.0015, .001, .002), recess);
			shine = (.28 + .26 * grain) * (1. - recess);
			rough = .45 - .13 * grain + .27 * recess;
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
		if (cavalier) {
			// The folded lining stays dark inside the cheeks. Only the front
			// of the tongue reaches daylight as the jaw and lips part.
			float tip = smoothstep(.359, .423, -v_bind.z);
			float groove = (1. - smoothstep(.0004, .0038, abs(v_bind.x))) * bare;
			c *= mix(vec3(.22, .14, .17), vec3(.94, .89, .93), bare);
			c *= (.32 + .68 * tip) * (1. - .23 * groove);
			open *= mix(.28, 1., tip);
			rough = mix(.42, .27, bare);
			shine *= .28 + .58 * tip;
		}
	} else if (kind == 4) {
		c = mix(vec3(.62, .54, .40), vec3(.40, .29, .15), smoothstep(.3, .8, soft_noise(v_bind * 300.)) * .7);
		// The baked light was measured with the lips closed. The visible
		// tooth tips pick up reflected light when the jaw drops.
		if (cavalier) open = max(open, .32 * smoothstep(.378, .412, -v_bind.z));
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
			vec3 orbit = vec3(abs(v_bind.x) - .0445, v_bind.y - .698, v_bind.z + .362);
			float rim = bare * (1. - smoothstep(.021, .032, length(orbit))) * smoothstep(0., .006, -orbit.y);
			rough = mix(rough, .16, rim);
			shine = mix(shine, .42, rim);
			float tear = pow(max(0., dot(NORMAL, VIEW)), 6.) * smoothstep(-.016, -.008, orbit.y);
			EMISSION = vec3(.063, .068, .075) * rim * tear;
			float lip = bare * smoothstep(.381, .414, -v_bind.z) * (1. - smoothstep(.630, .643, v_bind.y));
			rough = mix(rough, .33, lip);
			shine = mix(shine, .38, lip);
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
