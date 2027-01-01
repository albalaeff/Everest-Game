shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
#include "res://shaders/city_weather.gdshaderinc"

uniform sampler2D canvas : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
#include "res://shaders/cloth_scan.gdshaderinc"
uniform float in_cabin = 0.;
uniform bool refitted = false;
// Fold and free edge of each strip, in world XZ. The shadow caster shares
// this material. At the passport desk the visitor wears it at rest.
uniform vec4 hem_l;
uniform vec4 hem_r;
uniform vec4 arm_l;
uniform vec4 arm_r;
uniform vec4 leg_l;
uniform vec4 leg_r;
uniform vec4 flex; // left and right elbow, then left and right knee

varying float height;
varying vec2 tension;

vec2 drape(vec4 strip, float t) {
    return mix(vec2(0.), strip.xy, smoothstep(0., .55, t))
        + (strip.zw - strip.xy) * smoothstep(.55, 1., t);
}

void vertex() {
    // Approach exposes the original position's XY through a second accessor.
    // Bind coordinates agree across UV seams, including the lining and snaps.
    // After skinning a sleeve can be below the waist or beside the face.
    float side = smoothstep(-.115, .115, UV2.x);
    float x = abs(UV2.x);
    height = UV2.y;
    if (refitted) {
        // Convert the fitted hem, shin and cuffs back into the pattern's
        // original metres. The wrist and boot tops stay attached.
        x -= .030 * smoothstep(.16, .27, x) + .028 * smoothstep(.27, .64, x);
        height -= .046 * smoothstep(.10, .94, height) + .034 * smoothstep(1.06, 1.60, height);
    }
    float jacket = 1. - smoothstep(.195, .252, x);
    float waist = smoothstep(.77, .89, height) * jacket;
    float sleeve = smoothstep(.24, .34, x) * (1. - smoothstep(.475, .534, x));
    float shin = smoothstep(.135, .26, height) * (1. - smoothstep(.40, .56, height));
    vec2 lag = waist * drape(mix(hem_r, hem_l, side), (1.21 - height) / .31)
             + sleeve * drape(mix(arm_r, arm_l, side), (x - .24) / .22)
             + shin * drape(mix(leg_r, leg_l, side), (.56 - height) / .30);
    VERTEX += transpose(mat3(MODEL_MATRIX)) * vec3(lag.x, 0., lag.y) * (1. - in_cabin);
    tension = vec2(mix(flex.y, flex.x, side), mix(flex.w, flex.z, side));
}

float grain_at(vec2 uv) {
    // Lift thread and creases from the actual waxed canvas and denim atlas.
    // Compress the highlights so the metal studs keep their rounded tops.
    return sqrt(dot(texture(canvas, uv).rgb, vec3(.3, .58, .12)));
}

float band(float d, float width, float aa) {
    return 1. - smoothstep(width - aa, width + aa, abs(d));
}

// A rolled lip, with a shadow below it. Distance is in atlas texels.
float piping(float d, float aa) {
    return band(d, 1.65, aa) - .68 * band(d - 2.8, 1.3, aa);
}

