# Run in a fresh Godot .NET process with --fixed-fps 60 and an isolated --pets-test-root.
extends SceneTree

var failures := 0
var hud: Node
var world: Node
var cam: Camera3D
var travel: Node
var stops := []
var shots: String

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if !ok:
        printerr("FAIL 02-11/", label)
        failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

func arrival() -> void:
    for i in 150:
        if !travel.InTransit: break
        await process_frame
    check(!travel.InTransit, "arrival within budget")
    await frames(4)

func mouse(point: Vector2, down: bool, index := MOUSE_BUTTON_LEFT) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = index
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func click(point: Vector2, index := MOUSE_BUTTON_LEFT) -> void:
    mouse(point, true, index)
    mouse(point, false, index)

func move(point: Vector2) -> void:
    var event := InputEventMouseMotion.new()
    event.button_mask = MOUSE_BUTTON_MASK_LEFT
    event.position = point
    root.push_input(event, true)

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event, true)

func swipe(start: Vector2, width: float) -> void:
    mouse(start, true)
    var end := start + Vector2(width * root.size.x, 0)
    for i in 5:
        move(start.lerp(end, (i + 1) / 5.0))
        await frames(2)
    mouse(end, false)

func shot(name: String) -> void:
    if shots.is_empty() or DisplayServer.get_name() == "headless": return
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(shots.path_join(name + str(root.size.x) + ".png"))

func run() -> void:
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--pets-test-root="):
            var folder := arg.trim_prefix("--pets-test-root=")
            if FileAccess.file_exists(folder.path_join(".pets-test")): shots = folder
    for action in ["previous_place", "next_place", "world_map", "album", "wheel_previous", "wheel_next"]:
        check(InputMap.has_action(action), action)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    world = main.get_node("World")
    travel = world.get_node("Travel")
    cam = world.get_node("Camera")
    hud = main.get_node_or_null("WorldHud")
    check(hud != null, "missing navigation")
    if hud:
        travel.Stopped.connect(func(place, _spring, _first): stops.append(place))
        if DisplayServer.get_name() != "headless":
            root.mode = Window.MODE_WINDOWED
            await frames(6)
        for size in [Vector2i(1280,800), Vector2i(1024,768)]:
            root.size = size
            await frames(15)
            print("02-11/window ", root.size)
            check(root.size == size, "window size")
            await exercise()
        root.size = Vector2i(800,800)
        await frames(6)
        world.get_node("Target/Travel").Stop()
        click(Vector2(400, 2))
        check(!world.get_node("Destination").visible, "sky click walked to origin")
    print("02-11/PageGesture failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func exercise() -> void:
    stops.clear()
    var right := hud.get_node("Next") as BaseButton
    var left := hud.get_node("Previous") as BaseButton
    var edge := Vector2(root.size.x * 0.94, root.size.y * 0.25)
    # The previous lap now leaves the pet on the right half of the lawn.
    var goal := cam.unproject_position(Vector3(0.45,0,2.1))
    check(hud.visible and left.get_global_rect().position.x >= 12 and right.get_global_rect().end.x <= root.size.x - 12, "safe edges")
    await shot("meadow")
    click(goal)
    check(world.get_node("Destination").visible, "short ground click")
    world.get_node("Target/Travel").Stop()
    var pet := world.get_node("Target") as Node3D
    var before := pet.position
    mouse(edge, true)
    move(edge - Vector2(root.size.x * 0.093, 1))
    await frames(12)
    check(cam.h_offset > 0.1 and !travel.InTransit and pet.position.distance_to(before) < 0.03, "preview only")
    move(edge)
    mouse(edge, false)
    await frames(22)
    check(absf(cam.h_offset) < 0.01 and stops.is_empty(), "pull back")
    mouse(edge, true)
    move(edge - Vector2(root.size.x * 0.2, 0))
    key(KEY_ESCAPE)
    mouse(edge, false)
    check(!paused and !travel.InTransit, "Esc cancels preview")
    mouse(edge, true)
    move(edge - Vector2(root.size.x * 0.18, 0))
    click(edge, MOUSE_BUTTON_RIGHT)
    mouse(edge, false)
    check(!travel.InTransit and !paused, "secondary cancels preview")
    mouse(edge, true)
    move(edge - Vector2(root.size.x * 0.2, 0))
    root.focus_exited.emit()
    root.focus_entered.emit()
    mouse(edge, false)
    await frames(18)
    check(!paused and stops.is_empty() and !travel.InTransit, "focus cancels preview")
    var ball := world.get_node("Meadow/Ball") as Node3D
    var at := cam.unproject_position(ball.global_position)
    mouse(at, true)
    click(at, MOUSE_BUTTON_WHEEL_DOWN)
    key(KEY_RIGHT)
    move(right.get_global_rect().get_center())
    key(KEY_ESCAPE)
    mouse(at, false)
    check(!travel.InTransit and !paused, "held ball owns swipe, wheel and keyboard")
    await swipe(goal, -0.21)
    check(travel.InTransit and travel.Target == 0, "ground swipe to bedroom")
    await swipe(edge, -0.19)
    check(travel.InTransit and travel.Target == 1, "second swipe to kitchen")
    await swipe(Vector2(root.size.x * 0.08, edge.y), 0.22)
    check(travel.Target == 0, "reverse to bedroom")
    key(KEY_SPACE)
    await frames(65)
    check(paused and stops.is_empty(), "pause freezes trip")
    key(KEY_SPACE)
    await arrival()
    print("02-11/rapid stops ", stops)
    check(stops == [0] and world.get_node("Layout/Bedroom").can_process(), "one final arrival")
    await shot("bedroom")
    click(right.get_global_rect().get_center())
    await arrival()
    check(travel.Current == 1, "next leaf")
    await shot("kitchen")
    for location in [2, 3, 2, 1]:
        click((right if location > travel.Current else left).get_global_rect().get_center())
        await arrival()
        check(travel.Current == location and world.get_node("Layout").Resolve(location).can_process(), "active place " + str(location))
    key(KEY_LEFT)
    await arrival()
    check(travel.Current == 0, "keyboard")
    # Fixed-step headless frames can advance faster than the real wheel debounce.
    OS.delay_msec(190)
    click(edge, MOUSE_BUTTON_WHEEL_UP)
    click(edge, MOUSE_BUTTON_WHEEL_UP)
    await arrival()
    check(travel.Current == 5 and world.get_node("Meadow").can_process(), "wheel burst one step")
    click(left.get_global_rect().get_center())
    await arrival()
    check(travel.Current == 4, "previous leaf")
    await shot("orchard")
    key(KEY_RIGHT)
    await arrival()
    check(travel.Current == 5 and world.get_node("Meadow").can_process(), "back on meadow")
    var head := pet.find_child("Head",true,false) as Node3D
    await swipe(cam.unproject_position(head.global_position), -0.22)
    check(!travel.InTransit and travel.Current == 5, "stroking turned a page")
    if root.size.x != 1024: return
    var play := world.get_node("Target/BallPlay")
    click(cam.unproject_position(ball.global_position))
    await frames(2)
    var rally: String = play.Activity
    check(rally != "Idle", "rally started")
    mouse(edge, true)
    move(edge - Vector2(root.size.x * 0.1, 0))
    move(edge)
    mouse(edge, false)
    check(play.Activity == rally, "cancelled preview stopped rally")
