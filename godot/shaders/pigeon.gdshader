shader_type spatial;
render_mode cull_disabled, diffuse_burley;
// Asan's pigeons (src/Core/Kathmandu/Pigeons). INSTANCE_CUSTOM: the bird's row in the bone texture, the load
// that bends its open feathers, how far its lids are shut, and a seed for its plumage.
uniform sampler2D bones : filter_nearest, repeat_disable;
uniform sampler2D plumage : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float wet = 0.;

varying flat vec3 v_tract; // tract, number, seed
varying vec4 v_zone;       // along the bird, up from its belly, across a tract, open to the light
varying float v_lid;
varying vec3 v_across;

void vertex() {
	int row = int(INSTANCE_CUSTOM.x + .5), kind = int(UV2.x + .5);
	ivec4 b = ivec4(CUSTOM0 * 255. + .5);
	mat4 m = mat4(texelFetch(bones, ivec2(b.x * 3, row), 0), texelFetch(bones, ivec2(b.x * 3 + 1, row), 0), texelFetch(bones, ivec2(b.x * 3 + 2, row), 0), vec4(0., 0., 0., 1.));
	if (CUSTOM0.z > .003)
		m = m * (1. - CUSTOM0.z) + CUSTOM0.z * mat4(texelFetch(bones, ivec2(b.y * 3, row), 0), texelFetch(bones, ivec2(b.y * 3 + 1, row), 0), texelFetch(bones, ivec2(b.y * 3 + 2, row), 0), vec4(0., 0., 0., 1.));
	vec4 p = vec4(VERTEX, 1.);
	// Air bends the long vanes, most at their ends.
	if (kind == 7 || kind == 8) p.y += INSTANCE_CUSTOM.y * UV.y * UV.y * (kind == 7 ? .034 : .014);
	v_across = normalize((vec4(1., 0., 0., 0.) * m).xyz + 1e-6);
	VERTEX = (p * m).xyz;
	NORMAL = normalize((vec4(NORMAL, 0.) * m).xyz + 1e-9);
	v_tract = vec3(float(kind), UV2.y, INSTANCE_CUSTOM.w);
	v_zone = COLOR;
	v_lid = INSTANCE_CUSTOM.z;
}

float hash(float n) { return fract(sin(n * 91.345 + 3.1) * 47453.5453); }

