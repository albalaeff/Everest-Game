extends Node3D
## One floor, no transfers between scenes. The shell, silhouettes and collision stay resident.
const Shutter := preload("res://src/Kathmandu/ShopShutter.gd")
var _shutter: Shutter
var _customer := false
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
# Fittings on the back wall must reach past the room-centred exit radius.
const FIT_LIMIT := 66.
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const Parcels := preload("res://src/Kathmandu/ShopParcels.gd")
const Dining := preload("res://src/Kathmandu/ShopDining.gd")
const Service := preload("res://src/Kathmandu/ShopService.gd")
const Counter := preload("res://src/Kathmandu/ShopCounter.gd")
const Expedition := preload("res://src/Kathmandu/ShopExpedition.gd")
const Market := preload("res://src/Kathmandu/ShopMarket.gd")
const Local := preload("res://src/Kathmandu/ShopLocal.gd")
const TRADES := {
    "trek":["KHUMBU ALPINE","BOOTS   /   GAITERS","DOWN   /   SHELLS","94362e",32],
    "oxygen":["SUMMIT OXYGEN","REGULATORS","SPARES   /   CASES","27587d",33],
    "kirana":["ASON PROVISIONS","दाल र चामल","मसला","206454",34],
    "craft":["COURTYARD CRAFTS","BOWLS","BRASSWORK","914337",11],
    "momo":["MOMO  &  DAL BHAT","मोमो","दाल भात","943d29",12],
    "tea":["CHIYA PASAL","चिया","BISCUITS","28716b",13],
    "textile":["ASAN HANDLOOM","सल र कम्बल","COTTON","753451",14],
    "pharmacy":["PHARMACY","FIRST AID","DRESSINGS","267966",15],
    "mobile":["PHONE REPAIRS","HANDSETS","SERVICE","35567c",16],
    "barber":["BARBER","SHAVE","CUT","316069",17],
    "tailor":["TAILOR","ALTERATIONS","THREAD","795535",18],
    "butcher":["MEAT COUNTER","FRESH CUTS","ORDERS","8b3636",19],
    "produce":["VEGETABLE MARKET","तरकारी","फलफूल","497042",20],
    "mithai":["MITHAI","मिठाई","GIFT BOXES","aa5128",21],
    "books":["BOOKS & MAPS","MAPS","FICTION","73482d",7],
    "pottery":["BHAKTAPUR POTTERY","THIMI   /   STONEWARE","माटोका भाँडा","973e29",0],
    "lokta":["NEPAL PAPER","नेपाली कागज","HANDMADE   /   LOKTA","8c3a40",23],
    "khaja":["DIDI KHAJA GHAR","खाजा","YOMARI   /   SEL ROTI","235848",26],
    "leaf":["MOUNTAIN TEA","ILAM   /   ORTHODOX","इलाम चिया","215749",4],
    "utensils":["SHRESTHA STORES","भाँडाकुँडा","COPPER   /   BRONZE","7a4331",27],
    "cafe":["HILL CAFÉ","COFFEE","TEA","664534",22]
}
const CREAM := "f3e7c9"
const DARK := "302824"
const OAK := "985e3c"
const BRASS := "c6944f"
const STEEL := "a8b2b1"
const TABLE_Z := -5.70
var _trade: String
var _layout: int
var _anchor: bool
var _half: float
var _colour: String
var _stock := Stock.new()
var _solid := StaticBody3D.new()
var _fittings := Node3D.new()
var _shell := Node3D.new()
var _proxy := Node3D.new()
var _fan := Node3D.new()
var _lamp := OmniLight3D.new()
var _display: Array[Vector3] = []
var _table_top := Vector3.ZERO
# Which way the room faces, its power and its daylight, as last told to the goods.
var _lit := Vector3.INF
var _loaded := false
var _inside := false
var _shown := Node3D.new()
var _drawer := Node3D.new()
var _readout: Label3D
var _receipt := 0.
var _sample: Node3D
var _offered := false
var _paper: AudioStreamPlayer3D
var _slide := 0.
var _rpm := 0.
var _night := false
var _rain := false
var _power := true
var _supply := 1.
var _steam: CPUParticles3D
var _tracks := Node3D.new()
var _wet := 0.
var _bell := AudioStreamPlayer3D.new()
var _till_sound := AudioStreamPlayer.new()
static var _glass: StandardMaterial3D

func build(trade: String, layout: int, width: float, anchor: bool) -> void:
    if trade in Local.STOCK:
        _stock = Local.new()
    _trade = trade
    _layout = layout
    _half = width * .5
    _anchor = anchor
    _colour = TRADES[trade][3]
    _fittings.name = "Fittings"
    _drawer.name = "CashDrawer"
    _shown.name = "Stock"
    _fittings.add_child(_shown)
    _fittings.add_child(_drawer)
    if not anchor:
        _make_sample()
    _fittings.visible = false
    _solid.collision_layer = 1
    _solid.collision_mask = 0
    add_child(_solid)
    add_child(_fittings)
    add_child(_shell)
    add_child(_proxy)
    var base := Kit.new(_shell, 105.)
    base.interior = true
    if not anchor:
        _threshold(base)
        _shutter = Shutter.new()
        _shutter.install(trade,layout,width)
        add_child(_shutter)
    _front(base)
    _walls(base)
    _fixtures(base)
    _lighting(base)
    if trade in ["momo","tea"]:
        _make_steam()
    _make_tracks()
    base.flush()
    _distant()
    if anchor:
        _dress()

