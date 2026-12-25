shader_type spatial;
// The painted faces of the cube over the dome. The relief's blue is where there is paint, which does not shine as gold does.
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : filter_linear_mipmap_anisotropic;
uniform float rain = 0.;
varying vec3 facing_;

void vertex() { facing_ = NORMAL; }

void fragment() {
	vec3 r = texture(relief, UV).rgb;
	vec3 c = texture(picture, UV).rgb;
	vec3 up = normalize(facing_), along = normalize(cross(vec3(0., 1., 0.), up)), rise = cross(up, along);
	vec2 s = r.rg * 2. - 1.;
	NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(up + along * s.x - rise * s.y, 0.)).xyz);
	ALBEDO = mix(pow(c, vec3(.85)) * vec3(1.1, .95, .8), c, r.b);
	METALLIC = .86 * (1. - r.b);
	ROUGHNESS = mix(.34, .62, r.b) - .1 * rain;
	SPECULAR = .5;
	AO = COLOR.a;
}
