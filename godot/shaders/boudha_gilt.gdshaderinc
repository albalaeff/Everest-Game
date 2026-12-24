// Fire-gilt copper (tools/boudha/paint.py). COLOR is a tint and how open to the sky the piece is, UV a place in the
// gilt atlas. UV2.x is 1 on the drum of a prayer wheel, which turns.
#include "boudha_turn.gdshaderinc"
uniform sampler2D gilt : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform float rain = 0.0;
varying vec3 local;
varying vec3 facing;
varying vec3 world;

void vertex() {
    if (UV2.x > .5) {
        // Every other wheel in a row carries the Tibetan letters.
        UV.x += .5 * step(.5, INSTANCE_CUSTOM.w);
        mat3 turn = about(wheel_angle(INSTANCE_CUSTOM));
        VERTEX = turn * VERTEX;
        NORMAL = turn * NORMAL;
    }
    local = VERTEX;
    facing = NORMAL;
    world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
}

void fragment() {
    vec3 r = texture(relief, UV).rgb;
#ifdef OPENWORK
    if (r.b < .065) discard;
#endif
    vec3 up = normalize(facing);
    vec3 along = abs(up.y) > .98 ? vec3(1., 0., 0.) : normalize(cross(vec3(0., 1., 0.), up));
    vec3 rise = cross(up, along);
    vec2 slope = (r.rg - .5) * 2.;
    vec3 wall = normalize(up + along * slope.x * .9 + rise * slope.y * .9);
    if (!FRONT_FACING) wall = -wall;
    NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(wall, 0.)).xyz);
    vec3 paint = texture(gilt, UV).rgb;
    float dirt = 1. - smoothstep(.05, .42, paint.r);
    float cloud = texture(grain, world.xz * .0052 + world.y * .0061).g;
    // What gold gives back: lighter than it is painted, for a metal is seen only by what it reflects.
    vec3 metal = pow(paint, vec3(.80)) * vec3(1.12, .92, .74) * COLOR.rgb * COLOR.rgb;
    ALBEDO = metal * mix(.90, 1.06, cloud);
    METALLIC = mix(.94, .35, dirt);
    ROUGHNESS = clamp(mix(.30, .74, dirt) + .16 * (cloud - .5) - .10 * rain, .16, 1.);
    AO = mix(.30, 1., COLOR.a) * mix(.45, 1., r.b);
    AO_LIGHT_AFFECT = .35;
    SPECULAR = .5;
}