# One opaque batch keeps the recess, colours and opening legible from across
# the block. The independent panes, shutter and collision never change tier.
func _distant() -> void:
    _proxy.visible = false
    var k := Kit.new(_proxy,105.)
    var opening := 1.39 if _anchor else .94
    var panel := _half-opening
    for side in [-1,1]:
        var x: float = side*(opening+panel*.5)
        k.box(Vector3(x,.26,0),Vector3(panel,.52,.225),DARK,"wood")
        k.box(Vector3(x,1.43,.04),Vector3(.041,1.8,.087),DARK,"metal")
        for post in [opening+.055,_half-.068]:
            k.box(Vector3(side*post,1.33,0),Vector3(.11,2.66,.25),DARK,"wood")
        k.box(Vector3(side*(_half-.52),1.,-3.37),Vector3(.58,2.,3.54),OAK,"wood")
        k.box(Vector3(side*(_half-1.07),.38,-.83),Vector3(1.55,.76,.70),_colour)
    k.box(Vector3(0,2.6,0),Vector3(2*_half,.55,.24),DARK,"wood")
    k.box(Vector3(0,.5,TABLE_Z),Vector3(4.94 if _anchor else _half*2-3.20,1.,.94),OAK,"wood")
    k.box(Vector3(0,1.44,-7.82),Vector3(2*_half-.25,2.88,.07),"dbc499","plaster")
    k.box(Vector3(0,.001,-3.98),Vector3(2*_half-.25,.01,7.82),"ad866a","tile")
    k.flush()

func schedule(minute: int) -> void:
    if _shutter:
        _shutter.schedule(minute)

func customer_inside(present: bool) -> void:
    _customer = present

func admitting() -> bool:
    return not _shutter or _shutter.admitting()

func shutter(player: Vector3, dt: float) -> void:
    if _shutter:
        _shutter.advance(player,dt,_customer)

func closed() -> bool:
    return _shutter != null and _shutter.closed()

# One identity for the street, back wall and counter, across all room layouts.
func sign_slot() -> int:
    return TRADES[_trade][4]

func store_name() -> String:
    return TRADES[_trade][0]

func half_width() -> float:
    return _half

func _threshold(k: Kit) -> void:
    # Gentle 1:8 bevel meets the footway even where it falls 55 mm below the shop.
    var support := StaticBody3D.new()
    support.collision_layer = 2
    support.collision_mask = 0
    add_child(support)
    var floor_box := BoxShape3D.new()
    floor_box.size = Vector3(_half*2-.19,.112,7.955)
    var slab := CollisionShape3D.new()
    slab.shape = floor_box
    slab.position = Vector3(0,-.056,-3.9625)
    support.add_child(slab)

    # An inclined box presents a vertical end face at the join. Bury that
    # edge inside the slab and bring the lip up gently to the metal surface.
    var lip := Vector3(0,.002,.02)
    var toe := Vector3(0,-.083,.70)
    var points := PackedVector3Array()
    for x in [-.97,.97]:
        for point in [Vector3(0,-.006,-.16),lip,toe,Vector3(0,-.112,.70),Vector3(0,-.112,-.16)]:
            points.append(point + Vector3.RIGHT*x)
    var wedge := ConvexPolygonShape3D.new()
    wedge.margin = .001
    wedge.points = points
    var ramp := CollisionShape3D.new()
    ramp.shape = wedge
    support.add_child(ramp)
    # Return the sill to the tile edge so the lower pavement cannot show
    # through between the metal and the shop floor.
    _sill_plate(k,Vector3(0,.006,-.07),lip)
    _sill_plate(k,lip,toe)

func _sill_plate(k: Kit, back: Vector3, front: Vector3) -> void:
    var angle := atan2(back.y-front.y,front.z-back.z)
    var centre := (back+front)*.5 - Vector3.UP.rotated(Vector3.RIGHT,angle)*.04
    k.box(centre,Vector3(1.94,.08,back.distance_to(front)),"8c7f70","metal",Vector3(angle,0,0))

func _block(p: Vector3, size: Vector3) -> void:
    var collision := CollisionShape3D.new()
    var shape := BoxShape3D.new()
    shape.size = size
    collision.shape = shape
    collision.position = p
    _solid.add_child(collision)

