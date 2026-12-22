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
    var args := OS.get_cmdline_user_args()
    if args.size()!=1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    var folder := args[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")) or DirAccess.dir_exists_absolute(folder.path_join("world")):
        quit(2)
        return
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
        # The spring has permanently translucent water, independent of warmup.
        var expected := 0.0
        if mesh.name=="Pond": expected = .34
        if mesh.name.begins_with("Bubble"): expected = .36
        check(is_equal_approx(mesh.transparency,expected), "restore " + str(mesh.name))
    check(not model.visible, "no early reveal")
    for i in 200:
        if FileAccess.file_exists(folder.path_join("world/world.json")) and !current_scene.get_node("Saves").Writing: break
        await process_frame
    reload_current_scene()
    await scene_changed
    await process_frame
    check(current_scene.get_node("Start").visible,"restart on title")
    current_scene.get_node("Start/Replay").pressed.emit()
    check(current_scene.get_node("World/Greeting").visible,"isolated replay")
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
