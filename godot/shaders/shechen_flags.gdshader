shader_type spatial;
#include "res://shaders/city_weather.gdshaderinc"
uniform sampler2D limestone : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec3 threshold;
uniform vec3 forward;
varying vec3 world;
varying vec3 room;

void vertex(){
    world = (MODEL_MATRIX * vec4(VERTEX,1.)).xyz;
    vec3 p = world - threshold;
    room = vec3(dot(p.xz,vec2(forward.z,-forward.x)), p.y, dot(p,forward));
}

void fragment(){
    vec3 n = (INV_VIEW_MATRIX * vec4(NORMAL,0.)).xyz;
    bool horizontal = n.y > .7;
    bool hall = abs(room.x)<13.55 && room.z < .56 && room.y>3.32;
    vec2 uv = horizontal ? room.xz : vec2(room.x+room.z,room.y);
    vec2 grid = uv / (hall ? vec2(.65,.65) : vec2(.94,.63));
    if(!hall) grid.x += .5 * mod(floor(grid.y),2.);
    vec2 gap = .5-abs(fract(grid)-.5);
    float aa = clamp(length(fwidth(grid)),.001,.16);
    float edge = 1.-smoothstep(.002,.009+aa,min(gap.x,gap.y));
    float variegation = fract(sin(dot(floor(grid),vec2(36.81,99.65)))*637.31);
    vec3 cut = textureGrad(limestone,uv*.37+variegation,dFdx(uv)*.37,dFdy(uv)*.37).rgb;
    float vein = dot(cut,vec3(.25,.55,.2))-.24;
    float height = vein*.002 - .0035*edge;
    vec3 base = hall ? vec3(.44,.225,.092) : vec3(.58,.49,.386);
    base *= 1.+(variegation-.5)*.2+vein*.84;
    float wet = hall ? 0. : Wetness * city_exposure(world);
    ALBEDO = base * (1.-edge*.45) * (1.-.31*wet);
    ROUGHNESS = mix(hall?.39:.78,.23,wet)+.07*edge;
    vec3 a = dFdx(VERTEX), b = dFdy(VERTEX);
    vec3 x = cross(b,NORMAL), y = cross(NORMAL,a);
    float det = dot(a,x);
    NORMAL = normalize(NORMAL - sign(det)*(dFdx(height)*x+dFdy(height)*y)/max(abs(det),.000001));
    if(horizontal && wet > .01){
        vec2 water = city_ripples(world.xz);
        NORMAL = normalize(NORMAL + mat3(VIEW_MATRIX)*vec3(water.x,0.,water.y)*wet);
    }
}
