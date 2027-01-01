extends RefCounted
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
## Room-local service wall. The caller owns the wall transform and collision.
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const OAK := "935c38"
const IRON := "343434"
const STEEL := "b0bcb9"
const CREAM := "efe0bd"
const BRASS := "c89a51"
const LIGHTS := {"momo":"fff2d6", "tea":"ffd297", "mithai":"ffe3bc"}
const KETTLE := Vector3(-.235,1.044,.205)
const STEAMER := Vector3(-.247,1.203,.19)
var goods := Stock.new()

# Face the working wall. Keep the hot station or the recessed packing
# counter under the task light as it moves between cabinet joints.
static func station(layout: int) -> float:
    return [0.,1.12,-1.12][layout]

static func steam(trade: String, layout: int) -> Vector3:
    var outlet := STEAMER + Vector3.UP*.20
    if trade == "tea":
        # End of the bent spout in the kettle mesh, scaled with the kettle.
        outlet = KETTLE + Vector3(.185,.149,0)*1.25
    return Vector3.RIGHT*station(layout) + outlet

func furnish(frame, k, trade: String, layout: int) -> void:
    var a := (layout-1)*1.12
    var b := station(layout)
    var c := ((layout+2)%3-1)*1.12
    match trade:
        "momo":
            _cooler(frame,k,a)
            _kitchen(frame,k,b)
            _pass(frame,k,c,layout)
        "tea":
            _reading_bench(frame,a)
            frame.box(Vector3(a,1.98,-.2965),Vector3(.96,.72,.105),OAK,"wood")
            _board(k,a,"दूध चिया\nकालो चिया\nअदुवा चिया")
            _brew(frame,k,b)
            _snacks(frame,k,c,layout)
        "mithai":
            _sweets(frame,k,a,layout)
            _packing(frame,k,b,layout)
            _sweets(frame,k,c,layout+3)

func cafe(k, layout: int) -> void:
    var a := (layout - 1) * 1.12
    var b := ((layout + 1) % 3 - 1) * 1.12
    var c := ((layout + 2) % 3 - 1) * 1.12
    _bar(k, a)
    _grinder(k, b)
    _cabinet(k, c, "674030", OAK)
    _board(k, c, "ESPRESSO\nFLAT WHITE\nFILTER COFFEE")
    goods.put(k, "espresso", Vector3(c,.91,.12), 0, 0, 1.05)
    goods.fill(k, "cup_dry", Vector3(c+.46,.91,.15), Vector2(.16,.5), {"deep":3,"gap":.02,"hues":["efeae0"]})

func _cooler(f, k, x: float) -> void:
    var red := "973932"
    f.box(Vector3(x,.191,.121),Vector3(.896,.382,.724),red,"metal")
    for i in 6:
        f.box(Vector3(x,.074+i*.035,.486),Vector3(.681,.014,.013),IRON,"rubber")
    f.box(Vector3(x,1.105,-.077),Vector3(.884,1.446,.324),"263634","metal")
    for s in [-1,1]:
        f.box(Vector3(x+s*.423,1.105,.279),Vector3(.05,1.446,.41),red,"metal")
        f.box(Vector3(x+s*.387,1.105,.42),Vector3(.02,1.446,.02),CREAM,"light")
    f.box(Vector3(x,1.938,.12),Vector3(.902,.22,.728),red,"metal")
    k.label(Vector3(x,1.94,.489),"COLD DRINKS",.086,CREAM)
    for row in 4:
        var y := .399 + row*.359
        f.box(Vector3(x,y,.286),Vector3(.797,.034,.399),STEEL,"metal")
        goods.fill(k, "bottle_drink", Vector3(x,y+.017,.3), Vector2(.744,.294), {"i":row*2,"each":2,"loose_turn":.02,"deep":3,"gap":.008,"light":1.,"lack":.2 if row else .4})

