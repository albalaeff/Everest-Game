extends SceneTree

# Distance-domain bake of the expedition wagon, dimensions in metres from ExpeditionBody.
# OpenGL normal convention. Occlusion is integrated against extrusion profiles, with
# reduced strength at a strip's ends and a larger contribution below overhangs.
const SIZE := 2048
var albedo := Image.create_empty(SIZE,SIZE,false,Image.FORMAT_RGB8)
var arm := Image.create_empty(SIZE,SIZE,false,Image.FORMAT_RGB8)
var normal := Image.create_empty(SIZE,SIZE,false,Image.FORMAT_RGB8)
var relief := PackedFloat32Array()
var tex := FastNoiseLite.new()

func _initialize():
    var args := OS.get_cmdline_user_args()
    if args.size() != 1 or not args[0].is_absolute_path() or not DirAccess.dir_exists_absolute(args[0]):
        push_error("Supply an empty output directory after --")
        quit(1)
        return
    var folder := args[0]
    var maps := {"HeroAlbedo.png": albedo, "HeroNormal.png": normal, "HeroARM.png": arm}
    for path in maps:
        if FileAccess.file_exists(folder.path_join(path)):
            push_error("Refusing to overwrite an existing map at " + folder.path_join(path))
            quit(1)
            return
    tex.seed = 230642
    tex.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
    tex.frequency = 1.0
    tex.fractal_type = FastNoiseLite.FRACTAL_NONE
    relief.resize(SIZE*SIZE)
    var t := Time.get_ticks_msec()
    for v in SIZE:
        if v % 256 == 0: print(v, " ", (Time.get_ticks_msec()-t)*.001)
        for u in SIZE:
            var h:float = v+.5
            var w:float = u+.5
            if v < 1408:
                var sign_side := -1 if v<704 else 1
                var z := clampf((w-1024.)/432.,-2.204,2.184)
                var y := clampf(1.052 + ((352. if v<704 else 1056.)-h)/432.,.304,1.8)
                side(u,v,z,y,sign_side)
            elif u < 952:
                roof(u,v,clampf(.66+(w-480.)/320.,-.738,2.055),clampf((1728.-h)/320.,-.851,.851))
            elif u < 1056:
                deck(u,v,clampf(2.092+(w-1000.)/320.,2.,2.184),clampf((1728.-h)/320.,-.94,.94),false)
            elif u < 1460:
                deck(u,v,clampf(-1.662+(w-1256.)/320.,-2.204,-1.12),clampf((1728.-h)/320.,-.94,.94),true)
            elif v<1728:
                cap(u,v,clampf((w-1744.)/320.,-.774,.774),clampf(.644+(1568.-h)/320.,.304,.93),true)
            else:
                cap(u,v,clampf((w-1744.)/320.,-.798,.798),clampf(.727+(1888.-h)/320.,.304,1.149),false)
    for v in SIZE:
        var scale := 216.0 if v<1408 else 160.0
        for u in SIZE:
            var index := v*SIZE+u
            var x := (relief[index-1]-relief[index+1])*scale if u>0 and u<2047 else 0.
            var y := (relief[index+SIZE]-relief[index-SIZE])*scale if v>0 and v<2047 else 0.
            if v in [703,704,1407,1408] or (u>=1460 and v in [1727,1728]): y=0.
            if v>=1408 and u in [951,952,1055,1056,1459,1460]: x=0.
            var n := Vector3(clampf(x,-.12,.12),clampf(y,-.12,.12),1.).normalized()
            normal.set_pixel(u,v,Color(.5+n.x*.5,.5+n.y*.5,.5+n.z*.5))
    for path in maps:
        if maps[path].save_png(folder.path_join(path)) != OK:
            push_error("Cannot write " + folder.path_join(path))
            quit(1)
            return
    print("Baked ", (Time.get_ticks_msec()-t)*.001)
    quit()

# Parallel strip horizon integral for diffuse irradiance.
static func ao(distance:float, rise:float) -> float:
    var d:=maxf(0.,distance)
    return .5*(1.-d/sqrt(d*d+rise*rise))

# Magnitude of a narrow contact edge, including the hidden part of the panel.
static func soft(d:float, width:float) -> float:
    return 1.-smoothstep(0.,width,maxf(d,0.))

