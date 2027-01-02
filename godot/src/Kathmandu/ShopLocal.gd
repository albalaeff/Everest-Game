extends "res://src/Kathmandu/ShopStock.gd"
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
## Additional walk-in traders. Goods on trays, shelves and risers share one set of physical footprints.
const STOCK := {
    "pottery":["ghaito","thimi","diyo","chiya_cup"],
    "lokta":["lokta_lamp","lokta_box","lokta_journal","lokta_roll"],
    "khaja":["yomari","sel_roti","juju_dhau"],
    "leaf":["ilam_caddy","ilam_pot","ilam_leaf","chiya_cup"],
    "utensils":["karuwa","copper_lota","karahi"]
}
const NAMES := {
    "ghaito":"Ghaito", "thimi":"Thimi stoneware", "diyo":"Diyo", "chiya_cup":"Chiya cup",
    "lokta_lamp":"Lokta lantern", "lokta_box":"Lokta gift box", "lokta_journal":"Stitched journal",
    "lokta_roll":"Lokta paper", "yomari":"Yomari", "sel_roti":"Sel roti", "juju_dhau":"Juju dhau",
    "ilam_caddy":"Ilam tea", "ilam_pot":"Teapot", "ilam_leaf":"Loose leaf tea",
    "karuwa":"Palpali karuwa", "copper_lota":"Copper lota", "karahi":"Karahi"
}
const LIGHT := {"pottery":"ffd09c","lokta":"ffeabc","khaja":"fff4da","leaf":"fff0c5","utensils":"ffdbab"}
const GLAZE := ["286b6a","394c64","cfac72","e4ddc0","844831"]
const SLIP := ["b5613e","b8754e","a45135","975339"]
const TINT := ["a33632","206b66","ddb344","335073","d58c55","7b3648"]
const GILT := "d5aa66"
const TIMBER := "583423"
const LINEN := "fff2cf"
const JOINTS := [-1.75,-.56,.56,1.75]

static func sample(trade: String, layout: int) -> String:
    return STOCK[trade][layout]

func tray(k, trade: String, layout: int) -> void:
    _item(k,sample(trade,layout),Vector3(0,.036,0),layout,1.16,-.15,true)

func _item(k, good: String, p: Vector3, i: int, scale := 1., angle := 0., focus := false) -> void:
    var hue := "ffffff"
    var ink := 0
    match good:
        "ghaito":
            hue = SLIP[i % SLIP.size()]
        "thimi","chiya_cup","ilam_pot":
            hue = GLAZE[i % GLAZE.size()]
        "ilam_leaf":
            hue = "697137" if i%2 else "582f19"
        "ilam_caddy":
            ink = 7 if i%2 else 4
            hue = "567343" if i%2 else "184a3a"
        "lokta_lamp","lokta_journal","lokta_roll","lokta_box":
            hue = TINT[i % TINT.size()]
    var turn := Vector3(0,angle,0)
    var own: AABB = Transform3D(Basis.from_euler(turn),Vector3.ZERO)*k.bounds(good+"_fine" if focus else good)
    var mid := own.get_center()
    k.thing(good,p-Vector3(mid.x,own.position.y,mid.z)*scale,turn,ink,hue,1.,scale,focus)

# In the bench the half-bays are only 494 mm apart. Keep shelf stock inside
# 480 mm and leave the retail shelf's front edge free for angled price tickets.
func _row(k, good: String, p: Vector3, seed_: int, count: int, pitch: float, scale := 1.) -> void:
    for i in count:
        _item(k,good,p+Vector3((i-(count-1)*.5)*pitch,0,0),seed_+i,scale)

func _stack(k, good: String, p: Vector3, seed_: int, count: int, scale := 1.) -> void:
    var step: float = k.bounds(good).size.y*scale
    for i in count:
        _item(k,good,p+Vector3.UP*i*step,seed_+i,scale)