func _board(k, x: float, words: String) -> void:
    k.box(Vector3(x,1.98,-.21), Vector3(1.02,.746,.068), OAK, "wood")
    k.box(Vector3(x,1.98,-.17), Vector3(.94,.666,.018), "243931")
    k.label(Vector3(x,1.98,-.157), words, .076, CREAM, Kit.Lettering.CHALK, .87)
    k.box(Vector3(x,1.627,-.131), Vector3(.94,.026,.09), OAK, "wood")
    k.rod(Vector3(x+.24,1.649,-.11),Vector3(x+.329,1.649,-.11),.017,CREAM)

func _cabinet(k, x: float, colour: String, top: String) -> void:
    k.box(Vector3(x,.07,.095),Vector3(.992,.14,.622),IRON,"metal")
    k.box(Vector3(x,.49,.125),Vector3(1.072,.70,.70),"493428","wood")
    for s in [-1,1]:
        k.box(Vector3(x+s*.265,.49,.486),Vector3(.514,.679,.033),colour,"wood")
        k.box(Vector3(x+s*.108,.754,.518),Vector3(.136,.028,.032),STEEL,"metal")
    k.box(Vector3(x,.875,.154),Vector3(1.114,.07,.792),top,"wood" if top == OAK else "metal")

func _range(f, k, x: float, colour: String) -> void:
    _cabinet(f,x,colour,STEEL)
    f.box(Vector3(x,.955,.16),Vector3(1.018,.09,.68),IRON,"metal")
    for s in [-1,1]:
        var burner := Vector3(x+s*.247,1.022,.19)
        f.tube(burner,Vector3(.266,.044,.266),"232324","metal")
        for j in 4:
            var turn := j*PI*.5
            k.box(burner+Vector3(.151,0,0).rotated(Vector3.UP,turn),Vector3(.09,.044,.023),IRON,"metal",Vector3(0,turn,0))
        var knob := Vector3(burner.x,.955,.522)
        k.tube(knob,Vector3(.067,.044,.067),STEEL,"metal",Vector3(PI/2,0,0))
        k.box(knob+Vector3.BACK*.026,Vector3(.013,.049,.012),IRON,"rubber",Vector3(0,0,s*.53))

func _kitchen(f, k, x: float) -> void:
    _range(f,k,x,"7c8283")
    # The library steamer already has two baskets and a full, open top.
    # Seat it on a water pot. Park its lid on the tile wall behind the karahi.
    var pot := Vector3.RIGHT*x + STEAMER
    f.tube(pot-Vector3.UP*.085,Vector3(.354,.148,.354),"849395","metal")
    f.tube(pot-Vector3.UP*.0055,Vector3(.404,.011,.404),STEEL,"metal")
    goods.put(k,"steamer",pot,0,0,1.24)
    goods.put(k,"wok",Vector3(x+.26,1.044,.19),-12)
    f.box(Vector3(x,1.405,-.2965),Vector3(1.1,.99,.103),"847c6f","plaster")
    for i in 6:
        for j in 5:
            k.box(Vector3(x+(i-2.5)*.182,1.008+j*.197,-.237),Vector3(.178,.193,.016),
                "38938c" if j == 1 else "ecdfc7","tile")
    var lid := Vector3(x+.266,1.571,-.209)
    k.tube(lid,Vector3(.414,.04,.414),STEEL,"metal",Vector3(PI/2,0,0))
    k.oval(lid+Vector3(0,0,.021),Vector3(.384,.384,.072),"93a5a8","metal")
    k.tube(lid+Vector3(0,0,.068),Vector3(.062,.036,.062),IRON,"rubber",Vector3(PI/2,0,0))
    f.box(Vector3(x,1.976,.154),Vector3(1.086,.164,.888),STEEL,"metal")
    f.box(Vector3(x,2.125,.068),Vector3(.78,.134,.624),"818d8b","metal")
    f.box(Vector3(x,2.419,-.04),Vector3(.424,.454,.439),STEEL,"metal")
    f.box(Vector3(x,2.562,-.298),Vector3(.399,.153,.102),IRON,"metal")
    for i in 5:
        k.box(Vector3(x,1.887,-.14+i*.126),Vector3(.9,.014,.067),IRON,"metal")
    k.box(Vector3(x,1.88,.521),Vector3(.86,.028,.05),LIGHTS.momo,"light")
    for i in 4:
        k.box(Vector3(x+.284+i*.048,1.97,.604),Vector3(.033,.033,.012),"9f3127" if i == 0 else IRON,"rubber")

