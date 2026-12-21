# Run with the Forward+ renderer and a real display.
extends SceneTree

var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 30/", label)

func run() -> void:
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    var meadow := current_scene.get_node("World")
    var crown := meadow.get_node("Meadow/PlayArea/Obstacles/Bush/Crown") as MeshInstance3D
    var model := meadow.get_node("Target/Model") as Node3D
    check(not model.visible and meadow.get_node("Greeting/Shade").is_visible_in_tree(), "covered opening")
    check(crown.transparency > 0.0, "prepare transparent pass before first draw")
    var prepared := []
    for mesh in meadow.find_children("*", "MeshInstance3D", true, false):
        if mesh.transparency > 0.0:
            check(not model.is_ancestor_of(mesh), "pet excluded")
            prepared.append(mesh)
    await RenderingServer.frame_post_draw
    await process_frame
    for mesh in prepared:
        check(is_zero_approx(mesh.transparency), "restore " + str(mesh.name))
    check(not model.visible, "no early reveal")
    current_scene.RestartMeeting()
    var fresh := current_scene.get_node("World/Meadow/PlayArea/Obstacles/Bush/Crown") as MeshInstance3D
    check(is_zero_approx(fresh.transparency), "no warmup on replay")
    await process_frame
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    var leaving := current_scene
    crown = leaving.get_node("World/Meadow/PlayArea/Obstacles/Bush/Crown")
    check(crown.transparency > 0.0, "pending first draw")
    root.remove_child(leaving)
    check(is_zero_approx(crown.transparency), "restore on early exit")
    leaving.free()
    await RenderingServer.frame_post_draw
    print("30/Foreground meshes=", prepared.size(), " failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)
