// The SVG is outlined at authoring time. Each business has a wide fascia and a separate
// projecting design below the ten fascia rows. Stay inside the painted bleed at the edges.
uniform sampler2D signs : source_color, repeat_disable, filter_linear_mipmap_anisotropic;

vec2 lettering_uv(vec3 point, vec3 face, float tile) {
    vec2 panel = vec2(.5 + point.x * face.z, .5 - point.y);
    bool projecting = tile >= 40.;
    float index = projecting ? tile - 40. : tile;
    float columns = projecting ? 16. : 4.;
    vec2 size = projecting ? vec2(256.) : vec2(1024., 128.);
    vec2 start = vec2(mod(index, columns), floor(index / columns)) * size;
    if (projecting) start.y += 1280.;
    return (start + 6. + panel * (size - 12.)) / vec2(4096., 2048.);
}
