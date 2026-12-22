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
            goods._plates(k, Vector3(c-.28,.91,.165), 6, STEEL)
            for i in 3:
                var x := c + i*.15
                goods._bottle(k, Vector3(x,.91,.035), ["b3311d","d38928","688240"][i])
                goods._bowl(k, Vector3(x,.91,.31), .135, STEEL)
        "tea":
            _reading_bench(k, a)
            _radio(k, b)
            _cabinet(k, c, "346460", OAK)
            _board(k, c, "MILK TEA\nBLACK TEA\nGINGER TEA")
            goods._kettle(k, Vector3(c-.24,.91,.14), "823426")
            for i in 2:
                goods._jar(k, Vector3(c+.18+i*.21,.91,-.054), "bd8752", .29+i*.072, IRON)
                goods._cup(k, Vector3(c+.19+i*.20,.91,.325), CREAM)
        "cafe":
            _bar(k, a)
            _grinder(k, b)
            _cabinet(k, c, "674030", OAK)
            _board(k, c, "ESPRESSO\nFLAT WHITE\nFILTER COFFEE")
            goods._espresso(k, Vector3(c,.91,.165), "97422b")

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
        for i in 5:
            if row == 1 and i < 2:
                continue
            var p := Vector3(x+(i-2)*.145,y+.017,.33)
            goods._bottle(k, p, ["6babb7","d3882a","519078","643a2d"][row])
            k.tube(p+Vector3.UP*.135,Vector3(.106,.066,.106),CREAM,"paper")

func _kitchen(k, x: float) -> void:
    _cabinet(k, x, "787d7a", STEEL)
    # Stackable steel steamer below an extraction hood, pan and serving spoon beside it.
    k.box(Vector3(x,.946,.15),Vector3(1.028,.072,.69),IRON,"metal")
    goods._steamer(k, Vector3(x-.208,.982,.153), 4)
    var pan := Vector3(x+.294,.982,.163)
    k.tube(pan+Vector3.UP*.073,Vector3(.339,.146,.339),STEEL,"metal")
    k.tube(pan+Vector3.UP*.146,Vector3(.316,.004,.316),"c68628")
    k.rod(pan+Vector3.UP*.138,pan+Vector3(.13,.41,.026),.019,STEEL,"metal")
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
    k.box(p,Vector3(.54,.33,.2),"924034","metal")
    k.tube(p+Vector3(-.11,0,.108),Vector3(.258,.019,.258),IRON,"rubber",FACE)
    for i in 7:
        k.box(p+Vector3(-.11,-.081+i*.027,.119),Vector3(.19,.008,.006),"70655b","metal")
    k.box(p+Vector3(.142,.075,.105),Vector3(.198,.057,.016),CREAM,"paper")
    for i in 2:
        k.tube(p+Vector3(.085+i*.117,-.051,.125),Vector3(.075,.056,.075),IRON,"rubber",FACE)
    k.rod(p+Vector3(.196,.16,-.06),p+Vector3(.52,.721,-.075),.012,STEEL,"metal")
    goods._cup(k, Vector3(x+.291,.91,.309), "5c9589")
    goods._plates(k, Vector3(x+.292,.91,.032), 3, STEEL)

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
    goods._cup(k, Vector3(x+.146,1.046,.164), CREAM)

func _grinder(k, x: float) -> void:
    _cabinet(k, x, "674030", OAK)
    var p := Vector3(x+.246,.91,.114)
    k.box(p+Vector3.UP*.039, Vector3(.328,.078,.396),IRON,"metal")
    k.tube(p+Vector3.UP*.232, Vector3(.226,.312,.226),"34665c","metal")
    k.tube(p+Vector3.UP*.408, Vector3(.132,.04,.132),STEEL,"metal")
    k.tube(p+Vector3.UP*.546, Vector3(.268,.237,.268),"4d3123","ceramic")
    k.tube(p+Vector3.UP*.679, Vector3(.288,.035,.288),IRON,"rubber")
    k.box(p+Vector3(0,.292,.147),Vector3(.072,.063,.133),IRON,"metal")
    for j in 2:
        goods._jar(k,Vector3(x-.354+j*.226,.91,.09),"795140",.356-j*.073,IRON)
    k.box(Vector3(x,1.764,-.036),Vector3(1.04,.046,.414),OAK,"wood")
    for i in 5:
        goods._cup(k,Vector3(x-.414+i*.194,1.787,-.032),CREAM)
