extends RefCounted
## Room-local service wall. The caller owns the wall transform and collision.
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const OAK := "935c38"
const IRON := "343434"
const STEEL := "b0bcb9"
const CREAM := "efe0bd"
const FACE := Vector3(PI / 2, 0, 0)
var goods := Stock.new()

func build(k, trade: String, layout: int) -> void:
    # Three stations. Move the tall equipment, working surface and customer end together.
    var a := (layout - 1) * 1.12
    var b := ((layout + 1) % 3 - 1) * 1.12
    var c := ((layout + 2) % 3 - 1) * 1.12
    match trade:
        "momo":
            _cooler(k, a)
            _kitchen(k, b)
            _cabinet(k, c, "774134", STEEL)
            _board(k, c, "VEG MOMO\nDAL BHAT\nEXTRA ACHAR")
            goods.fill(k, "plates", Vector3(c-.32,.91,.1), Vector2(.32,.34), {"high":2,"deep":1,"lack":0.})
            goods.fill(k, "bottle_oil", Vector3(c+.12,.91,.0), Vector2(.4,.09), {"i":1,"deep":1,"gap":.02,"each":2,"lack":0.})
            goods.fill(k, "bowls", Vector3(c+.0,.91,.2), Vector2(.13,.13), {"deep":1,"lack":0.})
            goods.put(k, "thali", Vector3(c+.29,.91,.26), 20)
            goods.put(k, "cutlery", Vector3(c+.44,.91,.0))
        "tea":
            _reading_bench(k, a)
            _radio(k, b)
            _cabinet(k, c, "346460", OAK)
            _board(k, c, "MILK TEA\nBLACK TEA\nGINGER TEA")
            goods.put(k, "kettle", Vector3(c-.26,.91,.1), 25, 0, 1.15)
            goods.fill(k, "jar_big", Vector3(c+.24,.91,-.03), Vector2(.52,.16), {"deep":1,"gap":.02,"lack":0.,"hues":["3a2115","5b4a2a","e8dab4"]})
            goods.fill(k, "tea_glass", Vector3(c+.22,.91,.3), Vector2(.36,.2), {"deep":2,"gap":.03})
        "cafe":
            _bar(k, a)
            _grinder(k, b)
            _cabinet(k, c, "674030", OAK)
            _board(k, c, "ESPRESSO\nFLAT WHITE\nFILTER COFFEE")
            goods.put(k, "espresso", Vector3(c,.91,.12), 0, 0, 1.05)
            goods.fill(k, "cup_dry", Vector3(c+.46,.91,.15), Vector2(.16,.5), {"deep":3,"gap":.02,"hues":["efeae0"]})

func _board(k, x: float, words: String) -> void:
    k.box(Vector3(x,1.98,-.21), Vector3(1.02,.746,.068), OAK, "wood")
    k.box(Vector3(x,1.98,-.17), Vector3(.94,.666,.018), "243931")
    k.label(Vector3(x,1.98,-.157), words, .076, CREAM)
    k.box(Vector3(x,1.627,-.131), Vector3(.94,.026,.09), OAK, "wood")
    k.rod(Vector3(x+.24,1.649,-.11),Vector3(x+.329,1.649,-.11),.017,CREAM)

func _cabinet(k, x: float, colour: String, top: String) -> void:
    k.box(Vector3(x,.07,.095),Vector3(.992,.14,.622),IRON,"metal")
    k.box(Vector3(x,.49,.125),Vector3(1.072,.70,.70),"493428","wood")
    for s in [-1,1]:
        k.box(Vector3(x+s*.265,.49,.486),Vector3(.514,.679,.033),colour,"wood")
        k.box(Vector3(x+s*.108,.754,.518),Vector3(.136,.028,.032),STEEL,"metal")
    k.box(Vector3(x,.875,.154),Vector3(1.114,.07,.792),top,"wood" if top == OAK else "metal")

func _cooler(k, x: float) -> void:
    var red := "973932"
    k.box(Vector3(x,.191,.121),Vector3(.896,.382,.724),red,"metal")
    for i in 6:
        k.box(Vector3(x,.074+i*.035,.486),Vector3(.681,.014,.013),IRON,"rubber")
    k.box(Vector3(x,1.105,-.077),Vector3(.884,1.446,.324),"263634","metal")
    for s in [-1,1]:
        k.box(Vector3(x+s*.423,1.105,.279),Vector3(.05,1.446,.41),red,"metal")
        k.box(Vector3(x+s*.387,1.105,.42),Vector3(.02,1.446,.02),CREAM,"light")
    k.box(Vector3(x,1.938,.12),Vector3(.902,.22,.728),red,"metal")
    k.label(Vector3(x,1.94,.489),"COLD DRINKS",.086,CREAM)
    for row in 4:
        var y := .399 + row*.359
        k.box(Vector3(x,y,.286),Vector3(.797,.034,.399),STEEL,"metal")
        goods.fill(k, "bottle_drink", Vector3(x,y+.017,.3), Vector2(.76,.3), {"i":row*2,"each":2,"deep":3,"gap":.008,"light":1.,"lack":.2 if row else .4})

