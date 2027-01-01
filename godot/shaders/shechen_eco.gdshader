shader_type spatial;
#include "res://shaders/city_weather.gdshaderinc"

uniform sampler2D artwork : source_color, repeat_disable, filter_linear_mipmap_anisotropic;
uniform sampler2D plaster : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 world;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
}

void fragment() {
    vec3 paint = texture(artwork, UV).rgb;
    vec2 p = UV * vec2(10.2, 1.7);
    vec3 lime = texture(plaster, p / 3.95).rgb;
    float grit = texture(grain, p*2.2).r;
    float drip = texture(grain, p*vec2(.08,.006)).g;
    float worn = smoothstep(.68,.86, grit*.43+lime.g*.47+drip*.22+.12*UV.y);
    float rain = max(Wetness, city_weather.x*.43) * city_exposure(world);
    vec3 colour = mix(paint,vec3(.65,.45,.31),worn*.7);
    ALBEDO = colour * (.61 + .78*lime + .15*grit) * (1.-.18*rain);
    ROUGHNESS = clamp(.9-.26*rain+.12*(grit-.5),.56,.97);
    float h = lime.g*.006 + grit*.0004;
    vec3 a = dFdx(VERTEX), b = dFdy(VERTEX);
    vec3 r = cross(b,NORMAL), s = cross(NORMAL,a);
    float det = dot(a,r);
    NORMAL = normalize(NORMAL-sign(det)*(dFdx(h)*r+dFdy(h)*s)/max(abs(det),.000001));
}
