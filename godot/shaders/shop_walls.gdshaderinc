// Written by tools/paint-shop-walls.mjs: where each family of prints lies in textures/shop_walls.jpg.
const vec4 WALL_CELL[8] = vec4[](
    vec4(0.00000000, 0.00000000, 0.12500000, 0.16601563), // poster
    vec4(0.00000000, 0.49804688, 0.25000000, 0.12500000), // board
    vec4(0.00000000, 0.74804688, 0.09375000, 0.12500000), // thangka
    vec4(0.56250000, 0.74804688, 0.12500000, 0.06250000), // tv
    vec4(0.00000000, 0.87304688, 0.06250000, 0.06250000), // tee
    vec4(0.50000000, 0.87304688, 0.06250000, 0.06250000), // tile
    vec4(0.00000000, 0.93554688, 0.12500000, 0.06250000), // paint
    vec4(0.50000000, 0.93554688, 0.09375000, 0.06250000) // shoebox
);
const ivec2 WALL_COUNT[8] = ivec2[](
    ivec2(8, 24), ivec2(4, 8), ivec2(6, 6), ivec2(3, 6), ivec2(8, 8), ivec2(8, 8), ivec2(4, 4), ivec2(5, 5)
);
const int WALL_CLOTH = 5;