func _front(k: Kit) -> void:
    var opening := 1.39 if _anchor else .94
    var w := _half-opening
    if not _glass:
        _glass = StandardMaterial3D.new()
        _glass.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
        _glass.cull_mode = BaseMaterial3D.CULL_DISABLED
        _glass.albedo_color = Color(.68,.81,.82,.105)
        _glass.roughness = .14
        _glass.metallic_specular = .48
    for side in [-1,1]:
        var x: float = side*(opening+w*.5)
        _block(Vector3(x,1.32,0), Vector3(w,2.64,.22))
        k.box(Vector3(x,.26,0),Vector3(w,.52,.225),DARK,"wood")
        k.box(Vector3(x,.51,0),Vector3(w,.06,.33),OAK,"wood")
        k.box(Vector3(x,2.44,0),Vector3(w,.24,.225),DARK,"wood")
        for post in [opening+.055,_half-.068]:
            k.box(Vector3(side*post,1.33,0),Vector3(.11,2.66,.25),DARK,"wood")
        k.box(Vector3(x,1.43,.04),Vector3(.041,1.8,.087),DARK,"metal")
        k.box(Vector3(x,2.06,.04),Vector3(w,.046,.09),DARK,"metal")
        k.box(Vector3(x,.87,.048),Vector3(w,.022,.032),BRASS,"brass")
        var glass := MeshInstance3D.new()
        var pane := QuadMesh.new()
        pane.size = Vector2(w-.17,1.81)
        glass.mesh = pane
        glass.position = Vector3(x,1.43,.031)
        glass.material_override = _glass
        glass.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        glass.visibility_range_end = 72
        add_child(glass)
    k.box(Vector3(0,2.69,0),Vector3(2*_half,.38,.24),DARK,"wood")
    for j in 4:
        k.box(Vector3(0,2.51+j*.056,.135),Vector3(opening*2,.051,.07),"85827a","metal")
    k.box(Vector3(0,.009,-.52),Vector3(1.63,.009,.82),"584339","rubber")
    for j in 10:
        k.box(Vector3(0,.015,-.86+j*.075),Vector3(1.53,.004,.013),"866746","fabric")
    _bell.name = "DoorBell"
    _bell.stream = preload("res://sounds/city/bell.ogg")
    _bell.pitch_scale = .96+.04*_layout
    _bell.max_polyphony = 2
    _bell.position = Vector3(.65,2.27,-.14)
    _bell.unit_size = 1.65
    _bell.max_distance = 8
    _bell.volume_db = -13
    _bell.max_db = -10
    add_child(_bell)
    _till_sound.name = "Till"
    _till_sound.stream = preload("res://sounds/city/till.ogg")
    _till_sound.process_mode = Node.PROCESS_MODE_ALWAYS
    _till_sound.volume_db = -14
    add_child(_till_sound)
    k.rod(Vector3(.65,2.54,-.14), _bell.position,.009,BRASS,"brass")
    k.oval(_bell.position,Vector3(.09,.09,.09),BRASS,"brass")
    k.tube(_bell.position-Vector3.UP*.04,Vector3(.114,.026,.114),BRASS,"brass")

func _walls(k: Kit) -> void:
    # Shallow painted linings inside the existing brick shell. Keep the original floor support.
    var w := _half*2-.25
    k.box(Vector3(0,2.92,-3.96),Vector3(w,.08,7.89),"c9b998","plaster")
    k.box(Vector3(0,.001,-3.98),Vector3(w,.01,7.82),
        ["ad866a","9fa8a7","b49978"][_layout],"tile")
    for i in 4:
        k.box(Vector3(0,2.804,-.41-i*2.35),Vector3(w,.15,.17),DARK,"wood")
    for side in [-1,1]:
        k.box(Vector3(side*(_half-.141),1.42,-3.96),Vector3(.063,2.84,7.85),"d6bc96","plaster")
        k.box(Vector3(side*(_half-.18),.45,-3.96),Vector3(.04,.90,7.85),OAK,"wood")
    k.box(Vector3(0,1.44,-7.82),Vector3(w,2.88,.07),"dbc499","plaster")
    k.board(Vector3(0,2.36,-7.73),Vector3(minf(5,w-.3),.52,.092),_colour,sign_slot())
    k.box(Vector3(0,2.09,-7.722),Vector3(minf(5,w-.3),.023,.14),BRASS,"brass")
    k.box(Vector3(0,.51,-7.75),Vector3(w,1.02,.08),DARK,"wood")

func _fixtures(k: Kit) -> void:
    var length := 4.94 if _anchor else _half*2-3.20
    var center := Vector3(0,.495,TABLE_Z)
    _block(center,Vector3(length,.99,.94))
    if _anchor:
        var detail := _fitting_kit(_fittings)
        k.bay(Vector3(0,0,TABLE_Z))
        detail.bay(Vector3(0,0,TABLE_Z))
        Counter.new().build(k,detail,_trade)
        detail.flush()
        k.bay()
    else:
        k.box(center,Vector3(length-.08,.99,.87),DARK,"wood")
        var strips := floori(length/.14)
        for i in strips:
            k.box(Vector3((i-(strips-1)*.5)*.136,.51,-5.245),Vector3(.127,.83,.04),
                OAK if i%4 else "865437","wood")
        k.box(Vector3(0,.983,TABLE_Z),Vector3(length,.074,.94),"553327","wood")
        k.box(Vector3(0,.93,-5.226),Vector3(length,.024,.021),BRASS,"brass")
    var badge := .67 if _anchor and _trade != "trek" else .57
    k.board(Vector3(0,badge,-5.195),Vector3(1.91,.28,.056),_colour,sign_slot())
    # The workstation replaces a rack. Preserve the facing wall for retail stock.
    for side in [-1,1]:
        var x: float = side * (_half-.52)
        if _work_side(side):
            _workstation(side,x)
            continue
        k.bay(Vector3(x,0,-3.37), -side*PI*.5)
        var rows := _rows(side)
        var h := .33 + .465*rows
        _block(Vector3(x,h*.5,-3.37),Vector3(.58,h,3.54))
        k.box(Vector3(0,h*.5,-.257),Vector3(3.54,h,.06),"563a2c","wood")
        for j in 4:
            k.box(Vector3(-1.735+1.156*j,h*.5,0),Vector3(.061,h,.535),DARK,"wood")
        for j in rows+1:
            k.box(Vector3(0,.195+j*.465,0),Vector3(3.53,.042,.545),OAK,"wood")
            k.box(Vector3(0,.19+j*.465,.275),Vector3(3.53,.024,.018),BRASS,"brass")
        k.box(Vector3(0,h-.062,0),Vector3(3.57,.196,.56),_colour,"wood")
        k.rail(Vector3(0,h-.063,.287),_trade,_layout,TRADES[_trade][1 if side<0 else 2])
        k.bay()
    var wx := _half-1.07
    # Offset a freestanding display in larger bays without cutting across the walk.
    var stand := -wx if _anchor or _layout != 2 else -1.53
    _table(k,Vector3(stand,.64,-.83))
    if _layout != 1:
        _table(k,Vector3(wx,.66,-.83))
    elif _anchor:
        _table(k,Vector3(wx,.54,-.84))
    if _anchor:
        # Keep the island across from the workstation. Leave a through route
        # between the island and the remaining stock wall as well.
        var x := -2.05 if _work_side(1) else 2.05
        var z: float = [-3.34,-2.62,-3.66][_layout]
        _table(k,Vector3(x,.74,z))
    elif _layout == 1:
        _table(k,Vector3(wx,.76,-1.03))
    if _trade in ["tea","momo","cafe"]:
        _seating(k)
    elif not _anchor and _half > 3.32:
        var lateral := 1.63 if _layout == 1 else -1.63
        _table(k,Vector3(lateral,.72,-2.36-_layout*.58))
    _backbar(k)

