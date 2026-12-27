shader_type spatial;
render_mode cull_disabled, diffuse_burley;
// The ruddy shelducks of the Bagmati: orange, with a pale head, black flight feathers and tail, a white forewing and
// a green gloss on the inner quills.
#include "bird.gdshaderinc"

void fragment() {
	int kind = int(v_coat.x + .5);
	float number = v_coat.y, seed = v_coat.z;
	float along = v_zone.x * 20., up = v_zone.y;
	bool drake = fract(seed) > .5;
	float shade = mix(.88, 1.08, hash(seed + 5.1));
	vec3 rust = vec3(.430, .128, .030) * shade, deep = vec3(.300, .072, .014) * shade, straw = vec3(.640, .285, .090) * shade;
	vec3 buff = mix(vec3(.640, .400, .200), vec3(.700, .500, .300), float(!drake)), chalk = vec3(.800, .740, .640), white = vec3(.740, .700, .620), ink = vec3(.0140, .0135, .0140);

	vec3 c = rust;
	float rough = .72, shine = .30, open = v_zone.w, thin = 0.;
	float fine = fwidth(UV.y) + fwidth(UV.x), patchy = hash(floor(number * 97.) + seed * 31.);
	vec3 plain = NORMAL;

	if (kind == 0 || kind == 1 || kind == 6) {
		// Small feathers: a pattern over the skin.
		vec2 at = kind == 0 ? vec2(UV.x * 3., UV.y * 1.5) : kind == 1 ? vec2(UV.y * .9, UV.x * 1.5).yx * vec2(1., -1.) : vec2(UV.x * 2.6, UV.y * .72);
		float head = kind == 0 ? smoothstep(11.6, 14., along) : 0.;
		// Those of the head and the neck are as fine as fur.
		vec4 tile = mix(texture(plumage, at + seed * 7.), texture(plumage, at * vec2(2., 2.) + seed * 3.), step(.5, head));
		vec2 slope = (tile.rg * 2. - 1.) * (kind == 0 ? mix(.42, .13, head) : .42);
		open *= mix(1., tile.a, kind == 0 ? mix(.7, .25, head) : .6);
		vec3 side = normalize(cross(NORMAL, normalize((VIEW_MATRIX * vec4(0., 1., .001, 0.)).xyz)));
		NORMAL = normalize(NORMAL + side * slope.x + cross(side, NORMAL) * slope.y);
		float tone = tile.b;
		if (kind == 0) {
			float ragged = along + (tone - .5) * 1.7;
			// Darker on the back, warmer on the breast, with pale edges to the feathers of the flanks.
			c = mix(rust, deep, .45 * smoothstep(.55, .9, up));
			c = mix(c, straw, .30 * smoothstep(.45, .9, tone) * smoothstep(.75, .35, up));
			// Black rump, and rust again under the tail.
			c = mix(c, ink, (1. - smoothstep(1.2, 2.1, ragged)) * smoothstep(.45, .6, up));
			// The neck pales to the head; the face is the palest, most of all in the duck.
			c = mix(c, buff, smoothstep(9., 13.6, ragged + (1. - up) * .6));
			float face = smoothstep(15.2, 17.6, along + (tone - .5) * .8) * smoothstep(1., .62, up);
			c = mix(c, chalk, face * (drake ? .55 : .95));
			float crown = smoothstep(14.5, 16., along) * smoothstep(.72, .95, up);
			c = mix(c, vec3(.50, .33, .19), crown * .40);
			// What is left in winter of the drake's black collar.
			if (drake) c = mix(c, ink, .62 * smoothstep(.50, .10, abs(along + (tone - .5) * .5 - 9.7 + (up - .5) * .5)));
			c *= mix(.86, 1.12, tone);
			rough = mix(.72, .82, head);
			thin = .04;
		} else if (kind == 1) {
			c = mix(rust, deep, .3 * v_zone.y);
			c = mix(c, ink, smoothstep(.70, .76, v_zone.x + .10 * v_zone.y));
			c *= mix(.85, 1.12, tone);
		} else {
			// The open arm: white above and below, a little cream near the body.
			c = mix(white, vec3(.72, .52, .33), .35 * smoothstep(.3, .0, v_zone.x)) * mix(.88, 1.05, tone);
			if (up < .5) c = white * mix(.80, 1., tone);
			thin = .16;
		}
	} else if (kind <= 5 || (kind >= 7 && kind <= 10) || kind == 16) {
		Vane v = vane(UV, number, fine, kind == 4 || kind == 5 ? .3 : 1.);
		c = rust;
		rough = .74;
		shine = .20;
		if (kind == 2) {
			c = ink * 1.25;
			rough = .46;
		} else if (kind == 3) {
			// The innermost quills, grey-brown and rust, lie over the green ones; the lowest edge shows a line of gloss.
			c = mix(mix(rust, vec3(.20, .095, .045), .55), deep, .35 * patchy);
			float gloss = 1. - smoothstep(.16, .26, number);
			c = mix(c, vec3(.012, .085, .040), gloss);
			shine = mix(.30, .8, gloss);
			rough = mix(.62, .36, gloss);
		} else if (kind == 4) {
			// Coverts: white at the bend, and most of it under the feathers of flank and shoulder.
			float bare = smoothstep(.20, .10, v_zone.y + .16 * (patchy - .5)) * smoothstep(.62, .3, v_zone.x);
			c = mix(mix(rust, straw, .18 * patchy), white, bare);
			c = mix(c, straw, .32 * smoothstep(.72, .97, v.along) * (1. - bare));
		} else if (kind == 5) {
			c = mix(rust, deep, .38 * patchy);
			c = mix(c, straw, .34 * smoothstep(.72, .97, v.along));
		} else if (kind == 7) {
			c = mix(ink, vec3(.030, .026, .022), .5 * v.along);
			rough = .45;
		} else if (kind == 8) {
			// The green glass of the outer secondaries, black beneath and at the root; the inner ones are rust.
			float inner = smoothstep(.70, .78, number), glance = clamp(dot(NORMAL, VIEW), 0., 1.);
			vec3 film = mix(vec3(.008, .070, .030), vec3(.040, .032, .055), smoothstep(.55, .15, glance));
			c = mix(film, ink, smoothstep(.25, .0, v.along));
			if (!FRONT_FACING) c = vec3(.050, .047, .045);
			c = mix(c, mix(rust, vec3(.20, .095, .045), .4), inner);
			shine = mix(.8, .3, inner);
			rough = mix(.34, .62, inner);
		} else if (kind == 9) {
			c = ink * 1.1;
			rough = .62;
			shine = .16;
		} else if (kind == 10) c = up > .5 ? ink * 1.2 : mix(deep, rust, patchy);
		else {
			c = mix(white, vec3(.72, .54, .36), .22 * patchy);
			// The coverts over the hand's quills are black.
			c = mix(c, ink, smoothstep(.70, .76, v_zone.x) * smoothstep(.24, .12, number));
		}
		c *= v.shade * (.95 + .1 * patchy);
		c = mix(c, c * .5 + .02, v.quill * .8);
		NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(v_across, 0.)).xyz * v.roll * (kind >= 7 ? .3 : .42) * (FRONT_FACING ? 1. : -1.));
		open *= mix(kind >= 7 ? .9 : .60, 1., smoothstep(0., .5, v.along)) * mix(1., .84, smoothstep(.75, 1., v.out_) * float(kind < 6));
		thin = kind >= 7 ? (kind == 16 ? .25 : .10) : 0.;
	} else if (kind == 11 || kind == 17) {
		// Dark grey skin in small plates, and the webs between the toes.
		float rows = UV.y * 700., plate = abs(fract(rows + step(.5, fract(UV.x * 2.)) * .5) - .5) * 2.;
		c = vec3(.040, .038, .038) * mix(1., mix(.65, 1.2, smoothstep(.1, .5, plate)), 1. - smoothstep(.3, .9, fwidth(rows)));
		if (kind == 17) {
			c = vec3(.032, .029, .029) * (.85 + .3 * bars(UV.y * 9., fwidth(UV.y * 9.)));
			thin = .5;
		}
		rough = .42;
		shine = .5;
	} else if (kind == 12) {
		// A black bill, dull at the root, with a slit of a nostril.
		c = mix(vec3(.017, .016, .017), vec3(.034, .031, .030), smoothstep(.02, .0, UV.y));
		rough = .30;
		shine = .5;
		float nostril = number < .2 ? smoothstep(.0035, .0015, length((UV - vec2(.17, .0165)) * vec2(.055, 1.))) + smoothstep(.0035, .0015, length((UV - vec2(.83, .0165)) * vec2(.055, 1.))) : 0.;
		c *= 1. - .8 * nostril;
	} else if (kind == 13) {
		c = vec3(.30, .085, .075);
		rough = .35;
	} else if (kind == 14) {
		// A dark brown eye. The lid comes up over it.
		float r = length(UV - .5) * 2.;
		c = mix(vec3(.0035), vec3(.048, .020, .009), smoothstep(.44, .52, r));
		c = mix(c, vec3(.022, .012, .007), smoothstep(.86, .98, r));
		float lid = smoothstep(0., .04, v_lid * 1.1 - UV.y);
		c = mix(c, chalk * .6, lid);
		rough = mix(.04, .7, lid);
		shine = mix(.6, .3, lid);
	} else {
		c = mix(chalk * .42, vec3(.10, .07, .05), .35);
		rough = .7;
	}
	float water = wet * float(kind < 11 || kind == 16);
	c *= mix(1., .70, water);
	open *= sky((INV_VIEW_MATRIX * vec4(plain, 0.)).xyz);
	ALBEDO = c * mix(.35, 1., open);
	AO = open;
	AO_LIGHT_AFFECT = .3;
	ROUGHNESS = mix(rough, rough * .6, water);
	SPECULAR = shine;
	BACKLIGHT = c * thin;
}
