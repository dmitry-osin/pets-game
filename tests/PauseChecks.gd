# Build and import first. Run with godot --headless --path game --script <absolute path> --quit-after 300.
extends SceneTree

class Observer extends Node:
    var mouse_events := 0

    func _unhandled_input(event: InputEvent) -> void:
        if event is InputEventMouseButton:
            mouse_events += 1

var failures := 0

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 03/", label)

func _initialize() -> void:
    run.call_deferred()

func key(code: Key, echo := false) -> void:
    var event := InputEventKey.new()
    event.keycode = code
    event.pressed = true
    event.echo = echo
    root.push_input(event, true)
    var release := InputEventKey.new()
    release.keycode = code
    root.push_input(release, true)

func mouse(point: Vector2, down: bool) -> void:
    var event := InputEventMouseButton.new()
    event.position = point
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = down
    root.push_input(event, true)

func click(point: Vector2) -> void:
    mouse(point, true)
    mouse(point, false)

func run() -> void:
    root.size = Vector2i(1280, 800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    var observer := Observer.new()
    observer.process_mode = Node.PROCESS_MODE_ALWAYS
    root.add_child(observer)
    await process_frame
    for action in ["primary", "cancel", "pause", "back"]:
        check(InputMap.has_action(action), "action " + action)
    for binding in [["primary", MOUSE_BUTTON_LEFT], ["cancel", MOUSE_BUTTON_RIGHT]]:
        var event := InputEventMouseButton.new()
        event.button_index = binding[1]
        event.pressed = true
        check(event.is_action_pressed(binding[0]), "binding " + binding[0])
    var camera := main.get_node("World/Camera") as Camera3D
    var target := main.get_node("World/Target") as Node3D
    target.position = Vector3(4, 0, 2)
    var start := camera.position
    key(KEY_SPACE)
    check(paused, "Space pauses")
    await process_frame
    await process_frame
    check(camera.position == start, "camera frozen mid-follow")
    key(KEY_SPACE, true)
    check(paused, "ignore key repeat")
    key(KEY_SPACE)
    await process_frame
    check(not paused and camera.position != start, "Space continues camera follow")
    key(KEY_ESCAPE)
    check(paused, "Esc pauses")
    root.focus_exited.emit()
    root.focus_entered.emit()
    check(paused, "manual pause survives focus change")
    key(KEY_SPACE)
    root.focus_exited.emit()
    check(paused, "focus loss pauses")
    root.focus_entered.emit()
    check(not paused, "short focus loss resumes")
    var hud := main.get_node_or_null("Pause")
    check(hud != null, "pause panel")
    if hud:
        check(await check_buttons(hud, observer), "button checks completed")
    print("03/Pause failures=", failures)
    quit(1 if failures else 0)

func check_buttons(hud: Node, observer: Observer) -> bool:
    var clock := hud.get_node("Clock") as BaseButton
    var panel := hud.get_node("Panel") as Control
    var resume := panel.get_node("Resume") as BaseButton
    var atlas := hud.get_node("../WorldHud/Map") as BaseButton
    var album := hud.get_node("../WorldHud/Album") as BaseButton
    var outside := Vector2(album.get_global_rect().end.x + 42, 30)
    check(!album.get_global_rect().has_point(outside), "background outside album button")
    check(!atlas.get_global_rect().has_point(outside), "background outside map button")
    click(outside)
    check(observer.mouse_events == 2, "meadow receives normal clicks")
    observer.mouse_events = 0
    mouse(outside, true)
    key(KEY_SPACE)
    root.focus_exited.emit()
    mouse(outside, false)
    root.focus_entered.emit()
    check(paused and observer.mouse_events == 1, "release during focus loss blocked")
    click(resume.get_global_rect().get_center())
    check(not paused and observer.mouse_events == 1, "only the original press reached the meadow")
    observer.mouse_events = 0
    mouse(outside, true)
    root.focus_exited.emit()
    root.focus_entered.emit()
    mouse(outside, false)
    check(not paused and observer.mouse_events == 1, "late release after short absence blocked")
    click(outside)
    check(observer.mouse_events == 3, "new click after return")
    observer.mouse_events = 0
    for size in [Vector2i(1280, 800), Vector2i(1280, 720), Vector2i(1024, 768)]:
        root.size = size
        await process_frame
        var rect := Rect2(Vector2.ZERO, Vector2(size))
        check(rect.encloses(clock.get_global_rect()), "visible clock " + str(size))
        click(clock.get_global_rect().get_center())
        await process_frame
        check(paused and panel.visible and not clock.visible, "clock opens panel")
        check(rect.encloses(resume.get_global_rect()), "visible resume " + str(size))
        click(outside)
        check(paused, "panel blocks outside clicks")
        var point := resume.get_global_rect().get_center()
        mouse(point, true)
        root.focus_exited.emit()
        root.focus_entered.emit()
        mouse(point, false)
        check(paused, "interrupted click cannot resume")
        click(point)
        check(not paused and not panel.visible and clock.visible, "arrow resumes")
        check(observer.mouse_events == 0, "panel click never reaches meadow")
    return true
