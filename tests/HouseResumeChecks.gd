# Run twice with --fixed-fps 60 --script ... -- --pets-test-root=<fresh marked temp folder>.
# The second launch uses the first launch's save. Never run against a live profile.
extends SceneTree

var path: String
var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    printerr("FAIL 02-13/", label)
    failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

func space() -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event, true)

func click(point: Vector2) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = point
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)

func press(node: String) -> void:
    var button := current_scene.get_node(node) as BaseButton
    check(button.is_visible_in_tree() and !button.disabled, "unavailable " + node)
    click(button.get_global_rect().get_center())

func read_save() -> Dictionary:
    if !FileAccess.file_exists(path): return {}
    return JSON.parse_string(FileAccess.get_file_as_string(path))

func saved_after(revision: int) -> Dictionary:
    for i in 200:
        var data := read_save()
        if data.get("Revision", -1) > revision: return data
        OS.delay_msec(8)
        await process_frame
    check(false, "timed out waiting for save")
    return {}

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    var folder := args[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")):
        quit(2)
        return
    path = folder.path_join("world/world.json")
    var previous := read_save()
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(90)
    if previous.is_empty():
        await first_visit()
    else:
        await return_visit(previous)
    print("02-13/HouseResume failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func first_visit() -> void:
    click(Vector2(400,340))
    await frames(20)
    var house := current_scene.get_node("World/HouseView")
    house.OpenHome()
    await frames(22)
    click_back()
    await frames(28)
    check(!house.Opened and !house.Seen,"aborted reveal")
    house.OpenHome()
    await frames(94)
    var data := read_save()
    for i in 12:
        if data.get("HouseSeen",false): break
        data = await saved_after(data.get("Revision",0))
    check(house.Choosing and data.get("HouseSeen",false),"first reveal saved")
    await frames(120)
    space()
    var frozen := await saved_after(data.Revision)
    check(paused and house.Choosing and data.ActiveSeconds == frozen.ActiveSeconds,"cutaway advanced day")
    check(frozen.Route.Visits == 32 and !frozen.Route.InTransit,"overview recorded a room visit")
    space()
    await frames(10)
    click_back()
    await frames(30)
    check(!house.Opened,"cancel overview")

func return_visit(previous: Dictionary) -> void:
    check(previous.HouseSeen, "reveal missing on restart")
    press("Start/Continue")
    await frames(65)
    var house := current_scene.get_node("World/HouseView")
    house.OpenHome()
    await frames(38)
    check(house.Seen and house.Choosing,"repeat duration after restart")
    click_back()
    await frames(28)
    house.OpenRoom(1,1)
    await frames(36)
    check(house.Opened and !house.Choosing,"map address opened chooser")
    await frames(60)
    check(current_scene.get_node("World/Travel").Current==1, "map address missed kitchen")

func click_back() -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_ESCAPE
        event.pressed = down
        root.push_input(event,true)
