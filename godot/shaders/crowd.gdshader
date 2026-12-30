shader_type spatial;
render_mode cull_disabled;
#include "res://shaders/city_weather.gdshaderinc"
global uniform vec3 sun_direction;
// Asan's crowd. Each figure is one instance: INSTANCE_CUSTOM = two rows of the bone texture, the
// blend between them and a seed; the instance colour = its main dye, with a bit mask of props in alpha.
uniform sampler2D bones : filter_nearest, repeat_disable;
// Those close by are posed afresh every frame, a row each. A row number below zero means one of these.
uniform sampler2D live : filter_nearest, repeat_disable;
// The bones of the left shin and of the right one.
uniform ivec2 shins;
// Skeleton3D actors keep their own animation and bone palette.
uniform bool native_head = false;
uniform float crowd_reach = 0.;
uniform float native_seed = .37;
uniform vec3 native_tone = vec3(1.);
uniform sampler2D body_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D head_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D head_bumps : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D pores : filter_linear_mipmap, repeat_enable;
uniform sampler2D hair_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;

// Textiles.cs packs ten yarns and a wider sheet of pressed folds in the last layer.
uniform sampler2DArray fabric : filter_linear_mipmap_anisotropic, repeat_enable;
varying flat vec3 v_kind; // part, weave, seed
varying flat vec3 v_dye;
varying flat vec3 v_skin;
varying vec4 v_tint;
varying vec3 v_rest;
varying vec4 v_seam;
varying float v_sky;
varying vec2 v_fold; // bend of a blended joint, cloth hanging from the waist
varying flat float v_rain;
varying float v_fade;

vec3 linear(vec3 c) { return pow(c, vec3(2.2)); }

// The three rows of a bone's matrix, kept as columns.
mat4 joint(int b, int row, int next, float t) {
	if (row < 0) return mat4(texelFetch(live, ivec2(b * 3, -1 - row), 0), texelFetch(live, ivec2(b * 3 + 1, -1 - row), 0), texelFetch(live, ivec2(b * 3 + 2, -1 - row), 0), vec4(0.));
	mat4 a = mat4(texelFetch(bones, ivec2(b * 3, row), 0), texelFetch(bones, ivec2(b * 3 + 1, row), 0), texelFetch(bones, ivec2(b * 3 + 2, row), 0), vec4(0.));
	if (t < .004) return a;
	mat4 c = mat4(texelFetch(bones, ivec2(b * 3, next), 0), texelFetch(bones, ivec2(b * 3 + 1, next), 0), texelFetch(bones, ivec2(b * 3 + 2, next), 0), vec4(0.));
	return a * (1. - t) + c * t;
}

vec3 second(float seed) {
	// Reds and greens, marigold, indigo, cream, rani pink, teal, maroon.
	const vec3 dyes[8] = { vec3(.45, .03, .04), vec3(.03, .2, .1), vec3(.72, .32, .03), vec3(.05, .07, .3), vec3(.72, .64, .5), vec3(.56, .04, .22), vec3(.03, .27, .28), vec3(.2, .02, .03) };
	return dyes[int(fract(seed * 7.31) * 8.) & 7];
}

