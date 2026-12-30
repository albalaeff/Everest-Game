shader_type spatial;
render_mode diffuse_burley, cull_back, depth_draw_never;
#include "res://shaders/shop_goods.gdshaderinc"

// Jars, tumblers and bottles: nearly nothing head on, a bright rim edge on, and the room in it.
varying flat float light;

#include "res://shaders/shop_edge.gdshaderinc"

void vertex() {
    shop_fade = front_fade(MAIN_CAM_INV_VIEW_MATRIX[3].xyz);
    light = INSTANCE_CUSTOM.y;
}

void fragment() {
    if (beyond_front(FRAGCOORD.xy)) discard;
    float edge = pow(1. - abs(dot(NORMAL, VIEW)), 2.6);
    vec3 c = pow(max(COLOR.rgb, vec3(.0005)), vec3(2.2));
    vec3 away = (INV_VIEW_MATRIX * vec4(reflect(-VIEW, NORMAL), 0.)).xyz;
    float s = sin(room_yaw), k = cos(room_yaw);
    away = vec3(k * away.x - s * away.z, away.y, s * away.x + k * away.z);
    vec3 seen = room_seen(away, .04) * light;
    float mirror = mix(.05, .75, edge);
    float body = max(0., -UV2.y);
    ALBEDO = c * .5 * light;
    EMISSION = seen * mirror;
    ROUGHNESS = .06;
    SPECULAR = .5;
    RADIANCE = vec4(0., 0., 0., 1.);
    ALPHA = clamp(body + edge * .34 + max(seen.r, seen.b) * mirror * .6, 0., .97);
}