# The back row sits on a separate plinth with a nosing and contrasting edge.
# The food pass uses washable steel, the paper shop pale, bound wood.
func _stage(k, trade: String, p: Vector3, h: float, depth: float, width := .476) -> Vector3:
    var colour: String = {"pottery":"844831","khaja":"385d57","lokta":"b88856",
        "leaf":"284b3f","utensils":"503831"}[trade]
    var food := trade=="khaja"
    k.box(p+Vector3.UP*(h-.014)*.5,Vector3(width-.012,h-.014,depth-.012),colour,"metal" if food else "wood")
    k.box(p+Vector3.UP*(h-.007),Vector3(width,.014,depth),STEEL if food else WALNUT,"metal" if food else "wood")
    k.box(p+Vector3(0,h-.021,depth*.5-.004),Vector3(width-.012,.006,.004),LINEN if food else GILT,"brass")
    return p+Vector3.UP*h

func shelf(k, trade: String, p: Vector3, slot: int) -> void:
    var line: Array = STOCK[trade]
    var good: String = line[slot%line.size()]
    var back := p+Vector3(0,0,-.095)
    var near := p+Vector3(0,0,.11)
    var rise := .134+.021*(slot%3)
    match good:
        "ghaito":
            var top := _stage(k,trade,back,.067,.226)
            _row(k,good,top,slot,2,.235,1.04)
            _row(k,"diyo",near,slot,2,.235)
        "thimi":
            _row(k,good,_stage(k,trade,back,rise,.211),slot,2,.234,1.08)
            _row(k,"diyo",near,slot,3,.148)
        "diyo","chiya_cup":
            _row(k,good,_stage(k,trade,back,rise,.17),slot,3,.155,1.14)
            _row(k,good,near,slot+3,2 if trade=="pottery" else 1,.167,1.04)
        "lokta_roll":
            # Pair each tall roll with a smaller sheet. A low slatted
            # bin keeps the paper upright without hiding the spiral or binding.
            for j in 4:
                _item(k,good,p+Vector3((j-1.5)*.106,0,.018),slot+j,1. if j%2 else .8)
            for side in [-1,1]:
                k.box(p+Vector3(.224*side,.054,.018),Vector3(.012,.108,.128),TIMBER,"wood")
                for y in [.022,.081]:
                    k.box(p+Vector3(0,y,.018+.057*side),Vector3(.436,.022,.014),WALNUT,"wood")
        "lokta_lamp":
            _row(k,good,_stage(k,trade,p,.032,.22),slot,2,.234,1.08)
        "lokta_journal":
            var top := _stage(k,trade,p,.086,.247)
            for side in [-1,1]:
                _stack(k,good,top+Vector3(.109*side,0,0),slot+side,5 if side>0 else 4,1.05)
        "lokta_box":
            _stack(k,good,p+Vector3(-.113,0,.02),slot,3,.86)
            _stack(k,good,p+Vector3(.107,0,.049),slot+3,2,1.06)
        "yomari","sel_roti":
            var top := _stage(k,trade,back+Vector3(0,0,.013),rise,.238)
            _row(k,good,top,slot,2,.238,.97)
            _row(k,"juju_dhau",near+Vector3(0,0,.005),slot,2,.238,.84)
        "juju_dhau":
            _row(k,good,_stage(k,trade,back,rise,.17),slot,3,.157,.91)
            _row(k,good,near,slot,2,.216,.94)
        "ilam_caddy":
            _row(k,good,_stage(k,trade,back,.113,.15),slot,3,.152,1.17)
            _row(k,good,near,slot+3,2,.165)
        "ilam_pot":
            _item(k,good,_stage(k,trade,back,.107,.211),slot,1.21)
            _row(k,"chiya_cup",near,slot,2,.174)
        "ilam_leaf":
            _row(k,good,_stage(k,trade,back,rise,.194),slot,2,.213,1.34)
            _item(k,good,near,slot+3,1.08)
        "karuwa":
            _row(k,good,_stage(k,trade,back,.068,.196),slot,2,.236,1.08)
            _item(k,"copper_lota",near,slot,1.1)
        "copper_lota":
            _row(k,good,_stage(k,trade,back,rise,.184),slot,2,.219,1.22)
            _row(k,good,near,slot,2,.177)
        "karahi":
            _item(k,good,_stage(k,trade,back,rise,.217),slot,.91)
            _item(k,good,p+Vector3(0,0,.105),slot,.76)

