// What the sunlit paving, the dome and the white walls round the Boudhanath Stupa throw back into each other's shade.
// ValleySky works it out, for the city only.
global uniform vec3 square_light;

// The way the surface faces and the way from the eye to it, both in the world.
vec3 thrown_back(vec3 base, float metal, vec3 up, vec3 to) {
    return base * square_light * mix(.56 - .44 * up.y, smoothstep(.45, -.55, reflect(to, up).y), metal);
}
