// The figures of the Buddha (tools/boudha/cast.py): dark bronze, worn gilding, chipped paint or clay. INSTANCE_CUSTOM
// says which of the four, a number of its own, how worn it is, and how much worship and dust lie on it. The finest
// level wears pictures of the true surface, the coarser ones keep the same in their corners.
#include "square_light.gdshaderinc"
#include "res://shaders/city_weather.gdshaderinc"
uniform sampler2D skin : repeat_enable, filter_linear_mipmap;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform float rain = 0.0;
// One for the figures that are made to be cast in metal, nought for those that are made to be painted all over.
uniform float powder = 0.0;
#ifdef NEAR
uniform sampler2D shape : repeat_disable, filter_linear_mipmap;
uniform sampler2D worn : repeat_disable, filter_linear_mipmap;
uniform sampler2D paint : source_color, repeat_disable, filter_linear_mipmap;
#endif
varying vec3 place;
varying vec3 facing;
varying flat vec4 one;
// How this one is turned: past vertex() MODEL_MATRIX is only the group's.
varying flat mat3 turned;
varying flat float tall;

void vertex() {
    tall = length(MODEL_MATRIX[0].xyz);
    place = VERTEX * tall;
    facing = NORMAL;
    one = INSTANCE_CUSTOM;
    turned = mat3(MODEL_MATRIX) / tall;
}

// What shines back from a figure under a roof of its own, in a niche or before a shop: the bright square in front of it
// with a strip of hazy sky, what it sits on, and all round them the shade of the place. The last number is how little of
// the open sky is left.
vec4 sheltered(vec3 to, vec3 front, float rough) {
    float soft = mix(.16, .62, rough);
    float before = smoothstep(-soft, soft, dot(to, front) - .20);
    float under = smoothstep(.10 * soft, -.9 * soft - .25, to.y);
    float sky = before * smoothstep(-.4 * soft, .8 * soft, to.y - .12) * smoothstep(.72 + .4 * soft, .60 - .6 * soft, to.y);
    vec3 seen = mix(vec3(.30, .225, .17), mix(vec3(1.36, 1.27, 1.15), vec3(.62, .52, .44), under), before);
    return vec4(square_light * seen, (1. - .38 * sky) * smoothstep(0., .02, square_light.g));
}

vec3 thrice(sampler2D t, vec3 p, vec3 w) {
    return texture(t, p.zy).rgb * w.x + texture(t, p.xz).rgb * w.y + texture(t, p.xy).rgb * w.z;
}

