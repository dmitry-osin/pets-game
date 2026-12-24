# Run against Main at 60 fixed frames per second after build and import.
extends SceneTree

var failures := 0
var pet: Node3D
var cam: Camera3D
var router: Node

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 10/", label)
        failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

func part(id: String) -> Node3D:
    return pet.find_child(id, true, false)

func screen(id: String, height := 0.0) -> Vector2:
    return cam.unproject_position(part(id).global_position + Vector3.UP * height)

func weight(id: String, key: String) -> float:
    var mesh := part(id) as MeshInstance3D
    return mesh.get_blend_shape_value(mesh.find_blend_shape_by_name(key))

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

func hold() -> void:
    var point := screen("Head", 0.1)
    button(point, true)
    move(point + Vector2(1, 0))
    check(router.CapturedId == pet.get_instance_id(), "pet owns the press")
    # Gesture duration uses real time even when the simulation runs at fixed FPS.
    OS.delay_msec(265)
    await frames(30)

func footprint() -> void:
    var obstacles := pet.get_node("../Meadow/PlayArea/Obstacles")
    for i in 5:
        var body := part("Body%02d" % (i + 1))
        var p := body.global_position * Vector3(1, 0, 1)
        var r := 0.60 if i == 0 else 0.35
        check(absf(p.x) <= 4.5 - r and absf(p.z) <= 2.6 - r, "inside grass " + str(i))
        for obstacle in obstacles.get_children():
            var center: Vector3 = obstacle.global_position * Vector3(1, 0, 1)
            check(p.distance_to(center) >= obstacle.shape.radius + r, "clear " + obstacle.name)
        check(p.distance_to(Vector3(2.2, 0, 1.2)) >= 0.43 + r, "clear ball")

func run() -> void:
    root.size = Vector2i(1280, 800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    await frames(12)
    var player := pet.find_child("AnimationPlayer", true, false) as AnimationPlayer
    check(player.has_animation("Carry"), "airborne animation")
    var start := cam.global_transform
    var pickup := screen("Head", 0.1)
    var head_mesh := part("SoftFaceR") as MeshInstance3D
    var original_shadow := head_mesh.cast_shadow
    await hold()
    check(pet.position.y > 1, "lift")
    check(head_mesh.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_OFF, "one shadow during carry")
    var foot := part("Foot02L")
    var before := foot.global_position - pet.position
    await frames(8)
    check((foot.global_position - pet.position).distance_to(before) > 0.04, "moving feet")
    move(cam.unproject_position(Vector3(2, 0, 0)))
    await frames(36)
    move(pickup)
    await frames(42)
    check(pet.position.z < -1.0, "crossing pickup does not pull the pet back to its starting point")
    var bush := Vector3(-2.55, 0, -0.85)
    var point := cam.unproject_position(bush)
    move(point)
    await frames(60)
    check(cam.global_transform.is_equal_approx(start), "camera fixed")
    check(pet.get_node("Model").rotation.length() < 0.005, "sway settles at rest")
    check((pet.position * Vector3(1, 0, 1)).distance_to(bush) < 0.15 and foot.global_position.y > 1, "over bush")
    var shadow := pet.get_node_or_null("../LandingShadow") as Node3D
    check(shadow != null and shadow.visible, "landing preview")
    var landing := shadow.global_position if shadow else Vector3.ZERO
    button(point, false)
    await frames(2)
    check(pet.position.y > 0.5, "smooth descent")
    # A new press during descent cannot start a mid-air roll or stall landing.
    button(screen("Body03", -0.07), true)
    for i in 60:
        move(screen("Body03", -0.07) + Vector2(20, 0))
        await process_frame
    button(screen("Body03"), false)
    check(pet.position.y == 0 and pet.position.distance_to(landing) < 0.02, "matches shadow")
    check(not shadow.visible and head_mesh.cast_shadow == original_shadow, "normal shadow restored")
    footprint()
    var head := screen("Head", 0.15)
    button(head, true)
    move(head + Vector2(28, 0))
    await frames(35)
    check(weight("SoftFaceR", "Smile") > 0.4 and pet.position.y == 0, "stroke after landing")
    button(head, false)
    await frames(45)
    await edge_and_cancel()
    await look_away()
    print("10/Carry failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func edge_and_cancel() -> void:
    await hold()
    var edge := root.get_visible_rect().end + Vector2(520, 200)
    move(edge)
    button(edge, false)
    await frames(85)
    check(pet.position.x > 2.4 and pet.position.y == 0, "fast release behind edge "+str([pet.position,edge]))
    footprint()
    var stopped := pet.position
    await frames(30)
    check(pet.position == stopped, "no throw")
    click(cam.unproject_position(Vector3(-2, 0, -1.7)))
    await frames(110)
    await hold()
    check(pet.position.y > 1 and not pet.get_node("../Destination").visible, "lift interrupts walking")
    var ball := cam.unproject_position(Vector3(2.2, 0, 1.2))
    move(ball)
    await frames(50)
    root.focus_exited.emit()
    check(paused and router.CapturedId == 0 and pet.position.y == 0, "focus loss releases to grass")
    var landed := pet.position
    button(edge, false)
    root.focus_entered.emit()
    await frames(60)
    check(not paused and pet.position == landed, "no second landing or old route")
    footprint()
    await hold()
    move(cam.unproject_position(Vector3.ZERO))
    await frames(42)
    var key := InputEventKey.new()
    key.keycode = KEY_SPACE
    key.pressed = true
    root.push_input(key, true)
    check(paused and router.CapturedId == 0 and pet.position.y == 0, "manual pause safely lands")
    key.pressed = false
    root.push_input(key, true)
    key.pressed = true
    root.push_input(key, true)
    button(edge, false)
    await frames(30)
    check(not paused and pet.position.y == 0, "resume requires fresh press")
    footprint()

func look_away() -> void:
    pet.get_node("Travel").GoTo(Vector3(0, 0, -2.05))
    await frames(184)
    await hold()
    var nose := part("Nose")
    var direction := nose.global_basis.x.normalized().dot(cam.global_basis.x)
    check(direction < -0.2, "facing away before lateral move")
    move(cam.unproject_position(Vector3(3.9, 0, -1.6)))
    await frames(14)
    var aim := weight("SoftFaceL", "LookRight") - weight("SoftFaceL", "LookLeft")
    check(aim * direction > 0.02, "gaze follows carry in screen space")
    button(Vector2.ZERO, true, MOUSE_BUTTON_RIGHT)
    await frames(90)
    check(router.CapturedId == 0 and pet.position.y == 0, "secondary cancel")
    footprint()
