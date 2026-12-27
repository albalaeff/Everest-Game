shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;

uniform sampler2D crowns : source_color, repeat_disable, filter_linear_mipmap;
varying flat vec2 cell;

void vertex() {
    float tile = 2.0 * round(INSTANCE_CUSTOM.x) + round(UV2.x);
    cell = vec2(mod(tile, 8.0), floor(tile / 8.0));
}

void fragment() {
    // Clamp the mip footprint inside this profile even on the last ridge.
    vec2 atlas = vec2(8., 4.);
    vec2 coord = (cell + UV) / atlas;
    float level = clamp(textureQueryLod(crowns, coord).x, 0., 4.);
    float margin = .5 * exp2(ceil(level)) / 128.;
    vec2 inner = clamp(UV, vec2(margin), vec2(1. - margin));
    vec4 tree = textureLod(crowns, (cell + inner) / atlas, level);
    if (tree.a < .28) discard;
    ALBEDO = tree.rgb / tree.a * pow(COLOR.rgb, vec3(2.2));
    ROUGHNESS = 1.;
}