func _pass(f, k, x: float, layout: int) -> void:
    _cabinet(f,x,"774134",STEEL)
    f.box(Vector3(x,1.98,-.2965),Vector3(.96,.72,.105),OAK,"wood")
    _board(k,x,"VEG MOMO\nDAL BHAT\nEXTRA ACHAR")
    # Raised pickup ledge, a row of achar pots and the order rail below the board.
    var depth := .59 + layout*.065
    for s in [-1,1]:
        f.box(Vector3(x+s*.472,.984,.491),Vector3(.044,.148,.249),STEEL,"metal")
    f.box(Vector3(x,1.08,depth),Vector3(1.094,.044,.41),OAK,"wood")
    k.box(Vector3(x,1.107,depth+.198),Vector3(1.094,.01,.014),BRASS,"brass")
    # The papad projects below the base of the steel plate. Seat it in a mat.
    k.tube(Vector3(x-.247,1.109,depth),Vector3(.332,.014,.332),"bd8549","fabric")
    goods.put(k,"thali",Vector3(x-.247,1.116,depth))
    goods.put(k,"momo_plate",Vector3(x+.238,1.102,depth))
    _shelf(f,x,1.186)
    goods.put(k,"plates",Vector3(x-.335,1.186,-.092))
    goods.put(k,"bowls",Vector3(x-.067,1.186,-.045))
    goods.put(k,"cutlery",Vector3(x+.418,1.186,-.026))
    for i in 3:
        goods.put(k,"bottle_oil",Vector3(x-.14+i*.135,.91,.17),0,i)
    for j in 3:
        var cup := Vector3(x+.067+j*.108,1.245,.014)
        k.tube(cup,Vector3(.1,.118,.1),STEEL,"metal")
        k.tube(cup+Vector3.UP*.06,Vector3(.089,.003,.089),["b84423","888936","d18431"][j],"ceramic")
        k.rod(cup+Vector3.UP*.06,cup+Vector3(.018,.171,-.023),.009,STEEL,"metal")
    k.box(Vector3(x,1.504,-.264),Vector3(1.03,.042,.17),STEEL,"metal")
    for i in 3+layout:
        k.box(Vector3(x-.41+i*.145,1.427,-.177),Vector3(.109,.156,.012),CREAM,"paper",Vector3(0,0,.08*(i%3-1)))
        k.box(Vector3(x-.41+i*.145,1.50,-.165),Vector3(.033,.04,.013),IRON,"metal")
        for j in 4:
            k.box(Vector3(x-.41+i*.145,1.458-.023*j,-.169),Vector3(.076,.004,.003),"594b41","paper")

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

func _shelf(f, x: float, y: float) -> void:
    f.box(Vector3(x,y-.019,-.1225),Vector3(1.078,.038,.453),OAK,"wood")
    for s in [-1,1]:
        var back := Vector3(x+s*.432,y-.227,-.333)
        f.rod(back,back+Vector3(0,.19,0),.032,IRON,"metal")
        f.rod(back,back+Vector3(0,.19,.36),.022,IRON,"metal")

