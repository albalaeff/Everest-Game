shader_type spatial;
render_mode diffuse_burley, cull_disabled;
#include "square_light.gdshaderinc"
#include "fired_clay.gdshaderinc"
#include "field_cover.gdshaderinc"
#include "city_weather.gdshaderinc"

// Ground only. Road vertices carry material, local water depth, stamp weight and
// segment seed. UV is (crossfall, station) in metres, UV2 is (half width, length).
uniform sampler2D pool_noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform sampler2D asphalt : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D gravel : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D slate : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D slate_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D slate_rough : hint_roughness_r, repeat_enable, filter_linear_mipmap;
uniform sampler2D brick : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D pebbles : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D near_wear : repeat_disable, filter_linear;
uniform sampler2D far_wear : repeat_disable, filter_linear;
uniform sampler2D lanes : repeat_disable, filter_linear;
uniform vec2 near_origin;
uniform vec2 far_origin;
varying float level;
uniform float dust_scale : hint_range(0, 1) = .84;
uniform float joint_depth : hint_range(0, .02) = .009;
// The square round the stupa, all measured from its middle: BoudhaPlan.cs and BoudhaSquare.cs.
uniform vec2 square_middle = vec2(619., -400.);
uniform vec2 square_lamps[4]; // Where butter lamps are lit and offerings fall
uniform int square_figures = 0; // One bit for each corner of the wheel wall that has a figure in a niche
varying vec3 world;
varying flat float kind;
varying flat float code;