func _kitchen(k, x: float) -> void:
    _cabinet(k, x, "787d7a", STEEL)
    # Stackable steel steamer below an extraction hood, pan and serving spoon beside it.
    k.box(Vector3(x,.946,.15),Vector3(1.028,.072,.69),IRON,"metal")
    goods.put(k, "steamer", Vector3(x-.24,.982,.14), 15, 0, 1.15)
    goods.put(k, "steamer", Vector3(x-.24,.982+k.bounds("steamer").end.y*.63,.14), 0, 0, 1.15)
    goods.put(k, "wok", Vector3(x+.27,.982,.15), -30)
    k.box(Vector3(x,1.946,.167),Vector3(1.086,.164,.811),STEEL,"metal")
    k.box(Vector3(x,2.095,.079),Vector3(.78,.134,.624),"818d8b","metal")
    k.box(Vector3(x,2.35,-.021),Vector3(.424,.376,.439),STEEL,"metal")
    for i in 4:
        k.box(Vector3(x,1.863,.04+i*.126),Vector3(.874,.012,.066),IRON,"metal")

func _reading_bench(k, x: float) -> void:
    k.box(Vector3(x,.414,.082),Vector3(1.088,.077,.524),OAK,"wood")
    for s in [-1,1]:
        k.box(Vector3(x+s*.451,.188,.082),Vector3(.069,.376,.476),OAK,"wood")
        k.box(Vector3(x+s*.451,.64,-.216),Vector3(.062,.63,.059),OAK,"wood")
    for i in 3:
        k.box(Vector3(x,.64+i*.117,-.15),Vector3(1.082,.096,.073),"29695e","wood")
    # Folded newspaper with a masthead, a half-tone photo and two columns.
    var p := Vector3(x-.31,.46,.115)
    k.box(p,Vector3(.336,.015,.395),CREAM,"paper")
    k.box(p+Vector3(0,.009,-.15),Vector3(.305,.004,.044),"763938","paper")
    k.box(p+Vector3(-.075,.009,-.039),Vector3(.133,.004,.125),"74726a","paper")
    for i in 11:
        k.box(p+Vector3(.075,.009,-.102+i*.026),Vector3(.13,.003,.006),"5a554a","paper")
        if i >= 6:
            k.box(p+Vector3(-.075,.009,-.102+i*.026),Vector3(.13,.003,.006),"736655","paper")

func _radio(k, x: float) -> void:
    _cabinet(k, x, "7d492d", OAK)
    var p := Vector3(x-.19,1.075,.029)
    goods.put(k, "radio", Vector3(p.x,.91,.05), 12, 0, 1.1)
    goods.put(k, "tea_glass", Vector3(x+.22,.91,.36))
    goods._sweets(k, Vector3(x+.3,.912,.06), 5)

func _bar(k, x: float) -> void:
    k.box(Vector3(x,1.004,.051),Vector3(1.112,.084,.582),OAK,"wood")
    k.box(Vector3(x,.972,.331),Vector3(1.112,.033,.036),"c59d50","brass")
    for s in [-1,1]:
        var leg := Vector3(x+s*.446,.481,.028)
        k.box(leg,Vector3(.073,.962,.432),IRON,"metal")
    var foot := Vector3(x,0,.662)
    k.tube(foot+Vector3.UP*.033,Vector3(.451,.066,.451),IRON,"metal")
    k.tube(foot+Vector3.UP*.372,Vector3(.066,.63,.066),STEEL,"metal")
    k.tube(foot+Vector3.UP*.235,Vector3(.318,.03,.318),IRON,"metal")
    k.tube(foot+Vector3.UP*.713,Vector3(.398,.073,.398),OAK,"wood")
    k.tube(foot+Vector3.UP*.765,Vector3(.376,.057,.376),"773b36","fabric")
    goods.put(k, "cup", Vector3(x+.146,1.046,.16), 40)
    goods._pile(k, Vector3(x-.2,1.046,.1), 9, 2)

func _grinder(k, x: float) -> void:
    _cabinet(k, x, "674030", OAK)
    var p := Vector3(x+.246,.91,.114)
    goods.put(k, "grinder", p, 0, 0, 1.12)
    goods.fill(k, "jar_big", Vector3(x-.3,.91,-.02), Vector2(.34,.2), {"deep":1,"gap":.03,"lack":0.,"hues":["3a2115","4b2d1a"]})
    goods.fill(k, "coffee_bag", Vector3(x-.24,.91,.24), Vector2(.36,.18), {"each":1,"deep":2,"prints":[0,1]})
    k.box(Vector3(x,1.764,-.036),Vector3(1.04,.046,.414),OAK,"wood")
    goods.fill(k, "cup_dry", Vector3(x,1.787,-.03), Vector2(1.,.34), {"gap":.025,"deep":2,"hues":["efeae0","8a3a2a"]})