func under(k, trade: String, p: Vector3, i: int) -> void:
    # The food counter keeps its crockery below, with perishables on the raised pass.
    var reserve: String = {"pottery":"thimi","lokta":"lokta_box","khaja":"chiya_cup",
        "leaf":"ilam_caddy","utensils":"copper_lota"}[trade]
    for j in 3:
        var here := p+Vector3((j-1)*.42,0,0)
        if (j+i)%3 == 1:
            carton(k,here,Vector3(.36,.21,.39),.03)
            carton(k,here+Vector3.UP*.212,Vector3(.33,.084,.32),-.07)
        else:
            carton(k,here+Vector3(0,0,-.126),Vector3(.38,.235,.217),0.)
            _row(k,reserve,here+Vector3(0,0,.118),j+i,2,.203,.9)

# Back row in the window, with the broad side of the display facing the room.
# Keep a margin around both edges of the 700 mm tabletop, even for a karahi.
func feature(k, trade: String, p: Vector3, variant: int) -> void:
    var line: Array = STOCK[trade]
    var accent: String = {"pottery":"b56748","lokta":TINT[variant],"khaja":"2b685a",
        "leaf":"516b39","utensils":"702e29"}[trade]
    for i in 3:
        var here := p+Vector3((i-1)*.49,0,-.149)
        var centre := i==1
        var good: String = line[(variant+i)%line.size()]
        var height := .244 if centre else .099+.047*((i+variant)%3)
        var top := _stage(k,trade,here,height,.355)
        var scale := 1.39 if centre else 1.18
        if good in ["diyo","chiya_cup","ilam_leaf","ilam_caddy"]:
            scale *= 1.26
        if centre and good=="lokta_journal":
            _stack(k,good,top,variant,3,scale)
            top.y += 3*k.bounds(good).size.y*scale
        _item(k,good,top,variant+i,scale,0.,centre)
        var mat := here+Vector3(0,0,.332)
        k.box(mat+Vector3.UP*.003,Vector3(.46,.006,.27),accent,"fabric")
        for side in [-1,1]:
            for edge in [.211,.22]:
                k.box(mat+Vector3(edge*side,.0065,0),Vector3(.004,.001,.27),LINEN,"fabric")
        var near := mat+Vector3.UP*.006
        var j := (i+variant)%3
        match trade:
            "pottery":
                var ware: String = ["diyo","thimi","chiya_cup"][j]
                _row(k,ware,near,j,2 if j==1 else 3,.204 if j==1 else .137)
            "lokta":
                if j==0:
                    _stack(k,"lokta_journal",near,j,4,1.08)
                elif j==1:
                    _row(k,"lokta_box",near,j,2,.212,.95)
                else:
                    _row(k,"lokta_roll",near,j,2,.114)
            "khaja":
                _item(k,STOCK.khaja[j],near+Vector3(-.09,0,0),j,.95)
                _item(k,"juju_dhau",near+Vector3(.122,0,0),j)
            "leaf":
                _row(k,["chiya_cup","ilam_caddy","ilam_leaf"][j],near,j,2,.181,1.1)
            "utensils":
                if j==1:
                    _item(k,"karahi",near,j)
                else:
                    _row(k,"copper_lota",near,j,2,.189,1.16)

func _drawers(k, x: float, colour: String) -> void:
    for col in 3:
        for row in 3:
            var h := .24+row*.209
            var centre := Vector3(x+.337*(col-1),h,.477)
            k.box(centre,Vector3(.327,.2,.038),colour,"wood")
            k.box(centre+Vector3(0,0,.022),Vector3(.162,.058,.009),GILT,"brass")
            k.box(centre+Vector3(0,0,.028),Vector3(.139,.038,.004),"44302a","wood")
            k.rod(centre+Vector3(-.059,0,.035),centre+Vector3(.059,0,.035),.012,GILT,"brass")
            for s in [-1,1]:
                k.rod(centre+Vector3(.058*s,0,.021),centre+Vector3(.058*s,0,.036),.012,GILT,"brass")

