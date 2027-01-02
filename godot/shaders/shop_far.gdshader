shader_type spatial;
render_mode diffuse_burley, specular_disabled;
#include "res://shaders/shop_sheets.gdshaderinc"

// A block that passes for a shop's good from across the street. COLOR: its mean colour.
// INSTANCE_CUSTOM: which print, the light on its place, one more than its print's family.
uniform sampler2D prints : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D walls : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
varying flat vec3 own;
varying flat float front;

#include "res://shaders/shop_edge.gdshaderinc"

void vertex() {
    shop_fade = front_fade(MAIN_CAM_INV_VIEW_MATRIX[3].xyz);
    own = INSTANCE_CUSTOM.xyz;
    front = step(.5, abs(NORMAL.z));
    if (NORMAL.z < -.5 && int(own.z + .5) == PARCEL_FRONT + 1) {
        own.z += 1.;
    }
    UV = vec2(VERTEX.x * sign(NORMAL.z + .001) + .5, .5 - VERTEX.y);
}

void fragment() {
    if (beyond_front(FRAGCOORD.xy)) discard;
    vec3 c = COLOR.rgb;
    int family = int(own.z + .5) - 1;
    if (family >= 0 && family != PRINT_CLOTH && front > .5) c = print_at(prints, walls, family, int(own.x + .5), UV).rgb;
    ALBEDO = pow(max(c, vec3(.0005)), vec3(2.2)) * own.y;
    AO = own.y;
    ROUGHNESS = .8;
}
