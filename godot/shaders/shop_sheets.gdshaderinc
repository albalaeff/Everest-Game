// Last two families in form.py are the front and reverse of shop parcels.
uniform sampler2D parcels : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
#include "res://shaders/shop_prints.gdshaderinc"
#include "res://shaders/shop_walls.gdshaderinc"

vec4 print_at(sampler2D prints, sampler2D walls, int family, int number, vec2 uv) {
    int first = PRINT_CELL.length();
    int parcel = family - first - WALL_CELL.length();
    if (parcel >= 0) {
        // Paired rows in tools/goods/labels.py. Keep the outer trim away from adjacent inks.
        vec2 grid = vec2(8., 6.);
        vec2 tile = vec2(float(number % 8), float(number / 8 + 3 * parcel));
        vec2 spot = (tile + clamp(uv, .009, .991)) / grid;
        vec2 dx = dFdx(uv), dy = dFdy(uv);
        return textureGrad(parcels, spot, dx / (grid * max(1., length(dx)*10.)),
            dy / (grid * max(1., length(dy)*10.)));
    }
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
