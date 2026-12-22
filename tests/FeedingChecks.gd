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
        printerr("FAIL 13/", label)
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
    await frames(30)
    var feeding := main.get_node_or_null("World/Meadow/Feeding")
    check(feeding != null, "feeding in main scene")
    if feeding:
        await serve()
        await exchange()
        root.remove_child(main)
        main.queue_free()
        main = load("res://app/Main.tscn").instantiate()
        root.add_child(main)
        pet = main.get_node("World/Target")
        cam = main.get_node("World/Camera")
        router = main.get_node("World/PointerRouter")
        destination = main.get_node("World/Destination")
        basket = main.get_node("World/Meadow/Basket")
        await frames(40)
        await interrupted()
        await repeat_and_finish()
        await nose_overlap()
        await stop_on_grass()
        root.remove_child(main)
        main.queue_free()
        var fresh := load("res://app/Main.tscn").instantiate() as Node
        root.add_child(fresh)
        pet = fresh.get_node("World/Target")
        cam = fresh.get_node("World/Camera")
        destination = fresh.get_node("World/Destination")
        basket = fresh.get_node("World/Meadow/Basket")
        await frames(40)
        await facing_away()
        await switch_while_chewing()
    print("13/Feeding failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func part(id: String) -> Node3D:
    return pet.find_child(id, true, false)

func screen(id: String) -> Vector2:
    return cam.unproject_position(part(id).global_position)

func weight(id: String, key: String) -> float:
    var mesh := part(id) as MeshInstance3D
    return mesh.get_blend_shape_value(mesh.find_blend_shape_by_name(key))

func stage(id: int, bites: int) -> bool:
    return fruit(id).get_node("Whole" if bites == 0 else "Bite%d" % bites).visible

func wait_bite(id: int, bites: int) -> void:
    for frame in 190:
        if stage(id, bites):
            return
        await process_frame
    check(false, "expected bite %d for apple %d" % [bites, id])

func offer(id: int) -> void:
    click(point(id))
    click(screen("Head"))

func serve() -> void:
    click(point(1))
    key(KEY_ESCAPE)
    check(fruit(1).global_position.is_equal_approx(seat(0)), "cancel before extraction")
    button(point(1), true)
    move(screen("Mouth"))
    await frames(16)
    var grass := cam.unproject_position(Vector3(0, 0, 2.1))
    move(grass)
    button(grass, false)
    await frames(100)
    check(stage(1, 0) and fruit(1).global_position.y < 0.25, "withdraw before bite")
    var nose_rest := part("ButtonNose").position.z
    offer(1)
    var opening := 0.0
    var sniff := 0.0
    for i in 100:
        opening = maxf(opening, weight("SoftFaceR", "Nibble"))
        sniff = maxf(sniff, absf(part("ButtonNose").position.z - nose_rest))
        if stage(1, 1): break
        await process_frame
    check(stage(1, 1) and opening > 0.72 and sniff > 0.006, "sniff, open and bite")
    check(fruit(1).global_position.distance_to(part("Mouth").global_position) < 0.26, "contact at mouth")
    await frames(12)
    check(weight("SoftFaceR", "Puff") > 0.4 and weight("SoftFaceL", "Puff") > 0.4, "round cheeks")
    check(not pet.get_node("../Loupe/Button").visible, "no loupe")
    var hearts := pet.get_node("../Meadow/Feeding") as MeshInstance3D
    check(hearts.mesh.get_surface_count() > 0, "hearts")
    click(point(1))
    await frames(100)
    check(stage(1, 1) and fruit(1).global_position.y < 0.25, "stop by clicking apple")
    check(weight("SoftFaceR","Puff") < 0.01, "finish without a new bite")

func exchange() -> void:
    for id in [2,3]:
        offer(id)
        for count in range(1, id+1):
            await wait_bite(id, count)
        click(point(id))
        await frames(65)
        check(stage(id,id), "keep distinct bite count")
    await frames(195)
    check(!basket.has_node("Apple4") and stage(1,1) and stage(2,2) and stage(3,3), "finite and distinct")
    offer(1)
    await wait_bite(1,2)
    check((pet.get_node("../Meadow/Feeding") as MeshInstance3D).mesh.get_surface_count() > 0, "repeat hearts")
    await wait_bite(1,3)
    var lick := 0.0
    var smile := 0.0
    for i in 210:
        await process_frame
        lick = maxf(lick, weight("SoftFaceR","Lick"))
        if lick > 0.5: smile = maxf(smile, weight("SoftFaceR","Smile"))
    check(not basket.has_node("Apple1") and lick > 0.7 and smile > 0.65, "eat remainder, lick, smile")

func interrupted() -> void:
    button(point(2), true)
    move(screen("Mouth"))
    await wait_bite(2, 1)
    key(KEY_SPACE)
    var pose := weight("SoftFaceR","Puff")
    await frames(150)
    check(paused and weight("SoftFaceR","Puff") == pose, "pause freezes chewing")
    key(KEY_SPACE)
    button(screen("Head"), false)
    await frames(155)
    check(stage(2,1) and router.CapturedId == 0, "release after pause")
    key(KEY_ESCAPE)
    check(not paused, "fruit remains selected")
    offer(2)
    await wait_bite(2,2)
    button(screen("Head"), true)
    OS.delay_msec(535)
    await frames(18)
    check(pet.position.y > 0.15 and stage(2,2) and weight("SoftFaceR","Puff") < 0.05, "lift after chewing")
    button(screen("Head"), false)
    await frames(80)

func repeat_and_finish() -> void:
    button(point(2), true)
    move(screen("Mouth"))
    await wait_bite(2,3)
    await frames(4)
    root.focus_exited.emit()
    root.focus_entered.emit()
    button(screen("Head"), false)
    await frames(115)
    check(router.CapturedId == 0 and stage(2,3), "focus loss keeps the accepted bite")
    key(KEY_ESCAPE)
    button(point(2), true)
    move(screen("Mouth"))
    for i in 180:
        await process_frame
        if not basket.has_node("Apple2"): break
    check(not basket.has_node("Apple2"), "finish while still holding")
    await frames(10)
    move(screen("Nose"))
    button(screen("Nose"), false)
    check(router.CapturedId == 0, "safe release after eating")
    for i in 90:
        await process_frame
        if weight("SoftFaceR","Lick") > 0.7: break
    check(weight("SoftFaceR","Lick") > 0.7, "lick in progress")
    offer(3)
    await frames(4)
    click(point(3))
    await frames(90)
    check(weight("SoftFaceR","Lick") < 0.01, "no stuck tongue after interrupted treat")

func stop_on_grass() -> void:
    offer(3)
    await frames(30)
    var goal := Vector3(3.2,0,1.8)
    click(cam.unproject_position(goal))
    check(not destination.visible and fruit(3).global_position.distance_to(goal) < 0.26, "grass places served fruit without travel")
    pet.get_node("Travel").Stop()
    offer(3)
    await frames(34)
    click(cam.unproject_position(Vector3(-2.55,0.45,-0.85)))
    await frames(105)
    check(fruit(3).global_position.y > 0.24 and stage(3,0), "decoration keeps selection without feeding")
    key(KEY_ESCAPE)
    check(not paused, "cancel selected apple")

func facing_away() -> void:
    pet.get_node("Travel").GoTo(Vector3(0,0,-2.16))
    for tick in 750:
        await process_frame
        if not destination.visible: break
    await frames(135)
    var mouth := screen("Mouth")
    button(point(1), true)
    move(mouth)
    await wait_bite(1,1)
    await frames(20)
    var depth := -cam.to_local(part("Head").global_position).z
    var separation := cam.project_position(point(1),depth).distance_to(part("Head").global_position)
    print("13/behind separation=",separation)
    check(separation > 0.62, "apple visible when facing away")
    button(mouth,false)
    await frames(140)
    check(stage(1,1), "released near mouth stops after one bite")

func nose_overlap() -> void:
    offer(3)
    await frames(62)
    var overlap := screen("Nose").lerp(point(3), 0.39)
    var depth := -cam.to_local(part("Nose").global_position).z
    var distance := cam.project_position(overlap, depth).distance_to(part("Nose").global_position)
    check(distance < 0.13, "in nose zone")
    button(overlap, true)
    check(router.CapturedId == fruit(3).get_instance_id(), "fruit before nose")
    button(overlap, false)
    await frames(12)
    check(weight("SoftFaceL", "LookLeft") < 0.6, "no nose reaction")
    await frames(105)
    check(stage(3,0) and fruit(3).global_position.y < 0.24, "no late contact")

func switch_while_chewing() -> void:
    offer(2)
    await wait_bite(2, 1)
    offer(3)
    await frames(67)
    check(stage(2, 1) and stage(3, 0), "new fruit waits for swallow and own approach")
    await wait_bite(3, 1)
    click(point(3))
    await frames(90)
    check(stage(2, 1) and stage(3, 1), "one bite per fruit after a quick switch")
