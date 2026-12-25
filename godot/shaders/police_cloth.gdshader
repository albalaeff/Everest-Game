shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The traffic policeman's shirt, trousers and shoes (tools/people/paint.py), with the weave that shows close by.
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D rough : hint_default_white, filter_linear_mipmap;
uniform float wet : hint_range(0., 1.) = 0.;

void fragment() {
	vec3 colour = texture(picture, UV).rgb;
	float dull = texture(rough, UV).r;
	// About eighteen threads to the centimetre: the sheet is 1.24 m across.
	vec2 thread = UV * 1.24 * 1800. * 3.14159;
	float far = length(fwidth(thread));
	float weave = (sin(thread.x) * sin(thread.y)) * smoothstep(2.6, .7, far) * step(.5, dull);
	ALBEDO = colour * (1. + .07 * weave) * mix(1., .62, wet);
	NORMAL_MAP = texture(relief, UV).rgb;
	NORMAL_MAP_DEPTH = 1.1;
	ROUGHNESS = mix(dull, dull * .55, wet);
	SPECULAR = mix(.5, .28, step(.5, dull));
}