func _work_side(side: int) -> bool:
    if _anchor:
        return side == (1 if _trade == "trek" else -1)
    return side == (-1 if _layout == 1 else 1)

func _fitting_kit(parent: Node3D) -> Kit:
    var kit := Kit.new(parent,FIT_LIMIT)
    kit.interior = true
    kit.cast_shadows = false
    return kit

func _workstation(side: int, x: float) -> void:
    var work := _fitting_kit(_fittings)
    var yaw := -side*PI*.5
    var centre := Vector3(x,0,-3.37)
    work.bay(centre,yaw)
    var frame := Kit.new(_shell,105.)
    frame.interior = true
    frame.bay(centre,yaw)
    if _trade in Local.STOCK:
        (_stock as Local).furnish(frame,work,_trade,_layout)
    elif _trade in Service.LIGHTS:
        Service.new().furnish(frame,work,_trade,_layout)
    elif _trade in Dining.LIGHTS:
        Dining.new().furnish(frame,work,_trade,_layout)
    elif _trade in Market.LIGHTS:
        Market.new().furnish(frame,work,_trade,_layout)
    else:
        Expedition.new().build(frame,work,_trade,_layout)
    if _trade in ["butcher","mithai"]:
        for i in 3:
            var offset := (i-1)*1.12
            if is_equal_approx(offset,Dining.station(_layout)):
                continue
            if _trade == "butcher":
                _case_glass(centre,yaw,Vector3(offset,.94,Market.GLASS_FRONT),Market.GLASS_SIZE)
            else:
                _case_glass(centre,yaw,Vector3(offset,.965,Dining.GLASS_FRONT),Dining.GLASS_SIZE)
    # Align contact to the working edge, including the recessed weigh point.
    var edges: Array = Market.JOINTS.get(_trade,Kit.SECTIONS)
    if _trade in Dining.LIGHTS or _trade in Service.LIGHTS:
        edges = Market.CABINETS
    if _trade in Local.STOCK:
        edges = Local.JOINTS
    var depths := work.front_depths(edges)
    var supports := frame.front_depths(edges)
    frame.flush()
    for i in depths.size():
        var span: float = edges[i+1]-edges[i]
        var z: float = -3.37+side*(edges[i]+span*.5)
        var d := maxf(depths[i],supports[i])+.30
        if d > .10:
            _block(Vector3(x+side*(.30-d*.5),.895,z),Vector3(d,1.79,span))
    work.flush()

func _case_glass(centre: Vector3, yaw: float, offset: Vector3, size: Vector2) -> void:
    var pane := MeshInstance3D.new()
    var glass := QuadMesh.new()
    glass.size = size
    pane.mesh = glass
    pane.material_override = _glass
    pane.rotation.y = yaw
    pane.position = centre + Basis(Vector3.UP,yaw)*offset
    pane.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    _fittings.add_child(pane)

func _seating(k: Kit) -> void:
    var side := 1 if _layout == 1 else -1
    var x := side * maxf(_half-1.36,1.35)
    var z := -2.72-_layout*.43
    _block(Vector3(x,.388,z),Vector3(.88,.77,1.93))
    k.box(Vector3(x,.74,z),Vector3(.84,.065,.82),OAK,"wood")
    k.tube(Vector3(x,.37,z),Vector3(.093,.74,.093),STEEL,"metal")
    k.tube(Vector3(x,.036,z),Vector3(.50,.07,.50),DARK,"metal")
    for facing in [-1,1]:
        var seat := Vector3(x,.424,z+.734*facing)
        k.box(seat,Vector3(.82,.084,.368),_colour,"wood")
        for leg in [-1,1]:
            k.box(seat+Vector3(.318*leg,-.21,0),Vector3(.082,.42,.29),DARK,"wood")
    # Two places laid, one of them just served. The base batch lives all day: draw only plain
    # shapes with it and leave the goods to the dressing.
    _table_top = Vector3(x,.773,z)

