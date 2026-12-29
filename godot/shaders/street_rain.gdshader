shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, fog_disabled, shadows_disabled;
#include "city_weather.gdshaderinc"

uniform vec3 travel;
uniform float daylight;
uniform bool cockpit;
uniform mat4 car_inverse;
varying flat float veil;
varying flat float intensity;
varying flat float fall_phase;

void vertex() {
    vec3 eye = MODEL_MATRIX[3].xyz;
    vec4 drop = INSTANCE_CUSTOM;
    // Interleave layers in the draw list so a light shower retains depth.
    bool sheet = drop.w > 10.5;
    bool close_drop = drop.w < 2.5;
    vec3 span = vec3(close_drop ? 10. : (sheet ? 36. : 24.), 10., 1.);
    span.z = span.x;
    vec3 d = mod(drop.xyz*span + travel - eye + .5*span,span) - .5*span;
    d.y += 1.7;
    vec3 at = eye + d;
    float r = length(d.xz);
    float height = sheet ? 3.2 : (close_drop ? .137 : .225);
    float width = sheet ? 1.35 : (close_drop ? .009 : .018);
    float fade = close_drop ? smoothstep(1.15,2.,r)*(1.-smoothstep(3.7,4.95,r)) :
        (sheet ? smoothstep(9.,13.,r)*(1.-smoothstep(15.,17.95,r)) :
        smoothstep(2.8,5.,r)*(1.-smoothstep(9.,11.95,r)));
    if (cockpit && close_drop) fade = 0.;
    fade *= 1. - smoothstep(3.8,4.98,abs(d.y-1.7));
    // Test the full fall against the eaves, including the upwind end.
    // The centre and foot can both clear a roof that the head crosses.
    vec2 drift = city_weather.zw * .0468;
    vec2 lean = drift * (.5*height);
    if (fade > 0. && at.y - .5*height < city_top(at.xz)) fade = 0.;
    if (fade > 0. && at.y - .5*height < city_top(at.xz + lean)) fade = 0.;
    if (fade > 0. && at.y - .5*height < city_top(at.xz - lean)) fade = 0.;
    vec3 local_car = (car_inverse * vec4(at,1.)).xyz;
    if (abs(local_car.x) < .99 && abs(local_car.z) < 2.2 && local_car.y < (local_car.z < -1.24 ? .48 : 1.28)) fade = 0.;
    veil = sheet ? 1. : 0.;
    intensity = fade * (sheet ? .047 : (close_drop ? .32 : .235)) * smoothstep(0.,.11,city_weather.x);
    fall_phase = drop.x*17. + drop.z*13.;
    vec3 rise = vec3(-drift.x,1.,-drift.y);
    vec3 axis = cross(rise, -d);
    axis /= max(length(axis),.001);
    vec3 pos = at + (axis * (UV.x-.5)*width + rise * (.5-UV.y)*height) * step(.0001,intensity);
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(pos,1.);
}

void fragment() {
    vec2 along = abs(2.*UV-1.);
    float a = (1.-smoothstep(.06,1.,along.x)) * (1.-smoothstep(.1,1.,along.y));
    if (veil > .5)
        a *= .61+.24*sin(42.*UV.x + fall_phase)+.15*sin(106.*UV.x-UV.y*2.+fall_phase);
    ALBEDO = mix(vec3(.13,.17,.22),vec3(.68,.79,.87),daylight);
    ALPHA = a * intensity;
}
