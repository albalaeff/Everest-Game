shader_type spatial;
render_mode diffuse_burley;
uniform sampler2D gravel : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D cliff : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D normal_map : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D noise_tex : repeat_enable, filter_linear_mipmap;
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
    float built = smoothstep(.19,.81, COLOR.a + .25 * (mottling.g-.5));
    float wet = 1.0 - smoothstep(.0, 21., UV.x + (mottling.g-.5)*8.);
    float shade = smoothstep(.04, .74, COLOR.r + .25 * (mottling.r-.5));
    float stone = max(COLOR.b, 1.-smoothstep(.68,.89,up));
    vec3 grass = mix(vec3(.29,.215,.085),vec3(.113,.148,.046),warp.g * .6 + .4 * mottling.r);
    grass = mix(grass,vec3(.076,.124,.048), wet);
    grass = mix(grass,vec3(.031,.066,.032),shade);
    vec3 ground = mix(grass,vec3(.30,.241,.16),built);
    vec3 rubble = texture(gravel, p / 3.65).rgb;
    vec3 rock = texture(cliff, p / 9.3 + world.yy*.064).rgb;
    ground = mix(ground, rock*1.35, smoothstep(.17,.8,stone));
    float field = floor(UV.y + .14);
    float furrows = 1. - smoothstep(.0, .34, abs(fract(UV.y * 59.)-.5));
    float grain = fract(sin(field * 113.31) * 389.234);
    vec3 paddy = mix(vec3(.18,.15,.043), vec3(.43,.29,.097),grain);
    paddy *= .90 + .22 * furrows * (1.-smoothstep(8.,64.,distance_to_eye));
    paddy *= 1. - .43 * smoothstep(.72,.87,fract(UV.y));
    ground = mix(ground, paddy, COLOR.g);
    float nearby = 1. - smoothstep(25.,130.,distance_to_eye);
    ground *= mix(vec3(1.),.56 + rubble * 2.45, .70*nearby);
    ground *= (.64+.24*warp.r+.30*mottling.g+.18*grit.b);
    ALBEDO = ground;
    ROUGHNESS = .92 - .18 * wet;
    NORMAL_MAP = texture(normal_map, p / 3.65).rgb;
    NORMAL_MAP_DEPTH = .46 * nearby;
}
