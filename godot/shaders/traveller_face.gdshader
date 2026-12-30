shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

// Approach's head, jaw fibres and moving eyes share one cutaway surface.
uniform sampler2D pigment : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D pores : hint_default_black, filter_linear_mipmap, repeat_enable;
instance uniform float lid_close = 0.;

float oval(vec2 p, vec2 centre, vec2 radius) {
    vec2 q = (p - centre) / radius;
    return 1. - smoothstep(0., 1., dot(q, q));
}

// Both globes use the same UV island. Preserve the sclera and tear corners,
// the radial fibres in the original iris and a soft reflection under the lid.
vec3 eye(vec2 p, vec3 white, float pixel) {
    float r = length(p);
    float edge = clamp(pixel * .65, .025, .55);
    float angle = atan(p.y, p.x + .00001);
    float rays = sin(37. * angle + 1.7 * sin(13. * angle) + 4. * r);
    vec3 iris = mix(vec3(.13, .084, .038), vec3(.061, .088, .081), smoothstep(.34, .67, r));
    iris *= 1. + .32 * rays * (1. - smoothstep(.06, .16, pixel));
    iris *= 1. - .69 * smoothstep(.76, .99, r);
    iris = mix(vec3(.004, .003, .003), iris, smoothstep(.35 - edge, .35 + edge, r));
    iris = mix(iris, white, .42);
    float lid = 1. - smoothstep(-1., .4, p.y - .13 * p.x * p.x);
    return mix(iris, white, smoothstep(1. - edge, 1. + edge, r)) * (.93 - .47 * lid);
}

float value_at(vec2 uv) {
    return dot(texture(pigment, uv).rgb, vec3(.3, .55, .15));
}

void fragment() {
    vec3 colour = texture(pigment, UV).rgb;
    float pixel = max(length(dFdx(UV)), length(dFdy(UV)));
    // The original clean-shaven head normal has no mip chain. Retire its
    // folds when their texels become smaller than a screen pixel.
    float detail = 1. - smoothstep(.8, 2., pixel * float(textureSize(relief, 0).x));
    vec2 slope = texture(relief, UV).rg * 2. - 1.;
    vec2 texel = 1. / vec2(textureSize(pigment, 0));
    vec2 u = vec2(texel.x, 0.);
    vec2 v = vec2(0., texel.y);
    vec2 fibre = vec2(value_at(UV - u) - value_at(UV + u), value_at(UV + v) - value_at(UV - v));

    // Keep the grain registered to the same skin through turns and jaw motion.
    // Standalone passport previews can load the material without the cast's tile.
    vec4 pore = texture(pores, UV * 19.);
    float grain = step(.01, pore.b) * detail;
    vec2 p = vec2(abs(UV.x - .5), UV.y);
    float cheek = oval(p, vec2(.089, .337), vec2(.066, .052));
    float ear = oval(p, vec2(.257, .352), vec2(.047, .084));
    float socket = oval(p, vec2(.071, .298), vec2(.045, .017));
    float lip = oval(p, vec2(0., .407), vec2(.054, .018));
    float nose = oval(p, vec2(0., .329), vec2(.039, .064));
    float forehead = oval(p, vec2(0., .212), vec2(.14, .073));
    float luma = dot(colour, vec3(.3, .55, .15));
    float head = 1. - smoothstep(.61, .68, UV.y);
    float skin = smoothstep(.066, .25, luma) * head;
    float hair = head - skin;
    float flush = skin * (.095 * cheek + .14 * ear + .067 * nose);
    colour *= vec3(1. + .23 * flush, 1. - .8 * flush, 1. - .62 * flush);
    colour *= 1. - skin * (.1 * socket + .19 * grain * pore.a * (cheek + .45 * forehead));

    // Lift the actual light and dark strands in the beard and hair instead
    // of projecting the old bare chin normals through the groom.
    slope *= detail * mix(.92, .21, hair);
    slope += detail * hair * clamp(fibre * 1.3, vec2(-.19), vec2(.19));
    slope += grain * skin * (pore.rg - .5) * .37;
    float gloss = skin * (.14 * nose + .078 * forehead + .18 * lip);
    float rough = .62 - gloss + .15 * hair + .17 * grain * skin * (pore.b - .47);
    float spec = .32 + gloss * .54 - .11 * hair;

    // Only a narrow strip of the open-eye atlas covers the unfolding lid.
    // Ease the stretched crease into adjacent skin as it closes.
    float cover = lid_close * oval(p, vec2(.07, .272), vec2(.038, .009));
    vec3 lid_skin = textureLod(pigment, vec2(UV.x, .265), 1.5).rgb;
    colour = mix(colour, lid_skin, cover * .74);
    slope *= 1. - cover * .93;

    // The mouth atlas stops at u=.194, the globes start at .207.
    if (UV.y > .84 && UV.x > .2) {
        float width = pixel / .0174;
        vec3 globe = eye((UV - vec2(.2634, .9324)) / .0174, colour, width);
        // Let the filtered atlas take over when the iris spans only two pixels.
        colour = mix(globe, colour, smoothstep(.45, 1., width));
        slope = vec2(0.);
        rough = mix(.18, .45, smoothstep(.15, .9, width));
        spec = .49;
    }
    ALBEDO = colour;
    NORMAL_MAP = vec3(slope * .5 + .5, 1.);
    ROUGHNESS = rough;
    SPECULAR = spec;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
    SSS_STRENGTH = skin * (.072 + .09 * ear + .04 * cheek);
#else
    BACKLIGHT = colour * vec3(.16, .07, .042) * skin * (.12 + ear + .3 * cheek);
#endif
}