func _brew(f, k, x: float) -> void:
    _range(f,k,x,"29695e")
    goods.put(k,"kettle",Vector3.RIGHT*x+KETTLE,0,0,1.25)
    # Blackened milk pan, rolled lip, tea and long-handled strainer.
    var pan := Vector3(x+.247,1.044,.19)
    k.tube(pan+Vector3.UP*.057,Vector3(.264,.114,.264),"67635a","metal")
    k.tube(pan+Vector3.UP*.115,Vector3(.28,.012,.28),STEEL,"metal")
    k.tube(pan+Vector3.UP*.122,Vector3(.254,.004,.254),"bc7543","ceramic")
    k.rod(pan+Vector3(0,.086,.12),pan+Vector3(.05,.114,.378),.033,IRON,"rubber")
    k.tube(pan+Vector3.UP*.128,Vector3(.118,.008,.118),STEEL,"metal")
    k.tube(pan+Vector3.UP*.133,Vector3(.103,.004,.103),"6d4834","metal")
    k.rod(pan+Vector3(0,.134,0),pan+Vector3(-.061,.146,-.286),.012,STEEL,"metal")
    _shelf(f,x,1.79)
    for i in 6:
        k.thing("jar_big",Vector3(x+(i-2.5)*.17,1.79,-.069),Vector3.ZERO,0,["653822","ede0c4","a26d33"][i%3])
    # A single bulb hangs forward of the tins on a gooseneck wall arm.
    var socket := Vector3(x,2.13,.45)
    f.box(Vector3(x,2.496,-.332),Vector3(.099,.127,.034),IRON,"metal")
    f.rod(Vector3(x,2.496,-.349),Vector3(x,2.496,.45),.029,IRON,"metal")
    f.rod(Vector3(x,2.496,.45),socket,.019,IRON,"rubber")
    k.tube(socket,Vector3(.064,.094,.064),BRASS,"brass")
    k.tube(socket-Vector3.UP*.046,Vector3(.247,.024,.247),"29695e","metal")
    k.oval(socket-Vector3.UP*.108,Vector3(.109,.142,.109),LIGHTS.tea,"light")

func _snacks(f, k, x: float, layout: int) -> void:
    _cabinet(f,x,"7d492d",OAK)
    goods.put(k,"radio",Vector3(x-.28,.91,.268),12,0,1.1)
    goods.put(k,"tray_samosa",Vector3(x+.229,.91,.066))
    # The draining board projects towards the stools. Carry six glasses
    # together in a wire rack with a centre grip.
    var p := Vector3(x,.936,.526+layout*.048)
    f.box(p-Vector3.UP*.013,Vector3(.855,.026,.388),STEEL,"metal")
    for j in 9:
        var rib := p+Vector3(-.38+.043*j,.004,0)
        k.box(rib,Vector3(.01,.008,.334),"7f9291","metal")
    var rack := p+Vector3(.214,.0,.0)
    for s in [-1,1]:
        var end := rack+Vector3(s*.148,0,0)
        k.rod(end,end+Vector3.UP*.19,.01,STEEL,"metal")
        for i in 3:
            goods.put(k,"tea_glass",rack+Vector3((i-1)*.096,0,s*.052))
        var rail := rack+Vector3(0,.052,s*.096)
        k.rod(rail-Vector3.RIGHT*.148,rail+Vector3.RIGHT*.148,.007,STEEL,"metal")
        k.box(end+Vector3.UP*.052,Vector3(.008,.008,.2),STEEL,"metal")
    k.rod(rack+Vector3(-.148,.19,0),rack+Vector3(.148,.19,0),.024,OAK,"wood")
    for j in 3:
        var top := 1.449+j*.276
        _shelf(f,x,top)
        goods.fill(k,"biscuits",Vector3(x,top,-.064),Vector2(1.014,.31),
            {"i":j+layout,"deep":2,"gap":.014,"lack":.06})
    k.box(Vector3(x,2.289,-.2155),Vector3(1.078,.193,.267),"305b52","wood")
    k.label(Vector3(x,2.289,-.077),"CHIYA PASAL",.096,CREAM,Kit.Lettering.SERIF,.98)

# Glazed counters flank the packing recess or run together at one end.
# Step the trays back on each rise so the names and lower rows stay in view.
const TRAYS := ["laddu","barfi","jalebi","rasgulla","peda","samosa"]
const GLASS_FRONT := .838
const GLASS_SIZE := Vector2(1.02,.946)

