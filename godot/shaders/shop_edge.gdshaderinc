// The painted back wall stays in place as all batches of the same front resolve.
// Only streamed shops supply a world origin and admission distance.
instance uniform vec4 shop_edge = vec4(0.);

bool beyond_front(vec3 eye, vec2 pixel) {
    if (shop_edge.w <= 0.) return false;
    float radius = distance(shop_edge.xyz, eye);
    if (radius <= shop_edge.w - 14.) return false;
    float threshold = fract(52.982 * fract(dot(floor(pixel), vec2(.06711056, .00583715))));
    return threshold < smoothstep(shop_edge.w - 14., shop_edge.w - 4., radius);
}
