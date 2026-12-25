// The compressed valley's ordinary distance fog would swallow the entire high range.
// Attenuate its own light separately, through less air above the basin inversion.
shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

global uniform vec3 sun_direction;
uniform sampler2D ridges : filter_linear_mipmap, repeat_enable;
uniform vec3 sun_light;
uniform vec3 sky_light;
uniform vec3 haze;
uniform float cloud;
uniform float steepness = 1.0; // the peaks' own height over distance, times this, is the city's
varying vec3 world;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    // The advancing cloud bank first veils the foothills and finally swallows
    // the summits. Screen-door fade keeps the mountain in the opaque depth pass.
    float coverage = smoothstep(.47, 1., cloud);
    vec3 n = normalize(cross(dFdx(world), dFdy(world)));
    if (n.y < 0.0) n = -n;
    // Sample along the arcuate front of the range. Vertical flutings on the steep
    // faces and ledges along the strata break up the snowline at different scales.
    float reach = length(world.xz);
    float along = atan(world.x, -world.z) * reach;
    vec2 uv = vec2(along, world.y);
    vec4 patch = texture(ridges, uv * vec2(.00033, .00048));
    vec4 groove = texture(ridges, uv * vec2(.0018, .00031) + patch.aa * .14);
    vec4 band = texture(ridges, uv * vec2(.00028, .0014) + patch.rg * .055);
    float altitude = world.y / reach * steepness;
    float frost = smoothstep(.16, .245, altitude + (patch.g - .5) * .047);
    float shelf = n.y + .22 * (groove.r - .5) + .21 * (band.g - .5);
    float holds = mix(.76, .37, smoothstep(.16, .35, altitude));
    float snow = frost * smoothstep(holds - .09, holds + .09, shelf);
    vec3 stone = vec3(.115, .142, .168) * (.66 + .7 * band.r);
    vec3 ice = vec3(.85, .92, 1.0) * (.83 + .17 * patch.a);
    vec3 colour = mix(stone, ice, snow);
    vec3 across = normalize(vec3(-world.z, 0.0, world.x));
    vec3 face = normalize(n + across * ((groove.g - .5) * .48));
    float light = max(dot(face, sun_direction), 0.0);
    vec3 lit = colour * (sky_light * (.65 + .35 * n.y) + sun_light * light);
    float veil = mix(.76, .36, smoothstep(.12, .36, altitude));
    veil += .12 * smoothstep(8500.0, 12000.0, reach);
    if (coverage > fract(52.982 * fract(dot(FRAGCOORD.xy, vec2(.06711, .00584))))) discard;
    veil = mix(veil, 1., cloud);
    ALBEDO = mix(lit, haze * vec3(1.02, 1.09, 1.14), veil);
}
