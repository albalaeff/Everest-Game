extends SceneTree
const Front = preload("res://src/Kathmandu/ShopFront.gd")
const Stock = preload("res://src/Kathmandu/ShopStock.gd")
const Kit = preload("res://src/Kathmandu/ShopKit.gd")
const Service = preload("res://src/Kathmandu/ShopService.gd")
const Counter = preload("res://src/Kathmandu/ShopCounter.gd")
var cam := Camera3D.new()
var failures := 0

func _initialize() -> void:
    call_deferred("run")

func counts(title: String, kit, area := AABB()) -> void:
    var totals := {}
    var depths := {}
    var rowlist := {}
    for piece in kit.placed():
        var good: String = piece[0]
        var bounds: AABB = piece[1]
        if good == "" or (area.has_volume() and not area.has_point(bounds.get_center())):
            continue
        totals[good] = totals.get(good,0)+1
        if not depths.has(good):
            depths[good] = Vector2(bounds.position.z,bounds.end.z)
            rowlist[good] = []
        var interval: Vector2 = depths[good]
        depths[good] = Vector2(minf(interval.x,bounds.position.z),maxf(interval.y,bounds.end.z))
        var z := bounds.get_center().z
        var found := false
        for row in rowlist[good]:
            if absf(z-row)<.017:
                found = true
                break
        if not found:
            rowlist[good].append(z)
    print("STOCK ",title," ",totals)
    for good in totals:
        var interval: Vector2 = depths[good]
        print("DEPTH ",title," ",good," n=",totals[good]," rows=",rowlist[good].size()," depth_mm=",roundi((interval.y-interval.x)*1000))

func photo(title: String, eye: Vector3, at: Vector3) -> void:
    cam.position = eye
    cam.look_at(at)
    for f in 4:
        await RenderingServer.frame_post_draw
    var picture := root.get_texture().get_image()
    if picture.save_png("res://density-%s.png"%title) != OK:
        failures += 1

func run():
    var world := WorldEnvironment.new()
    world.environment = Environment.new()
    world.environment.background_mode = Environment.BG_COLOR
    world.environment.background_color = Color("928980")
    world.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    world.environment.ambient_light_color = Color.WHITE
    world.environment.ambient_light_energy = .9
    root.add_child(world)
    var lamp := OmniLight3D.new()
    lamp.position = Vector3(0, 2.1, .62)
    lamp.omni_range = 4.
    lamp.light_energy = .5
    root.add_child(lamp)
    cam.near = .015
    cam.fov = 50.
    root.add_child(cam)
    cam.make_current()
    var atlas: Texture2D = load("res://textures/shop_windows.jpg")
    var sheet := atlas.get_image()
    if sheet.is_compressed():
        if sheet.decompress() != OK:
            failures += 1
    print("ATLAS ",sheet.get_size()," imported ",sheet.get_format())
    if sheet.get_size()!=Vector2i(3072,2080):
        failures += 1
    var swatches := Image.create(768,312,false,Image.FORMAT_RGB8)
    sheet.convert(Image.FORMAT_RGB8)
    var selection := 0
    for trade in [100,104,139]:
        var number: int = (trade-100+32)*6
        swatches.blit_rect(sheet, Rect2i(number%24*128,(number/24)*104,768,104), Vector2i(0,selection*104))
        selection += 1
        var shop = Front.new()
        shop.arrange(trade,3.,trade==104,1,(number+1)*37)
        var name_ := "trade%d" % trade
        counts(name_+"-back",shop.k,AABB(Vector3(-1.4,.23,-1.72),Vector3(2.8,1.96,.36)))
        counts(name_+"-side",shop.k,AABB(Vector3(-1.4,.23,-1.34),Vector3(.32,1.96,.98)))
        counts(name_+"-counter",shop.k,AABB(Vector3(-1.07,.1,-.92),Vector3(2.1,1.04,.83)))
        shop.k.flush()
        root.add_child(shop)
        await photo(name_+"-front",Vector3(.25,1.63,2.4),Vector3(0,1.13,-.81))
        await photo(name_+"-side",Vector3(.79,1.47,.13),Vector3(-1.,1.27,-.84))
        await photo(name_+"-back",Vector3(0,1.67,.09),Vector3(.05,1.22,-1.5))
        shop.free()
    if swatches.save_png("res://density-imported.png") != OK:
        failures += 1
    var desk := Node3D.new()
    var kit := Kit.new(desk,19.)
    Service.new().build(kit,"pharmacy",0)
    counts("dispensary",kit,AABB(Vector3(-.51,.89,-.06),Vector3(1.02,.55,.66)))
    kit.flush()
    root.add_child(desk)
    await photo("dispensary",Vector3(.68,1.53,1.14),Vector3(0,1.,.25))
    desk.free()
    desk = Node3D.new()
    kit = Kit.new(desk,19.)
    var frame := Kit.new(desk,19.)
    Counter.new().build(frame,kit,"kirana")
    counts("jarcase",kit)
    kit.flush()
    frame.flush()
    root.add_child(desk)
    await photo("jarcase",Vector3(1.88,.76,1.45),Vector3(1.7,.684,.3))
    desk.free()
    for trial in [["pharmacy",0],["kirana",0],["tea",0]]:
        desk = Node3D.new()
        kit = Kit.new(desk,19.)
        var stock = Stock.new()
        stock.against_wall = false
        kit.box(Vector3(0,.914,0),Vector3(1.55,.072,.81),"ae8050","wood")
        stock.feature(kit,trial[0],Vector3(0,.95,0),trial[1])
        counts("open-"+trial[0],kit)
        kit.flush()
        root.add_child(desk)
        await photo("open-"+trial[0],Vector3(.94,1.66,1.38),Vector3(0,1.07,0))
        await photo("rear-"+trial[0],Vector3(-.95,1.6,-1.32),Vector3(0,1.07,0))
        desk.free()
    print("DENSITY failures=",failures)
    quit(mini(failures,100))
