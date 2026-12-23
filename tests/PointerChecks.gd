# Build and import first. Run with godot --headless --path game --script <absolute path> --quit-after 600.
extends SceneTree

var failures := 0
var camera: Camera3D
var marker: Node3D
var destination: Node3D
var travel: Node
var router: Node
var clock: BaseButton
var resume: BaseButton

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 04/", label)

func _initialize() -> void:
    run.call_deferred()

func button(point: Vector2, down: bool, index := MOUSE_BUTTON_LEFT) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = index
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func move(point: Vector2) -> void:
    var event := InputEventMouseMotion.new()
    event.button_mask = MOUSE_BUTTON_MASK_LEFT
    event.position = point
    root.push_input(event, true)

func click(point: Vector2) -> void:
    button(point, true)
    button(point, false)

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event, true)

func run() -> void:
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    camera = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    marker = main.get_node("World/Target")
    destination = main.get_node("World/Destination")
    travel = marker.get_node("Travel")
    clock = main.get_node("Pause/Clock")
    resume = main.get_node("Pause/Panel/Resume")
    for size in [Vector2i(1280, 800), Vector2i(1280, 720), Vector2i(1024, 768)]:
        root.size = size
        await process_frame
        print("04/Viewport ", root.get_visible_rect().size)
        check_blooms(main)
        check_selection()
        travel.Stop()
        check_capture()
        check_cancel()
        travel.Stop()
    # Let the sound from the bush hit finish on the real-time audio mixer.
    var rustle := main.get_node("World/Meadow/Foliage/Rustle") as AudioStreamPlayer3D
    var deadline := Time.get_ticks_msec() + 1500
    while rustle.playing and Time.get_ticks_msec() < deadline:
        OS.delay_msec(12)
        await process_frame
    check(not rustle.playing, "bush sound ends")
    print("04/Pointer failures=", failures)
    quit(1 if failures else 0)

func check_blooms(main: Node) -> void:
    var blooms := get_nodes_in_group("blossoms")
    blooms.append_array(main.get_node("World/Meadow/Foliage/Flowers").get_children())
    var previous := main.get_node("WorldHud/Previous") as Control
    var next := main.get_node("WorldHud/Next") as Control
    for bloom in blooms:
        var center: Vector3 = bloom.global_position if bloom.is_in_group("blossoms") else bloom.to_global(Vector3.UP * 0.416)
        var point := camera.unproject_position(center)
        if previous.get_global_rect().has_point(point) or next.get_global_rect().has_point(point):
            check(false, "page arrow covers " + bloom.name)
            continue
        button(point, true)
        check(router.CapturedId == bloom.get_instance_id(), "flower owns press " + bloom.name)
        button(point, false)

func check_selection() -> void:
    marker.position = Vector3.ZERO
    var goal := Vector3(1.2, 0, -0.5)
    var point := camera.unproject_position(goal)
    button(point, true)
    check(not destination.visible and marker.position == Vector3.ZERO, "no action on press")
    button(point + Vector2(1, 0), false)
    check(destination.visible and destination.position.distance_to(goal) < 0.001, "click uses original point")
    var before := destination.position
    for target in [marker.position + Vector3.UP, Vector3(2.2, 0.43, 1.2), Vector3(-3.15, 0.4, 1.3),
            Vector3(-1.85, 0.3, 1.55), Vector3(-2.55, 0.5, -0.85), Vector3(0, 0, -5)]:
        click(camera.unproject_position(target))
        check(destination.position == before and marker.position == Vector3.ZERO, "no ground click through " + str(target))
    var ball := marker.get_node("../Meadow/Ball") as Node3D
    marker.global_position = ball.global_position - Vector3.UP * 0.43
    var overlap := camera.unproject_position(ball.global_position)
    button(overlap, true)
    check(router.CapturedId == marker.get_instance_id(), "marker wins overlap with ball")
    button(overlap, false)
    marker.position = Vector3.ZERO
    button(overlap, true)
    check(router.CapturedId == ball.get_instance_id(), "ball owns press after marker leaves")
    button(overlap, false)
    var beside_ball := Vector3(3.1, 0, -1)
    click(camera.unproject_position(beside_ball))
    check(destination.position.distance_to(beside_ball) < 0.001, "clear grass beside ball")
    # The basket limits the left route. Check the same landing as a direct walk.
    var left := Vector3(-4.45, 0, 2.55)
    travel.GoTo(left)
    var landing := destination.position
    travel.Stop()
    var corner := camera.unproject_position(left)
    button(corner, true)
    check(router.CapturedId == marker.get_node("../Meadow/PlayArea").get_instance_id(), "left hedge clears floor")
    button(corner, false)
    check(destination.visible and destination.position.distance_to(landing) < 0.001, "left route through pointer")
    click(camera.unproject_position(Vector3(4.45, 0, 2.55)))
    check(destination.position.distance_to(Vector3(4.2, 0, 2.3)) < 0.001, "safe corner")

func check_capture() -> void:
    marker.position = Vector3.ZERO
    var point := camera.unproject_position(Vector3(1.2, 0, 0))
    var hours := clock.get_global_rect().get_center()
    button(point, true)
    var floor_id := marker.get_node("../Meadow/PlayArea").get_instance_id()
    check(router.CapturedId == floor_id, "ground owns initial press")
    move(hours)
    check(router.CapturedId == floor_id, "gesture stays captured over UI")
    button(hours, false)
    check(router.CapturedId == 0, "release over UI finishes capture")
    check(not paused and marker.position == Vector3.ZERO and not destination.visible, "crossing clock cannot activate it")
    button(point, false)
    check(marker.position == Vector3.ZERO and not destination.visible, "no duplicate release")
    click(hours)
    check(paused, "fresh clock press")
    click(resume.get_global_rect().get_center())
    check(not paused and marker.position == Vector3.ZERO and not destination.visible, "resume consumed")
    button(point, true)
    move(point + Vector2(22, 0))
    move(point)
    button(point, false)
    check(marker.position == Vector3.ZERO and not destination.visible, "drag returning to start cannot click")

func check_cancel() -> void:
    marker.position = Vector3.ZERO
    var goal := Vector3(1, 0, -0.3)
    var point := camera.unproject_position(goal)
    button(point, true)
    key(KEY_ESCAPE)
    button(point, false)
    check(not paused and marker.position == Vector3.ZERO, "Esc cancels before pause")
    button(point, true)
    button(point, true, MOUSE_BUTTON_RIGHT)
    button(point, false, MOUSE_BUTTON_RIGHT)
    button(point, false)
    check(marker.position == Vector3.ZERO and not destination.visible, "secondary cancels")
    button(point, true)
    root.focus_exited.emit()
    check(router.CapturedId == 0, "focus loss clears owner immediately")
    root.focus_entered.emit()
    button(point, false)
    check(not paused and marker.position == Vector3.ZERO, "lost focus drops capture")
    button(point, true)
    key(KEY_SPACE)
    check(paused, "manual pause during capture")
    key(KEY_SPACE)
    button(point, false)
    check(not paused and marker.position == Vector3.ZERO, "manual pause drops capture")
    click(point)
    check(destination.visible and destination.position.distance_to(goal) < 0.001, "fresh click after cancel")
