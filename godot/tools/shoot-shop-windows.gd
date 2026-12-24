extends SceneTree
## Photographs every trade's shop in each of its looks (ShopFront.gd) for textures/shop_windows.jpg: what
## hangs at the back of the city's small shops until somebody is near enough for the shop to be laid out.
## godot --path . --resolution 256x208 --script tools/shoot-shop-windows.gd   (needs a display, not --headless)
const LOOKS := 6
const COLUMNS := 24
const CELL := Vector2i(128, 104)
const WIDE := 3.
const HIGH := 2.44


func _initialize() -> void:
    call_deferred("_shoot")


func _shoot() -> void:
    var script: GDScript = load("res://src/Kathmandu/ShopFront.gd")
    var trades := range(32) + range(100, 148)
    var many := trades.size() * LOOKS
    var sheet := Image.create(COLUMNS * CELL.x, ceili(float(many) / COLUMNS) * CELL.y, false, Image.FORMAT_RGB8)
    var world := WorldEnvironment.new()
    world.environment = Environment.new()
    world.environment.background_mode = Environment.BG_COLOR
    world.environment.background_color = Color("6b655c")
    world.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    world.environment.ambient_light_color = Color.WHITE
    world.environment.ambient_light_energy = .8
    root.add_child(world)
    var lamp := OmniLight3D.new()
    lamp.position = Vector3(0, 2.1, -.5)
    lamp.omni_range = 4.
    lamp.light_energy = .5
    root.add_child(lamp)
    var camera := Camera3D.new()
    camera.projection = Camera3D.PROJECTION_ORTHOGONAL
    camera.size = HIGH
    camera.position = Vector3(0, HIGH / 2, 4)
    root.add_child(camera)
    camera.make_current()
    root.size = CELL * 2
    for i in many:
        var shop: Node3D = script.new()
        shop.build(trades[i / LOOKS], WIDE, false, i % LOOKS, i * 37)
        root.add_child(shop)
        # The goods themselves, not the blocks that stand for them from far off.
        for batch in shop.get_children():
            if batch is GeometryInstance3D:
                batch.visible = batch.visibility_range_begin < 1.
                batch.visibility_range_end = 0.
        for frame in 2:
            await RenderingServer.frame_post_draw
        var photo := root.get_texture().get_image()
        photo.convert(Image.FORMAT_RGB8)
        photo.resize(CELL.x, CELL.y, Image.INTERPOLATE_LANCZOS)
        sheet.blit_rect(photo, Rect2i(Vector2i.ZERO, CELL), Vector2i(i % COLUMNS, i / COLUMNS) * CELL)
        shop.free()
    sheet.save_jpg("res://textures/shop_windows.jpg", .9)
    print("Shop windows: %d photographs, %s" % [many, sheet.get_size()])
    quit()
