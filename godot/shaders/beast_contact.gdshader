shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled, fog_disabled, cull_disabled, skip_vertex_transform;
// The little light that gets in under an animal (src/Kathmandu/Animals/Contact.cs): a patch laid over the road round it,
// darker the more of the sky its trunk, feet and head take from a place.
const int SIDE = 13, SPOTS = 9;
uniform vec3 middle;
uniform float wide = 2.;
uniform float heights[169];
uniform vec4 spots[9]; // where, in the world, and how thick
uniform float strength = 1.;
varying vec3 v_at;

void vertex() {
	int x = int(UV.x * float(SIDE - 1) + .5), z = int(UV.y * float(SIDE - 1) + .5);
	v_at = vec3(middle.x + (UV.x - .5) * wide, heights[z * SIDE + x], middle.z + (UV.y - .5) * wide);
	// A little nearer to the eye than the road, and still in the same place of the picture.
	VERTEX = (VIEW_MATRIX * vec4(v_at, 1.)).xyz * .996;
	NORMAL = vec3(0., 0., 1.);
}

void fragment() {
	float open = 1.;
	for (int i = 0; i < SPOTS; i++) {
		vec3 to = spots[i].xyz - v_at;
		float r = spots[i].w, up = max(to.y, r * .7), far = sqrt(to.x * to.x + to.z * to.z + up * up);
		open *= 1. - min(.85, r * r * up / (far * far * far));
	}
	vec2 rim = abs(UV * 2. - 1.);
	ALBEDO = vec3(0.);
	ALPHA = (1. - open) * strength * smoothstep(1., .7, max(rim.x, rim.y));
}
