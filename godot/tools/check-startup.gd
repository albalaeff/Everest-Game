# Inherit the disposable-profile guard and real mouse input from the save/Continue check.
# Run only through test_startup.py. The dummy driver has no automatic draws.
extends "res://tools/check-save-continue.gd"

func run():
    if DisplayServer.get_name() != "headless" or phase not in ["start", "continue"]:
        quit(1)
        return
    var before := RenderingServer.frame_pre_draw.get_connections().size()
    var after := RenderingServer.frame_post_draw.get_connections().size()
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    await process_frame
    # Exercise the actual signal handlers without a swap. No pixels or timing claims.
    for i in 4:
        RenderingServer.force_draw(false)
    await settle(2)
    check(RenderingServer.frame_pre_draw.get_connections().size() == before, "pre-draw detached")
    check(RenderingServer.frame_post_draw.get_connections().size() == after, "post-draw detached")
    check(current_scene.get_node("Climb").Underway == (phase == "continue"), "expected save state")
    for key in (["climb"] if phase == "continue" else ["climb", "next", "set-off"]):
        if not await click(key):
            quit(1)
            return
        await settle(0.5)
    await settle(1.2)
    check(not paused and current_scene.get_node("Climb").Underway, "departed")
    if phase == "continue":
        quit(0 if failures == 0 else 1)
        return
    # Return through the menu without the pause screen's native framebuffer readback.
    for i in 3:
        current_scene.get_node("Screens").ToMainMenu()
        await settle(2)
        if not await click("climb"):
            quit(1)
            return
        await settle(2)
        check(not paused, "returned to climb")
        check(RenderingServer.frame_pre_draw.get_connections().size() == before, "detached after return")
    quit(0 if failures == 0 else 1)
