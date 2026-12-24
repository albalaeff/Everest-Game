// Written by tools/paint-shop-goods.mjs: where each family of prints lies in textures/shop_goods.jpg.
const vec4 PRINT_CELL[20] = vec4[](
    vec4(0.00000000, 0.00000000, 0.09375000, 0.12500000), // noodles
    vec4(0.00000000, 0.75000000, 0.12500000, 0.05468750), // biscuit
    vec4(0.00000000, 0.12500000, 0.09375000, 0.12500000), // carton
    vec4(0.00000000, 0.80468750, 0.12500000, 0.04687500), // jar
    vec4(0.00000000, 0.85156250, 0.12500000, 0.04687500), // bottle
    vec4(0.00000000, 0.89843750, 0.06250000, 0.04687500), // medicine
    vec4(0.00000000, 0.37500000, 0.06250000, 0.09375000), // cover
    vec4(0.56250000, 0.25000000, 0.01562500, 0.12500000), // spine
    vec4(0.75000000, 0.00000000, 0.06250000, 0.12500000), // map
    vec4(0.75000000, 0.56250000, 0.06250000, 0.09375000), // screen
    vec4(0.75000000, 0.65625000, 0.06250000, 0.09375000), // handset
    vec4(0.00000000, 0.46875000, 0.09375000, 0.09375000), // cloth
    vec4(0.00000000, 0.94531250, 0.04687500, 0.05468750), // sachet
    vec4(0.37500000, 0.56250000, 0.09375000, 0.09375000), // dial
    vec4(0.00000000, 0.65625000, 0.09375000, 0.09375000), // gear
    vec4(0.00000000, 0.56250000, 0.09375000, 0.09375000), // sack
    vec4(0.37500000, 0.94531250, 0.07812500, 0.05468750), // soap
    vec4(0.93750000, 0.46875000, 0.03125000, 0.02343750), // price
    vec4(0.00000000, 0.25000000, 0.09375000, 0.12500000), // coffee
    vec4(0.75000000, 0.12500000, 0.06250000, 0.12500000) // tin
);
const ivec2 PRINT_COUNT[20] = ivec2[](
    ivec2(8, 8), ivec2(8, 8), ivec2(8, 8), ivec2(8, 8), ivec2(8, 8), ivec2(16, 16), ivec2(16, 16), ivec2(28, 28), ivec2(4, 4), ivec2(4, 4), ivec2(4, 4), ivec2(10, 10), ivec2(8, 8), ivec2(4, 4), ivec2(8, 8), ivec2(4, 4), ivec2(8, 8), ivec2(2, 8), ivec2(6, 6), ivec2(4, 4)
);
const int PRINT_CLOTH = 11;

vec4 print_at(sampler2D prints, int family, int number, vec2 uv) {
    vec4 cell = PRINT_CELL[family];
    ivec2 many = PRINT_COUNT[family];
    number = number % many.y;
    // Cloth repeats. Everything else ends at its edge.
    vec2 at = family == PRINT_CLOTH ? .012 + .976 * fract(uv) : clamp(uv, .004, .996);
    vec2 corner = cell.xy + cell.zw * vec2(float(number % many.x), float(number / many.x));
    vec2 dx = dFdx(uv) * cell.zw, dy = dFdy(uv) * cell.zw;
    // Stop before a coarse level mixes the neighbours in.
    float most = min(cell.z, cell.w) * .12;
    dx *= min(1., most / max(length(dx), 1e-7));
    dy *= min(1., most / max(length(dy), 1e-7));
    return textureGrad(prints, corner + at * cell.zw, dx, dy);
}