func _lay_table(k: Kit) -> void:
    if _table_top == Vector3.ZERO:
        return
    var p := _table_top
    k.part()
    for s in [-1,1]:
        var q := p+Vector3(.03*s,0,.24*s)
        match _trade:
            "momo":
                k.thing("momo_plate",q,Vector3(0,s*.7,0))
                _stock.put(k,"cutlery",p+Vector3(.3,0,.16*s))
                k.thing("tumblers",p+Vector3(-.26,0,.2*s),Vector3.ZERO,0,"ffffff",1.,.8)
            "tea":
                _stock.put(k,"tea_glass",q,30*s)
                _stock.fill(k,"biscuits",p+Vector3(-.22,0,.1*s),Vector2(.2,.07),{"i":s+1,"deep":1})
            _:
                _stock.put(k,"cup",q,70*s,2+s)
    match _trade:
        "momo":
            k.thing("jar_label",p+Vector3(-.05,0,0),Vector3(0,.4,0),4,"a5260f")
            k.thing("bottle_oil",p+Vector3(.09,0,-.03),Vector3(0,-.3,0),7,"b0230f")
        "tea":
            _stock.put(k,"jar_big",p+Vector3(.16,0,-.04),0,6)
        _:
            _stock.put(k,"tray_cake",p+Vector3(-.02,.002,0),90)

func _rows(side: int) -> int:
    if _trade in ["tea","momo","cafe","barber"]:
        return 2 if side == 1 else 3
    return 3 if (_layout == 1 and side < 0) or (_layout == 2 and side > 0) else 5

func _table(k: Kit, p: Vector3) -> void:
    _display.append(p)
    var body := Vector3(p.x,p.y*.5,p.z)
    _block(body,Vector3(1.55,p.y,.70))
    k.box(p-Vector3.UP*.036,Vector3(1.55,.072,.70),OAK,"wood")
    k.box(p-Vector3.UP*.093,Vector3(1.48,.046,.64),_colour)
    for x in [-.69,.69]:
        for z in [-.27,.27]:
            k.box(body+Vector3(x,0,z),Vector3(.072,p.y-.055,.07),DARK,"wood")
    k.box(Vector3(p.x,.17,p.z),Vector3(1.45,.056,.61),DARK,"wood")

func _backbar(k: Kit) -> void:
    var reserve := Expedition.reserve_width(_trade,_half)
    if reserve > 0.:
        _block(Expedition.reserve_centre(reserve),Vector3(reserve,.984,.566))
    var w := minf(2.62,_half-.48)
    var x := -.26-w*.5
    _block(Vector3(x,1.0,-7.455),Vector3(w,2.,.51))
    k.box(Vector3(x,1.,-7.69),Vector3(w,2.,.07),DARK,"wood")
    # Stop at the inner faces of the posts. Full-width shelves flicker through
    # the sides when the player moves at the counter.
    var post := .056
    var depth := .46
    var z := -7.655 + depth*.5
    for j in 4:
        k.box(Vector3(x,.527+j*.484,z),Vector3(w-2.*post,.048,depth),OAK,"wood")
    for side in [-1,1]:
        k.box(Vector3(x+side*(w-post)*.5,1.0,z),Vector3(post,2.,depth),DARK,"wood")

func _lighting(k: Kit) -> void:
    var white: String = ["ffe3b1","e2f5ff","ffdeb2"][_layout]
    _lamp.position = Vector3(0,2.42,-3.83)
    if _trade in Local.STOCK:
        white = Local.LIGHT[_trade]
        var side := 1. if _work_side(1) else -1.
        _lamp.position = Vector3(side*(_half-1.66),2.08,-3.37+side*((_layout+1)%3-1)*1.12)
    elif _trade in Service.LIGHTS:
        white = Service.LIGHTS[_trade]
        var side := 1. if _work_side(1) else -1.
        _lamp.position = Vector3(side*(_half-1.58),1.93,-3.37+side*Service.station(_layout))
    elif _trade in Market.LIGHTS:
        white = Market.LIGHTS[_trade]
        var side := 1. if _work_side(1) else -1.
        var z := -3.37
        if _trade == "books":
            z += side*((_layout+1)%3-1)*1.12
        elif _trade in ["textile","tailor","butcher"]:
            z += side*Dining.station(_layout)
        _lamp.position = Vector3(side*(_half-1.74),2.16 if _trade != "produce" else 1.87,z)
    elif _trade in Dining.LIGHTS:
        white = Dining.LIGHTS[_trade]
        var side := 1. if _work_side(1) else -1.
        _lamp.position = Vector3(side*(_half-1.57),1.86,-3.37+side*Dining.station(_layout))
    _lamp.light_color = Color(white)
    _lamp.omni_attenuation = .73
    _lamp.omni_range = 5.85
    _lamp.light_energy = 1.96
    _lamp.visible = false
    add_child(_lamp)
    for side in [-1,1]:
        var x: float = side * _half*.54
        k.box(Vector3(x,2.795,-4.1),Vector3(.21,.16,1.83),STEEL,"metal")
        for n in [-1,1]:
            k.rod(Vector3(x+.051*n,2.694,-4.92),Vector3(x+.051*n,2.694,-3.28),.042,white,"light")
        var socket := Vector3(x,2.47,-1.18)
        k.rod(socket,Vector3(x,2.88,-1.18),.025,DARK,"rubber")
        k.tube(socket,Vector3(.26,.115,.26),_colour,"metal")
        k.oval(socket-Vector3.UP*.074,Vector3(.158,.088,.158),white,"light")
    _fan.position = Vector3(0,2.54,-3.05)
    _fittings.add_child(_fan)
    var hub := _fitting_kit(_fan)
    hub.tube(Vector3.UP*.165,Vector3(.029,.33,.029),STEEL,"metal")
    hub.tube(Vector3.ZERO,Vector3(.206,.117,.206),DARK,"metal")
    for j in 3:
        hub.bay(Vector3.ZERO,j*TAU/3)
        hub.box(Vector3(.339,0,0),Vector3(.514,.018,.104),"76604b","metal",Vector3(.115,0,0))
    hub.flush()

