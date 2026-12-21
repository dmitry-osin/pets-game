# Three launches per fresh marked Pets-test-bite16-*, Pets-test-chew16-* or Pets-test-sip16-* folder.
# Run at 60 fixed frames per second. Inspect only the save in that folder.
extends SceneTree

var path: String
var sip: bool
var failures := 0
var camera: Camera3D
var cup: Node
var fruit: Node3D
var head: Node3D

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    failures += 1
    printerr("FAIL 02-16/", label)

func frames(count: int) -> void:
    for i in count:
        await process_frame

func click(at: Vector2) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)

func read_save() -> Dictionary:
    # The writer replaces the file atomically. Retry an unavailable handle, never parse an open error.
    var file := FileAccess.open(path, FileAccess.READ)
    if file == null: return {}
    var body := file.get_as_text()
    file.close()
    var parsed := JSON.new()
    if parsed.parse(body) != OK or !(parsed.data is Dictionary):
        check(false, "invalid saved JSON")
        return {}
    return parsed.data

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    var folder := args[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")):
        quit(2)
        return
    sip = folder.contains("sip16")
    path = folder.path_join("world/world.json")
    var exists := FileAccess.file_exists(path)
    var previous := read_save()
    if exists and previous.is_empty():
        quit(2)
        return
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(90)
    if previous.is_empty():
        click(Vector2(400,340))
    else:
        click(current_scene.get_node("Start/Continue").get_global_rect().get_center())
    await frames(110)
    camera = current_scene.get_node("World/Camera")
    cup = current_scene.get_node("World/Meadow/Cup")
    head = current_scene.get_node("World/Target").find_child("Head", true, false)
    var basket := current_scene.get_node("World/Meadow/Basket")
    fruit = basket.get_node("Apple1" if previous.is_empty() or sip else "Apple4")
    if previous.is_empty():
        await before_contact()
    elif !previous.Ate and !previous.Drank:
        await after_contact(previous)
    else:
        await resume_portion(previous)
    print("02-16/CareResume failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func item_point() -> Vector2:
    var item: Node3D = cup.get_node("Mug") if sip else fruit
    return camera.unproject_position(item.global_position)

func offer() -> void:
    click(item_point())
    click(camera.unproject_position(head.global_position))

func remains(portions: int) -> bool:
    if sip: return cup.Level == portions * 0.25
    return fruit.get_node("Whole" if portions == 4 else "Bite%d" % (4 - portions)).visible

func on_disk(data: Dictionary) -> int:
    if sip: return data.Cup.Portions
    if data.Basket.Outside.is_empty(): return -1
    return data.Basket.Outside[0].Remaining

func wait_save(revision: int, portions: int) -> Dictionary:
    for i in 200:
        OS.delay_msec(8)
        await process_frame
        var data := read_save()
        if data.get("Revision", -1) <= revision or data.Mode != 1: continue
        if sip and data.Cup.Position == null: continue
        if on_disk(data) == portions:
            print("02-16 ", [data.Revision, data.Ate, data.Drank, portions])
            return data
    check(false, "missing save for %d portions" % portions)
    return read_save()

func before_contact() -> void:
    var hover := InputEventMouseMotion.new()
    hover.position = item_point()
    root.push_input(hover, true)
    await frames(12)
    var start := item_point()
    offer()
    await frames(26)
    check(start.distance_to(item_point()) > 10 and remains(4), "approaching without consuming")
    for down in [true, false]:
        var key := InputEventKey.new()
        key.keycode = KEY_SPACE
        key.pressed = down
        root.push_input(key, true)
    var saved := await wait_save(0, 4)
    check(paused and !saved.Ate and !saved.Drank, "no mark during approach")

func contact(left: int) -> void:
    offer()
    for i in 150:
        await process_frame
        if remains(left): return
    check(false, "no contact")

func after_contact(previous: Dictionary) -> void:
    check(remains(4), "restart after approach must wait for a new offer")
    await contact(3)
    if path.contains("chew16"): await frames(23)
    # Freeze without sending a pause save. The contact must already have submitted its result.
    paused = true
    var saved := await wait_save(previous.Revision, 3)
    check(saved.Ate == !sip and saved.Drank == sip, "one mark committed with the remainder")

func resume_portion(previous: Dictionary) -> void:
    check(previous.Ate == !sip and previous.Drank == sip and remains(3), "no repeated bite or sip")
    await contact(2)
    click(item_point())
    await frames(85)
    check(remains(2), "stop after the new contact")
    var saved := await wait_save(previous.Revision, 2)
    check(saved.Ate == !sip and saved.Drank == sip, "same need stays satisfied")
    sip = !sip
    await contact(3)
    paused = true
    var both := await wait_save(saved.Revision, 3)
    check(both.Ate and both.Drank, "both needs retained")
