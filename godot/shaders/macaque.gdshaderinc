// What the macaques' skin, fur and locks share (src/Swayambhu/Pelts.cs), on top of what the dogs' and cows' coats know.
// INSTANCE_CUSTOM: the monkey's row in the bone texture, how high in the fur this layer is, whether it is furred at all.
// After its bones come what is its own (which coat, a number of its own, paler or darker, how much of a child it is) and
// how high the ground under it is, how red its face.
#include "beast.gdshaderinc"

const float LEVEL = .4680, FRONT = -.2900; // of the eyes, in the model

// One model for all ages: a child has a shorter muzzle, a rounder crown and larger eyes.
vec3 aged(vec3 v, float young) {
	float head = smoothstep(.392, .418, v.y) * smoothstep(-.185, -.215, v.z), ahead = FRONT - v.z;
	vec3 eye = v - vec3(sign(v.x) * .0157, LEVEL, FRONT);
	v += eye * .17 * young * head * (1. - smoothstep(.0105, .021, length(eye)));
	v.z += head * young * .44 * max(ahead + .012, 0.);
	v.y += head * young * (.0045 * smoothstep(0., .035, ahead) + .10 * max(v.y - LEVEL - .008, 0.));
	return v;
}

// The paving gives back more light than a road does: a monkey's shaded side is never quite as dark as a dog's.
float shade_of(vec3 at, vec3 out_, float size, int row) {
	return mix(light_of(at, out_, size, row, stands), 1., .38);
}

// No two of a coat are quite alike: greyer or more golden, darker or paler.
vec3 monkey_coat(vec3 c, vec3 at, vec4 own) {
	float grey = grey_of(c);
	c = mix(vec3(grey) * vec3(1.03, 1., .95), c, .80 + .34 * fract(own.y * 7.3));
	return c * (1. + own.z * .15 + (soft_noise(at * 14. + own.y * 31.) - .5) * .18);
}
