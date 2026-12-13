// How the snow in the air is lit (#407): the light the rest of the scene has, as Snowfall.cs reads it
// off Daylight and the headlamp each frame, worked out once a grain at its centre rather than at
// every pixel, since a grain is a few pixels and a streak is a grain's light spread out. A grain of
// snow is a small white ball: it sends most light back the way it came, so it's brightest lit from
// behind the eye, as by the headlamp. Fine grains and crystals also send light on through, so a
// plume of spindrift between the eye and the sun glows. The sun's shade is the glacier's: a map of
// how high its shade reaches over each metre (TopSurface.Shade), which a grain under it is in.

global uniform vec3 sun_direction;

// The sun's or the moon's colour times its energy, as Daylight sets the scene's light.
uniform vec3 sun_light = vec3(1.0);
// The sky's light, and the snow's thrown back from below, as the sky shader has them.
uniform vec3 sky_light = vec3(0.2, 0.3, 0.5);
uniform vec3 snow_light = vec3(0.6, 0.7, 0.85);
// The headlamp: where it is, the way it shines, its colour times its energy (nothing while it's
// off), its reach, the cosine of the angle it's gone by, and its two fall-offs, as Godot's spot.
uniform vec3 lamp_position;
uniform vec3 lamp_direction = vec3(0.0, 0.0, -1.0);
uniform vec3 lamp_light = vec3(0.0);
uniform float lamp_range = 45.0;
uniform float lamp_cutoff = 0.8;
uniform float lamp_rim = 1.3;
uniform float lamp_decay = 1.0;
// The nearest the headlamp's light is reckoned from, in metres: a soft puff is many grains spread
// over a metre or more, not all of them a hand's breadth from the lamp.
uniform float lamp_nearest = 0.0;
// How much of the headlamp's light the snow sends back towards the eye beside the lamp: a veil of
// grains seen from the lamp's side is lit through, mostly, not on its face.
uniform float lamp_share = 1.0;
// The sun's shade over the glacier: a height a cell (R32F), the first cell's corner and the cells'
// size, and how many there are each way.
uniform sampler2D shade : filter_nearest, repeat_disable;
uniform vec2 shade_origin;
uniform float shade_cell = 1.0;
uniform ivec2 shade_size = ivec2(0);

// How much of the light a veil of grains sends back is spread evenly round it, as a cloud's
// many grains, each lighting the next, spread it: 0 for one grain.
uniform float diffuse = 0.0;

const float SNOW_WHITE = 0.9;
// The share of a white card's light a cloud of snow sends back, spread evenly.
const float EVEN = 0.45;
// How far forward the light a fine grain sends on through goes (Henyey-Greenstein's g).
const float FORWARD = 0.65;

float shade_at(ivec2 cell) {
	if (cell.x < 0 || cell.y < 0 || cell.x >= shade_size.x || cell.y >= shade_size.y) {
		return -1e4;
	}
	return texelFetch(shade, cell, 0).r;
}

// How much of the sun reaches a point: none under the glacier's shade, all over it, a little of
// each across the shade's edge.
float sun_seen(vec3 world) {
	vec2 cell = (world.xz - shade_origin) / shade_cell - 0.5;
	ivec2 c0 = ivec2(floor(cell));
	vec2 f = cell - vec2(c0);
	float a = shade_at(c0);
	float b = shade_at(c0 + ivec2(1, 0));
	float c = shade_at(c0 + ivec2(0, 1));
	float d = shade_at(c0 + ivec2(1, 1));
	float top = mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
	return smoothstep(top - 0.4, top + 0.4, world.y);
}

// acos to within a ten-thousandth of a radian (Abramowitz and Stegun 4.4.45), cheaper than the
// graphics card's own, which each lit corner of every grain would pay for twice.
float fast_acos(float x) {
	float a = abs(x);
	float r = sqrt(1.0 - a) * (1.5707288 + a * (-0.2121144 + a * (0.0742610 - 0.0187293 * a)));
	return x < 0.0 ? PI - r : r;
}

// The share of the light a white card facing it would send back that a grain sends to the eye,
// lit from `towards` (a unit vector to the light): a white ball's, and some sent on through.
float grain_phase(vec3 towards, vec3 to_eye, float through) {
	float c = clamp(dot(towards, to_eye), -1.0, 1.0);
	float a = fast_acos(c);
	// A Lambert sphere: 2/3 of the card's full on, nothing straight through.
	float ball = (2.0 / (3.0 * PI)) * (sqrt(1.0 - c * c) + (PI - a) * c);
	float g = FORWARD;
	float on = (1.0 - g * g) / (4.0 * pow(1.0 + g * g + 2.0 * g * c, 1.5));
	return mix(mix(ball, on, through), EVEN, diffuse);
}

// The headlamp's light at a point: its colour times its energy times Godot's fall-offs, and the
// way to it.
vec3 lamp_at(vec3 world, out vec3 towards) {
	vec3 rel = lamp_position - world;
	float d = length(rel);
	towards = rel / max(d, 1e-4);
	float nd = d / lamp_range;
	nd *= nd;
	nd *= nd;
	nd = max(1.0 - nd, 0.0);
	nd *= nd;
	float fall = nd * pow(max(d, max(lamp_nearest, 1e-4)), -lamp_decay);
	float scos = max(dot(-towards, lamp_direction), lamp_cutoff);
	float rim = max(1e-4, (1.0 - scos) / (1.0 - lamp_cutoff));
	return lamp_light * fall * (1.0 - pow(rim, lamp_rim));
}

// The light a white grain at `world` sends to the eye: the sun's (or the moon's) where it reaches,
// the sky's and the snow's from all round, and the headlamp's.
vec3 grain_light(vec3 world, vec3 to_eye, float through) {
	vec3 light = sun_light * sun_seen(world) * grain_phase(sun_direction, to_eye, through);
	light += 0.5 * (1.1 * sky_light + snow_light);
	vec3 to_lamp;
	vec3 lamp = lamp_at(world, to_lamp);
	light += lamp_share * lamp * grain_phase(to_lamp, to_eye, through);
	return light * SNOW_WHITE;
}

// The flash off a crystal's face turned just between a light and the eye: the sun's and the
// headlamp's, as bright as a mirror's for the moment it lasts.
vec3 glint_light(vec3 world, vec3 to_eye, vec3 face, float sharpness) {
	vec3 half_sun = normalize(sun_direction + to_eye);
	vec3 flash = sun_light * sun_seen(world) * pow(abs(dot(half_sun, face)), sharpness);
	vec3 to_lamp;
	vec3 lamp = lamp_at(world, to_lamp);
	flash += lamp * pow(abs(dot(normalize(to_lamp + to_eye), face)), sharpness);
	return flash;
}