func _sweets(f, k, x: float, offset: int) -> void:
    f.box(Vector3(x,.238,.232),Vector3(1.098,.464,.937),"7a2620","wood")
    for i in 13:
        k.box(Vector3(x+(i-6)*.08,.243,.708),Vector3(.037,.397,.015),"ae5030","wood")
    f.box(Vector3(x,.26,.723),Vector3(.824,.19,.026),"782326","wood")
    k.label(Vector3(x,.26,.739),"मिठाई",.105,"ffe29a")
    f.box(Vector3(x,.481,.31),Vector3(1.105,.022,1.08),BRASS,"brass")
    for s in [-1,1]:
        for z in [-.207,.826]:
            f.box(Vector3(x+s*.526,1.012,z),Vector3(.032,1.04,.042),BRASS,"brass")
    for row in 3:
        var y := .537+.316*row
        var z := .592-.078*row
        f.box(Vector3(x,y-.0225,.287-.039*row),Vector3(1.021,.045,1.056-.078*row),STEEL,"metal")
        if row > 0:
            # Side channels carry the shallower shelves back to both uprights.
            for s in [-1,1]:
                f.box(Vector3(x+s*.522,y-.026,.309),Vector3(.024,.031,1.03),BRASS,"brass")
        k.box(Vector3(x,y-.014,z+.226),Vector3(1.017,.024,.008),BRASS,"brass")
        k.box(Vector3(x,y+.256,z+.119),Vector3(.967,.026,.045),"ffebbd","light")
        for i in 3:
            var index := (offset+row*2+i)%TRAYS.size()
            var p := Vector3(x+(i-1)*.333,y,z)
            goods.put(k,"tray_"+TRAYS[index],p)
            goods.price(k,p+Vector3(.109,0,.192),index)
            k.box(p+Vector3(-.027,.031,.177),Vector3(.178,.062,.01),CREAM,"paper")
            k.label(p+Vector3(-.027,.032,.184),TRAYS[index].to_upper(),.029,"7b2021",Kit.Lettering.TICKET,.163)
    f.box(Vector3(x,1.485,.292),Vector3(1.107,.094,1.127),"6d231e","wood")
    k.box(Vector3(x,1.489,.861),Vector3(1.107,.036,.014),BRASS,"brass")
    _shelf(f,x,1.842)
    for i in 4:
        goods.put(k,"sweet_box",Vector3(x+(i-1.5)*.247,1.842,-.024),0,i+offset,1.12)
    f.box(Vector3(x,2.141,-.2815),Vector3(1.063,.226,.135),"762a26","wood")
    k.label(Vector3(x,2.141,-.208),"LADDU  •  PEDA" if offset < 3 else "BARFI  •  JALEBI",.093,"ffe2a1",Kit.Lettering.PAINT,.98)

func _packing(f, k, x: float, layout: int) -> void:
    _cabinet(f,x,"812f24",OAK)
    goods.put(k,"scale",Vector3(x-.299,.91,.214),0,layout,1.15)
    goods.put(k,"sweet_box",Vector3(x+.19,.91,.229),-6,layout,1.38)
    # Greaseproof sheets, a spring pair of tongs, and twine on a spindle.
    k.box(Vector3(x+.211,.932,-.1),Vector3(.406,.044,.212),CREAM,"paper")
    for s in [-1,1]:
        var tip := Vector3(x+.185,.924,.454+s*.031)
        k.rod(Vector3(x-.034,.918,.454),tip,.013,STEEL,"metal")
        k.oval(tip,Vector3(.06,.028,.016),STEEL,"metal")
    var spool := Vector3(x+.452,.91,.162)
    k.tube(spool+Vector3.UP*.105,Vector3(.042,.21,.042),OAK,"wood")
    k.tube(spool+Vector3.UP*.088,Vector3(.104,.176,.104),BRASS,"fabric")
    for i in 6:
        k.tube(spool+Vector3.UP*(.014+.03*i),Vector3(.11,.009,.11),CREAM,"fabric")
    for j in 3:
        var y := 1.416+j*.226
        _shelf(f,x,y)
        for i in 4:
            goods.put(k,"sweet_box",Vector3(x+(i-1.5)*.252,y,-.017),0,i+j+layout,1.12)
    f.box(Vector3(x,2.157,-.2245),Vector3(1.068,.261,.249),"264b44","wood")
    k.label(Vector3(x,2.157,-.094),"GIFT BOXES",.103,CREAM)
    k.box(Vector3(x,2.006,-.167),Vector3(.973,.041,.084),LIGHTS.mithai,"light")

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
