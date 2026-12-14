// A mark a pick or a boot left on the ice (#456), as today's game draws one (IceStrikes): a quad laid
// on the ice, a hair out from it, drawn from its cell of the baked craters (ice-craters.gdshader). The
// eye's ray is followed down into the hole, step by step, to where it meets the relief, and the last
// step halved a few times, so the hole has depth from every side; the relief's slope bends the light.
// A fresh break in glacier ice is clear and glassy, bluer the deeper into it; crushed ice is white,
// and so is a crack. The cracks grow out from where it was struck over a moment; the mark fades out
// at the end of its half hour. Per mark (INSTANCE_CUSTOM): its cell across and up, when it was made,
// and how deep it goes for its width.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, diffuse_lambert, specular_schlick_ggx;

uniform sampler2D craters : filter_linear_mipmap, repeat_disable;
// The scars' own clock, seconds.
uniform float now = 0.0;

const vec2 CELLS = vec2(4.0, 2.0);
const int STEPS = 14;
const int HALVINGS = 4;
const float GROW = 0.09;
const float STAYS = 1800.0;
const float FADES = 60.0;

varying vec2 v_uv;
varying vec2 v_cell;
varying float v_age;
varying float v_deep;
varying vec3 v_across;
varying vec3 v_up;
varying vec3 v_normal;

void vertex() {
	v_uv = UV;
	v_cell = INSTANCE_CUSTOM.xy;
	v_age = now - INSTANCE_CUSTOM.z;
	v_deep = INSTANCE_CUSTOM.w;
	v_across = (MODELVIEW_MATRIX * vec4(1.0, 0.0, 0.0, 0.0)).xyz;
	v_up = (MODELVIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	v_normal = (MODELVIEW_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz;
}

// The mark's relief at a point of its own cell, 0 to 1 across it and up it, read at level of detail lod.
vec4 crater_at(vec2 uv, float lod) {
	return textureLod(craters, (v_cell + clamp(uv, 0.004, 0.996)) / CELLS, lod);
}

void fragment() {
	vec3 across = normalize(v_across);
	vec3 up = normalize(v_up);
	vec3 normal = normalize(v_normal);
	vec3 to_eye = normalize(VIEW);
	vec2 texels = vec2(textureSize(craters, 0)) / CELLS;
	vec2 dx = dFdx(v_uv * texels);
	vec2 dy = dFdy(v_uv * texels);
	float lod = max(0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-8)), 0.0);
	vec4 top = crater_at(v_uv, lod);
	float grown = clamp(v_age / GROW, 0.0, 1.0) * 1.05;
	float fade = 1.0 - smoothstep(STAYS - FADES, STAYS, v_age);
	float cracked = top.b * (1.0 - smoothstep(grown - 0.06, grown, top.a));
	float alpha = max(max(smoothstep(0.0, 0.04, top.r), min(top.g * 1.15, 1.0)), cracked * 0.85) * fade;
	if (alpha < 0.01) {
		discard;
	}
	// Down into the hole along the eye's ray, to where it meets the relief.
	vec3 seen = vec3(dot(-to_eye, across), dot(-to_eye, up), dot(-to_eye, normal));
	vec2 uv = v_uv;
	float depth = top.r;
	if (top.r > 0.004) {
		vec2 shift = seen.xy / max(-seen.z, 0.25) * v_deep / float(STEPS);
		float layer = 0.0;
		float surface = top.r;
		vec2 last = uv;
		float last_layer = 0.0;
		for (int k = 0; k < STEPS; k++) {
			if (layer >= surface) {
				break;
			}
			last = uv;
			last_layer = layer;
			layer += 1.0 / float(STEPS);
			uv += shift;
			surface = crater_at(uv, lod).r;
		}
		for (int k = 0; k < HALVINGS; k++) {
			vec2 middle = (last + uv) * 0.5;
			float middle_layer = (last_layer + layer) * 0.5;
			if (crater_at(middle, lod).r > middle_layer) {
				last = middle;
				last_layer = middle_layer;
			} else {
				uv = middle;
				layer = middle_layer;
			}
		}
		uv = (last + uv) * 0.5;
		depth = (last_layer + layer) * 0.5;
	}
	// The relief's own slope there, a texel each way, as the light falls on it.
	vec2 texel = exp2(lod) / texels;
	float slope_x = crater_at(uv + vec2(texel.x, 0.0), lod).r - crater_at(uv - vec2(texel.x, 0.0), lod).r;
	float slope_y = crater_at(uv + vec2(0.0, texel.y), lod).r - crater_at(uv - vec2(0.0, texel.y), lod).r;
	vec3 bent = normalize(vec3(slope_x / (2.0 * texel.x), slope_y / (2.0 * texel.y), 0.0) * v_deep + vec3(0.0, 0.0, 1.0));
	vec3 facing = normalize(across * bent.x + up * bent.y + normal * bent.z);
	vec4 mark = crater_at(uv, lod);
	float crack = mark.b * (1.0 - smoothstep(grown - 0.06, grown, mark.a));
	// Down a slot the crushed ice is out of the light: dark, not white.
	float white = mark.g * (1.0 - 0.7 * smoothstep(0.45, 0.9, depth));
	vec3 colour = mix(vec3(0.24, 0.5, 0.66), vec3(0.95, 0.97, 0.99), white);
	colour = mix(colour, vec3(0.05, 0.22, 0.34), smoothstep(0.3, 1.0, depth) * (1.0 - 0.6 * white));
	colour = mix(colour, vec3(0.92, 0.96, 0.99), crack * 0.8);
	// Down in the hole less of the sky and the sun reach it; the light gone into the ice comes back
	// out of it blue-green.
	float open = 1.0 - 0.7 * depth;
	ALBEDO = colour * mix(1.0, 0.75, smoothstep(0.15, 0.7, depth)) + vec3(0.05, 0.29, 0.36) * (1.0 - white) * 0.22 * open;
	AO = open;
	AO_LIGHT_AFFECT = 0.3;
	// Glassy ice shines tight and bright; crushed ice, dull and wide.
	ROUGHNESS = mix(0.12, 0.5, white);
	SPECULAR = mix(0.7, 0.35, white);
	NORMAL = facing;
	ALPHA = alpha;
}
