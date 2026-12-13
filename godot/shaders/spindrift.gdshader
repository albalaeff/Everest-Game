// Spindrift (#407): snow the wind blows off a lip, the far edge of an ice tower's top or a crevasse's
// lip, or off a summit's ridge in the jet stream (weather.jet-stream-plumes), streaming downwind in a
// plume of faint puffs that rise over the edge in its updraft, spread as they go and sink into the
// lee, growing fainter until they're gone. Each quad is a puff of one lip, of its own age in a life
// that starts again, so the plume never ends while the wind blows. Lit as the snow in the air is
// (snow_light.gdshaderinc), sent on through towards the eye, so a plume against the sun glows.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform;

#include "res://shaders/snow_light.gdshaderinc"
#include "res://shaders/snow_surface.gdshaderinc"

const int MOST_LIPS = 48;

// Where each lip is (xyz), and how hard it streams now, 0 to 1 (w). Snowfall.cs keeps the nearest.
uniform vec4 lips[MOST_LIPS];
// How many lips the puffs are dealt among, in turn (FlakeField's groups).
uniform float groups = 48.0;
// The wind at the lips, in metres a second.
uniform vec3 wind;
// The seconds, wrapped every minute, and a puff's life in each of its four classes, each a whole
// number of times into a minute.
uniform float clock = 0.0;
uniform vec4 lives = vec4(1.0, 1.5, 2.0, 2.5);
// How big the plumes are: 1 for an ice tower's, hundreds for a summit's.
uniform float scale = 1.0;
// How fast a puff goes, of the wind's speed, and how fast the plume widens as it goes.
uniform float pace = 0.8;
uniform float widening = 0.2;
// How far a puff is drawn out along the wind, in its radii, where the wind crosses the view.
uniform float stretch = 2.0;
uniform float opacity = 0.35;
uniform float through = 0.55;
// The farthest a plume is drawn, in metres from the eye, fading from three quarters of it.
uniform float farthest = 140.0;
// How far over the glacier's top a puff fades out, in metres: 0 for none.
uniform float ground_fade = 0.0;

varying vec3 puff_colour;
varying vec2 shape;
varying float seen;
varying float above;

void vertex() {
	vec3 seed = VERTEX;
	vec2 corner = UV;
	vec4 own = COLOR;
	vec2 more = UV2;
	seen = 0.0;
	above = 1e4;
	shape = corner;
	puff_colour = vec3(0.0);
	int index = clamp(int(more.x * groups), 0, MOST_LIPS - 1);
	vec4 lip = lips[index];
	float life = lives[int(clamp(floor(own.g * 3.999), 0.0, 3.0))];
	float age = fract(clock / life + own.b);
	float speed = length(wind.xz);
	vec2 way = speed > 1e-3 ? wind.xz / speed : vec2(0.0, -1.0);
	float gone = speed * pace * age * life;
	// A turbulent plume widens as it goes; the updraft over the edge lifts it at first, and it
	// settles into the lee after.
	vec3 scatter = (seed * 2.0 - 1.0) * (0.15 * scale + widening * gone) * vec3(1.0, 0.6, 1.0);
	float rise = scale * (0.7 * sin(min(age * 3.0, 1.0) * 1.5708) - 0.9 * age * age);
	vec3 world = lip.xyz + vec3(way.x, 0.0, way.y) * gone + scatter + vec3(0.0, rise, 0.0);
	vec3 eye = CAMERA_POSITION_WORLD;
	float far = length(world - eye);
	float shown = lip.w * smoothstep(0.0, 0.08, age) * pow(1.0 - age, 1.5);
	shown *= 1.0 - smoothstep(0.75 * farthest, farthest, far);
	vec3 centre = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	if (shown <= 0.001 || centre.z > -0.3) {
		// Off the screen, or not there: drawn as nothing.
		VERTEX = vec3(0.0, 0.0, 1.0);
	} else {
		float radius = scale * (0.25 + 0.9 * age) * mix(0.6, 1.4, own.r);
		// Never under a pixel and a half, and fainter by as much.
		float pixel = 2.0 * -centre.z / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
		float drawn = max(radius, 1.5 * pixel);
		// Drawn out along the wind as much as the wind crosses the line of sight: a plume seen
		// from the side streams, one seen end on doesn't.
		vec3 sight = normalize(centre);
		vec3 downwind = mat3(VIEW_MATRIX) * vec3(way.x, 0.0, way.y);
		vec3 across = downwind - dot(downwind, sight) * sight;
		float crossing = length(across);
		vec3 along = crossing > 1e-4 ? across / crossing : vec3(1.0, 0.0, 0.0);
		vec3 side = normalize(cross(along, sight));
		float drawn_out = 1.0 + stretch * crossing;
		// Past the screen's edges by more than the puff reaches, it isn't seen, and isn't lit.
		vec2 past = vec2(abs(PROJECTION_MATRIX[0][0]), abs(PROJECTION_MATRIX[1][1])) * (abs(centre.xy) - drawn * drawn_out) / -centre.z;
		if (max(past.x, past.y) > 1.0) {
			VERTEX = vec3(0.0, 0.0, 1.0);
		} else {
			VERTEX = centre + along * (corner.x * 2.0 - 1.0) * drawn * drawn_out + side * corner.y * drawn;
			shape = vec2(corner.x * 2.0 - 1.0, corner.y);
			if (ground_fade > 0.0) {
				above = card_over_surface(VERTEX, INV_VIEW_MATRIX);
			}
			puff_colour = grain_light(world, normalize(eye - world), through);
			seen = opacity * shown * (radius * radius) / (drawn * drawn) / sqrt(drawn_out);
		}
	}
}

void fragment() {
	float d = dot(shape, shape);
	ALBEDO = puff_colour;
	// A soft round puff, thinning to nothing at its edge.
	ALPHA = seen * exp(-3.5 * d) * (1.0 - smoothstep(0.7, 1.0, d)) * smoothstep(0.0, max(ground_fade, 1e-4), above);
}
