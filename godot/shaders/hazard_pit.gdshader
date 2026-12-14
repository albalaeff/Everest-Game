// What's seen down a snow bridge's hole (#315): the snow's cut edge, white, then the crevasse's blue
// walls going down into the dark, and the snow that fell in. Drawn only where the hole's top marked
// the stencil (hazard_pit_cap.gdshader), over the snow there whatever its depth, as through the hole;
// only the faces turned to the eye, so of the crevasse's walls the far ones, and nearer things last
// (render priority). The walls' colour is in COLOR (sRGB); the lumps are snow. Lit by the light down
// in a crevasse, the sky's and the snow's spread evenly (Hazards.cs feeds it), fading into the dark
// the deeper it is under the hole's edge.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_back, shadows_disabled;
stencil_mode read, compare_equal, 6;

// The light down the hole, linear.
uniform vec3 light = vec3(1.0);
// 1 for the walls (their colour in COLOR, how far under the hole's edge in UV.x), 0 for the snow
// that fell in (how far under the edge from its height).
uniform float coloured = 1.0;
// How deep the light reaches before it's a third, in metres.
uniform float reach = 1.8;
// How much of the light reaches the crevasse's walls, under the snow left of the bridge.
uniform float shaded = 0.75;
// The height of the hole's edge, for the snow that fell in.
uniform float edge = 0.0;

varying float below;
varying float facing;

void vertex() {
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	below = mix(max(edge - world.y, 0.0), UV.x, coloured);
	facing = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz).y;
}

void fragment() {
	vec3 own = pow(COLOR.rgb, vec3(2.2));
	vec3 snow = vec3(0.86, 0.9, 0.95) * (0.8 + 0.2 * facing);
	vec3 albedo = mix(snow, own * mix(1.0, shaded, COLOR.a), coloured);
	ALBEDO = albedo * light * exp(-below / reach);
	ALPHA = 1.0;
}
