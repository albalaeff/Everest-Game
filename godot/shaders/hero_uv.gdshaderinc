// Body metres. Keep both flanks independent. UV +U goes right across the image,
// the green channel of the normal map points up the image (decreasing V).
vec2 hero_uv(vec3 p, vec3 n, out vec3 tangent, out vec3 up) {
    vec2 pixel;
    if (p.y >= 1.788 || n.y > 0.8) {
        // Roof and two decks. +Z right, +X up.
        tangent = vec3(0.0, 0.0, 1.0);
        up = vec3(1.0, 0.0, 0.0);
        float u = p.y >= 1.788 ? 480.0 + 320.0 * (p.z - 0.660)
            : (p.z > 0.0 ? 1000.0 + 320.0 * (p.z - 2.092)
                         : 1256.0 + 320.0 * (p.z + 1.662));
        pixel = vec2(u, 1728.0 - 320.0 * p.x);
    } else if (abs(n.z) > 0.98 && abs(p.z) > 2.17) {
        // Nose and tail face. +X right, +Y up.
        tangent = vec3(1.0, 0.0, 0.0);
        up = vec3(0.0, 1.0, 0.0);
        float v = p.z < 0.0 ? 1568.0 + 320.0 * (0.644 - p.y)
                            : 1888.0 + 320.0 * (0.727 - p.y);
        pixel = vec2(1744.0 + 320.0 * p.x, v);
    } else {
        tangent = vec3(0.0, 0.0, 1.0);
        up = vec3(0.0, 1.0, 0.0);
        pixel = vec2(1024.0 + 432.0 * p.z, (p.x < 0.0 ? 352.0 : 1056.0) + 432.0 * (1.052 - p.y));
    }
    return pixel / 2048.0;
}
