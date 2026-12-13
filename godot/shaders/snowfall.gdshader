// The snow in the air round the eye (#407): each quad a grain of graupel, a snowflake, an ice crystal
// or a wisp of drifting snow, its own few random numbers in its four corners. Each lies in a box
// round the eye, carried by the wind and its own fall, and comes back in at the box's far side once
// past its near one, faded out by then, so the box never shows. It's drawn as long as it moves in a
// frame, a dot in calm and a streak in a gale, and lit as snow is (snow_light.gdshaderinc). The
// drifting snow rides the glacier's top surface, in ribbons that come and go down the valley with
// the gusts. Nothing is simulated on the processor: Snowfall.cs sets the numbers below each frame.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform;

#include "res://shaders/snow_light.gdshaderinc"
#include "res://shaders/snow_surface.gdshaderinc"

// The box the grains fill round the eye, in metres a side.
uniform float box = 7.0;
// How far the air has carried the grains, in metres across and up the valley (x, z), and how far a
// grain of the middle speed has fallen (y): each kept within four boxes, into which every grain's
// own speed fits a whole number of boxes, so the wrap never shows.
uniform vec3 drift;
// The air's velocity now, and how fast the eye moves, in metres a second.
uniform vec3 wind;
uniform vec3 eye_velocity;
// A grain's fall speed at its middle class, in metres a second: the classes fall at half of it to
// one and a half times it.
uniform float fall = 1.0;
// A grain's size across, smallest to largest, in metres.
uniform vec2 size = vec2(0.001, 0.005);
// The share of the grains in the air now: the rest lie still, unseen.
uniform float share = 1.0;
// How far the air's eddies throw a grain about, in metres, and the seconds, wrapped every 8π.
uniform float eddies = 0.2;
uniform float clock = 0.0;
// How long the eye takes a grain in, in seconds: a gale's grain is a streak that long.
uniform float shutter = 0.0167;
uniform float opacity = 1.0;
// How much of its light a grain sends on through itself, rather than back.
uniform float through = 0.15;
// 1 for crystals too small to see, but for the flash off a face turned to the light.
uniform float glints = 0.0;
// How much less a streak shows than its grain would standing still, by its length.
uniform float spread = 0.06;
// The nearest a grain is drawn, in metres: nearer, it fades.
uniform float nearest = 0.12;
// 0 for a grain, crisp; 1 for a veil, a soft puff of many grains too small to see one by one.
uniform float soft = 0.0;
// How far a veil is drawn out along the way it goes, in metres: drift streams in ribbons.
uniform float stretch = 0.0;

// The drifting snow: it rides the glacier's top surface (snow_surface.gdshaderinc), up to `ride`
// metres over it, where the wind lifts it (`lift`, 0 to 1), in the ribbons a noise moved down the
// valley gives it.
uniform bool on_ground = false;
uniform float ride = 0.3;
uniform float lift = 0.0;
uniform sampler2D ribbons : filter_linear, repeat_enable;
uniform vec2 ribbons_drift;
// How far over the surface a soft puff fades out, in metres: 0 for none.
uniform float ground_fade = 0.0;

varying vec3 grain_colour;
varying vec2 shape;
varying float streak;
varying float seen;
varying float fuzz;
varying float above;

