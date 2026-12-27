shader_type spatial;
render_mode diffuse_burley, cull_back;

// The root and four successively finer layers of hair use the same skin.
// Work in the moving part's own coordinates so the grain follows the pose.
varying vec3 fibres;
varying vec3 pigment;
varying flat float layer;

void vertex() {
    layer = INSTANCE_CUSTOM.x;
    float length_m = INSTANCE_CUSTOM.y;
    vec3 flow = mix(vec3(0., -1., .18), vec3(0., -.65, 1.), INSTANCE_CUSTOM.z);
    vec3 nap = flow - NORMAL * dot(flow, NORMAL);
    vec3 p = mix(VERTEX, VERTEX.xzy, INSTANCE_CUSTOM.z);
    p.x += .0016 * sin(181. * p.y + 86. * p.z);
    p.z += .0013 * sin(227. * p.y + 59. * p.x);
    fibres = p * vec3(850., 172., 850.);
    VERTEX += (NORMAL * .45 + nap * (.4 + .7 * layer)) * (length_m * layer);
    float up = (MODEL_NORMAL_MATRIX * NORMAL).y;
    pigment = pow(COLOR.rgb, vec3(2.2)) * mix(.51, 1., smoothstep(-1., .55, up));
    NORMAL = normalize(NORMAL + (.28 * layer) * nap);
}

float grain(vec3 p) {
    p = fract(p * .1031);
    p += dot(p, p.zyx + 31.32);
    return fract((p.x + p.y) * p.z);
}

void fragment() {
    // Thin, then retire the individual hairs as they become subpixel.
    float footprint = min(length(dFdx(fibres)), length(dFdy(fibres)));
    float detail = 1. - smoothstep(.65, 3.2, footprint);
    float lock_tone = grain(floor(fibres * .42));
    float tip = grain(floor(fibres));
    if (layer > .0 && tip > detail * (1. - layer) * (.72 + .28 * lock_tone)) {
        discard;
    }
    float shade = mix(.94, .79 + .42 * layer + .23 * (lock_tone - .5) + .31 * (.5 - tip), detail);
    ALBEDO = pigment * shade;
    ROUGHNESS = .84;
    SPECULAR = .16;
    RIM = .045;
    RIM_TINT = .9;
}