func _dress() -> void:
    var k := _fitting_kit(_shown)
    for side in [-1,1]:
        if _work_side(side):
            continue
        k.bay(Vector3(side * (_half-.52),0,-3.37), -side*PI*.5)
        for col in 6:
            # Each third of the wall is drawn as finely as its own distance asks.
            if col%2 == 0:
                k.part()
            for row in _rows(side):
                var slot: int = row*7+col+_layout*17+(7 if side>0 else 0)
                var x := (col-2.5)*.577
                var foot := Vector3(x,.216+row*.465,.017)
                if slot%13 == 3 or (col < 3 and row == 1 and side == 1):
                    Parcels.shelf(k,_trade,foot,slot)
                else:
                    _stock.shelf(k,_trade,foot,slot)
                if (col+row)%3 == 0:
                    _stock.price(k,Vector3(x+.17,.216+row*.465,.243),slot,8.-slot%17)
    k.bay()
    _stock.against_wall = false
    for i in _display.size():
        k.part()
        _stock.feature(k,_trade,_display[i],i%3)
        _stock.under(k,_trade,Vector3(_display[i].x,.198,_display[i].z),i)
    _stock.against_wall = true
    k.part()
    var w := minf(2.62,_half-.48)
    var cols := floori((w-.12)/.54)
    for row in 3:
        for i in cols:
            var foot := Vector3(-.26-w*.5+(i-(cols-1)*.5)*.54,.551+row*.484,-7.43)
            if row == 1 and i == 0:
                Parcels.shelf(k,_trade,foot,_layout)
            else:
                _stock.shelf(k,_trade,foot,row*7+i+9)
    var reserve := Expedition.reserve_width(_trade,_half)
    if reserve > 0.:
        k.part()
        Expedition.new().reserve(k,_trade,_layout,reserve)
    _lay_table(k)
    k.part()
    _till(k)
    _wiring(k)
    k.flush()
    _loaded = true
    _lit = Vector3.INF

func _till(k: Kit) -> void:
    # Preserve the view of the existing seller. The register display faces the queue.
    var x := 1.77 if _anchor else -.45
    var p := Vector3(x,1.02,-5.75)
    # Keys and drawer to the seller, a small display on a post to the queue.
    k.thing("till",p,Vector3(0,PI,0))
    k.tube(p+Vector3(.12,.29,.09),Vector3(.022,.3,.022),DARK,"metal")
    k.box(p+Vector3(.12,.45,.09),Vector3(.25,.085,.042),"25282d","rubber")
    k.box(p+Vector3(.12,.45,.112),Vector3(.226,.062,.003),"17332c")
    _readout = k.label(p+Vector3(.12,.45,.1145),"NPR     0.00",.026,"a6e5ca",Kit.Lettering.SCREEN,.211)
    if _anchor:
        _drawer.position = p
        var slide := Kit.new(_drawer,17.)
        slide.box(Vector3(0,.044,-.025),Vector3(.33,.06,.31),STEEL,"metal")
        slide.box(Vector3(0,.044,-.189),Vector3(.342,.07,.014),"50545a","metal")
        slide.box(Vector3(0,.046,-.2),Vector3(.1,.016,.016),STEEL,"metal")
        for j in 3:
            slide.box(Vector3((j-1)*.1,.077,-.09),Vector3(.082,.012,.141),
                ["bac89b","c7a6a4","a7c6ce"][j],"paper")
        slide.flush()
    # The day's bills, a calculator's worth of sums, and something to write with.
    for j in 3:
        k.box(Vector3(.69+j*.014,1.024+j*.002,-5.62),Vector3(.148,.002,.21),CREAM,"paper",Vector3(0,.08*j,0))
    for j in 9:
        k.box(Vector3(.70-.01*(j%3),1.0302,-5.70+j*.018),Vector3(.112-.02*(j%3),.0004,.0016),"6a6e7c","paper",Vector3(0,.16,0))
    _stock.put(k,"pens",Vector3(.9,1.02,-5.79),30,1)
    # The narrowest showroom counter ends at x=1.10.
    var journal := 1.1 if _anchor else minf(1.1,_half-1.69)
    _stock.put(k,"notebook",Vector3(journal,1.02,-5.92),0,2)
    if _anchor:
        _stock.put(k,"tea_glass",Vector3(.33,1.02,-5.52),20)
        k.tube(Vector3(.33,1.0215,-5.52),Vector3(.1,.003,.1),STEEL,"metal")
        _stock.shelf(k, _trade, Vector3(-1.81,1.02,-5.65),0)
        _stock.shelf(k, _trade, Vector3(-1.11,1.02,-5.62),1)
        if _trade == "kirana":
            _stock.put(k,"scale",Vector3(-.40,1.02,-5.69),0,1)
    else:
        Parcels.counter(k,_trade,_layout,_half-1.60)
    # A tear-off stock sheet, pin, ruled columns and a turned corner behind the seller.
    p = Vector3(1.71,1.60,-7.76)
    k.box(p,Vector3(.49,.69,.022),CREAM,"paper")
    k.box(p+Vector3(0,.27,.013),Vector3(.49,.15,.008),_colour,"paper")
    k.label(p+Vector3(0,.27,.02),"Deliveries",.052,CREAM,Kit.Lettering.CHALK,.45)
    for j in 9:
        k.box(p+Vector3(0,.15-j*.051,.015),Vector3(.443,.004,.004),"ac937a","paper")
        if j%4 != 2:
            k.box(p+Vector3(-.08,.165-j*.051,.016),Vector3(.12+j*.009,.009,.005),"67584c","paper")
    k.oval(p+Vector3(0,.32,.024),Vector3(.022,.022,.012),BRASS,"brass")