void vertex() {
	vec3 seed = VERTEX;
	vec2 corner = UV;
	vec4 own = COLOR;
	vec2 more = UV2;
	seen = 0.0;
	fuzz = 0.0;
	above = 1e4;
	shape = vec2(0.0);
	streak = 0.0;
	grain_colour = vec3(0.0);
	vec3 eye = CAMERA_POSITION_WORLD;
	// Its speed's class: a half, three quarters, one, one and a quarter or one and a half.
	float k = 0.5 + 0.25 * floor(own.g * 4.999);
	// Its eddies: three slow sines each way, at whole quarters of a radian a second.
	vec3 w = 0.25 * (vec3(2.0, 3.0, 4.0) + floor(fract(own.b * vec3(7.31, 3.17, 5.71)) * 5.0));
	vec3 phase = own.b * vec3(17.0, 29.0, 41.0) + more.x * 6.2832;
	vec3 sway = vec3(sin(w.x * clock + phase.x), 0.5 * sin(w.y * clock + phase.y), sin(w.z * clock + phase.z));
	vec3 sway_speed = w * vec3(cos(w.x * clock + phase.x), 0.5 * cos(w.y * clock + phase.y), cos(w.z * clock + phase.z));

	vec3 rel;
	vec3 velocity;
	float shown = 1.0;
	if (on_ground) {
		// Most of the drift rides low: the cube keeps it near the snow.
		float high = more.y * more.y * more.y;
		vec2 at = seed.xz * box + drift.xz * k + sway.xz * eddies;
		rel.xz = mod(at - eye.xz + 0.5 * box, box) - 0.5 * box;
		vec2 xz = eye.xz + rel.xz;
		float ground = ground_at(xz);
		shown = step(-1000.0, ground);
		// A veil sits on the snow, most of it over it: a grain in the lowest few centimetres.
		float lifted = soft * 0.5 * mix(size.x, size.y, own.r * own.r);
		float y = ground + 0.03 + lifted + high * ride * (1.0 + 0.3 * sway.y);
		rel.y = y - eye.y;
		velocity = vec3(wind.x * k * 0.5, 0.4 * ride * sway_speed.y * high, wind.z * k * 0.5) + vec3(sway_speed.x, 0.0, sway_speed.z) * eddies;
		// The ribbons: long down the valley, narrow across it, moved down it with the wind.
		vec2 p = xz - ribbons_drift;
		float noise = textureLod(ribbons, vec2(p.y / 48.0, p.x / 12.0), 0.0).r;
		shown *= smoothstep(0.5 - 0.2 * lift, 0.8 - 0.2 * lift, noise + 0.1 * high);
	} else {
		vec3 at = seed * box + vec3(drift.x, -k * drift.y, drift.z) + sway * eddies;
		rel = mod(at - eye + 0.5 * box, box) - 0.5 * box;
		velocity = vec3(wind.x, -k * fall, wind.z) + sway_speed * eddies;
	}
	vec3 world = eye + rel;
	float far = length(rel);
	shown *= (1.0 - smoothstep(0.36 * box, 0.5 * box, far)) * smoothstep(nearest, nearest * 2.5, far);
	shown *= step(own.a, share);

	vec3 head = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	// Past the screen's edges by more than the grain's card can reach (its streak, its blur, a
	// veil drawn out, its eddies), it isn't seen: half the grains in front of the eye are, and they
	// cost the most to light.
	float reach = 0.12 * -head.z + stretch + 2.0 * size.y + eddies;
	vec2 past = vec2(abs(PROJECTION_MATRIX[0][0]), abs(PROJECTION_MATRIX[1][1])) * (abs(head.xy) - reach) / max(-head.z, 1e-3);
	if (shown <= 0.0 || head.z > -0.05 || max(past.x, past.y) > 1.0) {
		// Off the screen, or not there: drawn as nothing.
		VERTEX = vec3(0.0, 0.0, 1.0);
	} else {
		float radius = 0.5 * mix(size.x, size.y, own.r * own.r);
		// Nearer than a metre and a half the eye can't bring a grain into focus: it's a blur, wider
		// and fainter by as much, and softer.
		float blur = 1.0 + (1.0 - soft) * 2.0 * max(1.5 + head.z, 0.0);
		fuzz = clamp(blur - 1.0, 0.0, 1.0);
		// A pixel's width at the grain's distance: a grain smaller than three quarters of one is drawn
		// that big, and fainter by as much.
		float pixel = 2.0 * -head.z / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
		float drawn = max(radius * blur, 0.75 * pixel);
		float cover = (radius * radius) / (drawn * drawn);

		// The streak: how far the grain moves across the line of sight while the eye takes it in.
		vec3 relative = velocity - eye_velocity;
		vec3 moved = mat3(VIEW_MATRIX) * (relative * shutter + normalize(relative + vec3(0.0, 1e-4, 0.0)) * stretch);
		vec3 sight = normalize(head);
		vec3 across = moved - dot(moved, sight) * sight;
		float moving = length(across);
		vec3 along = moving > 1e-6 ? across / moving : vec3(0.0, 1.0, 0.0);
		// No streak longer than an eighth of the way to the eye: a grain that near is only a blur.
		float length_across = min(moving, 0.12 * -head.z);
		vec3 side = normalize(cross(along, sight));
		streak = length_across / drawn;
		float back = corner.x < 0.5 ? -(length_across + drawn) : drawn;
		VERTEX = head + along * back + side * drawn * corner.y;
		shape = vec2(back / drawn, corner.y);
		if (ground_fade > 0.0) {
			above = card_over_surface(VERTEX, INV_VIEW_MATRIX);
		}

		vec3 world_to_eye = normalize(eye - world);
		if (glints > 0.0) {
			// A crystal's face, tumbling slowly about an axis of its own.
			vec3 axis = normalize(vec3(own.b, more.x, own.r) * 2.0 - 1.0 + vec3(0.001));
			vec3 rest = normalize(cross(axis, vec3(0.37, 0.83, 0.41)));
			float spin = clock * (0.5 + floor(own.g * 3.999) * 0.25) + more.x * 6.2832;
			vec3 face = rest * cos(spin) + cross(axis, rest) * sin(spin);
			vec3 flash = glint_light(world, world_to_eye, face, 1800.0);
			float bright = max(flash.r, max(flash.g, flash.b));
			grain_colour = flash / max(bright, 1e-4) * min(bright, 3.0);
			seen = opacity * shown * clamp(bright * 4.0, 0.0, 1.0);
		} else {
			grain_colour = grain_light(world, world_to_eye, through);
			seen = opacity * shown * cover / (1.0 + spread * streak);
		}
	}
}

void fragment() {
	// The distance from the streak's line, in the grain's radii: its round ends and its sides.
	float beyond = shape.x > 0.0 ? shape.x : max(-streak - shape.x, 0.0);
	float d = length(vec2(beyond, shape.y));
	ALBEDO = grain_colour;
	float grain = 1.0 - smoothstep(0.35, 1.0, d);
	float veil = exp(-3.0 * d * d) * (1.0 - smoothstep(0.75, 1.0, d));
	ALPHA = seen * mix(grain, veil, max(soft, fuzz)) * smoothstep(0.0, max(ground_fade, 1e-4), above);
}
