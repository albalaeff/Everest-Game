// Linear scans shared from climbers/cloth/LICENSE.md. In layer order,
// ripstop nylon, denim, coarse linen and leather. Return slopes and relative
// lightness about zero. Derivatives belong to the pattern, not its layer.
uniform sampler2DArray fabric_scan : filter_linear_mipmap_anisotropic, repeat_enable;
const vec4 FABRIC_WIDTHS = vec4(.264, .254, .271, .400);
const vec4 FABRIC_GAINS = vec4(2.513, 3.002, 6.626, 2.728);

vec3 fabric_detail(vec2 metres, int layer, vec2 dx, vec2 dy) {
    float scale = 1. / FABRIC_WIDTHS[layer];
    vec3 raw = textureGrad(fabric_scan, vec3(metres * scale, float(layer)), dx * scale, dy * scale).rgb;
    return vec3((raw.rg * 2. - 1.) / FABRIC_GAINS[layer], raw.b * 2. - 1.);
}

vec3 scanned_fabric(vec2 metres, int layer) {
    return fabric_detail(metres, layer, dFdx(metres), dFdy(metres));
}
