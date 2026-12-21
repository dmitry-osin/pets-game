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
        printerr("FAIL 14/", label)
        failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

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

var basket: Node3D
var cup: Node3D
var model: Node3D
var home: Vector3

func fruit(id: int) -> Node3D:
    return basket.get_node("Apple%d" % id)

func point(id: int) -> Vector2:
    return cam.unproject_position(fruit(id).global_position)

func seat(slot: int) -> Vector3:
    return basket.get_node("Willow/Seat%d" % slot).global_position

func run() -> void:
    root.size = Vector2i(1280, 800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    cup = main.get_node_or_null("World/Meadow/Cup")
    basket = main.get_node_or_null("World/Meadow/Basket")
    await frames(30)
    check(cup != null, "cup in meadow")
    if cup:
        model = cup.get_node("Mug")
        home = model.global_position
        await serve()
        await interruption()
        await finish()
        main = await another_meeting(main)
        await held_to_empty()
        main = await another_meeting(main)
        await switch_while_drinking()
        await placement()
        root.remove_child(main)
        main.queue_free()
        var fresh := load("res://app/Main.tscn").instantiate() as Node
        root.add_child(fresh)
        await frames(30)
        cup = fresh.get_node("World/Meadow/Cup")
        check(cup.Level == 1 and cup.get_node("Mug").global_position.is_equal_approx(home), "new meeting starts full")
    print("14/Cup failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func another_meeting(main: Node) -> Node:
    root.remove_child(main)
    main.queue_free()
    var fresh := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(fresh)
    pet = fresh.get_node("World/Target")
    cam = fresh.get_node("World/Camera")
    router = fresh.get_node("World/PointerRouter")
    cup = fresh.get_node("World/Meadow/Cup")
    model = cup.get_node("Mug")
    basket = fresh.get_node("World/Meadow/Basket")
    await frames(30)
    return fresh

func part(id: String) -> Node3D:
    return pet.find_child(id, true, false)

func screen(id: String) -> Vector2:
    return cam.unproject_position(part(id).global_position)

func weight(id: String, key: String) -> float:
    var mesh := part(id) as MeshInstance3D
    return mesh.get_blend_shape_value(mesh.find_blend_shape_by_name(key))

func mug() -> Vector2:
    return cam.unproject_position(model.global_position)

func offer() -> void:
    click(mug())
    click(screen("Head"))

func wait_level(level: float) -> void:
    for frame in 130:
        await process_frame
        if cup.Level == level: return
    check(false, "expected %s got %s" % [level, cup.Level])

func serve() -> void:
    check(cup.Level == 1, "full at start")
    click(point(1))
    click(mug())
    check(fruit(1).global_position.is_equal_approx(seat(0)), "release reserved apple")
    move(screen("Head"))
    await frames(2)
    check(cup.get_node("Glow").mesh.get_aabb().size.x > 1, "water target guide on pet")
    click(point(2))
    check(home.is_equal_approx(model.global_position), "cup back")
    key(KEY_ESCAPE)
    check(fruit(2).global_position.is_equal_approx(seat(1)), "selection only")
    button(mug(),true)
    move(screen("Mouth"))
    await frames(18)
    var grass := cam.unproject_position(Vector3(0,0,2.1))
    move(grass)
    button(grass,false)
    await frames(40)
    check(cup.Level == 1 and model.global_position.distance_to(home) > 1, "early withdrawal")
    offer()
    await wait_level(0.75)
    check(weight("HappyMouth","Sip") > 0.6, "sip shape")
    check(model.global_basis.y.z < -0.15, "tilt")
    check(not pet.get_node("../Loupe/Button").visible, "no loupe")
    var rim := model.get_node("RimContact") as Node3D
    check(rim.global_position.distance_to(part("Mouth").global_position) < 0.06, "rim contact")
    for pair in [["L","R"],["R","L"]]:
        var grip := model.get_node("Grip"+pair[1]) as Node3D
        var distance := grip.global_position.distance_to(part("Paw"+pair[0]).global_position)
        print("14/grip ",pair[0]," ",distance)
        check(distance < 0.045, "paws on handles")
    var overlap := cam.unproject_position(rim.global_position)
    button(overlap,true)
    check(router.CapturedId == model.get_instance_id(), "cup owns overlap")
    button(overlap,false)
    await frames(180)
    check(model.global_basis.is_equal_approx(Basis.IDENTITY) and cup.Level == 0.75, "upright, no extra sip")
    check(part("PawL").global_position.y < 0.2 and weight("HappyMouth","Sip") == 0, "release")

func interruption() -> void:
    button(mug(),true)
    move(screen("Mouth"))
    await wait_level(0.5)
    root.focus_exited.emit()
    root.focus_entered.emit()
    button(screen("Head"),false)
    await frames(100)
    check(cup.Level == 0.5 and router.CapturedId == 0 and model.global_position.y < 0.24, "lost capture")
    offer()
    await wait_level(0.25)
    var head := screen("Head") + Vector2.UP * 30
    button(head,true)
    OS.delay_msec(535)
    await frames(20)
    check(pet.position.y > 0.15 and cup.Level == 0.25 and part("Foot01R").position.length() < 0.01, "carry interrupts sip")
    button(head,false)
    await frames(90)

func finish() -> void:
    offer()
    await wait_level(0)
    key(KEY_SPACE)
    var stopped := model.global_transform
    await frames(90)
    check(paused and cup.Level == 0 and model.global_transform == stopped, "pause last sip")
    key(KEY_SPACE)
    await frames(150)
    check(!cup.visible and cup.Level == 0, "empty mug leaves the meadow")
    key(KEY_SPACE)
    await frames(150)
    check(paused and cup.Level == 0, "empty on pause")
    key(KEY_SPACE)
    await frames(195)
    check(cup.Level == 0 and pet.get_node("../Layout/Kitchen/Cup").visible, "only manual filling")

func held_to_empty() -> void:
    offer()
    await wait_level(0.75)
    key(KEY_ESCAPE)
    await frames(100)
    check(not paused and cup.Level == 0.75, "cancel after one sip")
    button(mug(),true)
    move(screen("Mouth"))
    await wait_level(0.5)
    var away := cam.unproject_position(Vector3(3.2,0,1.8))
    move(away)
    await frames(2)
    check(part("PawL").global_position.distance_to(part("Head").global_position) < 1.4, "release paws before drag away")
    button(away,false)
    await frames(50)
    button(mug(),true)
    move(screen("Mouth"))
    await wait_level(0.25)
    await wait_level(0)
    await frames(330)
    check(not cup.visible and cup.Level == 0, "an old press cannot take a returned cup")
    button(screen("Head"),false)
    check(router.CapturedId == 0, "release old press")

func switch_while_drinking() -> void:
    offer()
    await wait_level(0.75)
    click(point(1))
    click(screen("Head"))
    await frames(100)
    check(fruit(1).get_node("Bite1").visible and cup.Level == 0.75, "swap cup for apple")
    offer()
    await wait_level(0.5)
    check(fruit(1).get_node("Bite1").visible, "swap apple for cup")
    key(KEY_ESCAPE)
    await frames(65)

func placement() -> void:
    for i in 3:
        click(point(i+1))
        click(cam.unproject_position(Vector3(0.9 + i * 0.9,0,2.1)))
    await frames(190)
    click(point(3))
    move(cam.unproject_position(Vector3(-0.2,0,2.0)))
    key(KEY_ESCAPE)
    var bush := Vector3(-2.55,0,-0.85)
    button(mug(),true)
    move(cam.unproject_position(bush))
    button(cam.unproject_position(bush),false)
    await frames(24)
    var ground := model.global_position * Vector3(1,0,1)
    check(ground.distance_to(bush) > 1.09, "preview preserves bush exclusion")
    var goal := Vector3(0.1,0,1.95)
    click(mug())
    click(cam.unproject_position(goal))
    await frames(35)
    check(model.global_position.distance_to(goal) < 0.24, "place by two clicks")
    pet.get_node("Travel").GoTo(goal)
    var dest := pet.get_node("../Destination") as Node3D
    check(dest.visible and dest.global_position.distance_to(goal) > 1.05, "avoid placed cup")
