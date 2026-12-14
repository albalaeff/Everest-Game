// The hole a snow bridge left (#315), at the snow's top: it marks where the snow is gone, in the
// stencil, where nothing nearer stands in front of it, so the crevasse under it (hazard_pit.gdshader)
// is drawn there and only there. It draws nothing of its own. In the transparent pass, after all the
// solid things, so a boot or a body over the hole keeps it out.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
stencil_mode write, compare_always, 6;

void fragment() {
	ALBEDO = vec3(0.0);
	ALPHA = 0.0;
}