static func rect(x:float,y:float,w:float,h:float) -> float:
    var a:=maxf(0.,absf(x)-w)
    var b:=maxf(0.,absf(y)-h)
    return sqrt(a*a+b*b)

func side(u:int,v:int,z:float,y:float,s:int):
    var belt := 1.105+.02*z-.17*maxf(0.,-z-1.22)
    var shoulder := belt-y
    var lip := absf(z)-1.39
    var top := maxf(0.,y-.415)
    var wheel := sqrt(lip*lip+top*top)-.544
    if wheel < -.035 or y > belt+.04:
        var f := clampf((y-belt)/(1.8-belt),0.,1.)
        var p := z-lerpf(-1.163,-.559,f)
        var q := z-lerpf(1.9375,1.8405,f)
        if wheel < -.035 or minf(absf(p),absf(q))>.118:
            finish(u,v,z+s*8.,y,0.,0.,0.,0.,0.)
            return
    var low := 1.-smoothstep(.42,.91,y)
    var seams := minf(absf(z+.795),absf(z-.344))
    if y>.928:
        seams = minf(seams, absf(z-1.237)+maxf(0.,.944-y))
    var door := soft(seams-.0025,.013)*smoothstep(.442,.454,y)*smoothstep(-.012,0.,shoulder)
    var pull := minf(absf(z-.154),absf(z-1.055))
    var grip := rect(pull,y-.945,.108,.0295)
    var handle := ao(grip,.029)*(.66 if y>.945 else 1.)
    var cover := rect(z,y-.484,.8425,.026)
    var base := rect(z,y-.362,.845,.063)
    var trim := ao(cover,.011)+ao(base,.033)
    var arch := ao(wheel+.007,.052)*.87
    var profile := soft(absf(shoulder-.058),.018)
    var seal := soft(absf(shoulder),.019)*smoothstep(-1.24,-1.15,z)*(1.-smoothstep(1.85,2.,z))
    var shade := .21*door+handle+.96*trim+arch+.11*seal
    if y>belt:
        shade += .7*ao(1.789-y,.027)
    var behind := (1.-smoothstep(-.04,.78,wheel)) * (1.-smoothstep(.46,.79,y))
    behind *= smoothstep(.33,.56,z-(-1.39 if z<.54 else 1.39))
    var trace := soft(absf(wheel-.018),.115)
    var splash := .34*low + .23*trace + .48*behind
    var scale := (.032*door+.13*handle+.09*trim+.045*trace+.02*seal)
    # Rain run-out below the two edges of the pull.
    var tracks := soft(absf(pull-.09),.008)*soft(.91-y,.19)*smoothstep(.90,.92,.91+(.91-y))
    scale += .036*tracks
    var height := .00004*profile - .00032*door - .00015*soft(grip,.017) -.00013*soft(wheel,.024) -.00007*seal
    var chip := .45*low+.4*trace+.12*door
    finish(u,v,z+s*8.,y,shade,splash,scale,height,chip)

func roof(u:int,v:int,z:float,x:float):
    var rail := rect(absf(x)-.674,z-.683,.0245,1.13)
    var link := minf(absf(z+.38),minf(absf(z-.624),absf(z-1.724)))
    var foot := rect(absf(x)-.674,link,.034,.0685)
    var crosspiece := minf(minf(absf(z+.242),absf(z-.347)),minf(absf(z-1.22),absf(z-1.614)))
    var bar:=rect(x,crosspiece,.6555,.033)
    var case:=rect(x,z-.747,.570,.842)
    # Raised rack bars leave a sliver of sky under the bars.
    var bars:=.33*ao(rail,.084)+.35*ao(bar,.089)
    var shade:=.83*ao(foot,.063)+bars+.59*ao(case,.135)
    var drain:=soft(absf(absf(x)-.786),.018)*smoothstep(-.54,-.48,z)*(1.-smoothstep(1.82,1.94,z))
    var dirt:=.031*drain+.14*ao(foot,.042)+.021*bars
    finish(u,v,z+16.,x,shade+.09*drain,.0,dirt,-.0002*drain,0.)

