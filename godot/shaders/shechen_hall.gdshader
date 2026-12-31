shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://shaders/interior_surface.gdshaderinc"

uniform sampler2D grain : repeat_enable, filter_linear_mipmap_anisotropic;
varying flat float skin;
varying vec3 metres;
varying vec3 axis;
varying float level;
uniform float base_height;

void vertex() {
    level = (MODEL_MATRIX*vec4(VERTEX,1.)).y-base_height;
    skin = round(COLOR.a * 15.);
    // Keep the pigment pattern upright after the building's site rotation.
    metres = VERTEX * vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
    axis = abs(NORMAL);
}

void fragment() {
    vec2 plane = axis.y > .71 ? metres.xz : vec2(axis.x > axis.z ? metres.z : metres.x, metres.y);
    vec3 pigment = pow(COLOR.rgb, vec3(2.2));
    float speck = texture(grain, plane * 1.78).r - .5;
    float rough = .51;
    float metal = 0.;
    float height = 0.;
    vec2 slope = vec2(0.);
    if (skin == 1.) {
        metal = .7;
        rough = .275 + .115 * speck;
        pigment *= 1. + .09 * speck;
        height = speck * .00019;
    } else if (skin == 2. || skin == 3. || skin == 5.) {
        vec3 yarn = scanned_fabric(plane, skin == 3. ? 2 : 0);
        pigment *= 1. + .56 * yarn.z + .08 * speck;
        slope = yarn.xy * .78;
        rough = skin == 3. ? .9 : .51;
        if (skin == 5.) {
            // Paired gold threads, eight petal rosettes and a central seed.
            vec2 q = plane / .113;
            float blur = max(length(fwidth(q)),.003);
            vec2 d = fract(q + .5) - .5;
            float r = length(d);
            float petal = .24 + .126 * cos(8. * atan(d.y, d.x+.00001));
            float thread = min(abs(r - petal), min(abs(r - .064), abs(abs(d.x)+abs(d.y)-.49)));
            float filigree = mix(1. - smoothstep(.012,.02 + .4*blur,thread),.14,smoothstep(.05,.29,blur));
            pigment = mix(pigment,vec3(.91,.485,.102),.78*filigree);
            metal = .35 * filigree;
            height = .00031 * filigree;
        }
    } else if (skin == 4.) {
        rough = .77;
        pigment *= .94 + .17 * speck + .13 * texture(grain, plane * .076).b;
        height = .00087 * speck;
    } else if (skin == 6.) {
        EMISSION = pigment * 3.2;
    } else {
        vec2 cut = skin == 7. ? plane.yx : plane;
        float grain_line = interior_timber(cut);
        float wood = texture(grain, cut * vec2(.54,.018)).g - .5;
        float coat = skin == 7. ? 1. : .36;
        pigment *= 1. + (grain_line + .35 * wood) * coat + .047 * speck;
        rough = .48 + coat * (.14 * wood - .27 * grain_line);
        height = coat * (.00028 * wood + .0006 * grain_line);
    }
    NORMAL = interior_normal(NORMAL, VERTEX, plane, slope, height);
    // Small undercuts along panel edges, floor bounce along the feet
    // of the posts, and less reflected light above the clerestory.
    float under = .65+.35*smoothstep(.0,.54,level);
    float ceiling = 1.-.23*smoothstep(4.05,4.88,level)+.12*smoothstep(5.6,6.4,level);
    float facing = (INV_VIEW_MATRIX*vec4(NORMAL,0.)).y;
    float contact = under*ceiling*(.76+.24*smoothstep(-1.,.23,facing));
    AO = contact;
    ALBEDO = pigment * (.74+.26*contact);
    ROUGHNESS = rough;
    METALLIC = metal;
}
