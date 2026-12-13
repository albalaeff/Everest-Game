// A climber's mesh bent by its bones in its own vertex shader (#403), as three.js bends today's
// (FigurePose.Skin): each bone three rows of a matrix that takes a point of the rest pose to where
// the bone has it now, in the figure's own frame; each point with up to four bones (CUSTOM2, their
// numbers over 255) and its share of each (CUSTOM3). Not a Skeleton3D: the rest pose stays to hand
// for what is laid on the cloth.

uniform vec4 bones[60];

// The bend of a point, its bones' rows mixed by their shares: x, y and z rows.
void bent_rows(vec4 at, vec4 shares, out vec4 x, out vec4 y, out vec4 z) {
	ivec4 bone = ivec4(round(at * 255.0)) * 3;
	x = bones[bone.x] * shares.x + bones[bone.y] * shares.y + bones[bone.z] * shares.z + bones[bone.w] * shares.w;
	y = bones[bone.x + 1] * shares.x + bones[bone.y + 1] * shares.y + bones[bone.z + 1] * shares.z + bones[bone.w + 1] * shares.w;
	z = bones[bone.x + 2] * shares.x + bones[bone.y + 2] * shares.y + bones[bone.z + 2] * shares.z + bones[bone.w + 2] * shares.w;
}

// A point of the rest pose where its bones have it, and its turn there.
vec3 bent(vec3 rest, vec4 x, vec4 y, vec4 z) {
	vec4 point = vec4(rest, 1.0);
	return vec3(dot(x, point), dot(y, point), dot(z, point));
}

mat3 turned(vec4 x, vec4 y, vec4 z) {
	return mat3(vec3(x.x, y.x, z.x), vec3(x.y, y.y, z.y), vec3(x.z, y.z, z.z));
}

// sRGB's numbers, as a point's colours are kept in eight bits, in linear light.
vec3 linear_of(vec3 srgb) {
	return mix(srgb / 12.92, pow((srgb + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), srgb));
}

// A normal map's normal, laid along the texture's places as they run over the screen (no tangents
// needed), from the point and the texture's place there. Godot's framebuffer runs down the screen,
// WebGL's up it (dFdy of a view-space height is negative here): the frame is worked out as WebGL
// works it out, the maps having been made for that, so their relief isn't turned inside out.
vec3 relief_on(vec3 normal, vec3 mapped, vec3 point, vec2 uv) {
	vec3 dp1 = dFdx(point);
	vec3 dp2 = -dFdy(point);
	vec2 duv1 = dFdx(uv);
	vec2 duv2 = -dFdy(uv);
	vec3 dp2perp = cross(dp2, normal);
	vec3 dp1perp = cross(normal, dp1);
	vec3 t = dp2perp * duv1.x + dp1perp * duv2.x;
	vec3 b = dp2perp * duv1.y + dp1perp * duv2.y;
	float scale = inversesqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
	return normalize(mat3(t * scale, b * scale, normal) * mapped);
}

// A normal map's texel as a normal: its two sideways parts, the upright one made from them, so a
// map kept in two channels (RGTC) reads as one kept in three.
vec3 mapped_normal(vec4 texel) {
	vec2 sideways = texel.xy * 2.0 - 1.0;
	return vec3(sideways, sqrt(max(1.0 - dot(sideways, sideways), 0.0)));
}

// Godot's own highlight (Schlick-GGX), as ground.gdshader has it, for the climbers' own light().
vec3 highlight(vec3 normal, vec3 light, vec3 view, float roughness, vec3 f0) {
	vec3 halfway = normalize(view + light);
	float nl = clamp(dot(normal, light), 0.0, 1.0);
	float nh = clamp(dot(normal, halfway), 0.0, 1.0);
	float nv = clamp(dot(normal, view), 1e-4, 1.0);
	float lh = clamp(dot(light, halfway), 0.0, 1.0);
	float alpha = max(roughness * roughness, 0.002);
	float a2 = alpha * alpha;
	float d = nh * nh * (a2 - 1.0) + 1.0;
	float distribution = a2 / (PI * d * d);
	float k = alpha * 0.5;
	float visibility = 0.25 / ((nl * (1.0 - k) + k) * (nv * (1.0 - k) + k));
	vec3 fresnel = f0 + (1.0 - f0) * pow(1.0 - lh, 5.0);
	return nl * distribution * visibility * fresnel;
}
