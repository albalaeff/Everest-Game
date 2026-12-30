// The painted back wall stays in place as all batches of the same front resolve.
// Only streamed shops supply a world origin and admission distance.
instance uniform vec4 shop_edge = vec4(0.);
varying flat float shop_fade;

// The viewport eye is a vertex built-in. A shadow pass has its own camera.
float front_fade(vec3 eye) {
    if (shop_edge.w <= 0.) return 0.;
    float radius = distance(shop_edge.xyz, eye);
    return smoothstep(shop_edge.w - 14., shop_edge.w - 4., radius);
}

bool beyond_front(vec2 pixel) {
    if (shop_fade <= 0.) return false;
    float threshold = fract(52.982 * fract(dot(floor(pixel), vec2(.06711056, .00583715))));
    return threshold < shop_fade;
}
