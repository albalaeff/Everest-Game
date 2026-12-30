shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://shaders/interior_surface.gdshaderinc"
uniform sampler2D stone_colour : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_bump : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_rough : hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable;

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
    vec2 slope = vec2(0.);
    float relief = 0.;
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
        vec2 span = max(fwidth(tile), vec2(.0001));
        vec2 joint = (1.-smoothstep(vec2(.001),.002+span*.5,dist)) * min(vec2(1.),.004/span);
        float seam = max(joint.x,joint.y);
        vec4 cut = interior_stone(stone_colour, stone_bump, stone_rough, q, floor(tile));
        vec3 stone = col*(.92+grit*.15+.18*small-.34*seam+.39*cut.z);
        stone += vec3(.14,.125,.11)*smoothstep(.75,.91,grain.x);
        stone *= 1.-.48*smoothstep(.70,.89,grain.y);

        vec2 weave = abs(fract((q * mat2(vec2(.83,.56),vec2(-.56,.83)))*9.)-.5);
        float motif = 1.-smoothstep(.018,.058+edge*8.,abs(weave.x+weave.y-.35));
        motif = mix(motif,.11,smoothstep(.012,.05,length(fwidth(q))));
        vec3 pile = scanned_fabric(q, 2);
        vec3 wool = vec3(.025,.079,.133)*(.91+.25*grit+.21*small+.45*motif+.59*pile.z);
        col = mix(stone,wool,carpet);
        slope = mix(.10*cut.xy, .9*pile.xy, carpet);
        relief = -.0009*seam*(1.-carpet);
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
        rough = mix(.24+.085*grit+.09*cut.w+.22*seam, .92-.055*pile.z, carpet);
    } else if (finish == 2. || finish == 3.) {
        vec2 t = finish == 2. ? uv : uv.yx;
        float warp = texture(flecks,t*vec2(.043,.008)).r;
        t.x += .026*warp;
        float grain = texture(flecks,t*vec2(.44,.008)).g;
        float rings = interior_timber(t);
        col *= .69+.44*grain+.19*warp+rings+.055*small;
        rough = .39+.19*grain-.17*rings;
        relief = .00075*rings + .00028*grain;
    } else if (finish == 4.) {
        metal = .68;
        rough = .29+small*.09;
        col *= .94+.12*texture(flecks,uv*vec2(.014,.83)).b;
    } else if (finish == 5.) {
        EMISSION = col * 2.25;
    } else if (finish == 6.) {
        vec4 cut = interior_stone(stone_colour, stone_bump, stone_rough, uv, vec2(0.));
        col *= 1.+small*.14+.56*cut.z;
        rough = .26+.19*cut.w;
        slope = .22*cut.xy;
    } else if (finish == 7.) {
        // A linked seat is built from curved strips. Carry one warp from
        // the front edge up the backrest instead of projecting its near-
        // vertical faces onto the shallow depth of each strip.
        bool seat = abs(p.z) > 6.8 && p.y < 1.03;
        if (seat) uv = vec2(p.x, p.y + abs(p.z));
        vec3 upholstery = scanned_fabric(uv, 1);
        float yarn = texture(flecks, uv * vec2(.83, .062)).g - .5;
        float slub = texture(flecks, uv * vec2(.29, .023)).b - .5;
        float warp = seat ? .32 * yarn + .21 * slub : 0.;
        col *= 1. + small * (seat ? .28 : .12) + .61 * upholstery.z + warp;
        rough = clamp(.84 - .08 * upholstery.z - .30 * warp, .58, .98);
        slope = .86 * upholstery.xy;
        relief = .00155 * warp;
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
    if ((finish >= 1. && finish <= 3.) || finish == 6. || finish == 7.)
        NORMAL = interior_normal(NORMAL, VERTEX, uv, slope, relief);
    ALBEDO = col;
    METALLIC = metal;
    ROUGHNESS = rough;
}
