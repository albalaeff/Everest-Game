shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The traffic policeman's shirt, trousers and shoes (tools/people/paint.py), with the weave that shows close by.
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D rough : hint_default_white, filter_linear_mipmap;
uniform sampler2D yarn : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float wet : hint_range(0., 1.) = 0.;

void fragment() {
	vec3 colour = texture(picture, UV).rgb;
	float dull = texture(rough, UV).r;
	// Preserve insignia, rank stripes and the original 1.24 m pattern sheet.
	vec4 thread = texture(yarn, UV * (1.24 / .064));
	float fabric = smoothstep(.48, .78, dull);
	ALBEDO = colour * (1. + .32 * (thread.a - .5) * fabric) * mix(1., .62, wet);
	vec3 normal = texture(relief, UV).rgb;
	normal.xy += (thread.xy - .5) * fabric * .65;
	NORMAL_MAP = normal;
	NORMAL_MAP_DEPTH = 1.1;
	ROUGHNESS = mix(dull, thread.b, fabric * .45) * mix(1., .55, wet);
	SPECULAR = mix(.5, .28, step(.5, dull));
}
