shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform float daylight;
varying flat vec2 impact;
varying vec2 offset;

void vertex() {
    impact = INSTANCE_CUSTOM.xy;
    vec2 slope = INSTANCE_CUSTOM.zw;
    vec3 up = vec3(slope.x,sqrt(max(0.,1.-dot(slope,slope))),slope.y);
    vec3 x = normalize(cross(up,vec3(0.,0.,1.)));
    vec3 z = cross(x,up);
    // Turn a translucent ring into a crown with a small lip over the surface.
    offset = UV * 2.-1.;
    vec3 p = MODEL_MATRIX[3].xyz;
    float reach = (.05+.25*impact.y)*(.3+.7*impact.x);
    p += (x*offset.x+z*offset.y)*reach;
    p += up * (.006+.085*impact.y)*4.*impact.x*(1.-impact.x);
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(p,1.);
}

void fragment() {
    float r = length(offset);
    // Strength travels with a drop, even as marks swap slots or a surface moves.
    // Break up the bright, identical circles without animating the spray pattern.
    vec2 seed = fract(impact.y * vec2(127.1, 311.7));
    float azimuth = atan(offset.y, offset.x) + TAU * seed.x;
    float tips = 7. + floor(7. * seed.y);
    float bead = pow(.5+.5*cos(azimuth*tips+2.*sin(azimuth*5.)),4.);
    float arc = smoothstep(-.6, .45, sin(3.*azimuth + TAU*seed.y) + .5*cos(5.*azimuth));
    float edge = abs(r-.65-.11*bead);
    float wave = 1.-smoothstep(.012,.12+min(.17,fwidth(r)),edge);
    ALBEDO = mix(vec3(.16,.19,.21),vec3(.81,.91,1.),daylight);
    float spray = mix(.12 + .63*arc, 1., smoothstep(.35, .5, impact.y));
    ALPHA = wave*(.36+.43*bead)*spray*(1.-impact.x);
}
