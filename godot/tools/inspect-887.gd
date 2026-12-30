extends SceneTree
const Room = preload("res://src/Kathmandu/ShopRoom.gd")
const Kit = preload("res://src/Kathmandu/ShopKit.gd")

func _initialize():
    call_deferred("run")

func run():
    var world := WorldEnvironment.new()
    world.environment = Environment.new()
    world.environment.background_mode = Environment.BG_COLOR
    world.environment.background_color = Color("9ca6b3")
    world.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    world.environment.ambient_light_color = Color.WHITE
    world.environment.ambient_light_energy = .9
    root.add_child(world)
    var camera := Camera3D.new()
    camera.near = .015
    camera.fov = 48.
    root.add_child(camera)
    camera.make_current()
    var room = Room.new()
    room.build("kirana",0,9.,true)
    root.add_child(room)
    room.visit(Vector3(-3.,1.6,-3.37),.25)
    var target := Vector3.ZERO
    for batch in room.find_children("*","MultiMeshInstance3D",true,false):
        var multi: MultiMesh = batch.multimesh
        if multi.mesh == Kit._goods["jar_big"].mesh and multi.instance_count == 18:
            var t: Transform3D = batch.global_transform * multi.get_instance_transform(9)
            target = t * Vector3(0,.11,0)
    print("TARGET ",target)
    if target == Vector3.ZERO:
        quit(1)
        return
    var n := 0
    for pos in [Vector3(.79,.18,.11),Vector3(.34,.12,.027),Vector3(.34,-.055,-.012),Vector3(.22,.165,-.055)]:
        camera.position = target + pos
        camera.look_at(target)
        room.visit(camera.position,.1)
        for f in 4:
            await RenderingServer.frame_post_draw
        var img := root.get_texture().get_image()
        img.save_png("res://jar%d.png" % n)
        n += 1
    room.free()
    for trade in ["kirana", "craft", "pharmacy", "tea", "mobile", "trek", "butcher"]:
        var anchor: bool = trade in ["kirana","trek"]
        var side: int = 1 if trade == "kirana" else -1
        var x: float = 3.98 if anchor else 2.18
        room = Room.new()
        room.build(trade,0,9. if anchor else 5.4,anchor)
        root.add_child(room)
        for j in 2:
            camera.position = Vector3(side*(x-1.4+j*.61),1.56,-3.13)
            camera.look_at(Vector3(side*(x-.13),1.30,-3.37))
            room.visit(camera.position,.25)
            for f in 3:
                await RenderingServer.frame_post_draw
            var image := root.get_texture().get_image()
            image.save_png("res://jar-%s-%d.png" % [trade,j])
        room.free()
    print("DONE")
    quit()
