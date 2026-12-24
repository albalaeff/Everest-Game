shader_type spatial;
render_mode diffuse_burley, cull_disabled;

// Ground only. Road vertices carry material, local water depth, stamp weight and
// segment seed. UV is (crossfall, station) in metres, UV2 is (half width, length).
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform sampler2D asphalt : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D gravel : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D slate : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D brick : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D pebbles : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D near_wear : repeat_disable, filter_linear;
uniform sampler2D far_wear : repeat_disable, filter_linear;
uniform sampler2D lanes : repeat_disable, filter_linear;
uniform vec2 near_origin;
uniform vec2 far_origin;
uniform float rain : hint_range(0, 1);
uniform float dust_scale : hint_range(0, 1) = .84;
uniform float joint_depth : hint_range(0, .02) = .009;
varying vec3 world;
varying flat float kind;
varying flat float code;

void vertex() {
    world = VERTEX;
    kind = round(COLOR.r * 8.);
    code = round(COLOR.a * 255.);
    TANGENT = normalize(cross(NORMAL, vec3(0.,0.,1.)));
    BINORMAL = normalize(cross(TANGENT, NORMAL));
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
void fragment() {
    vec2 p = world.xz;
    float dist = length(VERTEX);
    float near_weight = 1. - smoothstep(18., 45., dist);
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
    vec3 chips = texture(gravel, p/2.95 + macro.rg*.067).rgb;
    float height = texture(pebbles,p/2.95).g;
    float scuff = smoothstep(.14,.83,.44*drift.b+.22*grit+.34*fleck.r);
    float basin = COLOR.g * smoothstep(.22,.69,drift.b*.78+fleck.g*.22);
    // Standing water breaks at the high points of the ruts.
    basin = max(basin, max(0., COLOR.g-.24));
    float gloss = 0.;
    float rough = .85;
    float relief = .14;
    float metallic = 0.;
    float joint = 0.;
    vec3 base;
    if (kind == 6.) {
        float bank = max(abs(p.x-477.)-9.5,abs(p.y-80.)-225.);
        float green = smoothstep(.28,.78,macro.g*.52+drift.g*.48+.23*(1.-smoothstep(0.,22.,bank)));
        vec3 grass = mix(vec3(.244,.181,.074), vec3(.061,.115,.03), green);
        float fringe = smoothstep(-34.,110.,max(abs(p.x)-745.,abs(p.y)-560.)+(macro.b-.5)*35.);
        base = mix(vec3(.236,.165,.099)*.76 + chips*.29,grass,max(fringe,.54*green));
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
            vec3 slab = clay ? vec3(.29,.10,.054)*.8+texture(brick,p/2.12).rgb*.4 :
                flag ? mix(vec3(.30,.265,.215),texture(slate,p/2.9).rgb,.42) :
                mix(vec3(.335,.31,.275),texture(asphalt,p/4.3).rgb*1.7,.3);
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
        vec2 stupa = p - vec2(619.,-400.);
        // The square round the stupa and its four lanes: BoudhaPlan.cs has the same sizes.
        float around = length(stupa);
        bool ring = around < 67. || (min(abs(stupa.x),abs(stupa.y)) < 4. && around > 55. && max(abs(stupa.x),abs(stupa.y)) < 88.);
        if (square < 22. || aisle < 3.2 || ring) {
            bool border = ring ? around < 50.8 : (square > 19.8 && aisle > 3.2) || square < 10.;
            vec2 q = (ring ? stupa : local) + (fleck.rg-.5)*.004;
            float course = ring ? .135 : .1725;
            // Soldier courses bound the diagonal brick fields. Two consecutive
            // phases of each four-cell diagonal share one rectangular paver.
            bool banding = abs(abs(q.x)-(ring ? 23. : 13.)) < course;
            vec2 tile;
            vec2 size;
            if (border || banding) {
                size = border ? vec2(.68,.46) : vec2(2.,1.)*course;
                tile = q/size;
                if (border) tile.x += mod(floor(tile.y),2.)*.5;
                else tile.x = (abs(q.x)-(ring ? 23. : 13.))/size.x+.5;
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
            vec3 clay = border ? vec3(.26,.205,.168) : (ring ? vec3(.34,.225,.169) : vec3(.295,.125,.076));
            base = clay * (.95 + close*(.32*block_hash(floor(tile))-.15)-.46*joint);
            base *= .89+.20*texture(brick,p/2.12).r+.13*drift.r;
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
        relief = .3 + .55*stones;
    } else if (kind == 0.) {
        vec3 tar = texture(asphalt,p/3.7).rgb;
        base = mix(tar,texture(asphalt,vec2(p.y,-p.x)/6.7).rgb,.3*macro.r+.1);
        base = base*.8 + vec3(.026,.026,.027);
        base *= 1.-.19*traffic*(.58+.42*drift.r);
        float loose = smoothstep(.30,.73,wash*.76+.22*height+.19*fleck.g);
        base = mix(base,vec3(.22,.15,.087)+chips*.34,loose*dust_scale*(1.-.64*rain));
        relief = .11 + .52*loose;
        rough = .74 + .15*loose - .11*traffic;
        if (dist < 65.) {
            // Warped, interrupted bitumen fissures taper out before the next repair.
            vec2 q = p + (drift.gb-.5)*.42 + (fleck.rg-.5)*.082 +
                .023*(texture(grain,p/2.95).rg-.5);
            float split = abs(texture(grain,q/108.).r-.48);
            float fissure = (1.-smoothstep(.0008,.006+aa*.12,split)) *
                smoothstep(.46,.79,.64*drift.r+.28*fleck.b+.12*grit) * near_weight;
            base *= 1.-.56*fissure;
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
        float zebra = band(UV.y-10.,1.28,aa)*band(mod(UV.x+UV2.x-.575,.85)-.425,.22,aa)*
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
        vec3 stone_map = texture(slate,p/3.3).rgb;
        base = mix(vec3(.295,.263,.214),stone_map,.39);
        if (clay) base = vec3(.29,.094,.049)*.82 + texture(brick,p/2.12).rgb*.44;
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
            } else if (feature==1.) {
                float d = length(delta);
                float lid = (1.-smoothstep(.307-aa,.31+aa,d))*vis;
                vec2 rib = mat2(vec2(.8,.6),vec2(-.6,.8))*delta;
                float crosshatch = max(band(fract(rib.x*26.)-.5,.085,aa*19.),band(fract(rib.y*26.)-.5,.085,aa*19.));
                float ring = band(d-.265,.011,aa)+band(d-.304,.01,aa);
                base = mix(base,vec3(.081,.069,.061)*(.76+crosshatch*.49-.59*ring),lid);
                metallic = lid*.64;
                rough = mix(rough,.55,lid);
            } else if (feature==2. && kind==0.) {
                float d = max(abs(delta.x),abs(delta.y)*.49)+.11*(fleck.g-.5);
                float repair = (1.-smoothstep(.83,.88,d))*vis;
                base = mix(base,texture(asphalt,p.yx/2.82).rgb*.62,repair*.92);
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
            vec3 face = texture(slate,p/2.6+id*.37*close).rgb;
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
    float water = smoothstep(.48,.97,rain)*smoothstep(.11,.41,basin+.15*(drift.b-.5)+.06*(fleck.g-.5));
    float wet = rain*(.45+.31*drift.g+.21*scuff);
    base *= .69+.18*grit+.18*drift.g+.25*macro.r;
    base *= 1.-.28*wet;
    water = max(water,standing);
    ALBEDO = mix(base,base*.42+vec3(.017,.024,.031),water);
    METALLIC = metallic;
    ROUGHNESS = mix(clamp(rough+.12*(grit-.5)-.43*wet-gloss,.17,.98),.085,water);
    SPECULAR = .36+.14*wet+.08*water;
    NORMAL_MAP = texture(pebbles,p/2.95).rgb;
    NORMAL_MAP_DEPTH = (relief+.22*joint)*near_weight*(1.-.95*water);
}