void vertex() {
	float reach = crowd_reach;
	v_seam = vec4(0.);
	bool join_skin = false;
	vec2 chest_uv = vec2(0.);
	if (native_head) {
		v_kind = vec3(1., round(UV2.x), native_seed);
		v_dye = vec3(1.);
		v_skin = native_tone;
		v_tint = COLOR;
		v_fold = vec2(0.);
		v_rain = 0.;
		v_rest = vec3(UV2.y, (COLOR.r - .5) * .29, (COLOR.g - .65) * .202);
		v_sky = mix(.5, 1., smoothstep(-.9, .7, NORMAL.y));
		join_skin = UV2.x < .5 && COLOR.b > .99;
		chest_uv = COLOR.rg;
	} else {
		int kind = int(UV2.x + .5), more = int(UV2.y + .5);
		join_skin = kind == 1 && CUSTOM3.b > .99 && CUSTOM3.a > .99;
		int prop = more & 15, dye = (more >> 4) & 3;
		v_rest = VERTEX;
		v_fold = vec2(0., step(255.5, UV2.x));
		float mask = COLOR.a;
		if (mask < 0.) {
			mask = -1. - mask;
			reach = 76.;
		}
		v_rain = clamp(fract(mask) / .375, 0., 1.);
		// Every triangle has one prop id, including on the shadow mesh (CheckClothing).
		// Collapse unequipped props to the same point before fetching any bone rows.
		if (prop > 0 && ((int(mask + .5) >> (prop - 1)) & 1) == 0) {
			VERTEX = vec3(0.);
			v_sky = 1.;
		} else {
			int row = int(floor(INSTANCE_CUSTOM.x + .5)), next = int(floor(INSTANCE_CUSTOM.y + .5));
			ivec4 b = ivec4(CUSTOM0 * 255. + .5);
			mat4 m = joint(b.x, row, next, INSTANCE_CUSTOM.z) * CUSTOM1.x;
			if (CUSTOM1.y > 0.) m += joint(b.y, row, next, INSTANCE_CUSTOM.z) * CUSTOM1.y;
			if (CUSTOM1.z > 0.) m += joint(b.z, row, next, INSTANCE_CUSTOM.z) * CUSTOM1.z;
			if (CUSTOM1.w > 0.) m += joint(b.w, row, next, INSTANCE_CUSTOM.z) * CUSTOM1.w;
			// Two bones turning apart shorten the blended basis at their joint.
			// This tightens the small creases even on a stationary, bent sleeve.
			if ((kind & 7) == 3) {
				float energy = dot(m[0].xyz, m[0].xyz) + dot(m[1].xyz, m[1].xyz) + dot(m[2].xyz, m[2].xyz);
				v_fold.x = 1. - smoothstep(2.30, 2.97, energy);
			}
			vec4 p = vec4(VERTEX, 1.);
			// Head weights in the bind pose, before the neck turns. Live articulation
			// uses three texels at the end of this person's existing palette row.
			if ((kind & 7) == 1 || (kind & 7) == 2) {
				v_fold = vec2(CUSTOM3.w, 0.);
				// On a rider, the fourth prop bit controls both the helmet's
				// cast line and its pressure on the scalp cards.
				if (dye == 1) {
					if ((int(mask + .5) & 8) == 0) v_fold.x = 0.;
					else if ((kind & 7) == 2) p.xyz += (CUSTOM3.rgb * 255. - 128.) * .001;
				}
				// Small differences even between two people sharing one cut. The
				// moving mouth follows the jaw. Leave the eyes, neck and hat seat fixed.
				if (!join_skin && (kind & 7) == 1 && ((kind >> 3) & 31) != 1) {
					float y = (CUSTOM3.r - .5) * 290.;
					float z = (CUSTOM3.g - .65) * 202.;
					float jaw = smoothstep(-118., -93., y) * (1. - smoothstep(-76., -35., y));
					float nose = (1. - smoothstep(7., 24., abs(y + 30.))) * (1. - smoothstep(.009, .024, abs(p.x)));
					vec2 shape = fract(INSTANCE_CUSTOM.w * vec2(33.27, 9.83)) - .5;
					p.x += p.x * .098 * jaw * shape.x * smoothstep(-60., -17., z);
					p.z += .0037 * nose * shape.y * smoothstep(0., 16., z);
				}
			}
			bool face = row < 0 && (kind & 7) == 1;
			if (face) {
				int last = textureSize(live, 0).x - 3; // Leave the two trailing cloth texels intact.
				vec4 mouth = texelFetch(live, ivec2(last - 2, -1 - row), 0);
				vec4 mood = texelFetch(live, ivec2(last - 1, -1 - row), 0);
				vec4 eye = texelFetch(live, ivec2(last, -1 - row), 0);
				ivec3 w = ivec3(CUSTOM2.rgb * 255. + .5);
				vec3 lo = vec3(w & ivec3(15)) / 15.;
				vec3 hi = vec3(w >> ivec3(4)) / 15.;
				int orbit = int(fract(UV2.x) * 1024. + .5);
				float ball = float(orbit & 15) / 15., lower = float(orbit >> 4) / 15.;
				float jaw = lo.x, bottom = hi.x, top = lo.y, corner = hi.y;
				float cheeks = lo.z, brows = hi.z;
				float side = clamp(p.x * 55., -1., 1.);
				float lips = top + bottom + .64 * corner;
				p.y -= mouth.x * (.0065 * jaw + .009 * bottom - .0017 * top + .002 * corner);
				p.y += mouth.w * .0006 * (bottom - top);
				p.z += mouth.y * .004 * lips - mouth.x * .0012 * jaw;
				p.x += side * (.003 * mouth.z - .004 * mouth.y) * (corner + .44 * (bottom + top));
				p.y += .0036 * mood.x * brows * (1. + .1 * side) + .003 * mood.y * (cheeks + corner);
				p.x += .011 * eye.x * ball;
				p.y += .011 * eye.y * ball;
				float shut = max(mood.z, mood.w);
				v_fold.y = shut;
				p.y += lower * (.0028 * shut + .0006 * mood.y);
				p.yz += vec2(-1., .18) * fract(UV2.y) * .05 * shut;
			}
			// The distant meshes still blink without fetching a live pose.
			float lid = fract(UV2.y);
			if (!face && lid > .001 && lid < .5) {
				float pause = 2.6 + 2.8 * fract(INSTANCE_CUSTOM.w * 3.7);
				float t = fract(TIME / pause + INSTANCE_CUSTOM.w * 9.1) * pause;
				float shut = smoothstep(0., .07, t) - smoothstep(.1, .22, t);
				v_fold.y = shut;
				p.yz += vec2(-1., .22) * lid * .05 * shut;
			}
			VERTEX = (p * m).xyz;
			if (UV2.x > 255.5) {
				// A skirt's hem hangs from the knees: it follows a heel kicked up behind only part of the way.
				float low = smoothstep(.5, .2, v_rest.y);
				VERTEX.y -= .6 * low * max(0., VERTEX.y - v_rest.y - .04);
				VERTEX.z += .5 * low * max(0., v_rest.z - .14 - VERTEX.z);
				// In front it falls straight from the knee, whichever way the shin goes on behind it.
				float knee = (vec4(v_rest.x, .5, v_rest.z, 1.) * m).z;
				VERTEX.z += .8 * smoothstep(.5, .4, v_rest.y) * smoothstep(-.06, .08, v_rest.z) * max(0., knee - .015 - VERTEX.z);
				// At a stride it spans from the one leg back to the other, and there its front and its back would run into each other:
				// each keeps to its own side of that line.
				vec4 shin = vec4(0., min(v_rest.y, .5), 0., 1.);
				float stride = (shin * joint(shins.x, row, next, INSTANCE_CUSTOM.z)).z - (shin * joint(shins.y, row, next, INSTANCE_CUSTOM.z)).z;
				VERTEX.x -= clamp(stride * .25, -.06, .06) * smoothstep(.95, .5, v_rest.y) * smoothstep(.2, .03, abs(v_rest.x)) * clamp(v_rest.z * 10., -1., 1.);
				// Sitting or down on the heels, the cloth sinks into the lap and between the knees instead of keeping its round, and
				// beneath, the seat presses it flat against the thighs: both only as far as the thighs lie down there, or what is
				// beneath comes up through the lap.
				float upright = (vec4(0., 1., 0., 0.) * m).y, lying = max(0., (vec4(0., 0., 1., 0.) * m).y);
				float lap = lying * smoothstep(.75, .3, upright) * smoothstep(.95, .8, v_rest.y);
				VERTEX.y -= lap * max(0., v_rest.z - .02) * mix(.3, 1.05, smoothstep(.17, .02, abs(v_rest.x)));
				VERTEX.y += lying * smoothstep(.85, .1, upright) * max(0., -v_rest.z - .062);
			}
			NORMAL = normalize((vec4(NORMAL, 0.) * m).xyz);
			if ((kind & 7) == 2) {
				// Use the combed normal on both sides near the roots. The lower
				// lengths retain their own two-sided response.
				v_seam.xyz = mat3(MODELVIEW_MATRIX) * NORMAL;
				v_seam.w = CUSTOM2.r;
			}
			// Lanes are lit from the strip of sky above: undersides and low folds go dark.
			v_sky = mix(.5, 1., smoothstep(-.9, .7, NORMAL.y)) * mix(.72, 1., smoothstep(0., 1.1, VERTEX.y));
			// Two points per suspended strip, simulated in world axes. The seam
			// never moves. Evaluate one continuous curve through the two offsets.
			if (row < 0 && more >= 64) {
				int column = textureSize(live, 0).x - (UV2.x > 255.5 ? 1 : 2);
				vec4 strip = texelFetch(live, ivec2(column, -1 - row), 0);
				float free_end = min(1., float(more >> 6) / 15.);
				vec2 swing = mix(4. * strip.xy - strip.zw, strip.zw, free_end) * free_end;
				// Slide along the underlying surface. Remove the inward component
				// using the posed radial direction, shared across duplicated seams.
				vec2 radial = (vec4(v_rest.x, 0., v_rest.z, 0.) * m).xz;
				radial *= inversesqrt(max(.000001, dot(radial, radial)));
				swing -= radial * min(0., dot(swing, radial));
				VERTEX.xz += swing;
				VERTEX.y += dot(swing, swing) * 2.4;
			}
		}
		float seed = INSTANCE_CUSTOM.w;
		v_kind = vec3(float(kind & 7), float((kind >> 3) & 31), seed);
		// Only body and face fragments read this flat varying. Visitors keep their own tone.
		v_skin = vec3(1.);
		if ((kind & 7) <= 1 && seed <= 1.5) {
			v_skin = mix(vec3(.95, .88, .82), vec3(.68, .56, .47), fract(seed * 5.17));
			// Those who were modelled dark need no more of it.
			float pale = smoothstep(.05, .2, dot(textureLod(head_map, vec2(.5), 5.).rgb, vec3(.3, .59, .11)));
			v_skin = mix(vec3(1., .96, .92), v_skin, pale);
		}
		v_dye = dye == 1 ? linear(COLOR.rgb) : dye == 2 ? second(seed) : vec3(1.);
		v_tint = vec4((kind & 7) == 1 ? CUSTOM3.rgb : linear(CUSTOM2.rgb), CUSTOM2.a);
		chest_uv = CUSTOM3.rg;
	}
	if (join_skin) {
		vec3 neck = textureLod(body_map, chest_uv, 1.).rgb;
		// Keep a neckline that meets fabric out of the skin blend.
		float warm = smoothstep(1.18, 1.6, neck.r / (neck.b + .004)) * smoothstep(1.05, 1.2, neck.r / (neck.g + .004));
		v_seam = vec4(neck * v_skin, 1.) * warm;
		v_tint.rgb = vec3(.01, .18, .2);
		v_fold.x = 0.;
	}
	// Shadow passes look from the light. Use the viewport eye for both meshes,
	// at the same height as Troupe.Show. A native head follows its skinned surface.
	v_fade = 0.;
	if (reach > 0.) {
		vec3 point = native_head ? (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz : MODEL_MATRIX[3].xyz + vec3(0., .9, 0.);
		float radius = distance(MAIN_CAM_INV_VIEW_MATRIX[3].xyz, point);
		float begin = reach - (reach == 76. ? 12. : 24.);
		v_fade = smoothstep(begin, reach - 2., radius);
	}
}

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float line(float x, float w) { float d = abs(fract(x) - .5); return 1. - smoothstep(w, w + fwidth(x) * 1.2 + .01, d); }

// The first 18 ids retain the garment and prop layout of the original wardrobe.
int swatch(int w) {
	if (w == 6) return 1;
	if (w == 18 || w == 19) return 2;
	if (w == 16 || w == 22) return 3;
	if (w == 20) return 4;
	if (w == 21) return 5;
	if (w == 23) return 6;
	if (w == 24) return 7;
	if (w == 17) return 8;
	if (w == 26) return 9;
	return 0;
}

// All pigmentation is locked to bind space, including on a moving jaw.
float oval(vec2 p, vec2 radius) {
	vec2 q = p / radius;
	return 1. - smoothstep(0., 1., dot(q, q));
}

// Millimetres in the moving eye. Filter the pigment separately from the
// reflection so the iris keeps its colour when it spans just a few pixels.
vec3 iris_colour(vec2 p, float seed, float pixel) {
	float r = length(p);
	float band = clamp(.64 * pixel, .14, 1.85);
	float pigment = fract(seed * 19.27);
	vec3 iris = mix(vec3(.031, .013, .007), vec3(.093, .041, .017), pigment);
	if (seed > 1.5 && pigment > .62) iris = vec3(.063, .108, .098);

	// A warm collarette around the pupil, a darker limbus and a crescent
	// catching light below the lid. Both eyes retain the same pigmentation.
	float inner = 1. - smoothstep(.18, .88 + band, abs(r - 3.08));
	float lower = 1. - smoothstep(-4.6, 1.8, p.y);
	iris *= (.78 + .54 * lower) * (1. + vec3(.35, .21, .04) * inner);
	if (pixel < 1.35) {
		float a = atan(p.y, p.x + .00001);
		float rays = sin(a * 17. + 1.3 * sin(a * 7.) + r * 1.6 + seed * 23.);
		float fibre = sin(a * 51. + 1.9 * rays + r * 2.);
		iris *= 1. + .18 * rays * (1. - smoothstep(.34, 1.35, pixel))
			+ .14 * fibre * (1. - smoothstep(.12, .54, pixel));
	}
	iris *= 1. - .66 * smoothstep(4.5, 5.76, r);
	iris = mix(vec3(.003, .0025, .003), iris, smoothstep(2.26 - band, 2.26 + band, r));
	float corner = smoothstep(6., 14., abs(p.x));
	vec3 white = mix(vec3(.395, .373, .349), vec3(.229, .151, .134), corner);
	return mix(iris, white, smoothstep(5.92 - band, 5.92 + band, r));
}

// An opening in the sky reflected by the curved globe. The same world
// direction lights both eyes, regardless of the mirrored iris coordinates.
// Widen the lobe by the pixel footprint and reduce its peak accordingly.
float cornea(vec3 ray, float pixel) {
	vec3 opening = normalize(vec3(sun_direction.x, .25, sun_direction.z));
	vec3 delta = ray - opening;
	float spread = 1. + .42 * pixel * pixel;
	float key = exp2(-20. * dot(delta, delta) / spread) / spread;
	// Indirect skylight is less concentrated on the opposite side of the street.
	vec3 bounce = ray + vec3(opening.x, -opening.y, opening.z);
	float fill = exp2(-15. * dot(bounce, bounce) / spread) / spread;
	float sky = smoothstep(.08, .55, ray.y);
	return .95 * key + .46 * fill + .025 * sky;
}

void fragment() {
	// Thin only the last few pixels of distant silhouettes. Stay in the opaque depth pass.
	if (v_fade > 0.) {
		float threshold = fract(52.982 * fract(dot(floor(FRAGCOORD.xy), vec2(.06711056, .00583715))));
		if (threshold < v_fade) discard;
	}
	int part = int(v_kind.x + .5), weave = int(v_kind.y + .5);
	float seed = v_kind.z;
	vec3 c;
	float cavity = 1.;
	ROUGHNESS = .82;
	SPECULAR = .3;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
	SSS_STRENGTH = 0.;
#else
	BACKLIGHT = vec3(0.);
#endif
	if (part == 0 || part == 5) {
		SPECULAR = .2;
		c = texture(body_map, UV).rgb;
		float warm = smoothstep(1.25, 1.6, c.r / (c.b + .004)) * smoothstep(1.05, 1.2, c.r / (c.g + .004)) * smoothstep(.05, .14, c.r);
		if (part == 5) {
			float l = dot(c, vec3(.3, .59, .11));
			vec3 dyed = v_dye * v_tint.rgb * (.35 + 1.5 * sqrt(l));
			c = mix(c, dyed, smoothstep(.49, .51, v_tint.a));
		} else {
			// The same jacket comes in other colours on other people.
			float k = fract(seed * 11.7), l = dot(c, vec3(.3, .59, .11));
			vec3 dye = k < .3 ? c : l * mix(second(seed + .37) * 2.2 + .35, vec3(1.1, 1., .9), .45);
			vec3 bare = weave == 1 ? mix(l * vec3(1.35, .95, .75), c, warm) : c;
			c = seed > 1.5 ? c : mix(dye, bare * v_skin, weave == 1 ? 1. : warm);
		}
	} else if (part == 1) {
		c = texture(head_map, UV).rgb;
		float l = dot(c, vec3(.33));
		float hairy = 1. - smoothstep(.015, .071, l);
		float most = max(c.r, max(c.g, c.b)), least = min(c.r, min(c.g, c.b));
		float flesh = smoothstep(.12, .31, (most - least) / (most + .001));
		float skin = flesh * (1. - hairy);
		float dist = length(VERTEX);
		float detail = 1. - smoothstep(1.8, 6.7, dist);
		float contact = v_fold.x;
		cavity *= 1. - .47 * contact;
		if (weave == 1) {
			vec2 p = (v_tint.rg - .5) * 40.;
			float cover = smoothstep(-1.8, 4.8, p.y + .017 * p.x * p.x + 7. * v_fold.y);
			cavity *= 1. - .58 * cover;
			if (dist < 11.) {
				vec2 px = dFdx(p), py = dFdy(p);
				float pixel = max(length(px), length(py));
				vec3 eye = iris_colour(p, seed, pixel);
				if (detail > 0.) {
					// The mesh smooths the small corneal dome into the sclera.
					// Restore its curvature for the reflection. The gradient of
					// r² in the surface plane also handles the mirrored eye.
					vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX);
					vec3 across = cross(dy, NORMAL), along = cross(NORMAL, dx);
					float area = dot(dx, across);
					vec3 slope = across * dot(p, px) + along * dot(p, py);
					float scale = sign(area) / max(abs(area), 1e-12);
					vec3 dome = normalize(NORMAL + slope * (.000058 * scale));
					vec3 ray = mat3(INV_VIEW_MATRIX) * reflect(-VIEW, dome);
					float lens = (1. - smoothstep(4.9, 7.4, length(p))) * smoothstep(-5., -1.8, (v_tint.b - .5) * 42.);
					float visible = lens * detail * (1. - smoothstep(.15, .82, v_fold.y));
					// Use the lit surface so the reflection dims under a roof
					// or at night. The ordinary sky and lamp specular stays live.
					eye = mix(eye, vec3(.79, .90, 1.), visible * cornea(ray, pixel));
				}
				c = mix(c, eye, 1. - smoothstep(4., 11., dist));
			}
			c *= cavity;
			ROUGHNESS = .33 - .13 * detail;
			SPECULAR = (.44 + .05 * detail) * (1. - .75 * cover);
		} else if (weave >= 2) {
			// Tapered brow hair, lash and stubble ribbons. Keep greying local to
			// the groom, with a little of the skin colour between fine strands.
			float ash = (1. - v_tint.a) * (weave == 3 ? .26 : .82);
			vec3 fibre = mix(vec3(.022, .013, .009), vec3(.215, .199, .173), ash);
			float amount = weave == 3 ? .94 : (weave == 2 ? .62 : .51);
			c = mix(c * v_skin, fibre, amount * (.44 + .56 * detail)) * cavity;
			ROUGHNESS = .69;
			SPECULAR = .18;
		} else {
			c *= mix(vec3(1.), v_skin, skin);
			c = mix(c, vec3(.21, .206, .2) * (.47 + 5. * l + .22 * smoothstep(18., 49., (v_tint.r - .5) * 290.)), hairy * (1. - v_tint.a));
			ROUGHNESS = .62;
			SPECULAR = .26;
			float x = abs(v_rest.x) * 1000.;
			float y = (v_tint.r - .5) * 290., z = (v_tint.g - .65) * 202., age = v_tint.b;
			float front = smoothstep(-33., -6., z);
			float ear = smoothstep(62., 80., x) * oval(vec2(y + 17., z + 98.), vec2(44., 41.));
			float cheek = front * oval(vec2(x - 41., y + 29.), vec2(25., 24.));
			float tear = front * oval(vec2(x - 19., y + 2.), vec2(3.6, 2.4));
			float under = front * oval(vec2(x - 32., y + 9.), vec2(21., 7.));
			float lip = front * oval(vec2(x, y + 70.), vec2(25., 12.)) * smoothstep(1.3, 2.5, c.r / (.007 + c.g));
			float forehead = front * oval(vec2(x, y - 41.), vec2(52., 29.));
			float warm = .105 * cheek + .19 * ear + .13 * lip + .32 * tear;
			c *= vec3(1. + warm, 1. - .27 * warm, 1. - .22 * warm);
			c *= 1. - (.055 + .084 * age) * under + .036 * forehead;
			if (dist < 10.) {
				// Surface gradients from the skin's own normal map, then a finer
				// physical-scale micro-normal and roughness field over the UV seams.
				vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX);
				vec2 ux = dFdx(UV), uy = dFdy(UV);
				vec3 across = cross(dy, NORMAL), along = cross(NORMAL, dx);
				vec3 tu = across * ux.x + along * uy.x, tv = across * ux.y + along * uy.y;
				float scale = inversesqrt(max(max(dot(tu, tu), dot(tv, tv)), 1e-20)) * sign(dot(dx, across));
				vec2 bump = texture(head_bumps, UV).rg * 2. - 1.;
				vec3 slope = (tu * bump.x - tv * bump.y) * scale * (1. - smoothstep(5., 10., dist));
				if (detail > 0.) {
					vec2 sheet = v_rest.xy + v_rest.z * vec2(.51, -.28);
					vec2 shift = fract(seed * vec2(12.7, 7.3));
					vec4 pore = texture(pores, sheet / .026 + shift);
					vec2 relief = (pore.rg - .5) * (.27 + .23 * age);
					float wrinkles = oval(vec2(x - 47., y + 3.), vec2(15., 12.)) + forehead;
					relief.y += .082 * age * wrinkles * sin(3000. * sheet.y + sin(x * .18));
					vec2 turn = vec2(dot(dFdx(sheet), relief), dot(dFdy(sheet), relief));
					vec3 bends = across * turn.x + along * turn.y;
					float area = dot(dx, across);
					float body = detail * skin;
					slope += bends * sign(area) * inversesqrt(max(max(area * area, dot(bends, bends) * 16.), 1e-20)) * body;
					float freckle = texture(pores, sheet / .044 + shift).a * smoothstep(.43, .97, fract(seed * 37.5));
					c *= 1. - (cheek + .27 * forehead) * body * .36 * freckle;
					ROUGHNESS += body * (.19 * (pore.b - .48) + .045 * age - .067 * forehead - .13 * lip);
				}
				NORMAL = normalize(NORMAL + slope);
			}
			c = (c * (1. - v_seam.a) + v_seam.rgb) * cavity;
			ROUGHNESS = mix(ROUGHNESS, .82, v_seam.a);
			SPECULAR = mix(SPECULAR, .2, v_seam.a);
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
			SSS_STRENGTH = detail * skin * (.078 + .09 * ear + .036 * cheek);
#else
			BACKLIGHT = c * vec3(.15, .072, .045) * (ear + .24 * cheek + .13) * skin * detail;
#endif
		}
	} else if (part == 2) {
		SPECULAR = .16;
		vec4 t = texture(hair_map, UV);
		// Fine fibre breaks along the card's texture flow, filtered at a distance.
		float lock = UV.x * 1120. + 3. * sin(UV.y * 18. + UV.x * 68.);
		float variation = 1. + (.11 * sin(lock) + .075 * sin(lock * 1.61)) * (1. - smoothstep(.6, 3., fwidth(lock)));
		if (t.a < .38) discard;
		c = t.rgb;
		if (seed < 1.5) c *= .55;
		cavity *= 1. - .46 * v_fold.x;
		vec3 comb = v_seam.xyz * inversesqrt(max(dot(v_seam.xyz, v_seam.xyz), .0001));
		if (v_seam.w > .2 && dot(NORMAL, comb) < 0.) NORMAL = -NORMAL;
		NORMAL = normalize(mix(NORMAL, comb, v_seam.w * .94));
		c = mix(c, vec3(.216, .208, .194) * (.7 + 1.9 * dot(c, vec3(.33))), 1. - v_tint.a);
		c *= variation;
		c *= cavity;
		ROUGHNESS = .63;
	} else {
		if (part == 3 && v_tint.a < .5) discard;
		c = v_dye * v_tint.rgb;
		// Cotton and wool don't mirror the sky at a glance, as a high value would have them do.
		bool woven = weave < 7 || weave > 14;
		if (woven) {
			SPECULAR = .14;
			// Subtle differences between dye lots keep repeated cuts distinct.
			float lot = fract(seed * 31.7) - .5;
			c *= vec3(1. + .19 * lot, 1. + .11 * lot, 1. - .12 * lot);
		}
		vec2 u = UV;
		float near = 1. - smoothstep(.004, .02, max(fwidth(u.x), fwidth(u.y)));
		float cloth = texture(grain, u * 7.).g;
		float print_fade = 1. - smoothstep(.003, .012, max(fwidth(u.x), fwidth(u.y)));
		if (weave == 1) { // Small printed sprigs
			vec2 g = u * 26. + vec2(0., floor(u.x * 26.) * .5);
			vec2 q = fract(g) - .5;
			float a = atan(q.y, q.x), r = length(q);
			float sprig = 1. - smoothstep(.0, .06, r - .16 - .09 * cos(a * 5. + hash(floor(g)) * 6.));
			c = mix(c, mix(second(seed + .13), vec3(.62, .5, .3), .35), mix(.085, sprig * .75, print_fade));
		} else if (weave == 2) { // A gold border and woven motifs
			float hem = 1. - smoothstep(.048, .052, abs(u.y - .11));
			vec2 q = abs(fract(u * vec2(11., 11.) + vec2(floor(u.y * 11.) * .5, 0.)) - .5);
			// Some have woven motifs all over, others none but the border.
			float motif = (1. - smoothstep(.1, .13, q.x + q.y)) * step(.4, fract(seed * 3.31));
			float band = hem * (.45 + .55 * line(u.x * 40. + abs(fract(u.y * 22.) - .5) * 2., .22));
			float gold = max(mix(hem * .68, band, near), motif * .75 * near);
			c = mix(c, vec3(.42, .24, .06) * (.7 + .6 * cloth), gold * .85);
			ROUGHNESS = mix(.6, .4, gold);
			SPECULAR = mix(.14, .45, gold);
		} else if (weave == 3) { // Dhaka: bands of small stepped diamonds, no two caps alike
			vec2 q = u * vec2(170., 230.);
			float band = floor(q.y / 6.), up = floor(mod(q.y, 6.));
			float off = hash(vec2(band, floor(seed * 97.)));
			float step1 = abs(up - 2.5) - .5;
			float across1 = abs(mod(floor(q.x) + floor(off * 6.), 6.) - 2.5) - .5;
			float inner = step(step1 + across1, .5), outer = step(step1 + across1, 1.5) - inner;
			const vec3 inks[6] = { vec3(.42, .02, .05), vec3(.6, .1, .02), vec3(.02, .02, .03), vec3(.5, .03, .2), vec3(.03, .1, .06), vec3(.05, .06, .2) };
			vec3 one = inks[int(off * 5.99)], two = inks[int(fract(off * 7.7 + seed) * 5.99)];
			vec3 base_dhaka = c;
			c = mix(c, one, inner * .9);
			c = mix(c, two, outer * .75);
			c = mix(c, vec3(.03), step(5., up) * .7);
			c = mix(mix(base_dhaka, vec3(.21, .09, .074), .55), c, print_fade);
		} else if (weave == 4) {
			// Both pitches divide the body and sleeve wraps into whole checks.
			float scale = fract(7.3 * seed) < .25 ? 31.25 : 15.625;
			vec2 grid = u * scale;
			float check = line(grid.x, .115) + line(grid.y, .115);
			float pick = line(grid.x + .22, .02) + line(grid.y + .22, .02);
			c = mix(c, second(seed), mix(.14, .28 * check, near));
			c = mix(c, vec3(.58, .54, .43), .15 * pick * near);
		} else if (weave == 5) {
			c = mix(c, second(seed), mix(.065, line(u.x * 31.25, .09) * .36, near));
		} else if (weave == 6) {
			c *= .82 + .3 * texture(grain, u * 3.).g;
			ROUGHNESS = .95;
		} else if (weave == 7) {
			float s = step(.5, fract(u.x * 22. + floor(u.y * 16.) * .5));
			c *= .5 + .5 * s * smoothstep(0., .3, abs(fract(u.y * 16.) - .5) * 2.);
		} else if (weave == 8) { METALLIC = .8; ROUGHNESS = .32; }
		else if (weave == 9) {
			// Sacking: coarse threads over and under, scuffed where it was dragged.
			vec2 q = u * vec2(110., 90.);
			float over = step(.5, fract((floor(q.x) + floor(q.y)) * .5));
			c *= mix(.86, .7 + .3 * mix(sin(fract(q.x) * 3.14), sin(fract(q.y) * 3.14), over), near) * (.8 + .35 * texture(grain, u * 1.7).g);
		}
		else if (weave == 10) { ROUGHNESS = .12; SPECULAR = .6; }
		else if (weave == 12) { // A leaf: a pale rib, and veins that run out from it to the edge
			float off = abs(u.x - .5) * 2.;
			float rib = 1. - smoothstep(.03, .1, off), vein = line(u.y * 8. - off * 1.6, .06) * (1. - off * .7);
			c *= (.72 + .5 * texture(grain, u * .6 + v_tint.rg * 9.).g) * (1. - .2 * off);
			c = mix(c, c * vec3(2., 1.7, 1.8) + .02, max(rib, vein * .45));
			ROUGHNESS = .55;
		}
		else if (weave == 13) { METALLIC = .7; ROUGHNESS = .4; }
		else if (weave == 14) { ROUGHNESS = .15; }
		else if (weave == 15) { // The apron of a married woman: three strips of narrow stripes, sewn together out of step
			const vec3 yarns[8] = { vec3(.4, .03, .05), vec3(.03, .16, .1), vec3(.05, .08, .3), vec3(.6, .3, .04), vec3(.55, .5, .42), vec3(.32, .04, .2), vec3(.02, .2, .24), vec3(.03, .03, .035) };
			float strip = floor(u.x * 8.2 + .5), at = u.y * 78. + strip * 4.4, own = floor(seed * 31.);
			// The same seven stripes over and over, broad and narrow, in wool that has faded together.
			float k = mod(floor(at), 11.);
			c = yarns[int(hash(vec2(k < 4. ? floor(k * .5) : k, own)) * 7.99)];
			c = mix(c, yarns[int(hash(vec2(own, 3.)) * 7.99)], .3) * .85;
			c *= 1. - .45 * line(u.x * 8.2, .02);
			c = mix(vec3(.156, .108, .098), c, print_fade);
		} else if (weave == 16 || weave == 22) {
			SPECULAR = .32;
			ROUGHNESS = .49;
		} else if (weave == 20) {
			SPECULAR = .25;
			ROUGHNESS = .54;
		}
		if (woven) {
			// Metric coordinates follow the material even when the sleeves bend. Build
			// a local frame from the deformed surface, with a safe limit at a dart.
			vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX);
			vec2 ux = dFdx(u), uy = dFdy(u);
			vec3 a = cross(dy, NORMAL), b = cross(NORMAL, dx);
			vec3 tu = a * ux.x + b * uy.x, tv = a * ux.y + b * uy.y;
			float scale = inversesqrt(max(max(dot(tu, tu), dot(tv, tv)), 1e-20)) * sign(dot(dx, a));
			vec4 yarn = texture(fabric, vec3(u / .064, float(swatch(weave))));
			vec2 slope = yarn.rg * 2. - 1.;
			vec3 relief = (tu * slope.x - tv * slope.y) * scale * near;
			if (weave != 2) ROUGHNESS = yarn.b;
			bool nap = weave == 6 || weave == 17 || weave == 23;
			bool trim = weave == 20 || weave == 21 || weave == 23 || weave == 24 || weave == 26;
			c *= 1. + (yarn.a - .5) * (nap ? .91 : .72) * near;
			if (weave == 18) c *= mix(vec3(1.), vec3(1.14, 1.11, 1.06), cloth * near);

			// Off-axis projection in the original cut. A fold crosses a cylindrical
			// UV seam continuously and follows the deformed surface. Turn the sheet
			// a quarter turn down a hanging panel. Hide, soles and trim stay taut.
			if (!trim) {
				vec2 sheet = vec2(v_rest.x + .64 * v_rest.z,
					v_rest.y + .19 * abs(v_rest.x) - .15 * v_rest.z);
				sheet = mix(sheet, vec2(sheet.y * .79, -sheet.x), v_fold.y);
				vec2 offset = fract(seed * vec2(5.7, 8.3));
				vec4 tuck = texture(fabric, vec3(sheet / .48 + offset, 10.));
				float waist = 1. - smoothstep(.035, .22, abs(v_rest.y - 1.03));
				float fullness = .66 + .24 * waist + .54 * v_fold.x;
				if (weave == 16 || weave == 17) fullness *= .72;
				vec2 tilt = (tuck.rg * 2. - 1.) * vec2(1., -1.);
				vec2 turn = vec2(dot(dFdx(sheet), tilt), dot(dFdy(sheet), tilt));
				float area = dot(dx, a);
				// Limit the grazing-angle gradient on slivers along a dart.
				vec3 bend = (a * turn.x + b * turn.y) * sign(area);
				float cap = max(area * area, 2.25 * dot(bend, bend));
				relief += bend * inversesqrt(max(cap, 1e-20)) * fullness;
				cavity = 1. - .29 * tuck.b * fullness;
				c *= cavity * (1. + .085 * tuck.a * fullness);
				ROUGHNESS += .045 * tuck.b - .047 * tuck.a;
				if (weave == 18) c = mix(c, vec3(.38, .39, .38), .075 * tuck.a * fullness);
			}
			NORMAL = normalize(NORMAL + relief);
			// Undyed fibres become visible at oblique angles. Keep this in the
			// diffuse response so shadow and night lighting still affect them.
			float grazing = 1. - clamp(abs(dot(NORMAL, VIEW)), 0., 1.);
			float loft = nap ? .082 : (trim ? .009 : .032);
			// The instance channel excludes passengers and people already in cover.
			// Sample the actual overhang at the cloth for partial shelter.
			float damp = min(v_rain, Wetness);
			if (damp > 0. && length(VERTEX) < 24.) damp *= city_exposure((INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz);
			float fuzz = loft * (.12 + grazing * grazing) * (1. - .73 * damp);
			c = mix(c, vec3(.49, .455, .405) + .24 * c, fuzz);
			// Shoulders catch the shower first. A coated jacket sheds more of it.
			float exposed = smoothstep(1.05, 1.46, v_rest.y);
			float water = damp * mix(.21, .94, exposed);
			bool shell = weave == 16 || weave == 22;
			c *= 1. - water * (shell ? .11 : .28);
			SPECULAR += water * (shell ? .09 : .04);
			ROUGHNESS = clamp(ROUGHNESS * (1. - water * (shell ? .5 : .28)), .22, .98);
		}
	}
	ALBEDO = c * mix(v_sky, 1., .15);
	AO = v_sky * cavity;
}