func deck(u:int,v:int,z:float,x:float,front:bool):
    var shoulder := .94-1.08*maxf(0.,absf(z)-2.)
    var rim := absf(absf(x)-shoulder)
    var line := soft(rim,.014)
    var shade:=0.
    var dirt:=.017*line
    var height:=-.00015*line
    var chip:=0.
    if front:
        var rib := absf(absf(x)-.68*shoulder)
        var cowl := rect(x,z+1.165,.891,.064)
        shade=.61*ao(cowl,.037)+.07*soft(rib,.032)
        dirt+=.13*ao(cowl,.038)+.012*soft(rib,.029)
        height+=.000085*soft(absf(absf(x)-.75*shoulder),.019)
        chip=.63*soft(z+2.204,.38)
    else:
        var sill:=rect(x,z-2.025,.9025,.034)
        shade=.54*ao(sill,.036)
        dirt+=.16*ao(sill,.027)
    finish(u,v,z+21.,x,shade+.07*line,0.,dirt,height,chip)

func cap(u:int,v:int,x:float,y:float,front:bool):
    var bumper:=ao(y-(.572 if front else .523),.04 if front else .047)
    var shade:=.85*bumper
    var height:=0.
    var dirt:=.1*bumper
    var chip:=0.
    if front:
        var lamp:=rect(absf(x)-.697,y-.76,.186,.118)
        var grille:=rect(x,y-.752,.5285,.1705)
        shade+=ao(lamp,.032)+.77*ao(grille,.024)
        dirt+=.062*ao(lamp,.034)
        chip=.48
    else:
        var lamp:=rect(absf(x)-.741,y-.84,.1135,.2795)
        var plate:=rect(x,y-.638,.2525,.089)
        var strip:=rect(x,y-.837,.592,.0245)
        shade+=ao(lamp,.031)+.74*ao(plate,.057)+.89*ao(strip,.035)
        dirt+=.08*ao(lamp,.027)+.084*ao(strip,.033)
        var cut:=soft(absf(absf(x)-.605),.008)*smoothstep(.523,.546,y)
        shade+=.22*cut
        height-=.00025*cut
    var low:=1.-smoothstep(.48,.84,y)
    finish(u,v,x+(30. if front else 34.),y,shade,low*(.18 if front else .47),dirt,height,chip)

func finish(u:int,v:int,a:float,b:float,shade:float,splash:float,dirt:float,height:float,chip:float):
    var broad:=tex.get_noise_2d(a*6.2,b*9.)
    var flecks:=tex.get_noise_2d(a*85.,b*112.)
    var fine:=tex.get_noise_2d(a*210.,b*287.)
    var peel:=tex.get_noise_2d(a*19.,b*24.)
    var granular:=0.
    var muck:=0.
    var score:=0.
    if splash>.001:
        var wave:=tex.get_noise_2d(a*17.,b*52.-a*13.)
        var drips:=tex.get_noise_2d(a*104.+b*.8,b*5.25)
        var wind:=tex.get_noise_2d(a*17.,b*197.-a*30.)
        var rake:=wave*.48+drips*.36+wind*.16
        granular = splash*maxf(.045,.148+.072*broad+.076*rake+.068*peel+.038*flecks)
        var mix_spots:=flecks*.67+fine*.4+.24*wave+.15*broad
        muck=smoothstep(.26,.65,mix_spots)*minf(1.,splash*1.35)
        height+=muck*.00031+granular*.00029
    if chip>.035:
        score=smoothstep(.375,.594, fine*.65+flecks*.43+.16*peel)*chip
        height-=score*.00042
    relief[v*SIZE+u]=height+(.000014*peel+.000026*flecks+.000012*fine)
    # Source-color multiplier with restrained warm, dry clay on gold paint.
    var soil:=clampf(dirt+granular+.37*muck,0.,.48)
    var cut:=.61*score
    var fade:=.004*maxf(0.,broad+.43*peel+.28)
    albedo.set_pixel(u,v,Color(1.-.75*soil-cut-fade,1.-.84*soil-.91*cut-fade,1.-.92*soil-.62*cut-fade))
    var occ:=1.-clampf(shade+.14*muck+.15*score,0.,.72)
    var rough:=.32+.016*broad+.012*peel+.008*flecks+.72*soil+.135*muck+.151*score
    var metal:=.23-.44*soil+.365*score
    arm.set_pixel(u,v,Color(occ,rough,metal))
