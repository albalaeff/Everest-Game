shader_type spatial;
render_mode world_vertex_coords, cull_disabled, diffuse_lambert_wrap, specular_disabled;

// Prayer flags and the lines they hang on. A flag swings from its top edge with the gusts that come across the square;
// UV.y is how far down it a point is. COLOR is the dye, its alpha the flag's age. INSTANCE_CUSTOM: the line's phase,
// the print, 1 for the long flags on the poles, the place along the line. A rope has 100 + phase in UV2.x, its place in UV2.y.
uniform sampler2D print : filter_linear_mipmap_anisotropic, repeat_disable;
uniform float seconds = 0.0;
uniform float rain = 0.0;
varying vec4 dye;
varying float cell;
varying float cloth;

float gust(vec3 p) {
    float t = seconds * .9 - dot(p.xz, vec2(.082, .038));
    return .5 + .28 * sin(t) + .16 * sin(t * 2.7 + 1.1) + .10 * sin(t * .31);
}

void vertex() {
    bool rope = UV2.x > 50.;
    float phase = rope ? UV2.x - 100. : INSTANCE_CUSTOM.x;
    float place = rope ? UV2.y : INSTANCE_CUSTOM.w;
    bool pole = !rope && INSTANCE_CUSTOM.z > .5;
    dye = COLOR;
    cell = INSTANCE_CUSTOM.y;
    cloth = rope ? 0. : 1.;
    vec3 wind = vec3(.908, 0., .419);
    float blow = gust(VERTEX) * (1. - .45 * rain);
    // The line itself sways as a whole; its ends are tied.
    if (!pole) {
        float sway = 4. * place * (1. - place) * (.16 * sin(seconds * .83 + phase) + .22 * (blow - .5));
        VERTEX += wind * sway + vec3(0., .06 * abs(sway), 0.);
    }
    if (!rope) {
        vec3 x = normalize(MODEL_MATRIX[0].xyz), y = MODEL_MATRIX[1].xyz, z = normalize(MODEL_MATRIX[2].xyz);
        float size = length(y);
        y /= size;
        float down = UV.y * .44 * size;
        vec3 top = VERTEX + y * down;
        float across = dot(wind, z), along = dot(wind, x);
        float own = fract(phase * 3.7 + dot(floor(MODEL_MATRIX[3].xyz * 7.), vec3(.137, .271, .713))) * 6.2832;
        float swing, ripple;
        if (pole) {
            swing = .10 * sin(seconds * 1.7 + top.y * .4) * UV.y;
            ripple = .10 * UV.y;
        } else {
            // Across the wind a flag lifts off its line, along it it only shivers and folds.
            swing = across * (.25 + 1.15 * blow) + .10 * sin(seconds * 2.3 + own);
            ripple = .012 + .035 * blow;
        }
        float beat = seconds * (6.5 + 2. * sin(own)) + own;
        float bend = swing * (.55 + .45 * UV.y);
        vec3 hang = -y * cos(bend) + z * sin(bend);
        vec3 off = z * cos(bend) + y * sin(bend);
        float wave = sin(UV.y * 5.2 - beat + UV.x * 1.9) * UV.y + .5 * sin(UV.x * 7. + beat * .7) * UV.y;
        VERTEX = top + hang * down + off * wave * ripple + x * along * blow * .12 * UV.y * UV.y;
        float lean = cos(UV.y * 5.2 - beat + UV.x * 1.9) * 5.2 * ripple * UV.y / (.44 * size);
        NORMAL = normalize(off - hang * lean);
    }
}

void fragment() {
    vec3 colour = pow(dye.rgb, vec3(2.2));
    if (cloth > .5) {
        // Years of sun: paler, greyer, the hem frayed.
        float age = dye.a;
        float grey = dot(colour, vec3(.3, .55, .15));
        colour = mix(colour, vec3(grey) * 1.15 + .10, age * .52);
        float ink = texture(print, vec2(cell - .125 + UV.x * .25, UV.y)).r;
        colour = mix(colour, colour * .22 + vec3(.006, .005, .004), ink * (.85 - .45 * age));
        float hem = step(.985, UV.y + .02 * sin(UV.x * 60. + cell * 40.) * age);
        colour *= 1. - .25 * hem;
        BACKLIGHT = colour * .55;
    }
    ALBEDO = colour * mix(1., .7, rain);
    ROUGHNESS = .95;
}
