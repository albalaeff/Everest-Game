shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://shaders/city_weather.gdshaderinc"

// Everything on a car but its glass, in one draw. COLOR is sRGB, its alpha how open the point lies.
// UV2.x is what the point is made of, UV2.y a number of the material's own.
#include "res://shaders/car_street.gdshaderinc"

uniform sampler2D prints : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float dust : hint_range(0.0, 1.0) = 0.35;
// Shared draws carry linear paint RGB and wear in INSTANCE_CUSTOM.
uniform bool many = false;
instance uniform vec4 paint : source_color = vec4(1.0);
// How dirty (0..1) and how old this one is; a hair either way makes each car its own.
instance uniform float wear = 0.4;
instance uniform float dipped = 0.0;
instance uniform float brake : hint_range(0.0, 1.0) = 0.0;
instance uniform float turn_signal : hint_range(-1.0, 1.0) = 0.0;
// Row of the number plate in the prints.
instance uniform float plate = 0.0;

const int PAINT = 0;
const int PLASTIC = 1;
const int RUBBER = 2;
const int CHROME = 3;
const int STEEL = 4;
const int CLOTH = 5;
const int DARK = 6;
const int BOWL = 7;
const int HEAD = 8;
const int TAIL = 9;
const int STOP = 10;
const int AMBER = 11;
const int CLEAR = 12;
const int PRINT = 13;
const int GLOSS = 14;
const int LACQUER = 15;
const int ALLOY = 16;
const int TYRE = 17;
const int PLATE = 18;
const int LEATHER = 19;
const int GRILLE = 20;
const int CANVAS = 21;
const int DIAL = 22;

varying vec3 local;
varying vec3 facing;
varying flat int stuff;
varying flat float extra;
varying flat vec4 coat;

vec3 linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c));
}

void vertex() {
    local = VERTEX;
    facing = NORMAL;
    stuff = int(UV2.x + 0.5);
    extra = UV2.y;
    coat = many ? INSTANCE_CUSTOM : vec4(paint.rgb, wear);
    COLOR.rgb = linear(COLOR.rgb);
}