# Three freestanding cases seat on the floor. The top and plinth stay with the room shell.
func furnish(f, k, trade: String, layout: int) -> void:
    var line: Array = STOCK[trade]
    var stain: String = {"pottery":"9e583a","lokta":"865735","khaja":"385d57",
        "leaf":"33594a","utensils":"734736"}[trade]
    for bay in 3:
        var x := (bay-1)*1.12
        var main := bay == (layout+1)%3
        var d := .86 if main else .74
        var front := d-.245
        f.box(Vector3(x,.076,.10),Vector3(1.01,.14,.55),TIMBER,"wood")
        f.box(Vector3(x,.458,.128),Vector3(1.081,.644,.664),TIMBER,"wood")
        f.box(Vector3(x,.803,front-d*.5),Vector3(1.112,.054,d),STEEL if trade == "khaja" else WALNUT,
            "metal" if trade == "khaja" else "wood")
        f.box(Vector3(x,1.54,-.215),Vector3(1.105,1.42,.05),stain,"wood")
        for side in [-1,1]:
            f.box(Vector3(x+side*.527,1.541,-.147),Vector3(.041,1.422,.094),TIMBER,"wood")
        f.box(Vector3(x,2.28,-.021),Vector3(1.113,.083,.456),TIMBER,"wood")
        k.box(Vector3(x,2.232,.113),Vector3(.84,.014,.047),LIGHT[trade],"light")
        _drawers(k,x,stain)
        var index := (bay+layout)%line.size()
        if main:
            _work(k,trade,x,layout)
        else:
            for row in 3:
                var h := .83+row*.462
                if row:
                    f.box(Vector3(x,h-.022,.039),Vector3(1.034,.044,.455),WALNUT,"wood")
                    k.box(Vector3(x,h-.02,.268),Vector3(1.012,.013,.006),GILT,"brass")
                for j in 2:
                    var slot := index+row*2+j
                    shelf(k,trade,Vector3(x+(j-.5)*.494,h,.045 if row else .237),slot)
        var name_: String = sample(trade,layout) if main else line[index]
        k.box(Vector3(x,.807,front+.008),Vector3(.73,.083,.026),INK,"paint")
        k.label(Vector3(x,.807,front+.023),NAMES[name_],.048,LINEN,Kit.Lettering.SERIF,.69)

# A turned stand with a rolled rim. The small dishes and metalware sit on the
# last disc, so their contact height follows the stem even on the low stands.
func _stand(k, p: Vector3, width: float, height: float, metal: String) -> Vector3:
    k.tube(p+Vector3.UP*.01,Vector3(width*.7,.02,width*.7),metal,"metal")
    k.tube(p+Vector3.UP*height*.5,Vector3(.062,height-.04,.062),GILT,"brass")
    k.tube(p+Vector3.UP*(height-.017),Vector3(width,.006,width),GILT,"brass")
    k.tube(p+Vector3.UP*(height-.007),Vector3(width-.009,.014,width-.009),metal,"metal")
    return p+Vector3.UP*height

func _potter(k, p: Vector3, layout: int) -> void:
    # Banding wheel, broad foot, hub and a wooden bat.
    var bottom := 0.
    for ring in [[.34,.046,TIMBER],[.31,.009,GILT],[.223,.02,TIMBER],[.129,.106,TIMBER],
            [.157,.012,GILT],[.409,.033,TIMBER],[.401,.01,"ba875d"]]:
        var d: float = ring[0]
        var h: float = ring[1]
        k.tube(p+Vector3.UP*(bottom+h*.5),Vector3(d,h,d),ring[2],"wood" if ring[2]!=GILT else "brass")
        bottom += h
    _item(k,sample("pottery",layout),p+Vector3.UP*bottom,layout,1.52,0.,true)
    for side in [-1,1]:
        _item(k,"ghaito",p+Vector3(.361*side,0,.086),side+2)
    _row(k,"diyo",p+Vector3(0,0,.293),layout,5,.19)
    # Glaze test tiles on the ply back, with the brushes stored bristle-up.
    for col in 5:
        var tile := p+Vector3((col-2)*.116,.464,-.409)
        k.box(tile,Vector3(.106,.133,.018),SLIP[col%4],"ceramic")
        k.box(tile+Vector3(0,.016,.011),Vector3(.106,.101,.004),GLAZE[col],"ceramic")
    for side in [-1,1]:
        var rack := p+Vector3(side*.383,.16,-.37)
        k.box(rack,Vector3(.187,.048,.096),WALNUT,"wood")
        for j in 3:
            var foot := rack+Vector3((j-1)*.052,.024,.017)
            var length := .164+j*.042
            k.tube(foot+Vector3.UP*length*.5,Vector3(.014,length,.014),TIMBER,"wood")
            k.tube(foot+Vector3.UP*(length+.018),Vector3(.024,.036,.024),GILT,"brass")
            k.tube(foot+Vector3.UP*(length+.061),Vector3(.022,.05,.022),GLAZE[j+side+1],"fabric")

