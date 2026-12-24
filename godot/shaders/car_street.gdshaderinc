// The street a car stands in, as its paint and glass see it: a row of house fronts to either
// side, the road below, and past the roofs whatever sky the game has.
uniform sampler2D street : source_color, filter_linear_mipmap, repeat_enable;
uniform float daylight : hint_range(0.0, 1.0) = 1.0;
uniform float rain : hint_range(0.0, 1.0) = 0.0;
// How far the car has come, so that the fronts slide over it.
instance uniform float travelled = 0.0;

const float WALL = 6.0; // Metres from the car to the fronts.
const vec2 FRONTS = vec2(64.0, 16.0); // Metres of street in the picture, across and up.

// rgb and how much of the sky it hides, for a direction and a place in the car's own axes.
vec4 street_seen(vec3 way, vec3 from, float rough) {
    float across = max(abs(way.x), 0.02);
    float far = WALL / across; // Along the ray until the wall.
    float high = from.y + way.y * far;
    float along = -from.z - way.z * far + travelled;
    float level = 1.0 + rough * 9.0 + log2(max(1.0, far / WALL)) * 1.3;
    vec2 st = vec2((way.x < 0.0 ? along : 31.0 - along) / FRONTS.x, 1.0 - clamp(high / FRONTS.y, 0.01, 0.99));
    vec4 front = textureLod(street, st, min(level, 6.0));
    float soft = 0.02 + rough * 0.6;
    // Far down the street the fronts fade into the haze.
    front.a *= 1.0 - smoothstep(0.86, 0.985, abs(way.z)) * 0.6;
    vec3 road = vec3(0.16, 0.15, 0.135) * (1.0 - 0.3 * rain);
    float ground = 1.0 - smoothstep(-soft, soft, (high - 0.1) / max(far, 1.0));
    float light = 0.018 + 1.0 * daylight * (1.0 - 0.45 * rain);
    return vec4(mix(front.rgb, road, ground) * light, max(front.a, ground));
}
