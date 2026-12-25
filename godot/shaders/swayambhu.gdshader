shader_type spatial;
#include "swayambhu.gdshaderinc"

void fragment() {
	vec2 at = UV / metres;
	vec3 r = texture(relief, at).rgb;
	vec3 up = normalize(facing_);
	// Height moves the patches only on walls: on a slope it would draw them out into streaks.
	float high = where_.y * smoothstep(.75, .35, abs(up.y));
	vec4 far = texture(cloudy, where_.xz * .013 + high * vec2(.017, .011));
	vec4 near = texture(cloudy, where_.xz * .11 + high * vec2(.09, .13));
	vec3 tint = pow(COLOR.rgb, vec3(2.2));
	vec3 c = mix(paint, texture(picture, at).rgb * paint, picture_share) * tint;
	c *= .86 + .28 * mix(far.r, near.g, .35);
	// Dark runs where water comes down, broken up along their length.
	float run = texture(cloudy, vec2(UV.x * .21, where_.y * .017)).b * .55 + texture(cloudy, vec2(UV.x * .9 + .4, where_.y * .06)).g * .45;
	float upright = 1. - abs(up.y);
	c *= 1. - streaks * upright * smoothstep(.42, .78, run) * (.45 + .55 * near.r);
	float damp = moss * smoothstep(.45, .75, far.g * .6 + near.r * .4) * mix(.55, 1., max(up.y, 0.)) * mix(1., .35, smoothstep(.35, .7, r.b));
	c = mix(c, vec3(.05, .066, .018) * (.7 + .6 * near.g), clamp(damp, 0., .85));
	float open = COLOR.a;
	c *= mix(.48, 1., open);
	vec3 n = leaned(up, (r.rg * 2. - 1.) * deep * (1. - .5 * damp));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.)).xyz) * (FRONT_FACING ? 1. : -1.);
	float wet = rain * mix(.35, 1., max(up.y, 0.));
	ALBEDO = c * mix(1., .62, wet);
	ROUGHNESS = clamp(rough + .22 * (near.b - .5) + .2 * (.5 - r.b) - wet * .45, .12, 1.);
	METALLIC = metal;
	SPECULAR = .42;
	AO = mix(.35, 1., open) * mix(.62, 1., smoothstep(.0, .45, r.b));
	AO_LIGHT_AFFECT = .25;
}
