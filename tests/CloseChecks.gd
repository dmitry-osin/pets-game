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
        printerr("FAIL 11/", label)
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

func stroke(point: Vector2) -> void:
    button(point, true)
    move(point + Vector2(22, 0))
    check(router.CapturedId == pet.get_instance_id(), "pet owns the stroke")

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event, true)

var loupe: BaseButton
var main: Node
var home_fov: float

func run() -> void:
    root.size = Vector2i(1280, 800)
    main = load("res://app/Main.tscn").instantiate()
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    loupe = main.get_node_or_null("World/Loupe/Button")
    check(loupe != null, "loupe on meadow")
    if loupe:
        await exercise()
    print("11/Close failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func toggle() -> void:
    check(loupe.is_visible_in_tree() and not loupe.disabled, "loupe available")
    click(loupe.get_global_rect().get_center())
    await frames(80)

func framed(label: String) -> void:
    var rect := root.get_visible_rect().grow(-8)
    for id in ["Nose", "Foot01L", "Foot05R", "SproutL", "SproutR", "Body05"]:
        check(rect.has_point(screen(id)), "visible " + id + " " + label)
    var head := part("Head")
    var dir := head.global_position.direction_to(part("Nose").global_position)
    check(dir.dot(head.global_position.direction_to(cam.global_position)) > 0.53, "face towards camera " + label)
    check(loupe.get_node("Minus").visible, "minus")
    var clock := main.get_node("Pause/Clock") as Control
    check(not clock.get_global_rect().intersects(loupe.get_global_rect()), "UI separated")

func exercise() -> void:
    await frames(85)
    home_fov = cam.fov
    var initial := pet.position
    var background := main.get_node("World/Meadow/Background")
    var motion := background.create_tween().set_loops()
    motion.tween_property(background.get_node("LeftBud"), "position:y", 0.63, 1)
    motion.tween_property(background.get_node("LeftBud"), "position:y", 0.47, 1)
    await toggle()
    check(cam.fov < home_fov * 0.55 and not paused, "close")
    framed("center")
    var cloud: Node3D = background.get_node("LeftBud")
    var previous := cloud.position
    await frames(10)
    check(previous != cloud.position, "background keeps animating")
    for pos in [Vector3(1, 0, 0), Vector3(2.2, 0.43, 1.2), Vector3(-2.55, 0.45, -0.85)]:
        var p := cam.unproject_position(pos)
        button(p, true)
        check(router.CapturedId == 0, "block background")
        button(p, false)
    await taps_and_tickles()
    check(main.get_node("World/Wish/View").LearnedCount == 0, "close view does not teach gestures")
    await tail_roll()
    key(KEY_SPACE)
    check(paused, "pause in close view")
    var frozen := cam.global_transform
    await frames(12)
    check(cam.global_transform == frozen, "pause freezes close view")
    key(KEY_SPACE)
    await frames(12)
    check(not paused and loupe.get_node("Minus").visible, "resume close view")
    await toggle()
    check(is_equal_approx(cam.fov, home_fov) and pet.position == initial, "return to meadow")
    await toggle()
    key(KEY_ESCAPE)
    await frames(80)
    check(not paused and is_equal_approx(cam.fov, home_fov), "Esc returns before pause")
    motion.kill()
    await layout_and_cancel()
    await edges()

func taps_and_tickles() -> void:
    click(screen("Nose"))
    await frames(12)
    check(weight("SoftFaceL", "LookLeft") > 0.5, "nose")
    await frames(57)
    click(screen("SproutL"))
    await frames(12)
    check(weight("SoftFaceL", "LookUp") > 0.55, "antenna")
    await frames(60)
    var head := screen("Head", 0.17)
    stroke(head)
    await frames(64)
    check(weight("SoftFaceL", "Blink") > 0.55, "head")
    button(head, false)
    await frames(42)
    var back := screen("Body04", 0.23)
    stroke(back)
    await frames(55)
    check(weight("SoftFaceR", "Smile") > 0.35 and part("Foot04L").global_position.y < 0.25, "back")
    button(back, false)
    await frames(40)
    var side := screen("Body03", -0.06)
    var before := cam.position
    stroke(side)
    await frames(90)
    check(part("Foot02R").global_position.y > 0.52 and cam.position.y > before.y + 0.5, "roll lifts camera")
    check(router.CapturedId == pet.get_instance_id(), "rolling preserves capture")
    move(screen("Body03"))
    await frames(15)
    button(screen("Body03"), false)
    await frames(6)
    var belly := screen("Body03")
    button(belly, true)
    OS.delay_msec(535)
    await frames(8)
    move(belly + Vector2(32, 0))
    await frames(82)
    check(pet.position.y == 0 and not pet.get_node("../LandingShadow").visible, "no lift on belly")
    check(part("Foot02R").global_position.y > 0.52, "tickle after hold")
    button(belly, false)
    await frames(170)
    check(cam.position.distance_to(before) < 0.04, "original framing restored")

func tail_roll() -> void:
    var start := screen("Body05", -0.07)
    var finger := start + Vector2(22, 0)
    stroke(start)
    var drift := 0.0
    var biggest_step := 0.0
    for i in 83:
        var anchor := cam.project_position(finger, -cam.to_local(part("Body05").global_position).z)
        var pitch := cam.rotation.x
        await process_frame
        drift = maxf(drift, cam.unproject_position(anchor).distance_to(finger))
        biggest_step = maxf(biggest_step, absf(cam.rotation.x - pitch))
    check(part("Foot04R").global_position.y > 0.50, "roll from tail")
    var last := cam.rotation.x
    button(finger, false)
    await process_frame
    biggest_step = maxf(biggest_step, absf(cam.rotation.x - last))
    print("11/contact px=", drift, " max angle=", rad_to_deg(biggest_step))
    check(drift < 0.2, "pinned at actual tail depth")
    check(biggest_step < 0.045, "no jump on release")
    await frames(8)
    var belly := screen("Body02")
    button(belly, true)
    check(router.CapturedId == pet.get_instance_id(), "hold different belly segment")
    var held_drift := 0.0
    for i in 115:
        var anchor := cam.project_position(belly, -cam.to_local(part("Body02").global_position).z)
        await process_frame
        held_drift = maxf(held_drift, cam.unproject_position(anchor).distance_to(belly))
    print("11/hold px=", held_drift)
    check(held_drift < 0.2, "fresh depth on belly press during roll back")
    button(belly, false)
    await frames(90)

func edges() -> void:
    var goals := [Vector3(-4.15, 0, -1.7), Vector3(4.15, 0, 1.8)]
    for i in goals.size():
        root.size = Vector2i(1024, 768) if i == 0 else Vector2i(1280, 720)
        await frames(3)
        pet.get_node("Travel").GoTo(goals[i])
        await frames(21)
        check(loupe.disabled or not loupe.visible, "hidden during travel")
        for tick in 1450:
            await process_frame
            if not pet.get_node("../Destination").visible:
                break
        await frames(120)
        var at_edge := pet.position
        var wide := cam.global_transform
        await toggle()
        framed(str(i))
        var bush := pet.get_node("../Meadow/PlayArea/Obstacles/Bush/Left") as MeshInstance3D
        if i == 0:
            check(not bush.visible or bush.transparency > 0.95, "left foreground clears tail")
        button(Vector2(50, 180), true, MOUSE_BUTTON_RIGHT)
        button(Vector2(50, 180), false, MOUSE_BUTTON_RIGHT)
        await frames(100)
        check(bush.visible and bush.transparency == 0, "restore foreground")
        check(not paused and pet.position == at_edge and cam.position.distance_to(wide.origin) < 0.03, "right button returns at edge")


func layout_and_cancel() -> void:
    root.size = Vector2i(640, 400)
    pet.position = Vector3(3.5, 0, -1.8)
    await frames(80)
    var clock := main.get_node("Pause/Clock") as Control
    check(not clock.get_global_rect().intersects(loupe.get_global_rect()), "wide loupe avoids pause")
    root.size = Vector2i(1280, 800)
    pet.position = Vector3(2.2, 0, -0.05)
    await frames(90)
    var ball := pet.get_node("../Meadow/Ball/RedBall/StarBall") as MeshInstance3D
    click(loupe.get_global_rect().get_center())
    key(KEY_ESCAPE)
    await frames(80)
    check(not paused and is_equal_approx(cam.fov, home_fov), "same-frame abort")
    pet.position = Vector3.ZERO
    await frames(90)
    await toggle()
    check(ball.transparency == 0, "no stale blockers")
    var root_ball := pet.get_node("../Meadow/Ball") as Node3D
    var shadow := pet.get_node("../Meadow/BallShadow") as MeshInstance3D
    var start := root_ball.position
    root_ball.position = Vector3(0,0.43,1.8)
    await frames(15)
    check(ball.transparency > 0.95 and shadow.transparency > 0.95,"moving ball and shadow in close view")
    root_ball.position = start
    await frames(15)
    check(ball.transparency == 0 and shadow.transparency == 0,"moving ball leaves foreground")
    await toggle()
    pet.position = Vector3(2.2, 0, -0.05)
    await frames(80)
    await toggle()
    check(ball.transparency > 0.95, "clear ball in foreground")
    await toggle()
    check(ball.transparency == 0, "restore ball")
    pet.position = Vector3.ZERO
    await frames(80)
    await toggle()
    root_ball.position = Vector3(-0.83,0.43,-0.89)
    root_ball.Apply(4,Vector3.ZERO)
    await frames(30)
    await toggle()
    await frames(30)
    var grab := cam.unproject_position(root_ball.global_position)
    button(grab,true)
    check(root_ball.IsHeld,"recover a ball settled behind the pet in close view")
    if root_ball.IsHeld:
        key(KEY_ESCAPE)
    button(grab,false)
    await frames(20)
    root_ball.position = start
    await frames(10)
