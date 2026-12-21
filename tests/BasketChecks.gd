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
        printerr("FAIL 12/", label)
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
var destination: Node3D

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
    destination = main.get_node("World/Destination")
    basket = main.get_node_or_null("World/Meadow/Basket")
    check(basket != null, "basket in main scene")
    if basket:
        await frames(20)
        await reserve()
        await exchange()
    print("12/Basket failures=", failures)
    quit(1 if failures else 0)

func reserve() -> void:
    for size in [Vector2i(1024, 768), Vector2i(1280, 720), Vector2i(1280, 800)]:
        root.size = size
        await frames(4)
        for id in range(1, 4):
            check(fruit(id).global_position.is_equal_approx(seat(id-1)), "three occupied places")
            click(point(id))
            await frames(12)
            check(fruit(id).global_position.y > seat(id-1).y + 0.05, "lift selected apple %d" % id)
            click(point(id))
            check(fruit(id).global_position.is_equal_approx(seat(id-1)), "click deselects")
    click(point(3))
    click(point(3).lerp(point(2), 0.55))
    check(fruit(2).global_position.is_equal_approx(seat(1)) and fruit(3).global_position.is_equal_approx(seat(2)), "selected wins overlap")
    click(point(1))
    click(point(2))
    var glow := (basket.get_node("Glow") as MeshInstance3D).mesh
    move(cam.unproject_position(Vector3(2.2, 0.43, 1.2)))
    await frames(2)
    check(glow.get_aabb().size.x < 1, "no landing guide over ball")
    var head := pet.find_child("Head", true, false) as Node3D
    move(cam.unproject_position(head.global_position))
    await frames(2)
    check(glow.get_aabb().size.x > 1, "apple target guide on pet")
    move(cam.unproject_position(Vector3(3.6, 0, -0.7)))
    await frames(2)
    check(glow.get_aabb().size.x > 4, "landing guide on grass")
    click(cam.unproject_position(Vector3(-2.55, 0.45, -0.85)))
    # The audio mixer runs in real time even when rendering fixed frames headlessly.
    var rustle := pet.get_node("../Meadow/Foliage/Rustle") as AudioStreamPlayer3D
    check(rustle.playing, "the bush reacts without taking the apple")
    var until := Time.get_ticks_msec() + 1500
    while rustle.playing and Time.get_ticks_msec() < until:
        OS.delay_msec(12)
        await process_frame
    check(not rustle.playing, "rustle ends")
    await frames(205)
    check(fruit(2).global_position.y > seat(1).y, "invalid target keeps selection")
    key(KEY_ESCAPE)
    check(not paused and fruit(2).global_position.is_equal_approx(seat(1)), "safe cancel")
    check(not basket.has_node("Apple4"), "selection never refills")
    var whole := fruit(1).get_node("Whole") as MeshInstance3D
    var bounds := whole.get_aabb().size
    print("12/apple size=", bounds)
    check(bounds.x > 0.42 and bounds.x < 0.47, "scale")
    for id in range(1, 4):
        var stage := fruit(1).get_node("Bite%d" % id) as MeshInstance3D
        check(not stage.visible and stage.mesh.get_surface_count() == 2, "peel and flesh")
        check(stage.transform == whole.transform, "common grip")

func exchange() -> void:
    pet.position = Vector3(-3.15, 0, -1.65)
    await frames(80)
    var goal := Vector3(0, 0, 1.65)
    click(point(1))
    click(cam.unproject_position(goal))
    check(not destination.visible and fruit(1).global_position.distance_to(goal) < 0.26, "place without walking")
    await frames(90)
    key(KEY_SPACE)
    await frames(200)
    check(paused and not basket.has_node("Apple4"), "pause refill")
    key(KEY_SPACE)
    var loupe := pet.get_node("../Loupe/Button") as Control
    click(loupe.get_global_rect().get_center())
    await frames(105)
    var bowl := basket.get_node("Willow/WillowBowl") as MeshInstance3D
    check(bowl.transparency > 0.95 and fruit(4).get_node("Whole").transparency > 0.95, "refill hidden with basket")
    key(KEY_ESCAPE)
    await frames(80)
    check(bowl.transparency == 0 and fruit(4).get_node("Whole").transparency == 0, "return with refill")
    pet.position = Vector3.ZERO
    await frames(80)
    check(fruit(4).global_position.is_equal_approx(seat(0)), "one delayed replacement")
    button(point(2), true)
    var bush := Vector3(-2.55, 0.45, -0.85)
    var over_bush := cam.unproject_position(bush)
    move(over_bush)
    await frames(3)
    check(cam.to_local(fruit(2).global_position).z > cam.to_local(bush).z + 0.95, "drag in front of bush")
    check(point(2).distance_to(over_bush) < 1, "held under cursor")
    move(Vector2(1210, 70))
    move(cam.unproject_position(Vector3(1, 0, 1.85)))
    check(not paused and fruit(2).global_position.x > 0.7, "drag through clock")
    button(cam.unproject_position(Vector3(1, 0, 1.85)), false)
    click(point(3))
    click(cam.unproject_position(Vector3(-0.88, 0, 1.8)))
    await frames(210)
    var last := fruit(2).global_position
    button(point(4), true)
    move(cam.unproject_position(Vector3(2.8, 0, -0.7)))
    check(fruit(1).global_position.is_equal_approx(seat(0)), "oldest back during drag")
    check(fruit(2).global_position == last, "other apple unaffected")
    key(KEY_SPACE)
    key(KEY_SPACE)
    button(point(4), false)
    check(fruit(4).global_position.y > 0.24, "pause retains selection")
    click(cam.unproject_position(Vector3(3.1, 0, -0.4)))
    check(fruit(4).global_position.y < 0.24 and not destination.visible, "place after resume")
    await frames(210)
    check(not basket.has_node("Apple7") and fruit(1).global_position.is_equal_approx(seat(0)), "six only")
    click(point(1))
    click(cam.unproject_position(Vector3(1.7, 0, -1.6)))
    check(fruit(2).global_position.is_equal_approx(seat(0)), "second exchange")
    click(cam.unproject_position(Vector3(3.5, 0, 0)))
    check(destination.visible, "walk with empty hand")
    click(point(3))
    var head := pet.find_child("Head", true, false) as Node3D
    var here := cam.unproject_position(head.global_position)
    move(here)
    await frames(800)
    var glow := basket.get_node("Glow") as MeshInstance3D
    var bounds := glow.global_transform * glow.mesh.get_aabb()
    print("12/stationary pet=", pet.global_position.x, " guide edge=", bounds.end.x)
    check(pet.global_position.x > 2 and bounds.end.x < 1.8, "stationary pointer stops targeting departed pet")
