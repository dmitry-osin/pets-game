# Run twice with --fixed-fps 60 --script ... -- --pets-test-root=<fresh marked temp folder>.
# The second launch uses the first launch's save. Never run against a live profile.
extends SceneTree

var path: String
var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    printerr("FAIL 02-09/", label)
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
    var saves := current_scene.get_node("Saves")
    for i in 200:
        # A concurrent reader can block atomic replacement on Windows.
        if !saves.Writing:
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
    print("02-09/WorldClock failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func first_visit() -> void:
    # The first publication and the pause boundary both contain the greeting.
    var initial := await saved_after(0)
    space()
    var intro := await saved_after(initial.Revision)
    check(paused and intro.ActiveSeconds == 0, "intro counted as play")
    space()
    await frames(12)
    click(Vector2(400, 340))
    check(!current_scene.get_node("World/Greeting").visible, "skip greeting")
    await frames(120)
    space()
    # Skipping the greeting publishes one result before the next pause.
    var idle := await saved_after(intro.Revision + 1)
    check(absf(idle.ActiveSeconds - 2) < 0.00001, "two seconds observing without input")
    await frames(75)
    space()
    await frames(61)
    root.focus_exited.emit()
    var away := await saved_after(idle.Revision)
    check(paused and absf(away.ActiveSeconds - idle.ActiveSeconds - 1) < 0.00001, "pause interval leaked")
    await frames(120)
    root.focus_entered.emit()
    check(!paused, "short absence should resume")
    current_scene.get_node("World/Camera").SetClose(true)
    await frames(61)
    space()
    var close := await saved_after(away.Revision)
    check(close.Mode == 2 and absf(close.ActiveSeconds - away.ActiveSeconds - 1) < 0.00001, "close-up or focus delta")
    print("02-09/seconds ", [intro.ActiveSeconds, idle.ActiveSeconds, away.ActiveSeconds, close.ActiveSeconds])

func return_visit(previous: Dictionary) -> void:
    check(current_scene.get_node("Start").visible, "expected start")
    press("Start/Replay")
    await frames(80)
    click(Vector2(400, 340))
    await frames(60)
    check(current_scene.get_node("Start").visible and previous == read_save(), "replay modified world")
    press("Start/Continue")
    await frames(60)
    space()
    var next := await saved_after(previous.Revision)
    check(paused and next.DaysLived == previous.DaysLived, "day changed")
    check(absf(next.ActiveSeconds - previous.ActiveSeconds - 1) < 0.00001, "return counted hidden time")
    print("02-09/return ", previous.ActiveSeconds, " -> ", next.ActiveSeconds)
