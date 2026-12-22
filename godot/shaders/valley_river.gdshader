shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D noise_tex : repeat_enable, filter_linear_mipmap;
varying vec3 world;

void vertex() {
    world = VERTEX;
}

void fragment() {
    float depth = mix(-UV.x, 9.5 - abs(UV.x), UV.y);
    float shallow = 1.-smoothstep(.0, 4.2, depth);
    vec2 p = world.xz;
    float t = TIME * .28;
    vec2 swell = texture(noise_tex, (p - vec2(.09,t)) * vec2(.006,.003)).rg - .5;
    vec2 ripples = texture(noise_tex, (p + vec2(.24*t,-t) + swell*.11) * vec2(.014,.028)).rg - .5;
    vec2 slope = .075 * swell + .058 * ripples;
    NORMAL = normalize((VIEW_MATRIX * vec4(slope.x,1.,slope.y,0.)).xyz);
    float glint = pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),4.);
    vec3 silt = mix(vec3(.039,.112,.115),vec3(.133,.161,.108),shallow);
    ALBEDO = silt * (.9 + .2 * swell.r) + vec3(.06,.09,.13) * glint;
    ROUGHNESS = .19 + .11 * shallow + .024*ripples.x;
    SPECULAR = .54;
}
