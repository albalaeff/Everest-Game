shader_type spatial;
render_mode diffuse_burley;
#include "field_cover.gdshaderinc"
uniform sampler2D gravel_rough : hint_roughness_r, repeat_enable, filter_linear_mipmap;
uniform sampler2D cliff_rough : hint_roughness_r, repeat_enable, filter_linear_mipmap;
uniform sampler2D gravel : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cliff : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D noise_tex : repeat_enable, filter_linear_mipmap;
uniform float storm;
varying vec3 world;
varying float up;

void vertex() {
    world = VERTEX;
    up = NORMAL.y;
    TANGENT = normalize(cross(NORMAL, vec3(0.,0.,1.)));
    BINORMAL = normalize(cross(TANGENT, NORMAL));
}

void fragment() {
    vec2 p = world.xz;
    float distance_to_eye = length(VERTEX);
    vec3 warp = texture(noise_tex, p / 12800.0).rgb;
    vec3 mottling = texture(noise_tex, (p + warp.xy * 5.) / 1880.).rgb;
    vec3 grit = texture(noise_tex, p * .014).rgb;
    float wet = 1.0 - smoothstep(.0, 21., UV.x + (mottling.g-.5)*8.);
    float shade = smoothstep(.04, .74, COLOR.r + .25 * (mottling.r-.5));
    float stone = max(COLOR.b, 1.-smoothstep(.68,.89,up));
    vec3 grass = mix(vec3(.245,.192,.076),vec3(.062,.12,.026),smoothstep(.19,.79,warp.g * .6 + .4 * mottling.r));
    grass = mix(grass,vec3(.076,.124,.048), wet);
    grass = mix(grass,vec3(.031,.066,.032),shade);
    float span = max(length(dFdx(p)), length(dFdy(p)));
    vec3 ground = field_cover(grass, p, span, wet);
    vec2 loose = (p + 2.3 * warp.xy) / 3.65;
    vec2 bed = p / 9.3 + world.yy*.064;
    vec3 rubble = texture(gravel, loose).rgb;
    vec3 rock = texture(cliff, bed).rgb;
    float bedrock = smoothstep(.17,.8,stone);
    ground = mix(ground, rock*1.35, bedrock);
    float field = floor(UV.y + .14);
    float furrows = 1. - smoothstep(.0, .34, abs(fract(UV.y * 59.)-.5));
    // Irrigated strips alternate with drying stubble. Hedged cross-divisions
    // break long contour lines into smaller fields without repeating a grid.
    float station = (p.x + p.y + warp.r * 18.) / 113. + field * .23;
    float grain = fract(sin(field * 63.53 + floor(station) * 52.17) * 389.234);
    vec3 paddy = mix(vec3(.057,.118,.023), vec3(.41,.285,.081),smoothstep(.17,.95,grain));
    paddy *= .73 + .27 * smoothstep(.0,.015,abs(fract(station)-.5));
    paddy *= .85 + .25 * mottling.g + .13 * warp.g;
    paddy *= .90 + .22 * furrows * (1.-smoothstep(8.,64.,distance_to_eye));
    paddy *= 1. - .43 * smoothstep(.72,.87,fract(UV.y));
    ground = mix(ground, paddy, COLOR.g);
    float nearby = 1. - smoothstep(25.,130.,distance_to_eye);
    ground *= mix(vec3(1.),.56 + rubble * 2.45, (.23 + .47 * bedrock) * nearby);
    // Silt at the waterline, then loose stones and vegetated shoulders.
    // The bank distance comes from the same signed field as the water mesh.
    float edge = UV.x + (mottling.g - .5) * 9. + (grit.r - .5) * 1.8;
    float bar = 1. - smoothstep(4., 12. + 13. * warp.b, edge);
    float aggregate = smoothstep(.055, .23, rubble.r + .11 * (grit.b - .5));
    vec3 stones = mix(vec3(.155,.113,.078), rubble * vec3(1.09,.98,.85), .38 + .62 * aggregate);
    vec3 silt = vec3(.127,.091,.058) * (.8 + .4 * mottling.r);
    ground = mix(ground, mix(silt, stones, smoothstep(-1., 4., edge + aggregate * 3.)), bar);
    ground *= (.51+.34*warp.r+.36*mottling.g+.27*grit.b);
    // Saturation spreads beyond the low water mark in rain. Keep the high
    // stones matte above wet fines and limit reflective film to low slopes.
    float damp = 1. - smoothstep(-.5, 3. + 7. * storm, edge + aggregate * 2.);
    float film = damp * smoothstep(.87,.98,up) * (1. - aggregate);
    ground *= 1. - .32 * damp - .14 * storm;
    ALBEDO = ground;
    float finish = .94 - .12 * wet - .13 * storm - .11 * bar * aggregate;
    vec2 stone_tilt = vec2(0.);
    vec2 ld = dFdx(loose), lt = dFdy(loose);
    vec2 bd = dFdx(bed), bt = dFdy(bed);
    if (nearby > 0.) {
        float fines = textureGrad(gravel_rough, loose, ld, lt).r;
        float outcrop = textureGrad(cliff_rough, bed, bd, bt).r;
        float exposed_gravel = bar * aggregate;
        finish = mix(finish, mix(outcrop, fines, exposed_gravel), .34 * nearby * max(bedrock, exposed_gravel));
        stone_tilt = (textureGrad(normal_map, loose, ld, lt).rg - .5) * vec2(1., -1.);
        stone_tilt *= .12 + .70 * exposed_gravel;
    }
    ROUGHNESS = mix(finish, .29, film);
    NORMAL_MAP = vec3(.5 + stone_tilt, 1.);
    NORMAL_MAP_DEPTH = (1. - .72 * film) * nearby;
}
