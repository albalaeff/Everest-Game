shader_type spatial;

// Fixed to the four eyelets. The hem bows under the tension of the fabric.
// Paper lifts only at its bottom edge. Both stay on the aisle side of the timber.
uniform sampler2D sheet : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec2 tile;
uniform bool linen;
uniform bool paper;
uniform bool enamel;

void vertex() {
    if (linen) {
        float span = 4.0 * UV.x * (1.0 - UV.x);
        float fold = sin(UV.x * 37.0 + 1.2 * UV.y);
        VERTEX.y -= .012 * span;
        VERTEX.z += span * (.009 + .007 * fold);
        NORMAL.x -= .098 * cos(UV.x * 37.0 + 1.2 * UV.y) * span;
        NORMAL = normalize(NORMAL);
    }
    if (paper) {
        float curl = smoothstep(.66, 1., UV.y);
        VERTEX.z += .003 * curl * curl * (.55 + .45 * sin(21.0 * UV.x));
    }
}

void fragment() {
    vec2 cell = vec2(1024., 256.);
    vec2 at = (tile * cell + 16. + UV * (cell - 32.)) / vec2(4096., 2048.);
    vec3 ink = texture(sheet, at).rgb;
    if (linen || paper) {
        // Fade the weave and paper tooth before they get smaller than a pixel.
        vec2 threads = UV * (linen ? vec2(592., 86.) : vec2(274., 42.));
        float detail = 1. - smoothstep(.16, .50, max(fwidth(threads.x), fwidth(threads.y)));
        float weave = sin(threads.x * 6.283) * cos(threads.y * 6.283);
        ink *= 1.0 + detail * (linen ? .13 : .045) * weave;
        if (linen) ink *= .97 + .03 * cos(37. * UV.x + 1.2 * UV.y);
    }
    ALBEDO = ink;
    ROUGHNESS = enamel ? .54 : (linen || paper ? .93 : .64);
    SPECULAR = enamel ? .28 : .22;
}