float speck(vec3 p) {
    p = fract(p * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float cloud(vec3 p) {
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    vec2 e = vec2(0.0, 1.0);
    return mix(mix(mix(speck(i), speck(i + e.yxx), f.x), mix(speck(i + e.xyx), speck(i + e.yyx), f.x), f.y),
               mix(mix(speck(i + e.xxy), speck(i + e.yxy), f.x), mix(speck(i + e.xyy), speck(i + e.yyy), f.x), f.y), f.z);
}

void fragment() {
    float open = COLOR.a;
    vec3 c = COLOR.rgb;
    float rough = 0.6;
    float metal = 0.0;
    float shine = 0.5;
    float dirt = 1.0; // How much of the street's dust it takes.
    vec3 glow = vec3(0.0);
    vec3 tilt = vec3(0.0); // Relief, as a lean of the normal in the car's own axes.
    float reach = length(fwidth(local));
    float close = 1.0 - smoothstep(0.0012, 0.005, reach);
    float side = sign(local.x);

    if (stuff == PAINT || stuff == LACQUER) {
        c = stuff == PAINT ? coat.rgb * c : c;
        rough = 0.07 + 0.16 * coat.a;
        shine = 0.62;
        // The clear coat is never quite flat: the reflections swim a little.
        tilt = (vec3(cloud(local * 9.0), cloud(local * 9.0 + 7.1), cloud(local * 9.0 + 3.7)) - 0.5) * 0.014;
        float turn = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
        c *= mix(0.72, 1.06, turn);
    } else if (stuff == PLASTIC) {
        rough = 0.56;
        shine = 0.42;
        float grain = speck(floor(local * 700.0)) - 0.5;
        tilt = vec3(grain, speck(floor(local * 610.0)) - 0.5, grain) * 0.13 * close;
        rough += 0.1 * grain * close;
    } else if (stuff == RUBBER) {
        rough = 0.74;
        shine = 0.35;
    } else if (stuff == TYRE) {
        rough = 0.86;
        shine = 0.3;
        // Turned round x: the tread runs round it, the maker's ribs lie on its wall.
        float round_ = atan(local.y, local.z);
        float wall = abs(facing.x);
        float span = length(local.yz);
        float near = 1.0 - smoothstep(0.0025, 0.012, reach);
        if (wall < 0.72) {
            float rows = local.x * 44.0;
            float shift = floor(rows + 0.5) * 0.37;
            float block = abs(fract(round_ * 11.0 + shift + 0.25 * sin(rows * 3.0)) - 0.5) * 2.0;
            float groove = max(1.0 - smoothstep(0.06, 0.16, abs(fract(rows) - 0.5) * 1.0), 1.0 - smoothstep(0.10, 0.24, block));
            c *= 1.0 - 0.75 * groove * near;
            open *= 1.0 - 0.5 * groove * near;
        } else {
            float rib = smoothstep(0.3, 0.7, 0.5 + 0.5 * sin(round_ * 90.0)) * smoothstep(0.004, 0.0, abs(fract(span * 24.0) - 0.5) * 0.04);
            c *= 1.0 + 0.5 * rib * near;
            tilt.x += 0.1 * rib * near;
        }
    } else if (stuff == CHROME) {
        rough = 0.09 + 0.2 * coat.a;
        metal = 1.0;
        dirt = 0.6;
    } else if (stuff == STEEL) {
        rough = 0.42;
        metal = 0.85;
    } else if (stuff == ALLOY) {
        rough = 0.3;
        metal = 0.75;
        dirt = 1.3;
    } else if (stuff == CLOTH || stuff == CANVAS) {
        rough = 0.93;
        shine = 0.2;
        dirt = stuff == CLOTH ? 0.0 : 0.8;
        vec2 w = sin(UV * (stuff == CLOTH ? 2400.0 : 1500.0));
        c *= 1.0 + 0.22 * w.x * w.y * close;
        c *= 0.9 + 0.2 * cloud(local * 14.0);
    } else if (stuff == LEATHER) {
        rough = 0.46 + 0.12 * cloud(local * 60.0);
        shine = 0.4;
        dirt = 0.0;
    } else if (stuff == DARK) {
        rough = 0.95;
        shine = 0.05;
    } else if (stuff == BOWL) {
        rough = 0.12;
        metal = 0.95;
        dirt = 0.0;
        // Pressed ribs in the reflector.
        if (extra > 0.0) tilt.x = 0.24 * sin(local.x * extra) * close;
        glow = vec3(0.95, 0.77, 0.52) * dipped;
    } else if (stuff == HEAD) {
        rough = 0.08;
        dirt = 0.0;
        glow = vec3(5.2, 4.3, 3.0) * dipped;
    } else if (stuff == TAIL || stuff == STOP || stuff == AMBER || stuff == CLEAR) {
        // A moulded lens: ribs inside, polish outside.
        rough = 0.1;
        shine = 0.6;
        dirt = 0.5;
        vec2 q = vec2(abs(facing.x) > 0.7 ? local.z : local.x, local.y) * (extra > 0.0 ? extra : 260.0);
        float rib = 0.5 + 0.5 * cos(q.x) * cos(q.y);
        float inner = mix(0.78, mix(0.45, 1.25, rib), close);
        c *= inner;
        glow = c * 0.10;
        if (stuff == TAIL) glow += c * inner * (0.75 * dipped + 3.4 * brake);
        else if (stuff == STOP) glow += c * inner * 3.6 * brake;
        else if (stuff == AMBER) glow += c * inner * 4.2 * max(0.0, side * turn_signal);
    } else if (stuff == PRINT || stuff == PLATE) {
        vec2 st = UV;
        if (stuff == PLATE) st.y += plate * extra;
        vec4 ink = texture(prints, st);
        rough = 0.2 + 0.2 * coat.a;
        shine = 0.55;
        dirt = stuff == PLATE ? 0.5 : 1.0;
        if (extra < 0.0) {
            // Lettering on the panel itself, under the same clear coat.
            c = mix(coat.rgb, ink.rgb, ink.a) * mix(0.72, 1.06, clamp(dot(NORMAL, VIEW), 0.0, 1.0));
            rough = 0.07 + 0.16 * coat.a;
            shine = 0.62;
        } else {
            c = mix(c, ink.rgb, ink.a);
        }
        if (extra > 1.0) {
            // A lit box: the roof sign after dark.
            glow = c * 0.7 * dipped;
        }
    } else if (stuff == GLOSS) {
        rough = 0.14;
        shine = 0.55;
        // Fine steps across the back of a lamp's housing.
        if (extra > 0.0) {
            float rib = sin(local.y * extra);
            tilt.y = 0.34 * rib * close;
            c *= 1.0 + 0.55 * rib * close;
            dirt = 0.0;
        }
    } else if (stuff == GRILLE) {
        // Fine net behind the bars.
        vec2 q = abs(fract(vec2(local.x + local.y, local.x - local.y) * extra) - 0.5);
        float wire = smoothstep(0.30, 0.40, max(q.x, q.y));
        float seen = 1.0 - smoothstep(0.2, 0.8, reach * extra);
        c *= mix(0.6, mix(0.12, 1.5, wire), seen);
        rough = 0.5;
    } else if (stuff == DIAL) {
        rough = 0.3;
        glow = c * (0.12 + 0.8 * dipped);
    }

    // Kathmandu's dust: thrown up from the road, settled on what lies flat, kept in the corners.
    // Use fragment position for the mask, including on instances in a traffic batch.
    float range_m = length(VERTEX);
    vec3 position_m = (INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz;
    float damp = max(Wetness, rain * .4) * smoothstep(.18, .81, open);
    if (damp > 0. && range_m < 32.) damp *= mix(city_exposure(position_m), 1., smoothstep(24., 32., range_m));
    if (stuff == CLOTH || stuff == LEATHER || stuff == DIAL) damp = 0.;
    float low = 1.0 - smoothstep(0.12, 0.85, local.y);
    float flat_ = smoothstep(0.55, 0.98, facing.y);
    float patchy = cloud(local * vec3(3.1, 5.0, 3.1) + 11.0) * 0.6 + cloud(local * 17.0) * 0.4;
    float soil = dust * (0.35 + 1.1 * coat.a) * dirt;
    float film = soil * (0.05 + 0.75 * low * low + 0.16 * flat_ + 0.30 * (1.0 - open)) * (0.45 + 1.1 * patchy);
    film = clamp(film * (1.0 - 0.7 * damp), 0.0, 0.85);
    c = mix(c, vec3(0.27, 0.215, 0.155), film);
    metal *= 1.0 - film;
    rough = mix(rough, 0.92, sqrt(film)) * (1.0 - 0.35 * damp);
    glow *= 1.0 - 0.6 * film;

    // Heading only: a wheel turns, what it mirrors doesn't.
    mat3 pose = mat3(MODEL_MATRIX);
    vec3 right = normalize(pose[0]);
    vec3 back = normalize(cross(right, vec3(0.0, 1.0, 0.0)));
    mat3 heading = mat3(right, cross(back, right), back);
    if (tilt != vec3(0.0)) NORMAL = normalize(NORMAL + mat3(VIEW_MATRIX) * pose * tilt);
    if (stuff == PAINT || stuff == LACQUER) {
        float film_depth = damp * smoothstep(.54, .95, (mat3(INV_VIEW_MATRIX) * NORMAL).y);
        // Rings stay on the moving panel, with the normal in vehicle space.
        if (!many && city_weather.x > .01 && film_depth > .01 && range_m < 12.) {
            vec2 ripple = city_ripples(local.xz) * film_depth * (1. - smoothstep(6., 12., range_m));
            NORMAL = normalize(NORMAL + mat3(VIEW_MATRIX) * heading * vec3(ripple.x, 0., ripple.y));
        }
        c *= 1. - .075 * damp;
        shine += .045 * damp;
    }
    ALBEDO = c * mix(0.55, 1.0, open);
    METALLIC = metal;
    ROUGHNESS = rough;
    SPECULAR = shine;
    AO = open;
    AO_LIGHT_AFFECT = 0.35;
    EMISSION = glow;
    // What stands round the car: the houses' fronts, the road, and the sky above them.
    vec3 away = reflect(-VIEW, NORMAL);
    vec4 seen = street_seen((transpose(heading) * (mat3(INV_VIEW_MATRIX) * away)), local, rough);
    float hidden = smoothstep(0.05, 0.75, open);
    RADIANCE = vec4(seen.rgb * hidden, max(seen.a, 1.0 - hidden));
}