void vertex() {
    world = VERTEX;
    level = smoothstep(.973,.999, NORMAL.y);
    kind = round(COLOR.r * 8.);
    code = round(COLOR.a * 255.);
    TANGENT = normalize(cross(NORMAL, vec3(0.,0.,1.)));
    BINORMAL = normalize(cross(TANGENT, NORMAL));
}
// PuddleField.Coverage samples the same static height field for contacts.
// The waterline moves through it, leaving the deepest patches until last.
float city_pool(vec2 p, float aa) {
    vec4 land = textureLod(pool_noise, p / 37., 0.);
    vec2 warped = p + 1.2 * (land.ga - .5);
    float basin = textureLod(pool_noise, warped / 17., 0.).g;
    vec2 fine = vec2(.28*p.x + .19*p.y, .28*p.y - .19*p.x);
    // Fade subpixel shore detail in grazing views. Near contacts use level zero.
    float lod = max(0., log2(aa * 86.)); // 256 texels * length(vec2(.28, .19)) per metre
    float edge = textureLod(pool_noise, fine, lod).r;
    float depth = .32 * land.r + .47 * basin + .21 * edge;
    float bank = .90 - .25 * city_weather.y;
    return smoothstep(bank - .07, bank + .07, depth) * smoothstep(.035, .45, city_weather.y);
}
float block_hash(vec2 v) {
    vec3 h = fract(v.xyx * vec3(.1031,.103,.0973));
    h += dot(h,h.yzx + 33.33);
    return fract((h.x + h.y)*h.z);
}
float band(float x, float width, float aa) {
    return 1. - smoothstep(width-aa, width+aa, abs(x));
}
// Metres outside Asan's flagged lanes, negative inside: Plan.Paving in src/Kathmandu/Asan/Plan.cs.
float lane(vec2 p, vec2 a, vec2 b, float half_width) {
    vec2 d = b - a;
    return length(p - a - d*clamp(dot(p-a,d)/dot(d,d),0.,1.)) - half_width;
}
float asan(vec2 p) {
    float d = lane(p,vec2(-4.,1.),vec2(5.,1.),13.);
    d = min(d,lane(p,vec2(0.),vec2(.75,-46.),6.6));
    d = min(d,lane(p,vec2(0.),vec2(24.,-.1),7.5));
    d = min(d,lane(p,vec2(0.),vec2(27.,-17.),5.));
    d = min(d,lane(p,vec2(0.),vec2(23.,30.6),5.));
    d = min(d,lane(p,vec2(0.),vec2(-49.2,42.5),5.6));
    return min(d,lane(p,vec2(0.),vec2(-40.,-21.8),5.6));
}
// Bricks four times as long as wide, laid in a herringbone. Gives the brick, and the place on it from 0 to 1.
vec4 herringbone(vec2 grid) {
    vec2 cell = floor(grid);
    vec2 part = fract(grid);
    float phase = mod(cell.x-cell.y,8.);
    if (phase >= 4.) {
        cell = cell.yx;
        part = part.yx;
        phase = 7.-phase;
    }
    return vec4(cell.x-phase,cell.y,(part.x+phase)*.25,part.y);
}
// How the worn edges of a paver lean, from the place on it, its size and the way its two sides run. Further off they
// lean less and over more of it, so that they don't glitter as one walks.
vec2 rounded(vec2 at, vec2 size, vec2 along, vec2 across, float edge, float aa) {
    vec2 near = clamp(1.-(.5-abs(at-.5))*size/(edge+aa),0.,1.);
    near *= near*sign(at-.5)*edge/(edge+aa);
    return along*near.x+across*near.y;
}
// Small things dropped on the paving: a hash for what lies in this cell, and how far the place is from its middle.
vec2 scatter(vec2 p, float size, float amount) {
    vec2 g = p/size;
    vec2 at = floor(g);
    float drop = block_hash(at);
    vec2 c = fract(g)-.5-.4*(vec2(block_hash(at+7.),block_hash(at+13.))-.5);
    float turn = drop*70.;
    c = mat2(vec2(cos(turn),sin(turn)),vec2(-sin(turn),cos(turn)))*c;
    return vec2(step(1.-amount,drop)*block_hash(at+31.),length(c*vec2(1.,1.9)));
}
void fragment() {
    vec2 p = world.xz;
    float dist = length(VERTEX);
    float near_weight = 1. - smoothstep(18., 45., dist);
    float exposed = 1.;
    if (dist < 20. && (Wetness + city_weather.y) > .001)
        exposed = mix(city_exposure(world),1.,smoothstep(16.,20.,dist));
    float rain = Wetness * exposed;
    float aa = max(.001, max(fwidth(p.x), fwidth(p.y)) * .65);
    vec3 macro = texture(grain,p/4050.).rgb;
    vec3 drift = texture(grain,p/615.+macro.xy*.018).rgb;
    vec3 fleck = texture(grain,p/9.).rgb;
    float grit = texture(grain,p*.57).r;
    float lateral = abs(UV.x);
    float margin = UV2.x - lateral;
    float end = min(UV.y, UV2.y - UV.y);
    float inner = smoothstep(6.,12.,end);
    float wash = (1.-smoothstep(.06,1.08,margin + .37*(drift.g-.5) + .22*(fleck.b-.5))) * inner;
    float wheel = abs(abs(lateral - UV2.x*.5 - .13*(drift.r-.5)) - .82);
    float traffic = (1.-smoothstep(.04,.39,wheel)) * inner;
    // The three kinds of relief are independent. Work in plan metres so
    // the pattern continues through road intersections and grade changes.
    vec2 plan_dx = dFdx(p), plan_dy = dFdy(p);
    vec2 rubble_uv = p/2.95 + macro.rg*.067;
    vec3 chips = texture(gravel, rubble_uv).rgb;
    float height = smoothstep(.035, .29, dot(chips, vec3(.3,.56,.14)));
    float gravel_weight = 0.;
    float slate_weight = 0.;
    vec2 slate_uv = vec2(0.);
    float slate_scale = 1.;
    float texture_height = 0.;
    float scuff = smoothstep(.14,.83,.44*drift.b+.22*grit+.34*fleck.r);
    float basin = COLOR.g * smoothstep(.22,.69,drift.b*.78+fleck.g*.22);
    // Standing water breaks at the high points of the ruts.
    basin = max(basin, max(0., COLOR.g-.24));
    float gloss = 0.;
    float rough = .85;
    float relief = .14;
    float metallic = 0.;
    float joint = 0.;
    vec2 tilt = vec2(0.); // How the edges of the pavers lean, in the plan
    float facing = 0.; // How much of the sunlit walls and dome round the stupa the ground sees
    vec3 base;
    if (kind == 6.) {
        float bank = max(abs(p.x-477.)-9.5,abs(p.y-80.)-225.);
        float green = smoothstep(.28,.78,macro.g*.52+drift.g*.48+.23*(1.-smoothstep(0.,22.,bank)));
        vec3 grass = mix(vec3(.244,.181,.074), vec3(.061,.115,.03), green);
        grass = field_cover(grass, p, aa, green);
        float fringe = smoothstep(-34.,110.,max(abs(p.x)-745.,abs(p.y)-560.)+(macro.b-.5)*35.);
        base = mix(vec3(.236,.165,.099)*.76 + chips*.29,grass,max(fringe,.54*green));
        gravel_weight = 1.;
        relief = .35;
        rough = .94;
        // Paving between the houses, worn through to the earth in places: Valley.Lanes.cs.
        vec2 yard = texture(lanes,(p+vec2(768.,576.))/vec2(1536.,1152.)).rg;
        float laid = smoothstep(.36,.46,yard.r+.30*(drift.g-.5)+.16*(fleck.g-.5)+.10*(grit-.5));
        if (laid > .01) {
            bool clay = yard.g > .75;
            bool flag = yard.g > .25 && !clay;
            vec2 size = clay ? vec2(.236,.118) : flag ? vec2(.52,.36) : vec2(1.9,1.45);
            vec2 q = p + (fleck.rg-.5)*(clay ? .004 : .012);
            float row = floor(q.y/size.y);
            if (flag) size.x *= .72+.6*block_hash(vec2(row,5.));
            q.x += size.x*(mod(row,2.)*.5+.13*block_hash(vec2(row,3.)));
            vec2 e = (.5-abs(fract(q/size)-.5))*size;
            float tint = block_hash(floor(q/size));
            float close = 1.-smoothstep(clay ? .02 : .05,clay ? .09 : .2,aa);
            float gap = clay ? .004 : .009;
            float seam = (1.-smoothstep(gap-aa,gap+aa+.002,min(e.x,e.y)))*close;
            vec3 slab;
            gravel_weight = 1. - laid;
            if (clay) {
                vec3 face = clay_face(brick, q / size, tint, aa);
                slab = mix(vec3(.352,.121,.056), face, .46 * close);
                texture_height = .0035 * fired_grain(face) * close * laid;
            } else if (flag) {
                slate_scale = 1. / 2.9;
                slate_uv = p * slate_scale + tint * .57;
                slate_weight = laid;
                vec3 face = textureGrad(slate, slate_uv, plan_dx * slate_scale, plan_dy * slate_scale).rgb;
                slab = mix(vec3(.30,.265,.215), face, .46);
            } else {
                vec3 cement = texture(asphalt,p/4.3).rgb;
                slab = mix(vec3(.335,.31,.275),cement*1.7,.3);
                texture_height = .004 * cement.g * laid;
            }
            slab *= 1.+(tint-.5)*(clay ? .3 : flag ? .42 : .2)*close;
            // Patched, stained and swept with mud.
            slab = mix(slab,slab*.62,smoothstep(.45,.75,macro.r*.35+drift.b*.5+fleck.b*.2)*.7);
            slab = mix(slab,vec3(.21,.145,.09),smoothstep(.42,.8,drift.r*.6+fleck.g*.4)*.45);
            slab *= 1.-.55*seam;
            base = mix(base,slab,laid);
            rough = mix(rough,.84,laid);
            relief = mix(relief,.15,laid);
            joint = seam*laid;
            basin = .12*seam*laid;
        }
        // Preserve the Patan threshold and its northeast approach when the
        // graded Soil moves off kathmandu.gdshader. No coplanar second floor.
        vec2 local = p - vec2(-55.,412.);
        vec2 approach = vec2(22.,-42.);
        float along = clamp(dot(local,approach)/dot(approach,approach),0.,1.);
        float aisle = length(local-approach*along);
        float square = max(abs(local.x),abs(local.y));
        vec2 stupa = p - square_middle;
        // The square round the stupa and its four lanes: BoudhaPlan.cs has the same sizes.
        float around = length(stupa);
        bool ring = around < 67. || (min(abs(stupa.x),abs(stupa.y)) < 4. && around > 55. && max(abs(stupa.x),abs(stupa.y)) < 88.);
        if (ring) {
            gravel_weight = 0.;
            slate_weight = 0.;
            texture_height = 0.;
            // Paved side by side, as the wheel wall stands: grey flags along it, then bricks on edge in a herringbone
            // between rows of soldiers. What the pilgrims' feet keep clean and smooth, dust and moss have elsewhere.
            const float brick_high = .0575;
            vec2 q = stupa + (fleck.rg-.5)*.004;
            float bearing = atan(q.x,q.y)/.39269908;
            float side = round(bearing);
            vec2 ahead = vec2(sin(side*.39269908),cos(side*.39269908));
            vec2 along_wall = vec2(ahead.y,-ahead.x);
            // Along the wall and out from the middle, then along the joint at the corner and across it.
            q = vec2(q.x*ahead.y-q.y*ahead.x,dot(q,ahead));
            vec2 corner = vec2(q.y*.98078528+abs(q.x)*.19509032,q.y*.19509032-abs(q.x)*.98078528);
            float strip = q.y-52.;
            float foot = q.y-47.6;
            float path = 1.-smoothstep(1.1,3.,abs(q.y-52.3+1.3*(drift.r-.5)));
            path = max(path,(1.-smoothstep(.9,2.7,abs(q.x+1.1*(drift.b-.5))))*smoothstep(55.,59.,q.y));
            float swept = .5*drift.g+.27*macro.r+.23*fleck.b;
            float dust = smoothstep(.34,.66,swept)*(1.-.72*path);
            float gap = (.0032+.0035*smoothstep(.5,.85,fleck.b))*(.55+.9*grit);
            facing = 1.-smoothstep(60.,75.,around);
            float seam;
            if (strip < 0.) {
                float row = floor(q.y/.305);
                float wide = .43+.27*block_hash(vec2(row,side+3.));
                float x = q.x/wide+block_hash(vec2(row,side+9.));
                vec2 e = vec2((.5-abs(fract(x)-.5))*wide,(.5-abs(fract(q.y/.305)-.5))*.305);
                float close = 1.-smoothstep(.03,.14,aa);
                float id = block_hash(vec2(floor(x)+side*31.,row));
                seam = (1.-smoothstep(gap+.002-aa*.7,gap+.006+aa*.7,min(min(e.x,e.y),corner.y)))*close;
                slate_scale = 1. / 2.7;
                slate_uv = p * slate_scale + id * .37;
                slate_weight = 1.;
                vec3 face = textureGrad(slate, slate_uv, plan_dx * slate_scale, plan_dy * slate_scale).rgb;
                vec3 tone = mix(vec3(.325,.285,.226),vec3(.258,.236,.198),smoothstep(.3,.7,id));
                tone = mix(tone,vec3(.188,.172,.146),step(.89,id)*close);
                base = mix(tone,face*vec3(1.12,1.04,.93),.34);
                base *= 1.+(fract(id*7.3)-.5)*.34*close;
                base = mix(base,vec3(.375,.318,.235),.34*dust+.12);
                // Dust lies in the joints and keeps them pale; only their edges are dark.
                base = mix(base,vec3(.285,.24,.18),seam*.75);
                base *= 1.-.3*seam*smoothstep(.45,.7,fleck.g);
                // Black along the foot of the wall, where the rain splashes and nobody treads.
                float grime = step(0.,foot)*exp(-foot*(4.5+5.*drift.b));
                base *= 1.-.58*grime;
                tilt = rounded(vec2(fract(x),fract(q.y/.305)),vec2(wide,.305),along_wall,ahead,.016,aa)*.34*close;
                tilt += (vec2(id,fract(id*5.7))-.5)*.05*close;
                rough = mix(.76,.57,path)+.12*dust;
                relief = .13+.1*seam;
            } else {
                vec2 tile;
                vec2 lengthways = ahead;
                vec2 crossways = along_wall;
                float fresh = 0.;
                float cement = 0.;
                float rim = 1.;
                float beyond = q.y-58.;
                if (strip < .23) tile = vec2(strip/.23,q.x/brick_high);
                else if (corner.y < .23) {
                    tile = vec2(corner.y/.23,corner.x/brick_high);
                    lengthways = ahead*.195-along_wall*.98*sign(q.x);
                    crossways = ahead*.98+along_wall*.195*sign(q.x);
                }
                else if (beyond > 0. && mod(beyond,6.1) < .23) tile = vec2(mod(beyond,6.1)/.23,q.x/brick_high);
                else {
                    vec2 grid = vec2(q.x+q.y,q.y-q.x)*(.70710678/brick_high);
                    vec4 laid = herringbone(grid);
                    tile = laid.xy+laid.zw*.999;
                    lengthways = (ahead+along_wall)*.70710678;
                    crossways = (ahead-along_wall)*.70710678;
                    if (mod(floor(grid.x)-floor(grid.y),8.) >= 4.) {
                        vec2 other = lengthways;
                        lengthways = crossways;
                        crossways = other;
                    }
                    // Now and then a piece was taken up and laid again another way, or just filled with cement.
                    vec2 plot = vec2(q.x,strip)/vec2(4.7,3.4)+side*7.31;
                    vec2 at = floor(plot);
                    float lot = block_hash(at+.5);
                    if (lot > .66) {
                        vec2 middle = .5+.3*(vec2(block_hash(at+2.3),block_hash(at+5.1))-.5);
                        vec2 reach = vec2(.3+.95*block_hash(at+8.7),.23+.55*block_hash(at+11.9));
                        reach = ceil(reach/vec2(.115,brick_high))*vec2(.115,brick_high);
                        vec2 d = reach-abs((plot-at-middle)*vec2(4.7,3.4));
                        rim = min(d.x,d.y);
                        if (rim > 0.) {
                            cement = step(.92,lot);
                            fresh = 1.-cement;
                            tile = vec2(q.x/.23,q.y/brick_high);
                            tile.x += .5*mod(floor(tile.y),2.);
                            lengthways = along_wall;
                            crossways = ahead;
                        }
                        rim = abs(rim);
                    }
                }
                vec2 e = (.5-abs(fract(tile)-.5))*vec2(.23,brick_high);
                float close = 1.-smoothstep(.007,.034,aa);
                seam = (1.-smoothstep(gap-aa*.7,gap+.0015+aa*.7,min(min(e.x,e.y),rim)))*close*(1.-cement);
                vec2 brick_id = floor(tile)+side*vec2(13.,29.);
                float id = block_hash(brick_id);
                float odd = block_hash(brick_id+vec2(3.7,8.1));
                vec3 clay = mix(vec3(.292,.112,.058),vec3(.392,.186,.104),id);
                clay = mix(clay,vec3(.175,.09,.066),step(.94,odd)*.75);
                clay = mix(clay,vec3(.43,.275,.18),step(odd,.07)*.75);
                clay = mix(vec3(.338,.15,.082),clay,close);
                float pores = fired_grain(clay_face(brick, tile, odd, aa)) * close * (1. - cement);
                clay *= .88 + .24 * grit + .82 * pores;
                texture_height = .003 * pores;
                clay = mix(clay,vec3(.43,.165,.07),.45*fresh);
                float broken = step(.982,odd)*close*(1.-fresh);
                clay = mix(clay,vec3(.21,.15,.1),broken*.8);
                clay = mix(clay,vec3(.305,.288,.25)*(.8+.4*fleck.g),cement);
                // Pale dust, thickest where nobody walks. Soles darken the path and round off its bricks.
                clay = mix(clay,vec3(.46,.335,.228),.56*dust*(1.-.4*fresh));
                clay *= 1.-.15*path*(1.-.5*fresh);
                clay *= 1.-.24*smoothstep(.56,.74,drift.b*.6+fleck.r*.4);
                vec3 mortar = mix(vec3(.135,.092,.066),vec3(.40,.31,.215),clamp(.28+.55*dust+.2*path+.6*fresh,0.,1.));
                float moss = smoothstep(.52,.72,.6*drift.r+.4*macro.g)*(1.-path)*(1.-fresh);
                mortar = mix(mortar,vec3(.058,.072,.026),moss*.8);
                base = mix(clay*mix(.94,1.,close),mortar,seam*.82);
                tilt = rounded(fract(tile),vec2(.23,brick_high),lengthways,crossways,.011,aa)*.5*close*(1.-cement);
                tilt += (vec2(id,odd)-.5)*.07*close*(1.-cement);
                rough = mix(.88,.66,path)+.06*dust;
                relief = .17+.1*broken;
                basin = .3*broken;
            }
            joint = seam;
            basin += .16*seam;
            // Marigold petals, rice and red powder before the figures and the lamps. Grain and droppings where the pigeons are fed.
            if (dist < 30.) {
                float gift = 0.;
                for (int i = 0; i < 4; i++) {
                    vec2 d = stupa-square_lamps[i];
                    gift = max(gift,exp(-.9*dot(d,d)));
                }
                float greasy = gift;
                if (((square_figures >> int(mod(floor(bearing),16.))) & 1) == 1)
                    gift = max(gift,exp(-.8*corner.y*corner.y-2.6*(corner.x-49.05)*(corner.x-49.05))*step(48.6,corner.x));
                vec2 west = stupa-vec2(-.7,60.1);
                vec2 east = stupa-vec2(1.,66.4);
                float fed = max(exp(-.09*dot(west,west)),exp(-.13*dot(east,east)));
                base = mix(base,base*vec3(.5,.44,.38),greasy*smoothstep(.35,.6,fleck.g*.6+drift.r*.4)*.8);
                vec2 petal = scatter(p,.052,.002*(1.-path)+.17*gift);
                float hue = petal.x;
                vec3 flower = hue < .5 ? vec3(.80,.27,.015) : hue < .72 ? vec3(.80,.50,.03) : hue < .82 ? vec3(.5,.03,.03) : vec3(.70,.63,.49);
                base = mix(base,flower,step(.001,hue)*(1.-smoothstep(.26,.34,petal.y))*(1.-smoothstep(.012,.05,aa))*.93);
                vec2 corn = scatter(p+vec2(3.1,1.7),.021,.2*fed);
                base = mix(base,vec3(.62,.50,.27),step(.001,corn.x)*(1.-smoothstep(.2,.3,corn.y))*(1.-smoothstep(.004,.018,aa))*.9);
                vec2 lime = scatter(p+vec2(5.3,.9),.125,.34*fed);
                float splash = step(.001,lime.x)*(1.-smoothstep(.10,.2+.12*lime.x,lime.y+.2*(grit-.5)))*(1.-smoothstep(.03,.1,aa));
                base = mix(base,vec3(.55,.53,.48),splash*.62);
            }
        } else if (square < 22. || aisle < 3.2) {
            bool border = (square > 19.8 && aisle > 3.2) || square < 10.;
            vec2 q = local + (fleck.rg-.5)*.004;
            const float course = .1725;
            // Soldier courses bound the diagonal brick fields. Two consecutive
            // phases of each four-cell diagonal share one rectangular paver.
            bool banding = abs(abs(q.x)-13.) < course;
            vec2 tile;
            vec2 size;
            if (border || banding) {
                size = border ? vec2(.68,.46) : vec2(2.,1.)*course;
                tile = q/size;
                if (border) tile.x += mod(floor(tile.y),2.)*.5;
                else tile.x = (abs(q.x)-13.)/size.x+.5;
            } else {
                vec2 grid = vec2(q.x+q.y,q.y-q.x)*(.70710678/course);
                vec2 cell = floor(grid);
                float phase = mod(cell.x-cell.y,4.);
                size = vec2(2.,1.)*course;
                if (phase >= 2.) {
                    grid = grid.yx;
                    cell = cell.yx;
                    phase = 3.-phase;
                }
                tile = vec2(cell.x-phase+.5*(fract(grid.x)+phase),grid.y);
            }
            vec2 seam = (.5-abs(fract(tile)-.5))*size;
            float close = 1.-smoothstep(.014,.092,aa);
            float gap = .004+.003*smoothstep(.57,.87,fleck.b);
            joint = (1.-smoothstep(gap-aa,gap+aa,min(seam.x,seam.y)))*close;
            vec3 clay = border ? vec3(.26,.205,.168) : vec3(.295,.125,.076);
            base = clay * (.95 + close*(.32*block_hash(floor(tile))-.15)-.46*joint);
            gravel_weight = 0.;
            slate_weight = border ? 1. : 0.;
            slate_scale = 1. / 2.9;
            slate_uv = p * slate_scale;
            float pores = fired_grain(clay_face(brick, tile, block_hash(floor(tile)), aa)) * close;
            if (border) {
                base *= .73 + 1.16 * textureGrad(slate, slate_uv, plan_dx * slate_scale, plan_dy * slate_scale).rgb;
                texture_height = 0.;
            } else {
                base *= .95 + .76 * pores + .13 * drift.r;
                texture_height = .003 * pores;
            }
            rough = border ? .7 : .83;
            relief = .17;
            basin = .18*joint;
        }
    } else if (kind == 3. || kind == 4.) {
        // Gravel stands proud of the fines where the wheel paths have washed out.
        float stones = smoothstep(.31,.73, .42*height+.35*drift.g+.23*fleck.b +
            (kind==4. ? .15 : -.15)+.15*wash-.21*traffic);
        vec3 soil = mix(vec3(.175,.097,.051),vec3(.39,.267,.153),.55*macro.b+.45*drift.g);
        base = mix(soil,chips*1.14,stones) * (1.-.24*traffic);
        base *= mix(vec3(1.),vec3(.56,.44,.32),rain*(1.-stones));
        rough = .93 - .19*rain;
        gravel_weight = .25 + .75 * stones;
        texture_height = .002 * grit * (1. - stones);
        relief = .3 + .55*stones;
    } else if (kind == 0.) {
        // Turn the coarse scan through a non-cardinal angle. Disturb the
        // repeat slowly, never in screen space or along a moving wheel.
        vec2 road = p + .72 * (drift.rg - .5);
        vec3 tar = texture(asphalt, road / 3.7).rgb;
        vec2 worn = mat2(vec2(.8,.6), vec2(-.6,.8)) * road / 6.7;
        base = mix(tar, texture(asphalt, worn).rgb, .15 + .36 * macro.r);
        float grit_top = sqrt(max(0., dot(base, vec3(.27, .63, .10))));
        texture_height = .006 * grit_top * (1. - .42 * traffic);
        base = base*.8 + vec3(.026,.026,.027);
        base *= 1.-.19*traffic*(.58+.42*drift.r);
        float loose = smoothstep(.30,.73,wash*.76+.22*height+.19*fleck.g);
        base = mix(base,vec3(.22,.15,.087)+chips*.34,loose*dust_scale*(1.-.64*rain));
        relief = .11 + .52*loose;
        gravel_weight = loose;
        rough = .74 + .15*loose - .11*traffic + .32 * (.36 - grit_top);
        if (dist < 65.) {
            // Warped, interrupted bitumen fissures taper out before the next repair.
            vec2 q = p + (drift.gb-.5)*.42 + (fleck.rg-.5)*.082 +
                .023*(texture(grain,p/2.95).rg-.5);
            float split = abs(texture(grain,q/108.).r-.48);
            float fissure = (1.-smoothstep(.0008,.006+aa*.12,split)) *
                smoothstep(.46,.79,.64*drift.r+.28*fleck.b+.12*grit) * near_weight;
            base *= 1.-.56*fissure;
            texture_height -= .0025 * fissure;
            // Small aggregate loss and short, disconnected chips beside the paint.
            base = mix(base,vec3(.075,.054,.044)+chips*.19,
                loose*smoothstep(.57,.74,.56*fleck.g+.44*grit)*.76);
            float stain = (1.-smoothstep(.16,.27,drift.b+.05*fleck.b)) * (.16+.84*traffic);
            base *= 1.-.32*stain;
            gloss = stain*.38;
        }
        // Thin broken paint stays flush with the support even on the crown.
        float edge = band(margin-.29,.046,aa)*smoothstep(8.,10.,end);
        float line = band(lateral,.056,aa)*band(mod(UV.y+4.,8.)-4.,1.85,aa)*inner;
        float zebra = band(end-10.,1.28,aa)*band(mod(UV.x+UV2.x-.575,.85)-.425,.22,aa)*
            smoothstep(.6,.7,margin)*step(90.,UV2.y);
        float paint = smoothstep(.19,.62,.47*drift.g+.25*fleck.r+.28*grit) *
            (1.-smoothstep(.05,.24,aa)) * (.62+.29*macro.b);
        if (UV2.x > 4.) {
            base = mix(base,vec3(.71,.385,.066),paint*edge);
            base = mix(base,vec3(.81,.758,.61),paint*max(line,zebra));
        }
    } else {
        bool clay = kind==2.;
        bool stone = kind==1.;
        vec2 size = clay ? vec2(.236,.118) : (stone ? vec2(.46,.29) :
            (kind==7. ? vec2(.34,.88) : vec2(.94,1.27)));
        vec2 pos = UV + (fleck.rg-.5)*(clay ? .003 : .006);
        float row = floor(pos.y/size.y);
        if (stone) size.x *= .75+.54*block_hash(vec2(row,code+11.));
        if (stone || clay) pos.x += size.x*(mod(row,2.)*.5+.11*block_hash(vec2(row,code)));
        vec2 grid = pos/size;
        vec2 edge = (.5-abs(fract(grid)-.5))*size;
        float bevel = min(edge.x,edge.y);
        vec2 id = floor(grid);
        float tint = block_hash(id);
        float seam = (clay ? .004 : .0075) + .008*smoothstep(.58,.82,fleck.b);
        float sink = smoothstep(.72,.93,tint)*.009;
        float close = 1.-smoothstep(.025,.11,aa);
        // Offset recessed joints along the sightline. Limit at grazing angles.
        vec3 look = (INV_VIEW_MATRIX * vec4(VIEW,0.)).xyz;
        vec2 dx = dFdx(p);
        vec2 dy = dFdy(p);
        float det = dx.x*dy.y - dx.y*dy.x;
        vec2 local_look = vec2(0.);
        if (abs(det) > 0.00000001) {
            local_look = (dFdx(UV)*(dy.y*look.x-dy.x*look.z) + dFdy(UV)*(dx.x*look.z-dx.y*look.x)) / det;
        }
        vec2 shift = local_look * (joint_depth + sink) * (1.-smoothstep(.0,.017,bevel)) / max(.38,look.y);
        vec2 rim = (.5-abs(fract(grid+shift/size)-.5))*size;
        joint = (1.-smoothstep(seam-aa,seam+aa,min(rim.x,rim.y)))*close;
        if (clay) {
            vec3 face = clay_face(brick, grid, tint, aa);
            base = mix(vec3(.37,.118,.057), face, close * .48);
            texture_height = .0035 * fired_grain(face) * close;
        } else {
            slate_scale = 1. / 3.3;
            slate_uv = p * slate_scale + vec2(tint, fract(tint * 13.)) * .61;
            slate_weight = stone ? 1. : .53;
            vec3 stone_map = textureGrad(slate, slate_uv, plan_dx * slate_scale, plan_dy * slate_scale).rgb;
            base = mix(vec3(.295,.263,.214),stone_map,.46);
        }
        if (!clay && !stone) base = mix(base,vec3(.367,.334,.291),.44);
        base *= 1.+(tint-.5)*(stone ? .53 : .3)*close;
        base *= 1.-(stone ? .16 : .08)*(1.-scuff);
        base = mix(base,vec3(.225,.135,.071),.18*drift.r*scuff*close);
        base *= 1.-sink*13.*close;
        float moss = smoothstep(.44,.8,drift.g+.24*rain)*joint;
        base = mix(base,vec3(.046,.032,.024),joint*.79);
        base = mix(base,vec3(.047,.081,.017),moss*.81);
        base += vec3(.037)*band(bevel-.011,.004,aa)*close*(1.-joint);
        relief = .19 + .18*joint;
        rough = (stone ? .66 : .81) + .12*(tint-.5)*close;
        basin += .18*joint + sink*21.*close;
    }
    if (near_weight > 0. && UV2.x > 0. && COLOR.b > .001) {
        // Same stamp index, footprint and pitch as RoadSurface.Strip.Stamp.
        float pitch = 41.+mod(code,17.);
        float cell = floor(UV.y/pitch);
        float id = code+cell*7.;
        float feature = mod(id,4.);
        bool earth = kind==3. || kind==4.;
        if (earth) feature=0.;
        float station = cell*pitch+19.+mod(3.*id,13.);
        vec2 delta = UV-vec2((1.-2.*mod(id,2.))*(UV2.x*.5+(mod(id,3.)-1.)*.83),station);
        float vis = near_weight*COLOR.b;
        if (station <= UV2.y-16. && kind!=1. && kind!=2.) {
            if (feature==0.) {
                vec2 radius = vec2(.39,.56)+vec2(.043,.061)*mod(id,7.);
                float d = length(delta/radius)+.26*(fleck.g-.5)+.12*(grit-.5);
                float border = band(d-.79,.16,aa)*vis*smoothstep(.15,.55,grit*.32+fleck.g*.68);
                base = mix(base,chips*.56,border*.87);
                base *= 1.-.54*vis*(1.-smoothstep(.45,.83,d));
                relief += .55*border;
                gravel_weight = mix(gravel_weight, 1., border);
            } else if (feature==1.) {
                float d = length(delta);
                float lid = (1.-smoothstep(.307-aa,.31+aa,d))*vis;
                vec2 rib = mat2(vec2(.8,.6),vec2(-.6,.8))*delta;
                float crosshatch = max(band(fract(rib.x*26.)-.5,.085,aa*19.),band(fract(rib.y*26.)-.5,.085,aa*19.));
                float ring = band(d-.265,.011,aa)+band(d-.304,.01,aa);
                base = mix(base,vec3(.081,.069,.061)*(.76+crosshatch*.49-.59*ring),lid);
                metallic = lid*.64;
                rough = mix(rough,.55,lid);
                texture_height = mix(texture_height, .0015 * (crosshatch - ring), lid);
                gravel_weight *= 1. - lid;
            } else if (feature==2. && kind==0.) {
                float d = max(abs(delta.x),abs(delta.y)*.49)+.11*(fleck.g-.5);
                float repair = (1.-smoothstep(.83,.88,d))*vis;
                vec3 patch = texture(asphalt,p.yx/2.82).rgb;
                base = mix(base,patch*.62,repair*.92);
                texture_height = mix(texture_height, .006 * sqrt(patch.g), repair);
                base *= 1.-.51*band(d-.86,.022,aa)*vis;
            }
        }
        // Narrow open gutter with iron gratings at intervals. Keep the vehicle lane clear.
        float drain = band(margin-.127,.107,aa)*vis;
        float grate = band(mod(UV.y+code,23.)-9.,.48,aa);
        float bars = band(fract(UV.y*13.)-.5,.132,aa*11.)*grate;
        base = mix(base,mix(vec3(.035,.025,.02),vec3(.167,.14,.12),bars),drain*(.64+.36*grate));
        basin += drain*.29;
    }
    // The rolling, world-aligned splat clipmaps contain sparse edge spills, oil and braking marks.
    if (dist < 45. && UV2.x > 0.) {
        vec2 small = (p-near_origin)/32.;
        vec2 large = (p-far_origin)/128.;
        float inner_weight = 1.-smoothstep(.31,.47,max(abs(small.x-.5),abs(small.y-.5)));
        float outer_weight = 1.-smoothstep(.34,.48,max(abs(large.x-.5),abs(large.y-.5)));
        vec3 marks = mix(texture(far_wear,large).rgb,texture(near_wear,small).rgb,inner_weight);
        marks *= outer_weight*near_weight*(.69+.38*fleck.g);
        float spill = smoothstep(.12,.59,marks.r+.13*(grit-.5));
        base *= 1.-.33*spill-.35*marks.g-.29*marks.b;
        rough = max(.27,rough-.39*spill-.29*marks.g);
    }
    float standing = 0.;
    vec2 market = p - vec2(-472.,-62.);
    if (dot(market,market) < 6400.) {
        float out_of = asan(market);
        if (out_of < 0.) {
            // Worn grey flags laid askew, rounded by feet, split and patched with cement.
            vec2 q = mat2(vec2(.82,.572),vec2(-.572,.82))*p + (fleck.rg-.5)*.03;
            float course = floor(q.y/.42);
            float width = .52+.36*block_hash(vec2(course,3.));
            q.x += width*block_hash(vec2(course,7.));
            vec2 cell = vec2(floor(q.x/width),course);
            vec2 size = vec2(width,.42);
            vec2 e = (.5-abs(fract(q/size)-.5))*size;
            float rim = min(e.x,e.y);
            float id = block_hash(cell);
            float close = 1.-smoothstep(.03,.16,aa);
            float gap = .007+.012*smoothstep(.5,.8,fleck.b);
            float seam = (1.-smoothstep(gap-aa*.7,gap+aa*.7+.004,rim))*close;
            slate_scale = 1. / 2.6;
            slate_uv = p * slate_scale + id * .37;
            slate_weight = 1.;
            gravel_weight = 0.;
            texture_height = 0.;
            vec3 face = textureGrad(slate, slate_uv, plan_dx * slate_scale, plan_dy * slate_scale).rgb;
            base = mix(vec3(.30,.262,.215),face*1.1,.45);
            base *= .82+.36*id*close+.22*(drift.g-.5);
            base = mix(base,vec3(.22,.12,.075),.7*step(.93,id)*close); // A brick patch here and there
            base = mix(base,vec3(.235,.225,.205),step(id,.05)*close*.8); // and cement
            base *= 1.-.68*seam;
            base += .045*(1.-smoothstep(.0,.03,rim-gap))*(1.-seam)*close;
            // Trodden peel, mud and old betel along the stalls; clean, polished stone where people walk.
            float edge = smoothstep(-3.4,-.6,out_of);
            float mud = smoothstep(.40,.78,drift.b*.5+macro.g*.2+fleck.g*.28+.2*edge);
            base = mix(base,vec3(.085,.062,.042),mud*.62);
            rough = .74-.14*(1.-mud);
            relief = .13+.12*seam;
            joint = seam;
            metallic = 0.;
            basin = .15*seam;
            // Washing water in the hollows, wet long before any rain.
            float hollow = smoothstep(.60,.70,texture(grain,p/62.).g*.62+drift.r*.3+.12*fleck.g);
            float damp = smoothstep(.50,.66,texture(grain,p/62.).g*.62+drift.r*.3+.12*fleck.g);
            base *= 1.-.34*damp;
            rough = mix(rough,.42,damp);
            standing = hollow*(.55+.45*seam)*smoothstep(.0,-.5,out_of);
            // Marigold petals, straw and leaf scraps, thickest by the shrines and stalls.
            vec2 g = p/.075;
            vec2 at = floor(g);
            float drop = block_hash(at);
            vec2 c = fract(g)-.5-.3*(vec2(block_hash(at+7.),block_hash(at+13.))-.5);
            float turn = drop*70.;
            c = mat2(vec2(cos(turn),sin(turn)),vec2(-sin(turn),cos(turn)))*c;
            float shrine = exp(-.045*min(min(dot(market-vec2(1.6,6.),market-vec2(1.6,6.)),
                dot(market-vec2(-3.9,-4.),market-vec2(-3.9,-4.))),dot(market-vec2(8.3,-3.),market-vec2(8.3,-3.))));
            float amount = .010+.05*shrine+.022*edge;
            float petal = step(1.-amount,drop)*(1.-smoothstep(.24,.3,length(c*vec2(1.,2.1))))*(1.-smoothstep(.02,.06,aa));
            float hue = block_hash(at+31.);
            vec3 flower = hue < .55 ? vec3(.80,.27,.015) : hue < .72 ? vec3(.80,.50,.03) : hue < .88 ? vec3(.10,.15,.03) : vec3(.36,.26,.12);
            base = mix(base,flower,petal*.92);
            standing *= 1.-petal;
        }
    }
    float water = 0.;
    if (city_weather.y > .001 && exposed > 0.) {
        float depression = smoothstep(.11,.41,basin+.15*(drift.b-.5)+.06*(fleck.g-.5));
        float hollows = smoothstep(.08,.89,city_weather.y)*depression;
        if (dist < 36. && city_weather.y > .035)
            hollows = max(hollows, city_pool(p, aa) * (1. - smoothstep(20., 36., dist)));
        water = hollows * exposed * level;
    }
    // Per-slab offsets never move with the camera. Explicit gradients keep
    // the change of atlas position at a joint out of the mip calculation.
    vec2 stone_slope = vec2(0.);
    if (near_weight > 0. && slate_weight > 0.) {
        vec2 sx = plan_dx * slate_scale, sy = plan_dy * slate_scale;
        stone_slope = (textureGrad(slate_normal, slate_uv, sx, sy).rg - .5) * slate_weight;
        float finish = textureGrad(slate_rough, slate_uv, sx, sy).r;
        rough += .29 * (finish - .72) * slate_weight * near_weight * (1. - joint);
    }
    if (near_weight > 0. && gravel_weight > 0.) {
        stone_slope += (textureGrad(pebbles, rubble_uv, plan_dx / 2.95, plan_dy / 2.95).rg - .5) * gravel_weight;
    }
    // Project the aggregate, clay and recessed joints into the same x/z
    // tangent frame. Flat gradients stay flat, even on a steep street.
    float micro = texture_height - .0017 * joint;
    float hx = dFdx(micro), hy = dFdy(micro);
    float area = plan_dx.x * plan_dy.y - plan_dx.y * plan_dy.x;
    vec2 gradient = vec2(hx * plan_dy.y - hy * plan_dx.y, hy * plan_dx.x - hx * plan_dy.x)
        * sign(area) / max(abs(area), .00000001);
    float wet = rain*(.45+.31*drift.g+.21*scuff);
    base *= .69+.18*grit+.18*drift.g+.25*macro.r;
    base *= 1.-.28*wet;
    water = max(water,standing);
    ALBEDO = mix(base,base*.36+vec3(.012,.018,.022),water);
    METALLIC = metallic;
    ROUGHNESS = mix(clamp(rough+.12*(grit-.5)-.43*wet-gloss,.17,.98),.045,water);
    SPECULAR = .36+.14*wet+.245*water;
    float depth = near_weight * (1. - .95 * water);
    vec2 bump = tilt - clamp(gradient, vec2(-.27), vec2(.27));
    vec2 bevel = (stone_slope * vec2(1., -1.) * (relief + .22 * joint) + .5 * bump) * depth;
    if (dist < 14. && city_weather.x > .001 && exposed > 0. && level > .1) {
        vec2 ripple = city_ripples(p) * exposed * level * (.22 + .78*water) * (1.-smoothstep(8.,14.,dist));
        bevel += .5 * ripple;
    }
    NORMAL_MAP = vec3(.5 + bevel / max(1., length(bevel) / .46), 1.);
    NORMAL_MAP_DEPTH = 1.;
    // The shade of the square is lit by what the sun strikes round it.
    EMISSION = ALBEDO*square_light*.2*facing;
}
