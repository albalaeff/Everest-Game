shader_type spatial;
render_mode cull_disabled, diffuse_burley;
// The black kites over Kathmandu: dark brown with a pale, streaked head, a pale bar across the forewing, a light patch
// under the hand and a finely barred, forked tail.
#include "bird.gdshaderinc"

void fragment() {
	int kind = int(v_coat.x + .5);
	float number = v_coat.y, seed = v_coat.z;
	float along = v_zone.x * 20., up = v_zone.y;
	// This year's young are paler, with a drop of buff at the end of every feather.
	float young = step(.72, hash(seed + 2.9)), shade = mix(.86, 1.14, hash(seed + 5.1));
	vec3 brown = vec3(.082, .050, .031) * shade, dark = vec3(.036, .023, .015) * shade, rufous = vec3(.118, .066, .037) * shade;
	vec3 tan_ = vec3(.215, .145, .088) * shade, pale = vec3(.330, .250, .170), ink = vec3(.020, .0145, .0105), drop = vec3(.44, .30, .17);

	vec3 c = brown;
	float rough = .74, shine = .28, open = v_zone.w, thin = 0.;
	float fine = fwidth(UV.y) + fwidth(UV.x), patchy = hash(floor(number * 97.) + seed * 31.);
	vec3 plain = NORMAL;

	if (kind == 0 || kind == 1 || kind == 6) {
		vec2 at = kind == 0 ? vec2(UV.x * 3., UV.y * 1.3) : kind == 1 ? vec2(UV.y * .9, UV.x * 1.5).yx * vec2(1., -1.) : vec2(UV.x * 3., UV.y * .72);
		vec4 tile = texture(plumage, at + seed * 7.);
		float head = kind == 0 ? smoothstep(12., 14., along) : 0.;
		vec2 slope = (tile.rg * 2. - 1.) * (kind == 0 ? mix(.50, .30, head) : .42);
		open *= mix(1., tile.a, kind == 0 ? mix(.75, .55, head) : .6);
		vec3 side = normalize(cross(NORMAL, normalize((VIEW_MATRIX * vec4(0., 1., .001, 0.)).xyz)));
		NORMAL = normalize(NORMAL + side * slope.x + cross(side, NORMAL) * slope.y);
		float tone = tile.b;
		// A dark line down the middle of each small feather.
		float shaft = (1. - smoothstep(.05, .30, abs(tile.r * 2. - 1.))) * (1. - smoothstep(.02, .06, fine * 3.));
		if (kind == 0) {
			c = mix(rufous, brown, smoothstep(.35, .75, up));
			c = mix(c, rufous * 1.25, (1. - smoothstep(2., 5., along)) * smoothstep(.6, .3, up));
			c = mix(c, mix(tan_, pale, .55 + .2 * tone), smoothstep(8.5, 14.6, along + (tone - .5) * .9));
			// A dark patch behind the eye, a pale throat.
			float ear = smoothstep(1.3, .5, length(vec2((along - 15.2) * .8, (up - .56) * 7.)));
			c = mix(c, dark, .62 * ear);
			c = mix(c, pale * 1.1, .5 * smoothstep(14.5, 17., along) * smoothstep(.35, .1, up));
			c = mix(c, dark, .80 * shaft * mix(.75, 1., head));
			c = mix(c, drop, young * .35 * (1. - abs(tile.r * 2. - 1.)) * smoothstep(.5, .9, tone) * (1. - head));
			c *= mix(.90, 1.10, tone);
			thin = .03;
		} else if (kind == 1) {
			c = mix(brown, dark, smoothstep(.5, .75, v_zone.x)) * mix(.8, 1.15, tone);
			c = mix(c, tan_, .5 * smoothstep(.25, .1, abs(v_zone.x - .25)));
		} else {
			c = mix(brown, dark, smoothstep(.6, .9, v_zone.x)) * mix(.8, 1.15, tone);
			if (up < .5) c = mix(mix(rufous, dark, .55 * smoothstep(.45, .9, v_zone.z)), dark, .5 * shaft) * mix(.8, 1.15, tone);
			thin = .06;
		}
	} else if (kind <= 5 || (kind >= 7 && kind <= 10) || kind == 16) {
		Vane v = vane(UV, number, fine, kind == 4 || kind == 5 ? .45 : 1.);
		float edge = smoothstep(.80, .97, v.along);
		rough = .66;
		if (kind == 2) c = mix(ink, dark, .4 * patchy);
		else if (kind == 3) c = mix(brown, dark, .5 + .3 * bars(v.along * 9., fwidth(v.along) * 9.));
		else if (kind == 4) {
			// The middle rows are tan: the bar across the shut and the open wing.
			float row = floor(number * 8.);
			c = mix(brown, tan_, (row > 1.5 && row < 4.5 ? .60 : .12) * (.7 + .5 * patchy));
			c = mix(c, tan_, .35 * edge);
		} else if (kind == 5) c = mix(mix(brown, dark, .6 * patchy), tan_, .4 * edge);
		else if (kind == 7) {
			c = mix(dark, ink, smoothstep(.25, .6, v.along));
			if (!FRONT_FACING) {
				// From below the hand has a pale window at its root, crossed by a few bars.
				float window = smoothstep(.62, .30, v.along) * smoothstep(.12, .35, number);
				c = mix(vec3(.050, .038, .030), vec3(.42, .34, .26), window * (.62 - .45 * bars(v.along * 9. + .3, fwidth(v.along) * 9.)));
			}
			rough = .55;
		} else if (kind == 8) {
			float bar = bars(v.along * 7.5 + .2 * v.out_, fwidth(v.along) * 7.5);
			c = mix(dark, brown, .5 * bar);
			if (!FRONT_FACING) c = mix(vec3(.060, .042, .030), vec3(.135, .092, .062), bar);
			c = mix(c, tan_, .35 * smoothstep(.93, .99, v.along));
		} else if (kind == 9) {
			// Rufous brown with some nine darker bars, paler beneath.
			float bar = bars(v.along * 9. + .35 * v.out_, fwidth(v.along) * 9.);
			c = mix(vec3(.150, .074, .034), vec3(.066, .034, .018), smoothstep(.45, .75, bar)) * shade;
			if (!FRONT_FACING) c = mix(c, vec3(.27, .19, .13), .5);
			c = mix(c, tan_, .4 * smoothstep(.95, .995, v.along));
		} else if (kind == 10) c = up > .5 ? mix(brown, dark, .5 * patchy) : mix(rufous, tan_, .5 * patchy);
		else {
			float row = floor(number * 8.);
			c = mix(brown, tan_, (row > .5 && row < 3.5 ? .72 : .10) * (1. - .8 * smoothstep(.62, .78, v_zone.x)) * (.7 + .5 * patchy));
			c = mix(c, tan_, .35 * edge);
		}
		if (kind == 4 || kind == 5 || kind == 16 || kind == 3) c = mix(c, drop, young * .8 * smoothstep(.86, .95, v.along) * smoothstep(.75, .3, v.out_));
		c *= v.shade * (.93 + .14 * patchy);
		c = mix(c, kind == 7 && !FRONT_FACING ? vec3(.50, .44, .36) : c * .45, v.quill * .8);
		NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(v_across, 0.)).xyz * v.roll * (kind >= 7 ? .3 : .42) * (FRONT_FACING ? 1. : -1.));
		open *= mix(kind >= 7 ? .9 : .58, 1., smoothstep(0., .5, v.along)) * mix(1., .82, smoothstep(.75, 1., v.out_) * float(kind < 6));
		thin = kind >= 7 ? .32 : 0.;
	} else if (kind == 11) {
		// Yellow feet in rough plates.
		float rows = UV.y * 620., plate = abs(fract(rows + step(.5, fract(UV.x * 2.)) * .5) - .5) * 2.;
		c = vec3(.560, .350, .055) * mix(1., mix(.62, 1.1, smoothstep(.1, .5, plate)), 1. - smoothstep(.3, .9, fwidth(rows)));
		rough = .55;
		shine = .4;
	} else if (kind == 12) {
		// The bill: a yellow cere with a nostril, then black horn.
		float cere = number < .5 ? 1. - smoothstep(.0095, .0115, UV.y) : .7 * (1. - smoothstep(.006, .012, UV.y));
		c = mix(vec3(.020, .018, .018), vec3(.600, .400, .060), number > .7 ? 0. : cere);
		float nostril = number < .2 ? smoothstep(.0024, .0010, length((UV - vec2(.17, .0065)) * vec2(.05, 1.))) + smoothstep(.0024, .0010, length((UV - vec2(.83, .0065)) * vec2(.05, 1.))) : 0.;
		c *= 1. - .9 * nostril;
		rough = mix(.28, .55, cere);
		shine = .5;
	} else if (kind == 13) {
		c = vec3(.34, .10, .085);
		rough = .35;
	} else if (kind == 14) {
		float r = length(UV - .5) * 2.;
		float ray = .5 + .5 * sin(atan(UV.y - .5, UV.x - .5) * 31.);
		c = mix(vec3(.0035), vec3(.085, .038, .014) * (.8 + .4 * ray), smoothstep(.46, .54, r));
		c = mix(c, vec3(.012, .007, .004), smoothstep(.86, .98, r));
		float lid = smoothstep(0., .04, v_lid * 1.1 - UV.y);
		c = mix(c, vec3(.20, .15, .11), lid);
		rough = mix(.04, .7, lid);
		shine = mix(.6, .3, lid);
	} else {
		c = vec3(.050, .037, .026);
		rough = .7;
	}
	float water = wet * float(kind < 11 || kind == 16);
	c *= mix(1., .62, water);
	open *= sky((INV_VIEW_MATRIX * vec4(plain, 0.)).xyz);
	ALBEDO = c * mix(.35, 1., open);
	AO = open;
	AO_LIGHT_AFFECT = .3;
	ROUGHNESS = mix(rough, rough * .6, water);
	SPECULAR = shine;
	BACKLIGHT = c * thin;
}