func _paper_shop(k, p: Vector3, layout: int) -> void:
    # Five dyed samples with stamped lozenges, a bound lower edge and a folded
    # top over the rail. The longest sheet stops above the handle of the press.
    var pole := Vector3(p.x,2.04,-.098)
    k.rod(pole-Vector3.RIGHT*.535,pole+Vector3.RIGHT*.535,.026,GILT,"brass")
    for j in 5:
        var h := .47+.057*(j%3)
        var colour: String = TINT[(j+layout)%6]
        var tip := pole+Vector3((j-2)*.186,-h,.0175)
        k.box(tip+Vector3.UP*h*.5,Vector3(.177,h,.009),colour,"paper")
        k.box(tip+Vector3(0,h+.009,-.017),Vector3(.177,.018,.043),colour,"paper")
        for y in [.022,.038,h-.046]:
            k.box(tip+Vector3(0,y,.0055),Vector3(.177,.005,.002),LINEN,"paper")
        for row in 3:
            var mark := tip+Vector3(0,.113+row*.113,.0055)
            k.box(mark,Vector3(.065,.065,.002),LINEN,"paper",Vector3(0,0,PI*.25))
            k.box(mark+Vector3(0,0,.002),Vector3(.044,.044,.002),colour,"paper",Vector3(0,0,PI*.25))
    # A small screw press around a real stack of sewn books.
    var bed := p+Vector3(0,0,-.205)
    var stack := _stage(k,"lokta",bed,.043,.275,.383)
    _stack(k,"lokta_journal",stack,layout,4)
    var platen: float = .043+4*k.bounds("lokta_journal").size.y
    k.box(bed+Vector3.UP*(platen+.016),Vector3(.247,.032,.241),WALNUT,"wood")
    for side in [-1,1]:
        k.box(bed+Vector3(.156*side,.183,0),Vector3(.043,.28,.089),TIMBER,"wood")
        _row(k,"lokta_roll",bed+Vector3(.343*side,0,0),layout+side+1,2,.094)
    k.box(bed+Vector3.UP*.346,Vector3(.37,.046,.092),TIMBER,"wood")
    k.rod(bed+Vector3.UP*(platen+.032),bed+Vector3.UP*.47,.036,GILT,"brass")
    for j in 8:
        k.tube(bed+Vector3.UP*(.219+j*.013),Vector3(.045,.005,.045),"aa783e","brass")
    k.rod(bed+Vector3(-.118,.453,0),bed+Vector3(.118,.453,0),.019,TIMBER,"wood")
    for side in [-1,1]:
        k.tube(bed+Vector3(.118*side,.453,0),Vector3(.035,.018,.035),GILT,"brass",Vector3(0,0,PI*.5))
    for j in 3:
        var good: String = sample("lokta",layout) if j==1 else "lokta_lamp"
        var top := _stage(k,"lokta",p+Vector3((j-1)*.326,0,.139),.11 if j==1 else .043,.312,.303)
        _item(k,good,top,layout+j,1.27,0.,j==1)

