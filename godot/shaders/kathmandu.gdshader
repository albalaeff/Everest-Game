shader_type spatial;
render_mode cull_disabled, diffuse_burley;
#include "res://shaders/city_weather.gdshaderinc"
#include "res://shaders/shop_signs.gdshaderinc"
#include "res://shaders/cloth_scan.gdshaderinc"
uniform sampler2D stone_cut : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform sampler2D brick : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D asphalt : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D plaster : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D shutter : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D joinery : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform float dusk = 0.0;
uniform float outage = 0.0;
uniform float rainfall = 0.0;
uniform float facade_range = 165.0;
varying flat vec3 shell;
varying flat vec2 fitting;
varying vec3 world;
varying vec2 wall;
varying flat float kind;
varying float up;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec3 n = abs(NORMAL);
    vec3 p = VERTEX * vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    wall = vec2(n.x > n.z ? p.z : p.x, world.y - INSTANCE_CUSTOM.r);
    up = n.y;
    kind = round(COLOR.a * 15.0);
    vec2 origin = MODEL_MATRIX[3].xz;
    fitting = vec2(INSTANCE_CUSTOM.g, fract(dot(floor(origin / 55.), vec2(.37,.73))));
    // Only the permanent occupied shells carry a negative profile.
    shell = vec3(0.);
    if (INSTANCE_CUSTOM.g < 0. && up < .55 && (kind == 1. || kind == 9.)) {
        float code = -INSTANCE_CUSTOM.g;
        float count = floor(mod(code, 10000.) / 1000.);
        float front = NORMAL.z > .9 ? 1. : 0.;
        if (n.x > .9) count = code > 10000. ? 2. : 3.;
        shell = vec3(mod(code, 1000.) / 100., count, front);
        UV.x = .5 + (n.x > .9 ? VERTEX.z : VERTEX.x);
    }
    if (kind == 14.) {
        fitting.x = fract(dot(floor(vec3(origin, MODEL_MATRIX[3].y) * .75), vec3(.325,.731,.441)));
        UV = VERTEX.xy + .5;
    }
    if (kind == 15.) {
        if (n.z > .9) {
            float count = fitting.x == 0. ? max(1., round(length(MODEL_MATRIX[0].xyz) / .95)) :
                (fitting.x == 2. ? max(1., round(length(MODEL_MATRIX[0].xyz) / .84)) : 1.);
            UV = vec2((VERTEX.x + .5) * count * .25, (fitting.x + .03 + (.5 - VERTEX.y) * .94) * .25);
        } else {
            kind = 0.;
            COLOR.rgb = fitting.x == 3. ? vec3(.55) : vec3(.15,.061,.031);
        }
    }
    if (kind == 13.) {
        if (n.z > .9) UV = lettering_uv(VERTEX, NORMAL, INSTANCE_CUSTOM.g);
        else kind = 0.; // Folded metal or wood edge
    }
}
float hash(vec2 p) { return fract(sin(dot(p,vec2(13.71,78.13))) * 1597.23); }
void fragment() {
    vec2 uv = up > 0.6 ? world.xz : wall;
    vec2 face_dx = dFdx(uv), face_dy = dFdy(uv);
    float detail = 1. - smoothstep(.006, .036, max(length(face_dx), length(face_dy)));
    float grit = texture(grain,uv * 0.38).r;
    float patina = texture(grain,uv * 0.021).g;
    float cloud = texture(grain,uv * 0.003).b;
    vec3 paint = pow(COLOR.rgb,vec3(2.15));
    float wear = 0.78 + grit*0.17 + patina*0.18 + cloud*0.09;
    float rough = 0.82;
    float power = dusk * (1. - outage * step(.16, fitting.y));
    float relief = 0.0;
    if (kind == 15.) {
        vec3 trim = texture(joinery, UV).rgb;
        paint *= trim;
        relief = trim.g * .009;
        rough = .64;
    }
    if (kind == 13.) {
        paint = texture(signs, UV).rgb;
        // A little sun bleaching and streaking, with the same light and shadows as the wall.
        paint = mix(paint, vec3(.52, .45, .34), .012 + .06 * cloud * patina);
        wear *= .95 + .1 * texture(grain, uv * vec2(.08, .006)).g;
        rough = .54;
        // Only the painted light portions of selected cases are translucent.
        EMISSION = paint * power * (fitting.x >= 40. ? 1.65 : .71) * smoothstep(.16,.71,max(paint.r,paint.g));
    } else if (kind == 1.0) {
        vec3 fired = texture(brick, vec2(uv.x, -uv.y) / vec2(1.44, 1.64)).rgb;
        paint = fired * (0.33 + paint * 1.46);
        // Mortar is less saturated. Keep its depth independent of the wall tint.
        float bond = smoothstep(.048, .175, fired.r - fired.g);
        relief = .0038 * bond + .0028 * fired.r;
        wear *= 0.62+0.38*smoothstep(.04,.31,fract(wall.y/3.1));
    } else if (kind == 12.0) {
        // Unpaved ground. Between the built plots, dry winter grass takes over
        // towards the fields. The irrigated banks remain greener than the lots.
        float margin = max(abs(world.x)-745.0,abs(world.z)-560.0);
        float bank = max(abs(world.x-477.0)-9.5,abs(world.z-80.0)-225.0);
        float wet = 1.0-smoothstep(0.0,22.0,bank + (patina-.5)*8.0);
        float green = smoothstep(.20,.80,cloud*.55 + patina*.45 + .22*wet);
        vec3 grass = mix(vec3(.245,.192,.076),vec3(.062,.12,.026),green);
        float edge = smoothstep(-30.,125.,margin + (cloud-.5)*40.);
        paint = mix(paint,grass,max(wet, .28*green + .72*edge));
        wear = .51 + .34*cloud + .36*patina + .27*grit;
        rough = .92 - .18*wet;
    } else if (kind == 5.0 || kind == 6.0) {
        vec2 t = uv / (kind == 5.0 ? vec2(0.48,0.32) : vec2(0.82));
        t.x += kind == 6.0 ? 0.0 : mod(floor(t.y),2.0) * 0.5;
        vec2 joint = abs(fract(t)-0.5);
        float edge = smoothstep(0.451,0.49,max(joint.x,joint.y));
        float close = 1.0-smoothstep(0.24,0.9,length(fwidth(t)));
        wear *= mix(1.0,0.78 + 0.44*hash(floor(t)),close);
        paint = mix(paint, paint*0.34, edge * close * 0.72);
        vec2 cut = uv / 2.1 + .53 * hash(floor(t));
        vec3 stone = textureGrad(stone_cut, cut, face_dx / 2.1, face_dy / 2.1).rgb;
        float grain_face = clamp(dot(stone, vec3(.3,.58,.12)) - .26, -.22, .33) * close;
        float fired = kind == 6. ? .35 : 1.;
        paint *= 1. + 1.22 * grain_face * fired;
        relief = (.003 + .004 * grain_face * fired - .0027 * edge) * close;
        rough = (kind == 6. ? .36 : .79) + .14 * edge * close - .31 * grain_face;
    } else if (kind == 2.0 || kind == 14.) {
        vec3 ray = reflect(-VIEW,NORMAL);
        float horizon = (INV_VIEW_MATRIX * vec4(ray,0.)).y;
        paint += vec3(0.085,0.14,0.19) * smoothstep(-0.2,0.85,horizon);
        paint *= 0.67+0.33*smoothstep(0.05,0.30,fract(wall.y/3.1));
        float damp = max(Wetness, .4 * rainfall);
        if (damp > 0. && length(VERTEX) < 24.) damp *= city_exposure(world);
        rough = mix(.22, .12, damp);
        if (kind == 14.) {
            float reveal = smoothstep(0., .09, min(min(UV.x,1.-UV.x),min(UV.y,1.-UV.y)));
            float blinds = step(.58 + .28*fitting.x, UV.y);
            float light = step(.43,fitting.x) * power;
            paint *= (.62 + .38 * reveal) * (.8 + .26 * fitting.x);
            EMISSION = mix(vec3(1.,.51,.19),vec3(.69,.78,.85),step(.88,fitting.x))
                * light * reveal * (.49 + .19 * sin(21.*UV.x + fitting.x)) * (1.-.72*blinds);
        }
    } else if (kind == 3.0 || kind == 11.0) {
        paint = mix(paint,texture(asphalt,uv/3.5).rgb,0.8);
        relief = .006 * sqrt(max(.0, paint.g)) * detail;
        rough = .79 - .31 * (paint.g - .14);
        wear *= 0.7 + 0.32*grit + 0.24*patina + 0.15*cloud;
        wear *= 1.0 - 0.32*smoothstep(0.82,0.91,texture(grain,uv*0.008).r);
        // Street UVs are in metres from the centre line and start junction.
        // Paint follows the pavement without a second, almost coplanar mesh.
        if (kind == 11.0) {
            float end = min(UV.y, UV2.y - UV.y);
            float across = abs(UV.x);
            float aa = max(0.005, fwidth(UV.x) * 0.55);
            float fade = 1.0 - smoothstep(0.05, 0.25, aa);
            float edge = 1.0 - smoothstep(0.045-aa, 0.045+aa, abs(across-UV2.x+0.29));
            if (end > 8.5) paint = mix(paint, vec3(0.79,0.40,0.06), edge * fade);
            if (UV2.x > 4.0 && end > 6.0) {
                float dash = 1.0 - smoothstep(0.05-aa, 0.05+aa, across);
                if (abs(mod(UV.y+4.0,8.0)-4.0) < 1.9) paint = mix(paint, vec3(0.85,0.78,0.63), dash * fade);
                if (UV2.y > 90.0 && abs(UV.y-10.0) < 1.3 && across < UV2.x-0.65) {
                    float stripe = abs(mod(UV.x+UV2.x-0.575,0.85)-0.425);
                    paint = mix(paint, vec3(0.85,0.78,0.63), 1.0-smoothstep(0.225-aa,0.225+aa,stripe));
                }
            }
        }
    } else if (kind == 4.0) {
        vec2 roll = vec2(uv.x/2.3, -uv.y/(32.*.085));
        vec3 enamel = texture(shutter, roll).rgb;
        paint = (paint*2.7+0.13)*enamel;
        float rib = .5 - .5 * cos(TAU * 32. * roll.y);
        wear *= .85 + .17 * (rib - .5) * detail;
        relief = (.006 * rib + .002 * enamel.g) * detail;
        float damp = Wetness;
        if (damp > 0. && length(VERTEX) < 24.) damp *= city_exposure(world);
        rough = .56 - .16 * damp - .22 * (enamel.g - .3);
        wear *= 1. - .12 * damp;
    } else if (kind == 7.0) {
        wear = 0.56 + 0.35*grit + 0.59*patina;
    } else if (kind == 8.0) {
        EMISSION = paint * (1.35 * power + .04);
    } else if (kind == 9.0) {
        paint *= mix(vec3(.86), texture(plaster,uv/3.95).rgb*2.7, .52);
        float pores = detail * (texture(plaster, uv.yx * 1.1).g - .38);
        paint *= 1. + .56 * pores;
        relief = .001 + paint.g * .006 + pores * .002;
        wear *= 0.64+0.36*smoothstep(.03,.25,fract(wall.y/3.1));
    } else if (kind == 10.0) {
        vec3 fibres = scanned_fabric(uv, 2);
        wear *= .83 + .2 * cos(uv.x * 76.) * detail + .15 * step(.82,fract(uv.y*5.)) + .47 * fibres.b;
        relief = .0008 * (1. + fibres.b);
        rough = .89 - .09 * fibres.b;
        paint += vec3(.32,.23,.09)*step(.76,fract(abs(uv.y*3.1)))*step(.59,fract(uv.x*19.));
    }
    // The Patan forecourt follows the existing graded ground. No extra
    // floor, depth offset or change to the walking surface at its seams.
    if (kind == 12. && up > .6) {
        vec2 local = world.xz - vec2(-55.,412.);
        vec2 approach = vec2(22.,-42.);
        float along = clamp(dot(local,approach)/dot(approach,approach),0.,1.);
        float aisle = length(local-approach*along);
        float square = max(abs(local.x),abs(local.y));
        if (square < 22. || aisle < 3.2) {
            bool border = (square > 19.8 && aisle > 3.2) || square < 10.;
            vec2 tile = world.xz / (border ? vec2(.68,.46) : vec2(.345,.1725));
            tile.x += mod(floor(tile.y),2.)*.5;
            vec2 joint = abs(fract(tile)-.5);
            float aa = clamp(length(fwidth(tile)),.014,.5);
            float seam = smoothstep(.47-aa*.52,.48+aa*.52,max(joint.x,joint.y));
            float close = 1.-smoothstep(.15,.5,aa);
            vec3 clay = border ? vec3(.26,.205,.168) : vec3(.295,.125,.076);
            paint = clay * (.95 + close*(.28*hash(floor(tile))-.12-.36*seam));
            wear = .82 + .23*patina + .14*grit;
            rough = .83;
        }
    }
    if (up < 0.55 && kind != 8.0) wear *= mix(0.37,1.,smoothstep(0.,0.82+0.56*patina,wall.y));
    if ((kind == 9. || kind == 1.) && up < .55) {
        // Projected weather masks follow the sill. Localised flaking, moss,
        // rain streaks under coping and fine fissures stay on the wall surface.
        float streak = texture(grain, uv * vec2(.073,.004)).r;
        float damp = 1. - smoothstep(.14,1.1 + .83*patina,wall.y);
        float peel = smoothstep(.71,.81,.47*patina + .28*cloud + .25*grit + damp*.14);
        float hair = abs(sin(uv.x*2.7 + sin(uv.y*3.)*.28 + patina*.72 + grit*.10));
        float crack = (1.-smoothstep(.004,.027+fwidth(uv.x),hair)) * smoothstep(.63,.8,cloud)
            * (1.-smoothstep(8.,23.,length(VERTEX)));
        paint = mix(paint, vec3(.21,.17,.13), peel * (kind == 9. ? .76 : .21));
        paint = mix(paint,vec3(.074,.10,.043),damp * smoothstep(.39,.75,patina)*.77);
        wear *= (1.-.36*crack) * (1.-.21*smoothstep(.72,.93,streak) * cloud);
        // Water gathers along the existing streaks. Keep the inset lintels
        // and returns behind a shelter at their dry colour and roughness.
        float water = max(Wetness, .4 * rainfall);
        if (water > 0. && length(VERTEX) < 24.) water *= city_exposure(world);
        water *= .48 + .52 * smoothstep(.47, .8, streak * .75 + .25 * cloud);
        rough = .87 - .21 * water;
        wear *= 1. - .17 * water;
    }
    // Window impostors on rear and flank walls. The front layer fades in on
    // the same solid shell as detailed window instances leave the range.
    if (shell.x > 0. && wall.y >= 3.18) {
        vec2 cell = vec2(UV.x * shell.y, (wall.y-3.18) / shell.x);
        vec2 pane = abs(fract(cell)-.5);
        // Close the transition one 72 m cell half-diagonal before the
        // batch range. The foreground frames cover these inset panes.
        float mask = shell.z > .5 ? smoothstep(facade_range-72.,facade_range-53.,length(VERTEX)) : 1.;
        float aa = clamp(length(fwidth(cell))*.38,.004,.18);
        float edge = max(pane.x,pane.y);
        float sill = 1.-smoothstep(.306-aa,.306+aa,edge);
        float cut = smoothstep(.024-aa,.024+aa,pane.x) * (1.-smoothstep(.26-aa,.26+aa,edge));
        float room = hash(floor(cell) + floor(fitting.y * 59.));
        vec3 recess = mix(vec3(.073,.057,.044), vec3(.034,.061,.084) * (.66+room),cut);
        paint = mix(paint,recess,mask*sill);
        EMISSION += vec3(.49,.26,.092) * power * mask * cut * step(.67,room);
    }
    vec3 dp1 = dFdx(VERTEX);
    vec3 dp2 = dFdy(VERTEX);
    vec3 r1 = cross(dp2,NORMAL);
    vec3 r2 = cross(NORMAL,dp1);
    float det = dot(dp1,r1);
    vec3 slope = (dFdx(relief)*r1 + dFdy(relief)*r2) * sign(det) / max(.000001,abs(det));
    if (relief > 0.) NORMAL = normalize(NORMAL - clamp(slope,vec3(-.26),vec3(.26)));
    ALBEDO = paint*wear;
    ROUGHNESS = rough;
}