void fragment() {
	int kind = int(v_tract.x + .5);
	float number = v_tract.y, seed = v_tract.z;
	float along = v_zone.x * 21., up = v_zone.y;
	// What the bird is: blue with two bars, chequered, nearly black, or red; and some are splashed with white.
	float sort = hash(seed);
	bool chequer = sort > .4 && sort < .74, dark = sort >= .74 && sort < .92, red = sort >= .92;
	float pied = hash(seed + 1.7) > .84 ? 1. : 0.;
	float shade = mix(.82, 1.12, hash(seed + 5.1));
	vec3 pale = vec3(.265, .285, .32) * shade, slate = vec3(.085, .097, .118) * shade, ink = vec3(.02, .021, .025), belly = vec3(.17, .186, .215) * shade;
	if (chequer) pale *= .84;
	if (dark) { pale = vec3(.055, .058, .066) * shade; slate = vec3(.034, .036, .043); belly = vec3(.06, .064, .075); ink = vec3(.014, .0145, .017); }
	if (red) { pale = vec3(.46, .385, .35) * shade; slate = vec3(.2, .085, .055) * shade; belly = vec3(.36, .29, .26); ink = vec3(.17, .058, .032); }
	vec3 white = vec3(.7, .7, .68);

	vec3 c = belly;
	float rough = .74, shine = .32, metal = 0., open = v_zone.w, thin = 0.;
	float feather = UV.x * 2. - 1.;
	float fw = fwidth(UV.y) + fwidth(UV.x);
	float patchy = hash(floor(number * 97.) + seed * 31.);

	if (kind == 0 || kind == 1 || kind == 6) {
		// Small feathers: a pattern over the skin.
		vec2 at = kind == 0 ? vec2(UV.x * 3., UV.y * 1.5) : kind == 1 ? vec2(UV.y * .9, UV.x * 1.5).yx * vec2(1., -1.) : vec2(UV.x * 2.2, UV.y * .72);
		vec4 tile = texture(plumage, at + seed * 7.);
		float head = smoothstep(13.6, 15., along);
		vec2 slope = (tile.rg * 2. - 1.) * (kind == 0 ? mix(.34, .12, head) : .4);
		open *= mix(1., tile.a, kind == 0 ? mix(.6, .3, head) : .6);
		vec3 side = normalize(cross(NORMAL, normalize((VIEW_MATRIX * vec4(0., 1., .001, 0.)).xyz)));
		NORMAL = normalize(NORMAL + side * slope.x + cross(side, NORMAL) * slope.y);
		float tone = tile.b;
		if (kind == 0) {
			float ragged = along + (tone - .5) * 1.5;
			// White rump, grey back and belly, dark neck and head.
			c = mix(belly, pale, smoothstep(.45, .8, up) * .85);
			float rump = (1. - smoothstep(1.7, 2.7, ragged)) * smoothstep(.42, .62, up);
			c = mix(c, dark || red ? pale * 1.1 : mix(pale * 1.25, white, chequer ? .35 : .85), rump);
			float neck = smoothstep(6.6, 9.2, ragged + (1. - up) * .9);
			c = mix(c, slate, neck);
			c = mix(c, slate * 1.25, head * .7);
			c *= mix(.82, 1.17, tone);
			// The neck shines green, and purple towards the breast and at a glance.
			float gloss = smoothstep(7.3, 9., ragged) * (1. - smoothstep(13.1, 14.6, ragged));
			float glance = clamp(dot(NORMAL, VIEW), 0., 1.);
			float hue = smoothstep(10.6, 8.6, ragged + (up - .5) * 1.6) * .75 + (1. - glance) * .75 + (tone - .5) * .5;
			vec3 green = vec3(.03, .2, .125), purple = vec3(.2, .055, .18);
			vec3 film = mix(green, purple, smoothstep(.2, .85, hue));
			film = mix(film, vec3(.05, .11, .19), smoothstep(1.05, 1.4, hue));
			gloss *= red ? .35 : dark ? .8 : 1.;
			c = mix(c, film * (.75 + .6 * tone), gloss * .72);
			metal = gloss * .62;
			rough = mix(rough, .4, gloss);
			// A few birds have white heads, throats or bellies.
			float splash = pied * smoothstep(.45, .6, sin(along * .7 + seed * 40.) * .5 + .5 + (tone - .5) * .5);
			c = mix(c, white * mix(.85, 1.05, tone), splash);
			gloss *= 1. - splash;
			metal *= 1. - splash;
		} else if (kind == 1) {
			// The shield alone, far off: its bars run down and forward.
			float reach = v_zone.x - .14 * v_zone.y;
			float bar = max(smoothstep(.40, .415, reach) * (1. - smoothstep(.455, .47, reach)), smoothstep(.55, .565, reach) * (1. - smoothstep(.62, .64, reach)));
			c = pale;
			if (chequer) c = mix(pale, ink, .62 * smoothstep(.08, .2, v_zone.x));
			c = mix(c, ink, max(bar, smoothstep(.72, .76, reach + .1 * v_zone.y)));
			c *= mix(.85, 1.12, tone);
		} else {
			// The open arm: grey coverts above, white below.
			float back = v_zone.z;
			c = pale * mix(.84, 1.14, tone);
			if (chequer || dark) c = mix(c, ink, .7 * smoothstep(.35, .6, tone + .15 * back));
			c = mix(c, slate, smoothstep(.72, .86, v_zone.x) * .7);
			if (up < .5) c = dark ? slate * 1.9 : mix(white * .82, pale, .25) * mix(.85, 1.08, tone);
			thin = .12;
		}
	} else if (kind <= 5 || (kind >= 7 && kind <= 10) || kind == 16) {
		// Single feathers. Barbs run out and forward from the quill; the vane splits here and there.
		float s = UV.y, w = abs(feather);
		float lines = sin((s * 5.2 - w * 1.1) * 60. + number * 40.);
		float clear = 1. - smoothstep(.012, .045, fw);
		float quill = (1. - smoothstep(.02, .035 + fw, w)) * (1. - s) * (kind == 4 || kind == 5 ? .3 : 1.);
		c = pale;
		if (kind == 2) c = mix(ink * 1.5, slate, .25 * (1. - s));
		else if (kind == 3) {
			// The inner flight feathers end in the hind bar.
			c = mix(pale, ink, smoothstep(.66, .7, s) * (1. - smoothstep(.93, .97, s) * .8));
			if (chequer) c = mix(c, ink, .75 * smoothstep(.35, .5, s) * step(.25, number));
		} else if (kind == 4) {
			// The hindmost row ends in the front bar.
			float row = floor(number * 8.);
			if (row < .5) c = mix(c, ink, smoothstep(.62, .66, s + w * .05));
			if (chequer) {
				float mark = smoothstep(.42, .5, s + .1 * (patchy - .5)) * (1. - .85 * smoothstep(.18, .3, w) * smoothstep(.74, .8, s));
				c = mix(c, ink, mark * .93 * step(row, 4.5));
			}
			c *= mix(.9, 1.1, patchy);
		} else if (kind == 5) {
			c = mix(c, slate, .12);
			if (chequer) c = mix(c, ink, .85 * smoothstep(.4, .5, s) * (1. - .8 * smoothstep(.2, .32, w) * smoothstep(.74, .8, s)));
			c *= mix(.9, 1.1, patchy);
		} else if (kind == 7) {
			// Grey vanes with a dark outer edge and tip.
			c = mix(pale * .72, slate * .55, smoothstep(.3, .95, s) * .85 + .35 * step(0., feather) * smoothstep(.2, .5, s));
			c = mix(c, ink * 1.4, .6 * smoothstep(.35, 1., number));
		} else if (kind == 8) c = mix(pale * .92, ink, smoothstep(.72, .76, s) * (1. - .75 * smoothstep(.95, .98, s)) * (dark ? .4 : 1.));
		else if (kind == 9) {
			// Slate, with a black band before a thin grey tip; the outermost pair has a white edge.
			c = mix(mix(slate, pale, .3), ink, smoothstep(.72, .77, s) * (1. - .7 * smoothstep(.945, .965, s)));
			float edge = smoothstep(.42, .455, abs(number - .5));
			if (!dark && !red) c = mix(c, white * .8, edge * step(.2, w) * step(number > .5 ? -feather : feather, 0.) * (1. - smoothstep(.68, .74, s)));
		} else if (kind == 16) {
			// Coverts of the open wing: the hindmost row by the body ends in the front bar.
			c *= mix(.88, 1.1, patchy);
			if (number < .12) c = mix(c, ink, smoothstep(.45, .5, s) * (1. - smoothstep(.6, .72, v_zone.x)) * float(!dark));
			if (chequer && v_zone.x < .75) c = mix(c, ink, .85 * smoothstep(.45, .55, s) * step(patchy, .8));
			c = mix(c, slate, .75 * smoothstep(.72, .86, v_zone.x));
		} else c = up > .5 ? mix(pale, slate, .35) : belly;
		if (pied > .5 && (kind == 7 || kind == 2)) c = mix(c, white, step(.45, patchy));
		if (pied > .5 && (kind == 4 || kind == 5 || kind == 16)) c = mix(c, white, step(.66, patchy));
		// Seen from below the open wing is pale.
		if (!FRONT_FACING && (kind == 7 || kind == 8)) c = dark ? mix(c, slate * 1.9, .7) : mix(c, mix(pale * 1.35, white, .35), .55 * (1. - smoothstep(.55, 1., s)));
		c *= 1. + .13 * lines * clear + .1 * (patchy - .5);
		c = mix(c, c * .55 + .03, quill * .8);
		// Each vane falls away from its quill, so that its edge catches the light.
		float roll = feather * (kind >= 7 ? .3 : .42) + lines * .05 * clear;
		NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(v_across, 0.)).xyz * roll * (FRONT_FACING ? 1. : -1.));
		open *= mix(kind >= 7 ? .9 : .62, 1., smoothstep(0., .5, s)) * mix(1., .86, smoothstep(.75, 1., w) * float(kind < 6));
		rough = kind == 2 || kind == 3 ? .55 : .68;
		thin = kind >= 7 ? .3 : 0.;
	} else if (kind == 11) {
		// Coral skin in rows of small plates.
		float rows = UV.y * 900., plate = abs(fract(rows + step(.5, fract(UV.x * 2.)) * .5) - .5) * 2.;
		float seen = 1. - smoothstep(.3, .9, fwidth(rows));
		c = mix(vec3(.43, .075, .07), vec3(.52, .17, .15), hash(seed + 3.3));
		c *= mix(1., mix(.72, 1.1, smoothstep(.1, .5, plate)), seen);
		c = mix(c, vec3(.2, .13, .11), .35 * (1. - up));
		rough = .5;
		shine = .45;
	} else if (kind == 12) {
		c = mix(vec3(.03, .029, .03), vec3(.1, .085, .08), smoothstep(.35, 0., v_zone.x) * .6);
		rough = .38;
		shine = .5;
	} else if (kind == 13) {
		c = vec3(.68, .65, .62);
		rough = .85;
	} else if (kind == 14) {
		// Pupil, a yellow inner ring and an orange iris. The lid comes down over them.
		float r = length(UV - .5) * 2.;
		float turn = atan(UV.y - .5, UV.x - .5);
		vec3 iris = mix(vec3(.72, .3, .03), vec3(.62, .085, .015), smoothstep(.45, .8, r + .05 * sin(turn * 23.)));
		if (hash(seed + 8.) > .85) iris = vec3(.55, .42, .25);
		c = mix(vec3(.004), iris, smoothstep(.38, .42, r));
		c = mix(c, vec3(.03, .012, .008), smoothstep(.82, .92, r));
		float lid = smoothstep(0., .04, v_lid * 1.1 - (1. - UV.y));
		c = mix(c, vec3(.3, .3, .32), lid);
		rough = mix(.04, .7, lid);
		shine = mix(.6, .3, lid);
	} else {
		// The bare ring round the eye.
		c = mix(vec3(.3, .3, .31), vec3(.4, .3, .28), hash(seed + 2.2));
		rough = .8;
	}
	c *= mix(1., .62, wet * float(kind < 11 || kind == 16));
	ALBEDO = c * mix(.35, 1., open);
	AO = open;
	AO_LIGHT_AFFECT = .3;
	ROUGHNESS = mix(rough, rough * .6, wet);
	SPECULAR = shine;
	METALLIC = metal;
	BACKLIGHT = c * thin;
}