func _pass(k, p: Vector3, layout: int) -> void:
    for j in 8:
        for row in 11:
            var colour := "eadfc9" if (row+j)%4 else "b5cabd"
            var tile := Vector3(p.x+(j-3.5)*.123,.896+row*.123,-.181)
            k.box(tile,Vector3(.12,.12,.018),colour,"tile")
    # Two stacked steel steamers with turned rims, lug handles and a lid grip.
    for side in [-1,1]:
        var foot := p+Vector3(.253*side,0,-.199)
        var count := 2 if side<0 else 3
        for layer in count:
            var base := foot+Vector3.UP*.118*layer
            k.tube(base+Vector3.UP*.054,Vector3(.307,.108,.307),STEEL,"metal")
            k.tube(base+Vector3.UP*.113,Vector3(.322,.01,.322),"dde1dd","metal")
            for end in [-1,1]:
                k.box(base+Vector3(.179*end,.078,0),Vector3(.062,.023,.055),INK,"rubber")
        var lid := foot+Vector3.UP*.118*count
        k.tube(lid+Vector3.UP*.012,Vector3(.318,.024,.318),STEEL,"metal")
        for vent in 7:
            var a := (vent-3)*.16
            k.tube(lid+Vector3(.112*sin(a),.0245,.112*cos(a)),Vector3(.009,.001,.009),INK,"metal")
        k.tube(lid+Vector3.UP*.041,Vector3(.044,.034,.044),INK,"rubber")
        k.tube(lid+Vector3.UP*.063,Vector3(.069,.01,.069),INK,"rubber")
    for j in 3:
        var top := _stand(k,p+Vector3((j-1)*.337,0,.19),.319,.191 if j==1 else .085,STEEL)
        _item(k,STOCK.khaja[(layout+j+2)%3],top,j,1.24 if j==1 else 1.08,0.,j==1)

func _work(k, trade: String, x: float, layout: int) -> void:
    var p := Vector3(x,.83,.228)
    var good := sample(trade,layout)
    match trade:
        "pottery":
            _potter(k,p,layout)
        "lokta":
            _paper_shop(k,p,layout)
            return
        "khaja":
            _pass(k,p,layout)
        "leaf":
            # A slatted tasting board over a catch tray and a row of open
            # sample bowls below. The full sweep of the spout fits the board.
            var top := _stage(k,trade,p+Vector3(0,0,-.136),.155,.343,.964)
            for j in 19:
                k.box(top+Vector3((j-9)*.05,.006,0),Vector3(.046,.012,.321),
                    "b38652" if j%2 else "ca9b5e","wood")
            top.y += .012
            _item(k,good,top,layout,1.38,0.,true)
            for side in [-1,1]:
                _item(k,"chiya_cup",top+Vector3(side*.339,0,.077),layout,1.18)
                _item(k,"ilam_caddy",top+Vector3(side*.339,0,-.067),layout+side+1)
            _row(k,"ilam_leaf",p+Vector3(0,0,.211),layout,5,.187,1.16)
        "utensils":
            # Turned brass covers on the backing board, behind three stands.
            for j in 3:
                var lid := Vector3(x+(j-1)*.321,1.234,-.19)
                for ring in [[.006,.012,.284,GILT],[.019,.014,.262,"bb753b"],
                        [.031,.01,.225,GILT],[.047,.022,.042,TIMBER],[.066,.016,.073,GILT]]:
                    k.tube(lid+Vector3.BACK*ring[0],Vector3(ring[2],ring[1],ring[2]),ring[3],
                        "wood" if ring[3]==TIMBER else "brass",Vector3(PI*.5,0,0))
            var top := _stand(k,p+Vector3(0,0,-.064),.438,.178,"ad6741")
            _item(k,good,top,layout,1.53,0.,true)
            for side in [-1,1]:
                var rest := _stand(k,p+Vector3(side*.365,0,-.064),.244,.082,"ad6741")
                _item(k,"karuwa",rest,layout,1.1)
            _row(k,"copper_lota",p+Vector3(0,0,.267),layout,4,.231,1.22)
    var food := trade=="khaja"
    for row in 2:
        var h := 1.485+row*.402
        var z := .061 if food else .042
        k.box(Vector3(x,h-.019,z),Vector3(1.025,.038,.425 if food else .459),STEEL if food else WALNUT,
            "metal" if food else "wood")
        for j in 2:
            shelf(k,trade,Vector3(x+(j-.5)*.494,h,z),layout+row+j)
