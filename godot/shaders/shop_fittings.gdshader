shader_type spatial;
render_mode diffuse_burley;
#include "res://shaders/shop_signs.gdshaderinc"
#include "res://shaders/interior_surface.gdshaderinc"
uniform sampler2D stone_colour : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_bump : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_rough : hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D lime_scan : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

// Keep colours in the same authored sRGB space as StreetMesh. Material identity and
// dimensions travel per instance so all finishes can share a draw for each shape.
instance uniform float supply = 1.;
varying flat float finish;
varying flat vec2 offset;
varying vec2 panel;
varying float high;

#include "res://shaders/shop_edge.gdshaderinc"

void vertex() {
    shop_fade = front_fade(MAIN_CAM_INV_VIEW_MATRIX[3].xyz);
    vec3 n = abs(NORMAL);
    vec3 m = VERTEX * INSTANCE_CUSTOM.yzw;
    vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    // An offset per fitting, anchored to the instance and independent of the camera.
    offset = fract(MODEL_MATRIX[3].xz * vec2(.671, .393) + MODEL_MATRIX[3].y * vec2(.41, .73));
    high = wp.y;
    panel = n.y > 0.6 ? m.xz : (n.x > n.z ? m.zy : m.xy);
    finish = round(INSTANCE_CUSTOM.x);
    if (finish >= 16.) {
        if (NORMAL.z > .9) UV = lettering_uv(VERTEX, NORMAL, finish - 16.);
        else finish = 1.;
    }
}
float grain(vec2 p) {
    vec3 q = fract(vec3(p.xyx) * vec3(0.1031,0.1030,0.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}
float texture_noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = smoothstep(vec2(0.), vec2(1.), fract(p));
    return mix(mix(grain(i),grain(i+vec2(1,0)),f.x),mix(grain(i+vec2(0,1)),grain(i+vec2(1,1)),f.x),f.y);
}
void fragment() {
    if (beyond_front(FRAGCOORD.xy)) discard;
    vec3 c = pow(max(COLOR.rgb, vec3(0.001)),vec3(2.15));
    float speckle = grain(floor(panel * 340.0));
    float close = 1.0 - smoothstep(0.001,0.012,length(fwidth(panel)));
    float rough = 0.61;
    float metal = 0.;
    vec2 slope = vec2(0.);
    float relief = 0.;
    float wear = 1.0 + (speckle-.5) * .095 * close;
    if (finish >= 16.) {
        c = texture(signs, UV).rgb;
        rough = .5;
    } else if (finish == 1.) {
        vec2 st = panel + offset;
        st.y += .005*sin(14.*st.x+high*4.)+.003*sin(33.*st.x+st.y*7.);
        float grooves = texture_noise(st*vec2(6.,190.));
        float rings = interior_timber(st.yx);
        wear *= .80 + texture_noise(st*vec2(2.,21.))*.31 + close*(grooves-.35)*.32 + rings;
        rough = .44+.25*grooves-.14*rings;
        relief = close*(grooves-.5)*.00025 + .0007*rings;
    } else if (finish == 2. || finish == 5.) {
        metal = finish == 5. ? .76 : .66;
        rough = .27 + .15 * texture_noise(panel * 18.);
    } else if (finish == 3.) {
        vec3 yarn = scanned_fabric(panel + offset, 2);
        wear *= 1. + .63*yarn.z;
        slope = yarn.xy;
        rough = .91 - .07*yarn.z;
    } else if (finish == 4.) {
        rough = .83;
        wear *= .95 + .1*texture_noise(panel*22.);
    } else if (finish == 6.) {
        rough = .91;
    } else if (finish == 7.) {
        rough = .23;
    } else if (finish == 8.) {
        EMISSION = c * 1.75 * supply;
        rough = .36;
    } else if (finish == 9.) {
        // Glazed quarry tiles. Darken under toe kicks and vary the traffic polish.
        vec2 t = panel / .405;
        vec2 seam = abs(fract(t+.5)-.5);
        vec2 span = max(fwidth(t), vec2(.001));
        vec2 joint = (1.-smoothstep(vec2(.002), .014+span*.5, seam)) * min(vec2(1.), .022/span);
        float grout = max(joint.x,joint.y);
        vec4 cut = interior_stone(stone_colour, stone_bump, stone_rough, panel, floor(t)+offset);
        float patch = texture_noise(panel*6.);
        wear *= (.83+.20*grain(floor(t))+.12*patch+.34*cut.z) * (1.-.52*grout);
        wear *= 1.-.12*smoothstep(2.45,3.8,abs(panel.x));
        rough = .33 + .23*patch + .10*cut.w + .25*grout;
        slope = cut.xy*.14*(1.-grout);
        relief = -.0013*grout;
    } else if (finish == 10.) {
        vec3 lime = texture(lime_scan, panel/3.4 + offset).rgb;
        float chalk = clamp(dot(lime,vec3(.3,.59,.11)) - .32, -.28, .38);
        wear *= .79+.19*texture_noise(panel*1.6)+.14*texture_noise(panel*14.)+.72*chalk;
        rough = .90-.16*chalk;
        relief = .003*chalk;
    }
    if (finish == 1. || finish == 3. || finish == 9. || finish == 10.)
        NORMAL = interior_normal(NORMAL, VERTEX, panel, slope, relief);
    ALBEDO = c * wear;
    METALLIC = metal;
    ROUGHNESS = rough;
}
