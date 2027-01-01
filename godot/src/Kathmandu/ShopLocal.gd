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
    _item(k,sample(trade,layout),Vector3(0,.036,0),layout,1.16,-.15)

func _item(k, good: String, p: Vector3, i: int, scale := 1., angle := 0.) -> void:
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
    var own: AABB = Transform3D(Basis.from_euler(turn),Vector3.ZERO)*k.bounds(good)
    var mid := own.get_center()
    k.thing(good,p-Vector3(mid.x,own.position.y,mid.z)*scale,turn,ink,hue,1.,scale)

# A shelf opening is .52 wide. Never offset one half of a stack separately from its support.
func shelf(k, trade: String, p: Vector3, slot: int) -> void:
    var line: Array = STOCK[trade]
    var good: String = line[slot%line.size()]
    var count := 2
    var pile := 1
    match good:
        "ilam_pot","karahi":
            count = 1
        "lokta_roll","ilam_caddy":
            count = 4
        "diyo","chiya_cup","copper_lota","ilam_leaf":
            count = 3
        "lokta_journal":
            pile = 4
        "lokta_box":
            pile = 2
    for col in count:
        var x := (col-(count-1)*.5)*(.50/count)
        for layer in pile:
            var top: float = layer*k.bounds(good).size.y
            var yaw := 0. if trade=="khaja" else .05*sin(slot*4.+col)
            _item(k,good,p+Vector3(x,top,.021),slot+col+layer,1.,yaw)

func under(k, trade: String, p: Vector3, i: int) -> void:
    # The food counter keeps its crockery below, with perishables on the raised pass.
    var reserve: String = {"pottery":"thimi","lokta":"lokta_box","khaja":"chiya_cup",
        "leaf":"ilam_caddy","utensils":"copper_lota"}[trade]
    for j in 3:
        var here := p+Vector3((j-1)*.42,0,0)
        if (j+i)%3 == 1:
            carton(k,here,Vector3(.36,.21,.39),.03)
        else:
            for x in [-.096,.096]:
                _item(k,reserve,here+Vector3(x,0,0),j+i,.85)

func feature(k, trade: String, p: Vector3, variant: int) -> void:
    var line: Array = STOCK[trade]
    for i in 3:
        var here := p+Vector3((i-1)*.46,0,-.14)
        var height := .15 if i == (variant+1)%3 else .074
        riser(k,here,.45,height,.323)
        _item(k,line[(variant+i)%line.size()],here+Vector3.UP*height,variant+i,1.25)
        _item(k,line[(variant+i+1)%line.size()],here+Vector3(0,0,.31),variant+i+2,1.,.13*(i-1))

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

func _work(k, trade: String, x: float, layout: int) -> void:
    var p := Vector3(x,.83,.228)
    var good := sample(trade,layout)
    match trade:
        "pottery":
            # A banding wheel and a pair of completed pieces, with a rack of smaller lamps behind.
            for tier in [[.043,.086,.34],[.141,.11,.138],[.216,.04,.409]]:
                k.tube(p+Vector3.UP*tier[0],Vector3(tier[2],tier[1],tier[2]),TIMBER,"wood")
            _item(k,good,p+Vector3.UP*.236,layout,1.52)
            for s in [-1,1]:
                _item(k,"ghaito",p+Vector3(.361*s,0,.086),s+2)
        "lokta":
            # Dyed sheets draped over the sample pole. The lower edge stays above the journals.
            k.rod(Vector3(x-.535,2.04,-.098),Vector3(x+.535,2.04,-.098),.026,GILT,"brass")
            for j in 5:
                var h := .47+.057*(j%3)
                k.box(Vector3(x+(j-2)*.186,2.04-h*.5,-.082),Vector3(.177,h,.009),TINT[(j+layout)%6],"paper")
            for j in 3:
                _item(k,good if j==1 else "lokta_lamp",p+Vector3((j-1)*.303,0,.13),j+layout,1.18)
            shelf(k,trade,Vector3(x,.83,.028),2)
            return
        "khaja":
            # Tiled pass with a turned-up lip and a raised serving shelf.
            for j in 8:
                for row in 5:
                    k.box(Vector3(x+(j-3.5)*.123,1.689+row*.123,-.18),Vector3(.12,.12,.018),
                        "eadfc9" if (row+j)%4 else "b5cabd","tile")
            for j in 3:
                _item(k,STOCK.khaja[(layout+j)%3],p+Vector3((j-1)*.314,0,.21),j,1.08)
        "leaf":
            for j in 5:
                _item(k,"ilam_leaf",p+Vector3((j-2)*.187,0,.211),j+layout)
            _item(k,good,p+Vector3(0,0,-.107),layout,1.28)
            for s in [-1,1]:
                _item(k,"chiya_cup",p+Vector3(s*.256,0,-.091),layout)
        "utensils":
            _item(k,good,p+Vector3(0,0,.077),layout,1.53)
            for s in [-1,1]:
                _item(k,"karuwa",p+Vector3(s*.36,0,.032),layout,1.1)
    for row in 2:
        var h := 1.485+row*.402
        k.box(Vector3(x,h-.019,.045),Vector3(1.025,.038,.459),STEEL if trade=="khaja" else WALNUT,
            "metal" if trade=="khaja" else "wood")
        for j in 2:
            shelf(k,trade,Vector3(x+(j-.5)*.494,h,.042),layout+row+j)
