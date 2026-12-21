# Run at 60 fixed frames per second after build and import.
extends SceneTree

var failures := 0
var main: Node
var cam: Camera3D
var pet: Node3D
var router: Node
var hand: CanvasLayer
var glove: TextureRect

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 23/", label)

func frames(count: int) -> void:
    for i in count:
        await process_frame

func part(id: String, height := 0.0) -> Vector2:
    var node := pet.find_child(id, true, false) as Node3D
    return cam.unproject_position(node.global_position + Vector3.UP * height)

func move(p: Vector2, held := false) -> void:
    var event := InputEventMouseMotion.new()
    event.position = p
    if held:
        event.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(event, true)

func button(p: Vector2, down: bool) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = down
    event.position = p
    root.push_input(event, true)

func click(p: Vector2) -> void:
    button(p, true)
    button(p, false)

func expect(p: Vector2, pose: String) -> void:
    check(hand.Pose == pose, "expected %s at %s, got %s" % [pose, p, hand.Pose])
    var tip := Vector2(0.85 if glove.flip_h else 0.15, 0.85 if glove.flip_v else 0.15)
    var actual := glove.get_global_transform() * (glove.size * tip)
    check(actual.distance_to(p) < 0.25, "stable tip " + pose)

func hover(p: Vector2, pose: String) -> void:
    move(p)
    await frames(2)
    expect(p, pose)

func exercise(size: Vector2i) -> void:
    root.size = size
    await frames(5)
    var edge := Vector2(size) - Vector2.ONE
    await hover(edge, "Relax")
    check(glove.flip_h and glove.flip_v, "visible at bottom right")
    await hover(Vector2.ONE, "Relax")
    await hover(cam.unproject_position(Vector3(1,0,1.9)), "Point")
    await hover(part("Nose"), "Point")
    await frames(10)
    check(glove.modulate.a > 0.3 and glove.modulate.a < 0.75, "face remains visible through the fingertip")
    await hover(part("SproutL"), "Point")
    await hover(part("Head", 0.25), "Stroke")
    await hover(part("Body04", 0.22), "Stroke")
    await hover(part("Body04"), "Tickle")
    var apple := main.get_node("World/Meadow/Basket/Apple1") as Node3D
    await hover(cam.unproject_position(apple.global_position), "Reach")
    await frames(10)
    check(glove.modulate.a > 0.99, "full contrast away from the face")
    var mug := main.get_node("World/Meadow/Cup/Mug") as Node3D
    await hover(cam.unproject_position(mug.global_position), "Reach")
    var ball := main.get_node("World/Meadow/Ball/RedBall") as Node3D
    var p := cam.unproject_position(ball.global_position)
    await hover(p, "Reach")
    var clock := main.get_node("Pause/Clock") as TextureButton
    var here := clock.get_global_rect().get_center()
    button(p, true)
    move(here, true)
    await frames(3)
    expect(here, "Grip")
    check(router.CapturedId == ball.get_parent().get_instance_id(), "ball owns crossing")
    button(here, false)
    check(not paused, "crossing does not press pause")
    await hover(here, "Point")
    click(here)
    check(paused, "clock works")
    var resume := main.get_node("Pause/Panel/Resume") as TextureButton
    var centre := resume.get_global_rect().get_center()
    await hover(centre, "Point")
    click(centre)
    check(not paused, "resume works")

func stationary() -> void:
    var p := part("Head", 0.24)
    await hover(p, "Stroke")
    button(p, true)
    OS.delay_msec(525)
    await frames(4)
    expect(p, "Support")
    button(p, false)
    await frames(72)
    var loupe := main.get_node("World/Loupe/Button") as TextureButton
    var where := loupe.get_global_rect().get_center()
    await hover(where, "Point")
    click(where)
    await frames(55)
    await hover(Vector2(24, 24), "Relax")
    p = part("Head", 0.24)
    button(p, true)
    OS.delay_msec(525)
    await frames(3)
    expect(p, "Stroke")
    button(p, false)
    click(loupe.get_global_rect().get_center())
    await frames(58)
    check(loupe.get_node("Minus").visible == false, "leave close view")

func stable_stroke() -> void:
    var p := part("Head", 0.26)
    await hover(p, "Stroke")
    button(p, true)
    var flips := 0
    var prev := glove.flip_h
    for i in 58:
        p = part("Head", 0.26) + Vector2(26 * sin(i * 0.2), 0)
        move(p, true)
        await process_frame
        if prev != glove.flip_h:
            flips += 1
        prev = glove.flip_h
    button(p, false)
    check(flips == 0, "stable cuff while stroking")
    await frames(30)

func inactive_items() -> void:
    var basket := main.get_node("World/Meadow/Basket")
    var willow := basket.get_node("Willow")
    var p := cam.unproject_position(Vector3(-3.15, 0.2, 1.57))
    button(p, true)
    check(router.CapturedId == willow.get_instance_id(), "basket body owns press")
    p += Vector2(36, 0)
    move(p, true)
    await frames(2)
    expect(p, "Relax")
    button(p, false)
    var apple := basket.get_node("Apple1") as Node3D
    button(cam.unproject_position(apple.global_position), true)
    p = part("Mouth")
    move(p, true)
    await frames(4)
    expect(p, "Grip")
    for i in 420:
        if not basket.has_node("Apple1"):
            break
        await process_frame
    check(not basket.has_node("Apple1"), "last bite while held")
    await frames(3)
    expect(p, "Relax")
    button(p, false)

func reenter() -> void:
    var p := main.get_node("Pause/Clock").get_global_rect().get_center() as Vector2
    await hover(p, "Point")
    var tile: Rect2 = glove.texture.region
    main.remove_child(hand)
    main.add_child(hand)
    await hover(p, "Point")
    check(glove.texture.region == tile, "correct art after reentry")

func run() -> void:
    AudioServer.set_bus_mute(0, true)
    for size in [Vector2i(1280,800), Vector2i(1024,768), Vector2i(1920,1080), Vector2i(2560,1600)]:
        main = load("res://app/Main.tscn").instantiate()
        root.add_child(main)
        cam = main.get_node("World/Camera")
        pet = main.get_node("World/Target")
        router = main.get_node("World/PointerRouter")
        hand = main.get_node_or_null("Hand")
        check(hand != null, "hand layer")
        if not hand:
            break
        glove = hand.get_node("Glove")
        for control in hand.get_children():
            check(control.mouse_filter == Control.MOUSE_FILTER_IGNORE, "visual only")
        await exercise(size)
        if size.x == 1280:
            await stationary()
        if size.x == 1920:
            await stable_stroke()
            await inactive_items()
        await reenter()
        root.focus_exited.emit()
        check(not hand.visible and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "restore cursor")
        root.focus_entered.emit()
        await hover(Vector2(1,1), "Relax")
        main.queue_free()
        await frames(2)
        check(Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "cursor on teardown")
        print("23/checked ", size)
    print("23/Hand failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)