func _wiring(k: Kit) -> void:
    var x := _half-.33
    k.box(Vector3(x,1.64,-7.735),Vector3(.23,.31,.069),"979081","metal")
    for index in 3:
        var a := Vector3(x-.055+index*.047,1.78,-7.69)
        var b := Vector3(x-.12,2.77,-7.61)
        k.rod(a,b,.012,DARK,"rubber")
        for j in 7:
            var u := (j+1)/7.
            var end := Vector3(lerpf(x-.12,-x,u),2.77-(.09+.04*index)*sin(PI*u),-7.61)
            k.rod(b,end,.012,DARK,"rubber")
            b = end

func visit(eye: Vector3, dt: float) -> void:
    var d := eye.distance_squared_to(Vector3(0,1.5,-3.8))
    _proxy.visible = d > (72.*72. if _proxy.visible else 80.*80.)
    _shell.visible = not _proxy.visible
    # Keep detail while inside or looking through a window. Hysteresis covers passing cars.
    var nearby := d < (58.*58. if _fittings.visible else 52.*52.) and eye.z > -9. and not closed()
    # Allow time to build stock behind the shell, even before rounding a corner.
    if not _loaded and d < 68.*68. and not closed():
        _dress()
    _fittings.visible = nearby
    _wet = maxf(0.,_wet-dt)
    _tracks.visible = nearby and _wet > 0. and d < 12.*12.
    if not _anchor and _loaded and d > 86.*86.:
        for item in _shown.get_children():
            _shown.remove_child(item)
            item.queue_free()
        _loaded = false
        _readout = null
    _lamp.visible = nearby and d < 24.*24. and _supply > .01
    if _steam:
        _steam.emitting = nearby and d < 14.*14. and _power
    if not _anchor and _offered and not can_inspect(eye):
        _offer(false)
    if nearby:
        _operate(dt)
    elif _receipt > 0:
        _receipt = 0
        _drawer.position.z = -5.75
    var entered := eye.z < -.19 and eye.z > -7.87 and absf(eye.x) < _half and eye.y < 2.98
    if entered and not _inside and eye.z > -.61 and absf(eye.x) < 1.4:
        _bell.play()
        if _rain:
            _wet = 28.
            _tracks.visible = true
    if entered or eye.z > .18 or not nearby:
        _inside = entered

# Only confirmed saves drive the till. The expedition inventory remains the single owner.
func paid(amount: int) -> void:
    if _anchor and _readout:
        _readout.text = "NPR  %d" % amount
        _till_sound.play()
        _receipt = 2.4

func set_conditions(night: bool, raining: bool, power: bool) -> void:
    _night = night
    _rain = raining
    _power = power

# Give each showroom one identifiable piece to examine, instead of fitting
# a whole shelf arrangement onto a shallower moving surface.
const SAMPLES := {
    "trek":[["boots","hiking boots"],["goggles","snow goggles"],["headlamp","headlamp"]],
    "oxygen":[["regulator","regulator"],["hose","oxygen hose"],["mask","oxygen mask"]],
    "kirana":[["jar_big","spice jar"],["rice_bag","rice bag"],["jar_label","pickle jar"]],
    "craft":[["bowl_sing","singing bowl"],["butter_lamp","butter lamp"],["prayer_drum","prayer wheel"]],
    "momo":[["momo_plate","momo plate"],["thali","thali"],["steamer","steamer"]],
    "tea":[["tea_glass","chiya glass"],["biscuits","biscuits"],["kettle","kettle"]],
    "textile":[["shawl_fold","folded shawl"],["bolt_flat","folded cloth"],["topi","Dhaka topi"]],
    "pharmacy":[["first_aid","first aid kit"],["soap","soap"],["medicine_box","sealed carton"]],
    "mobile":[["phone","handset"],["charger","charger"],["phone_box","boxed phone"]],
    "barber":[["clippers","clippers"],["combs","comb set"],["aftershave","aftershave bottle"]],
    "tailor":[["scissors","tailoring shears"],["tape","measuring tape"],["cone","thread cone"]],
    "butcher":[["eggs","egg tray"],["tray_steel","steel tray"],["carton","packing carton"]],
    "produce":[["nanglo","nanglo"],["poly_bag","packed produce"],["nanglo","winnowing tray"]],
    "mithai":[["sweet_box","mithai box"],["tray_laddu","laddu"],["tray_jalebi","jalebi"]],
    "books":[["map_folded","trekking map"],["book","book"],["notebook","notebook"]],
    "cafe":[["coffee_bag","coffee beans"],["cup","coffee cup"],["tray_cake","cake selection"]]
}

func _tray_good(kit: Kit) -> void:
    if _trade in Local.STOCK:
        (_stock as Local).tray(kit,_trade,_layout)
        return
    var good: String = SAMPLES[_trade][_layout][0]
    var box := Kit.bounds(good)
    var scale_ := minf(1.,minf(.54/box.size.x,minf(.39/box.size.y,.381/box.size.z)))
    var foot := box.get_center()
    foot.y = box.position.y
    _stock.put(kit,good,Vector3(0,.036,-.008)-foot*scale_,0,_layout,scale_)

