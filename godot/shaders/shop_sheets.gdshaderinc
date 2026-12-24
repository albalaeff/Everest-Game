// The two sheets of prints on the shops' goods: labels and cloth on one (PRINT), posters, boards,
// box ends and tiles on the other (WALL), their families numbered on from the first's.
#include "res://shaders/shop_prints.gdshaderinc"
#include "res://shaders/shop_walls.gdshaderinc"

vec4 print_at(sampler2D prints, sampler2D walls, int family, int number, vec2 uv) {
    int first = PRINT_CELL.length();
    bool wall = family >= first;
    vec4 cell = wall ? WALL_CELL[family - first] : PRINT_CELL[family];
    ivec2 many = wall ? WALL_COUNT[family - first] : PRINT_COUNT[family];
    number = number % many.y;
    // Cloth and tiles repeat. Everything else ends at its edge.
    vec2 at = family == PRINT_CLOTH || family == first + WALL_CLOTH ? .012 + .976 * fract(uv) : clamp(uv, .004, .996);
    vec2 corner = cell.xy + cell.zw * vec2(float(number % many.x), float(number / many.x));
    vec2 dx = dFdx(uv) * cell.zw, dy = dFdy(uv) * cell.zw;
    // Stop before a coarse level mixes the neighbours in.
    float most = min(cell.z, cell.w) * .12;
    dx *= min(1., most / max(length(dx), 1e-7));
    dy *= min(1., most / max(length(dy), 1e-7));
    vec2 spot = corner + at * cell.zw;
    return wall ? textureGrad(walls, spot, dx, dy) : textureGrad(prints, spot, dx, dy);
}
