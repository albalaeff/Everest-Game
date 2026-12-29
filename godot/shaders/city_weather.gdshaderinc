// Kathmandu only. x rain, y pooled water, zw wind in metres per second.
global uniform float Wetness;
global uniform vec4 city_weather;
global uniform sampler2D city_roof_map : filter_nearest, repeat_disable;
global uniform vec3 city_roof_window;
global uniform vec2 city_rain_eye;

float city_top(vec2 wx_xz) {
    vec2 wx_uv = (wx_xz - city_roof_window.xy) * city_roof_window.z;
    if (city_roof_window.z <= 0. || any(lessThan(wx_uv,vec2(0.))) || any(greaterThanEqual(wx_uv,vec2(1.)))) return -10000.;
    return textureLod(city_roof_map,wx_uv,0.).r;
}

float city_exposure(vec3 world_point) {
    vec2 wx_delta = world_point.xz-city_rain_eye;
    float wx_dist = dot(wx_delta,wx_delta);
    if (wx_dist >= 400.) return 1.;
    float wx_open = smoothstep(-.14, -.015, world_point.y - city_top(world_point.xz));
    return mix(wx_open,1.,smoothstep(289.,400.,wx_dist));
}

// The same low spots drive the close stone normal, shoe impacts and spatial audio.
float city_pool(vec2 wx_p) {
    float wx_a = sin(wx_p.x * 1.69 + sin(wx_p.y * .87)) * cos(wx_p.y * 1.31 - wx_p.x * .54);
    float wx_b = sin(dot(wx_p,vec2(3.5,2.3))) * sin(dot(wx_p,vec2(-2.3,4.1)));
    return smoothstep(.54,.83,.48 + .39*wx_a + .15*wx_b) * smoothstep(.035,.82,city_weather.y);
}

// A drop expands into two damped waves. Keep the envelope inside the cell
// so an adjacent stone never shows a clipped ring.
vec2 city_ring(vec2 wx_p, float wx_t) {
    vec2 wx_cell = floor(wx_p);
    vec3 wx_h = fract(wx_cell.xyx * vec3(.1031,.103,.0973));
    wx_h += dot(wx_h,wx_h.yzx + 33.33);
    vec3 wx_seed = fract((wx_h.xxy+wx_h.yzz)*wx_h.zyx);
    vec2 wx_off = fract(wx_p) - .5 - .24*(wx_seed.xy-.5);
    float wx_r = max(.001,length(wx_off));
    float wx_age = fract(wx_t + wx_seed.z);
    float wx_wave = wx_r - .36*wx_age;
    float wx_band = (1.-smoothstep(.005,.103,abs(wx_wave))) * smoothstep(0.,.15,wx_age) * (1.-wx_age);
    return wx_off * (sin(82.*wx_wave) * (.089 * wx_band/wx_r));
}

vec2 city_ripples(vec2 wx_p) {
    if (city_weather.x <= .001) return vec2(0.);
    vec2 wx_n = city_ring(wx_p*1.51, TIME*1.39);
    if (city_weather.x > .34)
        wx_n += smoothstep(.34,.97,city_weather.x)*city_ring(wx_p*2.83+17.12, TIME*1.95);
    return city_weather.x*wx_n;
}