# A physical sliding tray keeps the sample supported, even when the visitor walks away.
# Inspecting it never adds goods to the expedition manifest.
func _make_sample() -> void:
    _sample = Node3D.new()
    _fittings.add_child(_sample)
    _sample.position = Vector3(.126,1.02,-5.91)
    var kit := Kit.new(_sample,19.)
    kit.interior = true
    kit.box(Vector3(0,.017,0),Vector3(.589,.034,.436),OAK,"wood")
    kit.box(Vector3(0,.036,.206),Vector3(.589,.046,.023),BRASS,"brass")
    kit.box(Vector3(0,.035,-.008),Vector3(.558,.002,.398),CREAM,"paper")
    _tray_good(kit)
    kit.flush()

func can_inspect(eye: Vector3) -> bool:
    return not _anchor and not closed() and eye.z > -5.21 and eye.z < -3.92 and absf(eye.x-.13)<.88 and eye.y < 2.45

func sample_prompt() -> String:
    if _offered:
        return "E   Return the tray"
    if _trade in Local.STOCK:
        return "E   Inspect " + Local.NAMES[Local.sample(_trade,_layout)]
    return "E   Inspect the " + SAMPLES[_trade][_layout][1]

func inspect_sample(eye: Vector3) -> void:
    if can_inspect(eye):
        _offer(not _offered)

func _offer(out: bool) -> void:
    _offered = out
    if not _paper:
        _paper = AudioStreamPlayer3D.new()
        _paper.unit_size = 1.
        _paper.max_distance = 3.
        _paper.volume_db = -12.
        _sample.add_child(_paper)
    _paper.stream = preload("res://sounds/city/pageOpen.ogg") if out else preload("res://sounds/city/pageClose.ogg")
    _paper.play()

func _operate(dt: float) -> void:
    if not _anchor:
        _slide = move_toward(_slide,1. if _offered else 0.,dt*1.77)
        _sample.position.z = -5.91+.441*smoothstep(0.,1.,_slide)
    if _receipt > 0.:
        _receipt = maxf(0.,_receipt-dt)
        var travel := smoothstep(0.,.49,_receipt)*(1.-smoothstep(2.07,2.4,_receipt))
        _drawer.position.z = -5.75-.125*travel
    _rpm = move_toward(_rpm,3.25+_layout*.51 if _power else 0.,dt*1.35)
    _fan.rotate_y(dt*_rpm)
    var supply := move_toward(_supply,1. if _power else 0.,dt*3.1)
    # A single brief dip in the local fixture on failure. Never pulse the scene exposure.
    var light := supply if _power else supply*(1.-.56*maxf(0.,1.-absf(supply-.74)*6.))
    if not is_equal_approx(_supply, supply):
        _supply = supply
        for mesh in _shell.get_children() + _fittings.get_children():
            if mesh is MultiMeshInstance3D:
                mesh.set_instance_shader_parameter("supply",light)
    var lit := Vector3(global_rotation.y,snappedf(light,.02),.12 if _night else .6 if _rain else 1.)
    if _loaded and lit != _lit:
        _lit = lit
        _tell_goods(_fittings)
    _lamp.light_energy = (2.18 if _night else 1.96)*light

# The goods' shine shows the room round them, so they need to know how it stands and how it is lit.
func _tell_goods(node: Node) -> void:
    for batch in node.get_children():
        if batch.is_in_group("shop_goods"):
            batch.set_instance_shader_parameter("room_yaw",_lit.x)
            batch.set_instance_shader_parameter("supply",_lit.y)
            batch.set_instance_shader_parameter("daylight",_lit.z)
        elif batch.get_child_count():
            _tell_goods(batch)

func _make_tracks() -> void:
    add_child(_tracks)
    _tracks.visible = false
    var kit := Kit.new(_tracks,12.)
    for i in 4:
        var foot := Vector3((i%2-.5)*.24,.009,-1.15-i*.48)
        kit.oval(foot,Vector3(.106,.003,.15),"645446","ceramic")
        kit.oval(foot+Vector3.BACK*.13,Vector3(.088,.003,.083),"645446","ceramic")
    kit.flush()

func _make_steam() -> void:
    _steam = CPUParticles3D.new()
    var card := QuadMesh.new()
    card.size = Vector2(.175,.22)
    var fog := StandardMaterial3D.new()
    fog.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
    fog.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
    fog.vertex_color_use_as_albedo = true
    var texture := GradientTexture2D.new()
    texture.fill = GradientTexture2D.FILL_RADIAL
    texture.fill_from = Vector2(.5,.5)
    texture.fill_to = Vector2(1.,.5)
    texture.gradient = Gradient.new()
    texture.gradient.colors = PackedColorArray([Color(1,1,1,.20),Color(1,1,1,0)])
    fog.albedo_texture = texture
    card.material = fog
    _steam.mesh = card
    var side := 1. if _work_side(1) else -1.
    var origin := Vector3(side*(_half-.52),0,-3.37)
    _steam.position = origin + Basis(Vector3.UP,-side*PI*.5)*Dining.steam(_trade,_layout)
    _steam.emitting = false
    _steam.amount = 12
    _steam.lifetime = 1.72
    _steam.direction = Vector3.UP
    _steam.spread = 11.
    _steam.initial_velocity_min = .16
    _steam.initial_velocity_max = .24
    _steam.gravity = Vector3(.052,.031,0)
    _steam.color_ramp = Gradient.new()
    _steam.color_ramp.offsets = PackedFloat32Array([0.,.18,1.])
    _steam.color_ramp.colors = PackedColorArray([Color(1,1,1,0),Color.WHITE,Color(1,1,1,0)])
    _steam.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    _fittings.add_child(_steam)
