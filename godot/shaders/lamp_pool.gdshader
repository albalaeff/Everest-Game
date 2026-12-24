shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// What a pair of dipped headlamps throws on the road. The quad lies on it, in metres from the lamps.
varying vec2 at;
varying flat vec2 lamp; // How far either lamp stands from the middle, and how bright the pair is.

void vertex() {
    at = vec2(VERTEX.x, -VERTEX.z);
    lamp = INSTANCE_CUSTOM.xy;
}

void fragment() {
    float wide = 0.45 + 0.19 * at.y;
    vec2 off = vec2(at.x - lamp.x, at.x + lamp.x) / wide;
    float beams = exp(-off.x * off.x) + exp(-off.y * off.y);
    // Dark under the nose, and cut off so as not to dazzle.
    beams *= smoothstep(-0.3, 1.9, at.y) * (1.0 - smoothstep(5.0, 15.0, at.y)) / (1.0 + 0.10 * at.y);
    beams *= 1.0 - smoothstep(2.6, 3.4, abs(at.x));
    ALBEDO = vec3(1.0, 0.84, 0.60) * 0.06 * beams * lamp.y;
}
