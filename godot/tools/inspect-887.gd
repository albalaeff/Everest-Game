extends SceneTree
const Room = preload("res://src/Kathmandu/ShopRoom.gd")
const Kit = preload("res://src/Kathmandu/ShopKit.gd")
const DT := 1. / 30.
var camera := Camera3D.new()
var failures := 0

func check(truth: bool, what: String) -> void:
    if not truth:
        push_error(what)
        failures += 1

func _initialize():
    call_deferred("run")

func record(sheet: Image, name_: String, frame: int) -> void:
    var img := root.get_texture().get_image()
    if frame in [0, 12, 25, 40, 51, 59]:
        check(img.save_png("res://motion-%s-%02d.png" % [name_, frame]) == OK, "Lost frame")
    img.convert(Image.FORMAT_RGB8)
    img.resize(216, 144, Image.INTERPOLATE_LANCZOS)
    sheet.blit_rect(img, Rect2i(0, 0, 216, 144), Vector2i((frame % 10)*216, (frame / 10)*144))

func run():
    var world := WorldEnvironment.new()
    world.environment = Environment.new()
    world.environment.background_mode = Environment.BG_COLOR
    world.environment.background_color = Color("9ca6b3")
    world.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    world.environment.ambient_light_color = Color.WHITE
    world.environment.ambient_light_energy = .9
    root.add_child(world)
    camera.near = .015
    camera.fov = 48.
    root.add_child(camera)
    camera.make_current()
    var room = Room.new()
    room.build("kirana",2,9.,true)
    root.add_child(room)
    room.visit(Vector3(-3.,1.6,-3.37),.25)
    var target := Vector3.ZERO
    for batch in room.find_children("*","MultiMeshInstance3D",true,false):
        var multi: MultiMesh = batch.multimesh
        if multi.mesh == Kit._goods["jar_big"].mesh and multi.instance_count == 18:
            var pose: Transform3D = batch.global_transform * multi.get_instance_transform(9)
            target = pose * Vector3(0,.11,0)
    print("TARGET ",target)
    check(target != Vector3.ZERO, "Missing red jar on shelf")
    var sheet := Image.create(2160,864,false,Image.FORMAT_RGB8)
    for i in 60:
        var t := smoothstep(0.,1.,i/59.)
        camera.position = target + Vector3(.38 - .09*sin(PI*t),.27-.36*t,.17-.34*t)
        camera.look_at(target)
        room.visit(camera.position,DT)
        if i == 0:
            for f in 4:
                await RenderingServer.frame_post_draw
        await RenderingServer.frame_post_draw
        record(sheet,"red",i)
    check(sheet.save_png("res://motion-red.png") == OK,"Lost shelf frames")
    room.free()
    for trade in ["pharmacy","momo"]:
        var good: String = "medicine_box" if trade == "pharmacy" else "jar_label"
        room = Room.new()
        room.build(trade,1,5.4,false)
        root.add_child(room)
        camera.position = Vector3(-.08,1.57,-4.82)
        camera.look_at(Vector3(.126,1.18,-5.62))
        room.visit(camera.position,DT)
        var tray: Node3D = room._sample
        var multi: MultiMesh
        var first: Transform3D
        for batch in tray.get_children():
            if batch is MultiMeshInstance3D and batch.multimesh.mesh == Kit._goods[good].mesh:
                multi = batch.multimesh
                first = multi.get_instance_transform(0)
        if multi == null:
            check(false, "No %s on tray" % good)
            room.free()
            continue
        for f in 3:
            await RenderingServer.frame_post_draw
        var start := tray.position
        var prev := tray.position
        var peak := 0.
        sheet = Image.create(2160,864,false,Image.FORMAT_RGB8)
        for i in 60:
            if i in [4, 32]:
                room.inspect_sample(camera.position)
            room.visit(camera.position,DT)
            var move := tray.position - prev
            check(move.length() <= .04, "Jump at %s %s" % [trade,i])
            check((move.z >= 0.) == (i < 32) or move.z == 0., "Reversal before endpoint")
            check(tray.position.y == start.y and tray.position.x == start.x, "Drift at %s %s" % [trade,i])
            check(first.is_equal_approx(multi.get_instance_transform(0)), "Sliding goods")
            peak = maxf(peak,tray.position.z-start.z)
            prev = tray.position
            await RenderingServer.frame_post_draw
            record(sheet,trade,i)
        check(is_equal_approx(peak,.441), "Incomplete offer")
        check(start.is_equal_approx(prev), "Incomplete return")
        check(sheet.save_png("res://motion-%s.png" % trade) == OK, "Lost tray frames")
        print("SAMPLE ",trade," ",good," instances=",multi.instance_count," peak=",peak," returned=",prev," frames=60 at 30Hz")
        room.free()
    print("MOTION failures=", failures)
    quit(mini(100,failures))
