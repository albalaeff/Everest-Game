// Fire-gilt copper (tools/boudha/paint.py). COLOR is a tint and how open to the sky the piece is, UV a place in the
// gilt atlas. UV2.x is 1 on the drum of a prayer wheel, which turns, UV2.y how far the weather has taken the shine off.
#include "boudha_turn.gdshaderinc"
#include "square_light.gdshaderinc"
#include "res://shaders/city_weather.gdshaderinc"
uniform sampler2D gilt : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D relief : repeat_enable, filter_linear_mipmap;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform float rain = 0.0;
varying vec3 local;
varying vec3 facing;
varying vec3 world;
varying float satin;
// Many of one kind are drawn as copies, and past vertex() MODEL_MATRIX no longer says how each is turned.
varying flat mat3 turned;

float hash(vec2 p) {
    vec3 h = fract(p.xyx * vec3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return fract((h.x + h.y) * h.z);
}

void vertex() {
    satin = UV2.y;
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
    turned = mat3(MODEL_MATRIX);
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
    wall = normalize(turned * wall);
    NORMAL = (VIEW_MATRIX * vec4(wall, 0.)).xyz;
    vec3 paint = texture(gilt, UV).rgb;
    float dirt = 1. - smoothstep(.05, .42, paint.r);
    float cloud = texture(grain, world.xz * .0052 + world.y * .0061).g;
    // What gold gives back: lighter than it is painted, for a metal is seen only by what it reflects.
    vec3 metal = pow(paint, vec3(.80)) * vec3(1.12, .92, .74) * COLOR.rgb * COLOR.rgb;
    float sheen = mix(.30, .43, satin) + .16 * (cloud - .5);
    if (satin > .5 && UV.y < .25) {
        // The sheets on the spire: each was gilt on another day, and takes the light in its own way.
        float row = floor(UV.y * 8.), at = UV.x * 8. + .37 * row;
        float own = mix(.5, hash(vec2(floor(at), row + floor(world.y * 1.71))), 1. - smoothstep(.35, .9, fwidth(at)));
        metal *= mix(.80, 1.16, own);
        sheen += .22 * (own - .5);
    }
    ALBEDO = metal * mix(.90, 1.06, cloud);
    METALLIC = mix(mix(.94, .74, satin), .35, dirt);
    float damp = Wetness * smoothstep(.36, .95, COLOR.a) * smoothstep(-.5, .4, wall.y);
    if (damp > 0. && length(VERTEX) < 32.) damp *= city_exposure(world);
    ROUGHNESS = clamp(mix(sheen, .74, dirt) - .065 * damp, .16, 1.);
    AO = mix(.30, 1., COLOR.a) * mix(.45, 1., r.b);
    AO_LIGHT_AFFECT = .35;
    SPECULAR = .5;
    EMISSION = thrown_back(ALBEDO, METALLIC, wall, normalize(world - CAMERA_POSITION_WORLD)) * AO;
}
