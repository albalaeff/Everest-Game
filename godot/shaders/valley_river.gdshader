shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D noise_tex : repeat_enable, filter_linear_mipmap;
varying vec3 world;
uniform float storm;

void vertex() {
    world = VERTEX;
}

void fragment() {
    float depth = mix(-UV.x, 9.5 - abs(UV.x), UV.y);
    float shallow = 1.-smoothstep(.0, 4.2, depth);
    vec2 p = world.xz;
    // Crossfade two advected samples so curved flow never stretches the ripples.
    vec2 speed = UV2 * (.32 - .19 * shallow);
    float a = fract(TIME / 6.);
    float b = fract(a + .5);
    float blend = abs(a * 2. - 1.);
    vec2 first = p - 6. * a * speed;
    vec2 second = p - 6. * b * speed;
    vec2 swell = mix(texture(noise_tex, first * vec2(.006,.003)).rg,
                     texture(noise_tex, second * vec2(.006,.003)).rg, blend) - .5;
    vec2 ripples = mix(texture(noise_tex, first * vec2(.014,.028)).rg,
                       texture(noise_tex, second * vec2(.014,.028)).rg, blend) - .5;
    vec2 slope = (.075 * swell + .058 * ripples) * (1. + storm * .75);
    NORMAL = normalize((VIEW_MATRIX * vec4(slope.x,1.,slope.y,0.)).xyz);
    float glint = pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),4.);
    vec3 silt = mix(vec3(.039,.112,.115),vec3(.133,.161,.108),shallow);
    ALBEDO = silt * (.9 + .2 * swell.r) + vec3(.06,.09,.13) * glint;
    ROUGHNESS = .19 + .11 * shallow + .024*ripples.x;
    SPECULAR = .54;
}
