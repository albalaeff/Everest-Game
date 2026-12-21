shader_type spatial;
render_mode cull_disabled, diffuse_burley;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform sampler2D brick : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D asphalt : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D plaster : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D shutter : source_color, repeat_enable, filter_linear_mipmap;
varying vec3 world;
varying vec2 wall;
varying flat float kind;
varying float up;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec3 n = abs(NORMAL);
    vec3 p = VERTEX * vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    wall = vec2(n.x > n.z ? p.z : p.x, world.y);
    up = n.y;
    kind = round(COLOR.a * 15.0);
}
float hash(vec2 p) { return fract(sin(dot(p,vec2(13.71,78.13))) * 1597.23); }
void fragment() {
    vec2 uv = up > 0.6 ? world.xz : wall;
    float grit = texture(grain,uv * 0.38).r;
    float patina = texture(grain,uv * 0.021).g;
    float cloud = texture(grain,uv * 0.003).b;
    vec3 paint = pow(COLOR.rgb,vec3(2.15));
    float wear = 0.78 + grit*0.17 + patina*0.18 + cloud*0.09;
    float rough = 0.82;
    if (kind == 1.0) {
        paint = texture(brick,vec2(uv.x,-uv.y)/2.05).rgb*(0.33+paint*1.46);
        wear *= 0.62+0.38*smoothstep(.04,.31,fract(world.y/3.1));
    } else if (kind == 5.0 || kind == 6.0) {
        vec2 t = uv / (kind == 5.0 ? vec2(0.48,0.32) : vec2(0.82));
        t.x += kind == 6.0 ? 0.0 : mod(floor(t.y),2.0) * 0.5;
        vec2 joint = abs(fract(t)-0.5);
        float edge = smoothstep(0.451,0.49,max(joint.x,joint.y));
        float close = 1.0-smoothstep(0.24,0.9,length(fwidth(t)));
        wear *= mix(1.0,0.78 + 0.44*hash(floor(t)),close);
        paint = mix(paint, paint*0.34, edge * close * 0.72);
        if (kind == 6.0) rough=0.36;
    } else if (kind == 2.0) {
        vec3 ray = reflect(-VIEW,NORMAL);
        float horizon = (INV_VIEW_MATRIX * vec4(ray,0.)).y;
        paint += vec3(0.085,0.14,0.19) * smoothstep(-0.2,0.85,horizon);
        paint *= 0.67+0.33*smoothstep(0.05,0.30,fract(world.y/3.1));
        rough = 0.22;
    } else if (kind == 3.0) {
        paint = mix(paint,texture(asphalt,uv/3.5).rgb,0.8);
        wear *= 0.7 + 0.32*grit + 0.24*patina + 0.15*cloud;
        wear *= 1.0 - 0.32*smoothstep(0.82,0.91,texture(grain,uv*0.008).r);
    } else if (kind == 4.0) {
        paint = (paint*2.7+0.13)*texture(shutter,vec2(uv.x,-uv.y)/2.3).rgb;
        wear *= 0.85 + 0.15*sin(world.y*88.)*(1.0-smoothstep(8.,32.,length(VERTEX)));
        rough = 0.56;
    } else if (kind == 7.0) {
        wear = 0.56 + 0.35*grit + 0.59*patina;
    } else if (kind == 8.0) {
        EMISSION = paint * 1.3;
    } else if (kind == 9.0) {
        paint *= texture(plaster,uv/3.95).rgb*2.7;
        wear *= 0.64+0.36*smoothstep(.03,.25,fract(world.y/3.1));
    } else if (kind == 10.0) {
        wear *= 0.8+0.2*cos(uv.x*76.)+0.15*step(0.82,fract(uv.y*5.));
        paint += vec3(.32,.23,.09)*step(.76,fract(abs(uv.y*3.1)))*step(.59,fract(uv.x*19.));
    }
    if (up < 0.55 && kind != 8.0) wear *= mix(0.37,1.,smoothstep(0.,0.82+0.56*patina,world.y));
    ALBEDO = paint*wear;
    ROUGHNESS = rough;
}
