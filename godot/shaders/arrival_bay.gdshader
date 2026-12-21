shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Metrical coordinates allow the tiling and wood fibres to continue across separate panels.
uniform sampler2D flecks : repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 p;
varying vec3 n;
varying flat float finish;

void vertex() {
    p = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz - vec3(676., 0., 150.);
    n = abs(NORMAL);
    finish = round(COLOR.a * 15.);
}

float patch(vec2 q, vec2 bounds, float feather) {
    return 1. - smoothstep(0., feather, length(max(abs(q)-bounds, vec2(0.))));
}

void fragment() {
    vec2 uv = n.y > .7 ? p.xz : vec2(n.x > n.z ? p.z : p.x, p.y);
    vec3 col = pow(COLOR.rgb, vec3(2.2));
    float rough = .63;
    float metal = 0.;
    float small = texture(flecks, uv*.76).r - .5;

    if (finish == 1.) {
        vec2 q = p.xz;
        float side = abs(q.y - .05);
        float edge = max(fwidth(q.y),.001);
        float carpet = smoothstep(2.67-edge,2.67+edge,side) * smoothstep(1.02,1.04,q.x);
        vec2 grain = texture(flecks, q*1.14).gb;
        float grit = texture(flecks, q*.12).b;
        vec2 tile = q / vec2(1.16,.87);
        vec2 dist = abs(fract(tile+.5)-.5);
        vec2 join = 1.-smoothstep(vec2(.001),.002+fwidth(tile),dist);
        vec3 stone = col*(.92+grit*.15+.21*small-.34*max(join.x,join.y));
        stone += vec3(.14,.125,.11)*smoothstep(.75,.91,grain.x);
        stone *= 1.-.48*smoothstep(.70,.89,grain.y);
        vec2 weave = abs(fract((q * mat2(vec2(.83,.56),vec2(-.56,.83)))*9.)-.5);
        float motif = 1.-smoothstep(.018,.058+edge*8.,abs(weave.x+weave.y-.35));
        vec3 wool = vec3(.025,.079,.133)*(.91+.25*grit+.42*small+.45*motif);
        col = mix(stone,wool,carpet);
        float band = abs(side-2.51);
        if (q.x>1.02 && (band<.057 || abs(band-.093)<.009))
            col = band<.036 ? vec3(.12,.17,.18) : vec3(.56,.31,.095);
        // Contact in the toe recesses, around the queue feet and under the bench frames.
        vec2 post = vec2(mod(q.x-1.2,1.6)-.8, min(abs(q.y+2.5),abs(q.y-2.6)));
        float shade = patch(vec2(q.x,mod(q.y+3.,4.)-2.),vec2(.55,1.32),.58);
        if (q.x>1.4 && q.x<9.) shade += 1.-smoothstep(.06,.32,length(post));
        vec2 pier = vec2(min(abs(q.x-1.9),abs(q.x-7.91)),abs(q.y-.55)-4.96);
        shade += patch(pier,vec2(.42),.72);
        shade += patch(vec2(abs(q.x-5.45)-1.9,abs(q.y)-7.56),vec2(1.12,.34),.6);
        float row = clamp(round((q.x-2.9)*.5), 0., 3.);
        vec2 waiting = vec2(q.x-2.9-2.*row, abs(q.y)-4.-mod(row,2.));
        shade += .75 * patch(waiting,vec2(.13,.16),.32);
        shade += .85 * patch(waiting-vec2(.37,.28),vec2(.16,.22),.16);
        col *= 1.-.53*clamp(shade,0.,1.);
        rough = mix(.29+.085*grit,.93,carpet);
    } else if (finish == 2. || finish == 3.) {
        vec2 t = finish == 2. ? uv : uv.yx;
        float warp = texture(flecks,t*vec2(.043,.008)).r;
        t.x += .026*warp;
        float grain = texture(flecks,t*vec2(.44,.008)).g;
        float rings = sin(t.x*124.+3.6*grain);
        col *= .69+.44*grain+.19*warp+.093*rings+.055*small;
        rough = .39+.19*grain;
    } else if (finish == 4.) {
        metal = .68;
        rough = .29+small*.09;
        col *= .94+.12*texture(flecks,uv*vec2(.014,.83)).b;
    } else if (finish == 5.) {
        EMISSION = col * 2.25;
    } else if (finish == 6.) {
        col *= 1.+small*.26;
        rough = .38;
    } else if (finish == 7.) {
        col *= 1.+small*.28;
        rough = .84;
    } else if (finish == 8.) {
        vec2 t = (uv - vec2(5.44,2.34))/vec2(8.034,2.03) + .5;
        float detail = texture(flecks, vec2(t.x*.23,.5)).b * .036;
        float ridge = .85-abs(t.x-.45)*1.48-.24*abs(sin(t.x*21.)) + detail;
        float near_ridge = .26+.12*sin(7.*t.x+.6)+.06*cos(22.*t.x) + detail;
        col = mix(vec3(.69,.46,.24),vec3(.39,.21,.115),step(t.y,ridge));
        col = mix(col,vec3(.12,.22,.21),step(t.y,.41+.16*cos(t.x*10.)+detail));
        col = mix(col,vec3(.027,.071,.089),step(t.y,near_ridge));
        col *= .95+.12*small;
        rough = .74;
    }
    ALBEDO = col;
    METALLIC = metal;
    ROUGHNESS = rough;
}
