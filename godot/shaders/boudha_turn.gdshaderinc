// How far a prayer wheel has turned. It was pushed at a time, with a speed, from an angle, and runs down on its own:
// the same sum as PrayerWheels.cs does. The city's own clock, so wheels stop with it.
uniform float seconds = 0.0;
const float RUN_DOWN = 5.5;

float wheel_angle(vec4 push) {
    float since = max(seconds - push.z, 0.);
    return push.x + push.y * RUN_DOWN * (1. - exp(-since / RUN_DOWN));
}

mat3 about(float a) {
    float c = cos(a), s = sin(a);
    return mat3(vec3(c, 0., -s), vec3(0., 1., 0.), vec3(s, 0., c));
}
