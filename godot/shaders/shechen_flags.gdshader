shader_type spatial;
#include "res://shaders/city_weather.gdshaderinc"
#include "res://shaders/interior_surface.gdshaderinc"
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

// Fixed furniture and post positions in the same frame as Hall and Gate.
// Integrate their near-field shadow into the paving even on the mobile renderer.
float footprint(vec2 point,vec2 extents){
    return length(max(abs(point)-extents,vec2(0.)));
}

float contact(vec2 p,bool hall){
    p.x = abs(p.x);
    float d = 10.;
    float soft = 1.;
    if (hall) {
        float rows = min(min(abs(p.x-2.72),abs(p.x-4.54)),min(abs(p.x-8.32),abs(p.x-11.54)));
        d = footprint(vec2(rows,p.y+9.56),vec2(.47,3.48));
        d = min(d,footprint(vec2(min(abs(p.x-2.03),abs(p.x-5.23)),p.y+9.56),vec2(.218,3.46)));
        float posts = clamp(round(-p.y*.2),1.,4.);
        d = min(d,footprint(vec2(p.x-7.,p.y+5.*posts),vec2(.38)));
        d = min(d,footprint(p-vec2(2.45,-5.),vec2(.38)));
        d = min(d,footprint(p-vec2(4.26,-16.57),vec2(2.57,.52)));
        d = min(d,footprint(p-vec2(0.,-16.08),vec2(1.24,1.)));
        d = min(d,min(13.-p.x,22.+p.y));
        if (p.x>1.6) d = min(d,abs(p.y));
        soft = .72+.28*smoothstep(0.,2.42,min(13.-p.x,22.+p.y));
    } else {
        if(room.y>3.32) {
            d = footprint(vec2(min(abs(p.x-1.7),abs(p.x-5.1)),p.y-4.3),vec2(.30));
            if (p.x>1.6) d = min(d,abs(p.y-.55));
        } else if (p.y < 35.5 && p.y>0.) {
            d = min(20.-p.x,length(max(vec2(1.82-p.x,35.5-p.y),vec2(0.))));
            d = min(d,footprint(p-vec2(17.39,18.1),vec2(1.78,14.1)));
            d = min(d,footprint(p-vec2(0.,2.52),vec2(13.55,2.52)));
            if (p.y>=8.) d=min(d,footprint(p-vec2(0.,6.53),vec2(7.5,1.48)));
        } else if (p.y >= 35.5 && p.y < 44.1) {
            d = min(abs(1.82-p.x),footprint(vec2(abs(p.x-2.1),p.y-43.58),vec2(.31)));
            soft = .72 + .28*smoothstep(.8,3.6,abs(p.y-39.));
        } else if (p.y>49.7) d=footprint(p-vec2(4.01,55.76),vec2(1.8,5.9));
    }
    float far_field=.82+.18*smoothstep(0.,.75,d);
    return soft*far_field*(.54+.46*smoothstep(0.,.151,d));
}

void fragment(){
    vec3 n = (INV_VIEW_MATRIX * vec4(NORMAL,0.)).xyz;
    bool horizontal = n.y > .7;
    bool hall = abs(room.x)<13.55 && room.z < .56 && room.y>3.32;
    vec2 uv = horizontal ? room.xz : vec2(room.x+room.z,room.y);
    // Lacquered boards in the assembly room. Stagger cut ends, keeping the
    // fibre continuous along a board and breaking it at the trimmed edge.
    vec2 grid = uv / (hall ? vec2(.218,2.63) : vec2(.94,.63));
    if(hall) grid.y += fract(floor(grid.x)*.381966);
    else grid.x += .5 * mod(floor(grid.y),2.);
    vec2 gap = .5-abs(fract(grid)-.5);
    float aa = clamp(length(fwidth(grid)),.001,.16);
    float edge = 1.-smoothstep(.002,.009+aa,min(gap.x,gap.y));
    float variegation = fract(sin(dot(floor(grid),vec2(36.81,99.65)))*637.31);
    vec3 cut = textureGrad(limestone,uv*.37+variegation,dFdx(uv)*.37,dFdy(uv)*.37).rgb;
    float vein = dot(cut,vec3(.25,.55,.2))-.24;
    float height = vein*.002 - .0035*edge;
    vec3 base = vec3(.58,.49,.386) * (1.+(variegation-.5)*.2+vein*.84);
    if(hall){
        float grain = interior_timber(uv);
        float growth = textureGrad(limestone,uv*vec2(2.31,.081)+variegation,
            dFdx(uv)*vec2(2.31,.081),dFdy(uv)*vec2(2.31,.081)).g-.21;
        base = vec3(.265,.109,.048)*(1.+.24*(variegation-.5)+1.17*growth+.72*grain);
        // The finite footprint of a seam fades along oblique sightlines.
        edge *= 1.-.88*smoothstep(.02,.145,aa);
        height=.00034*growth+.00021*grain-.00084*edge;
    }
    // Hold the rain film under open sky. Suppress standing water towards each
    // slotted drain, matching ShechenPlan.Retention for footfalls and drops.
    vec2 drain = vec2(abs(abs(room.x)-14.9),max(0.,abs(room.z-20.)-14.5));
    float retained = smoothstep(.16,1.4,length(drain));
    bool sheltered = hall || (room.z > 34.94 && room.z < 43.05) ||
        (room.z < 5.35 && abs(room.x) < 7.04 && room.z > .48 && room.y>3.32);
    float wet = sheltered ? 0. : Wetness * city_exposure(world);
    float sheet = wet*city_weather.y*(1.-retained);
    float runnel = .5+.5*sin(62.*drain.x + TIME*7. + .35*sin(4.7*room.z+TIME));
    float shade = horizontal ? contact(room.xz,hall) : .91;
    ALBEDO = base * (1.-edge*.45) * (1.-.31*wet) * shade;
    AO = shade;
    ROUGHNESS = mix(hall ? .34+.12*variegation : .78,.23,wet)+.07*edge+.14*sheet;
    SPECULAR = hall ? .36 : .50;
    height += sheet*runnel*.00032;
    vec3 a = dFdx(VERTEX), b = dFdy(VERTEX);
    vec3 x = cross(b,NORMAL), y = cross(NORMAL,a);
    float det = dot(a,x);
    NORMAL = normalize(NORMAL - sign(det)*(dFdx(height)*x+dFdy(height)*y)/max(abs(det),.000001));
    if(horizontal && wet > .01){
        vec2 water = city_ripples(world.xz) * mix(.21,1.,retained);
        NORMAL = normalize(NORMAL + mat3(VIEW_MATRIX)*vec3(water.x,0.,water.y)*wet);
    }
}