void fragment() {
#ifdef NEAR
    vec3 n = normalize(texture(shape, UV).rgb * 2. - 1.);
    vec3 w = texture(worn, UV).rgb;
    float open = w.r, raised = w.g, painted = w.b;
    vec3 tint = texture(paint, UV).rgb;
#else
    vec3 n = normalize(facing);
    float open = UV.x, raised = UV.y, painted = COLOR.a;
    vec3 tint = pow(COLOR.rgb, vec3(2.2));
#endif
    // Metal is painted on the hair, the eyes and the lips alone: what else a painted figure wears counts half (buddhas.py).
    if (powder < .5) painted = max(painted * 2. - 1., 0.);
    vec3 side = pow(abs(n), vec3(4.));
    side /= side.x + side.y + side.z;
    // Chips and scratches are as large on every figure, but on one the size of a hand they are finer work.
    vec3 at = place * max(1., sqrt(.35 / tall)) + one.y * vec3(3.7, 1.9, 5.3);
    // Clouds a hand wide and a finger wide, and what is finer still.
    vec3 wide = thrice(grain, at * .055, side), mid = thrice(grain, at * .24, side);
    float cloud = wide.r * .62 + mid.g * .38;
    float speck = thrice(grain, at * 1.35, side).b;
#ifdef NEAR
    vec3 p = at * 6.5;
    vec3 a = texture(skin, p.zy).rgb, b = texture(skin, p.xz).rgb, c = texture(skin, p.xy).rgb;
    float deep = a.b * side.x + b.b * side.y + c.b * side.z;
    vec3 rough_ = vec3(0., a.g - .5, a.r - .5) * side.x + vec3(b.r - .5, 0., b.g - .5) * side.y + vec3(c.r - .5, c.g - .5, 0.) * side.z;
#else
    float deep = .5;
    vec3 rough_ = vec3(0.);
#endif
    float edge = smoothstep(.53, .74, raised), groove = smoothstep(.47, .30, raised);
    float hollow = clamp((1. - open) * 1.1 + groove * .75 - .08, 0., 1.);
    float use = one.z;
    vec3 up = turned * n;
    float level = clamp(up.y, 0., 1.);

    vec3 base;
    float metal, rough, keep = .35;
    if (one.x < .5) { // Dark bronze, brassy where hands and cloths have rubbed it, green in the folds
        float rub = smoothstep(.52, 1.05, edge * .62 + open * .36 + (cloud - .5) * 1.5 + (use - .5) * .8 + (deep - .5) * .5);
        float green = smoothstep(.42, .86, hollow + (mid.r - .5) * .9 - (use - .5) * .3);
        base = mix(vec3(.088, .054, .034), vec3(.58, .37, .155), rub);
        base = mix(base, vec3(.040, .030, .024), smoothstep(.2, .7, hollow) * .85);
        base = mix(base, mix(vec3(.085, .140, .105), vec3(.17, .27, .205), smoothstep(.35, .75, mid.g)), green * .60);
        metal = mix(mix(.78, 1., rub), .12, green * .85);
        rough = mix(.45, .30, rub) + .38 * green + (.5 - deep) * .22 + (cloud - .5) * .10;
        keep = .15;
        // Of the paint only what sits deep has stayed.
        painted *= smoothstep(.30, .62, hollow + (mid.b - .5) * .7 + .30 - use * .45);
    } else if (one.x < 1.5) { // Fire-gilt copper: gold stays in the folds and goes where it is touched
        float gone = smoothstep(.50, .66, edge * .42 + (cloud - .5) * 1.55 + (speck - .5) * .22 + (.5 - deep) * .30 + use * .52);
        float dirt = smoothstep(.45, 1., hollow + (mid.b - .5) * .5);
        vec3 gold = vec3(1., .600, .185) * mix(.88, 1.03, mid.r);
        vec3 copper = mix(vec3(.36, .155, .085), vec3(.20, .095, .065), wide.g);
        base = mix(mix(gold, copper, gone), vec3(.13, .048, .030), dirt * .85);
        metal = mix(mix(1., .82, gone), .20, dirt * .8);
        rough = mix(mix(.29, .45, gone), .78, dirt) + (.5 - deep) * .20 + (cloud - .5) * .08;
    } else if (one.x < 2.5) { // Painted all over: a white ground under the colour, chipped along what stands out
        // Small flakes, most on the edges, a few on the flat, none in the folds. From further off they run together.
        float flake = thrice(grain, at * 1.1, side).g;
        float worn_ = edge * .46 - (1. - edge) * .13 + (flake - .5) * 1.05 + (speck - .5) * .50 + (mid.b - .5) * .55 + (use - .5) * .36 - hollow * .25;
        // Straight from the painter there are next to none.
        worn_ -= .22 * smoothstep(.25, 0., use);
        float blur = clamp(fwidth(worn_) * .8, .0125, .2);
        float chip = smoothstep(.458 - blur, .458 + blur, worn_), bare = smoothstep(.568 - blur, .568 + blur, worn_);
        float leaf = smoothstep(.25, .5, tint.r - tint.b) * smoothstep(.10, .22, tint.g);
        // Coats of paint of different years, sun-bleached above, lamp soot in the folds.
        base = mix(tint, vec3(dot(tint, vec3(.3, .55, .15))) * 1.3 + .03, .10 + .22 * level * (1. - leaf)) * mix(.66, 1.10, cloud);
        base = mix(base, base * .42 + vec3(.010, .007, .004), smoothstep(.15, .85, hollow + (mid.r - .5) * .5) * .85);
        base = mix(base, vec3(.52, .47, .385) * mix(.85, 1.1, mid.g), chip);
        base = mix(base, vec3(.205, .160, .125) * mix(.75, 1.25, mid.g), bare);
        metal = leaf * .70 * (1. - chip);
        rough = mix(.52 - .10 * leaf + (cloud - .5) * .25, .93, chip) + (.5 - deep) * .18 + hollow * .2;
        painted = 0.;
        keep = 0.;
    } else { // Baked clay, with what is left of its colours in the folds
        float left = smoothstep(.62, .40, edge * .8 + (cloud - .5) * 1.5 + use * .62 + (speck - .5) * .25);
        base = mix(vec3(.345, .165, .095), vec3(.215, .105, .066), cloud) * mix(.85, 1.15, deep) * mix(.6, 1., open);
        base = mix(base, mix(tint, vec3(dot(tint, vec3(.3, .55, .15))), .30) * .62, left * .66);
        metal = 0.;
        rough = .90;
        painted = 0.;
        keep = 0.;
    }
    if (one.x < 1.5) {
        // Gold powder in glue on the face, matt, put on again every few years: on gilt figures, and on every other bronze.
        vec3 head = place / tall;
        float face = smoothstep(-.006, .010, head.y - .714 - max(.085 - head.z, 0.) * .45) * smoothstep(-.012, .022, head.z) * smoothstep(.128, .110, abs(head.x));
        face *= smoothstep(.74, .60, edge * .34 + (speck - .5) * .5 + (cloud - .5) * .9 + use * .34) * powder * (one.x > .5 ? 1. : .85 * step(.5, fract(one.y * 7.3)));
        base = mix(base, mix(vec3(.80, .435, .125), vec3(.38, .17, .05), smoothstep(.25, .9, hollow)) * mix(.86, 1.08, cloud), face);
        metal = mix(metal, .42, face);
        rough = mix(rough, .56, face);
    }
    // The painted hair, eyes and lips of a metal figure, rubbed through to the metal here and there.
    float on = painted * smoothstep(.62, .50, edge * .30 + (speck - .5) * .55 + (cloud - .5) * .7 + use * .40);
    base = mix(base, tint * mix(.8, 1.1, cloud), on);
    metal = mix(metal, 0., on);
    rough = mix(rough, .58, on);
    // Dust settles on whatever looks up, and in the folds; vermilion where people touch it in prayer.
    float dust = clamp((level * .55 * smoothstep(.35, .75, mid.g) + hollow * .30) * one.w * 1.3, 0., 1.) * (one.x < 1.5 ? .5 : 1.);
    base = mix(base, vec3(.33, .285, .23), dust * .6);
    metal *= 1. - dust * .8;
    rough = mix(rough, .93, dust * .8);
    float red = smoothstep(.60, .80, one.w * .42 + level * .38 + (mid.r - .5) * .9) * smoothstep(.62, .8, one.w);
    base = mix(base, vec3(.52, .045, .030), red * .85);
    metal *= 1. - red;
    rough = mix(rough, .95, red);

    vec3 wall = normalize(n + rough_ * mix(.42, .16, red) * (1. - dust * .5));
    vec3 out_ = turned * wall;
    NORMAL = (VIEW_MATRIX * vec4(out_, 0.)).xyz;
    // The niche roof keeps the figure dry. Only exposed, upward-facing
    // ridges take on a slight sheen. Leave paint and gold powder legible.
    vec3 point = (INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz;
    float damp = Wetness * smoothstep(.55, .97, open) * smoothstep(.15, .94, out_.y) * (1. - painted);
    if (damp > 0. && length(VERTEX) < 32.) damp *= city_exposure(point);
    ALBEDO = base * mix(1., .92, damp * (1. - metal));
    METALLIC = metal;
    ROUGHNESS = clamp(rough - .05 * damp, .16, 1.);
    SPECULAR = .5;
    // A dot of the sun's shadow map is as wide as a finger here: the shade of what is that close is in the pictures already.
    LIGHT_VERTEX = VERTEX + (VIEW_MATRIX * vec4(up, 0.)).xyz * .03;
    AO = mix(keep, 1., open) * mix(1., .72, groove);
    AO_LIGHT_AFFECT = .30;
    vec3 to = normalize(point - CAMERA_POSITION_WORLD);
    RADIANCE = sheltered(reflect(to, out_), turned[2], ROUGHNESS);
    EMISSION = thrown_back(ALBEDO, 0., out_, to) * (1. - metal) * AO;
}