void fragment() {
    vec3 colour = texture(canvas, UV).rgb;
    vec2 px = UV * 1254.;
    float footprint = max(length(dFdx(px)), length(dFdy(px)));
    float aa = max(.65, footprint * .65);
    float fine = 1. - smoothstep(1., 5., footprint);
    float close = 1. - smoothstep(3., 15., footprint);
    vec2 texel = 1. / vec2(textureSize(canvas, 0));
    vec2 u = vec2(texel.x, 0.);
    vec2 v = vec2(0., texel.y);
    vec2 nap = vec2(grain_at(UV - u) - grain_at(UV + u), grain_at(UV + v) - grain_at(UV - v));
    float middle = step(abs(px.x - 627.), 213.);
    float front = middle * step(614., px.y) * step(px.y, 1078.);
    float sleeve = (1. - middle) * step(545., px.y) * step(px.y, 1083.);
    float denim = (1. - middle) * step(px.y, 544.);
    float boot = 1. - smoothstep(.075, .12, height);
    float leather = max(boot, max(middle * step(1080., px.y), sleeve * smoothstep(1041., 1050., px.y)));
    float thread = close * (1. - leather);
    float rough = mix(.615, .78, denim);
    rough = mix(rough, .53, leather);
    float spec = mix(.36, .24, denim);

    // The yoke, pocket flaps and placket follow the stitches on the pattern.
    float chest = abs(px.x - 626.);
    float pocket = abs(chest - 86.);
    float flap = px.y - 741. + pocket * .41;
    float pocket_width = band(pocket, 45., aa) * front;
    float under = pocket_width * smoothstep(-1., 2., flap) * (1. - smoothstep(2., 10., flap));
    float flap_lip = pocket_width * piping(flap, aa);
    float tape = front * band(px.x - 622., 7.8, aa);
    float yoke = px.y - 459. - abs(px.x - 627.) * .37;
    float back = middle * step(px.y, 543.);
    float edge = flap_lip + back * piping(yoke, aa);
    vec2 slope = nap * mix(1.04, .68, leather) * close;
    slope.y += .22 * edge * close;
    slope.x += front * .15 * close * (piping(607. - px.x, aa) - piping(px.x - 658., aa));
    colour *= 1. + close * (.09 * edge - .27 * under);

    // The low-frequency creases on the original body map still belong to
    // the legs and sleeves. Keep the old shirt front out of the field jacket.
    slope += (texture(relief, UV).rg * 2. - 1.) * (.49 * denim + .26 * sleeve) * fine;

    // Compress folds behind the knee and inside the elbow as each joint flexes.
    // Colours and seams never slide over the moving cloth.
    float fold_x = min(px.x, 1254. - px.x);
    float arm = sleeve * band(px.y - 845., 54., 37.) * tension.x;
    float knee = denim * band(px.y - 282., 38., 27.) * tension.y;
    float bunch = thread * (arm + knee);
    float crease = .38 * px.y + 2.6 * sin(.043 * fold_x) + .6 * sin(.13 * px.y);
    slope.y += bunch * .135 * sin(crease);
    colour *= 1. - .065 * bunch * (1. + cos(crease));

    // Isolate the brass hardware from leather and wax so it catches a small,
    // warm highlight. The zipper pull and the individual teeth have different gloss.
    float button_y = min(min(min(abs(px.y - 662.), abs(px.y - 735.)), min(abs(px.y - 809.), abs(px.y - 885.))),
                         min(abs(px.y - 966.), abs(px.y - 1046.)));
    float button = min(length(vec2(px.x - 643., button_y)), length(vec2(pocket, px.y - 726.)));
    float stud = front * band(button, 6.4, aa) + sleeve * band(length(vec2(fold_x - 120., px.y - 1065.)), 5.8, aa);
    float pull = tape * band(px.y - 670., 18., aa);
    float teeth = tape * smoothstep(689., 695., px.y) * (.54 + .2 * fine * cos(1.31 * px.y));
    float metal = clamp((stud + pull + teeth) * close, 0., 1.);
    // 540 pattern pixels cover about 0.7 m of jacket. Sample in the pattern
    // so the grain bends with the sleeves. The metalwork stays untextured.
    vec2 pattern = px * vec2(.00130, -.00130);
    vec2 dx = dFdx(pattern), dy = dFdy(pattern);
    if (close > 0.) {
        // Same packed slopes and relative lightness as the climbers' cloth.
        int layer = leather > .5 ? 3 : (denim > .5 ? 1 : 2);
        vec3 scan = fabric_detail(pattern, layer, dx, dy);
        float strength = (1. - metal) * close;
        float light = clamp(scan.b, -.55, .55) * strength;
        colour *= 1. + .64 * light;
        slope += scan.xy * (.85 * strength);
        rough -= .16 * light;
    }
    rough = mix(rough, .33, metal);
    METALLIC = .73 * metal;
    colour *= 1. + .38 * metal;

    float damp = Wetness;
    if (damp > 0.) {
        vec3 p = (INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz;
        damp *= mix(city_exposure(p), .24, in_cabin);
        float up = (mat3(INV_VIEW_MATRIX) * NORMAL).y;
        float shoulder = smoothstep(1.07, 1.46, height);
        float cuff = 1. - smoothstep(.13, .45, height);
        damp *= clamp(.22 + .48 * shoulder + .32 * max(0., up) + .45 * cuff, 0., 1.);
    }
    ALBEDO = colour * (1. - damp * mix(.21, .12, smoothstep(.89, 1.06, height)));
    NORMAL_MAP = vec3(.5 + .5 * clamp(slope, vec2(-.65), vec2(.65)), 1.);
    ROUGHNESS = mix(rough, rough * .66, damp);
    SPECULAR = spec + .08 * damp;
}
