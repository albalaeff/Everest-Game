shader_type spatial;
#include "res://shaders/city_weather.gdshaderinc"

uniform sampler2D plaster : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap_anisotropic;
uniform float base_height;
varying vec3 world;
varying vec2 plane;

void vertex(){
    world = (MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    vec3 direction = normalize(MODEL_MATRIX[0].xyz);
    vec3 depth = normalize(MODEL_MATRIX[2].xyz);
    float run = dot(world, direction);
    float rise = dot(world,depth);
    plane = abs(NORMAL.y)>.7 ? vec2(run,rise) : vec2(abs(NORMAL.x)>.7 ? rise : run,world.y);
}

void fragment(){
    vec3 wash = texture(plaster,plane/3.95).rgb;
    float pores = texture(plaster,plane.yx*1.07).g-.38;
    float grit = texture(grain,plane*2.4).g-.5;
    float y = world.y-base_height;
    float exposed = Wetness*city_exposure(world);
    float foot = 1.-smoothstep(.04,.43+.28*wash.g,y);
    vec3 pigment = pow(COLOR.rgb,vec3(2.2));
    pigment *= clamp(.715+wash*.77+.26*pores+.1*grit,vec3(.68),vec3(1.29));
    ALBEDO = pigment*(1.-.14*foot)*(1.-.075*exposed);
    AO = 1.-.29*foot;
    ROUGHNESS = clamp(.88+.17*pores-.13*exposed,.61,.98);
    float h = wash.g*.0056+pores*.0011+grit*.00038;
    vec3 a = dFdx(VERTEX), b = dFdy(VERTEX);
    vec3 u = cross(b,NORMAL), v = cross(NORMAL,a);
    float det = dot(a,u);
    NORMAL = normalize(NORMAL - sign(det)*(dFdx(h)*u+dFdy(h)*v)/max(abs(det),.000001));
}
