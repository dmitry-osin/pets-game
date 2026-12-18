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
        printerr("FAIL 09/", label)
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

func run() -> void:
    root.size = Vector2i(1280, 800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    pet = main.get_node("Meadow/Target")
    cam = main.get_node("Meadow/Camera")
    router = main.get_node("Meadow/PointerRouter")
    await frames(10)
    var player := pet.find_child("AnimationPlayer", true, false) as AnimationPlayer
    for clip in ["Nuzzle", "Giggle"]:
        check(player.has_animation(clip), clip + " imported")
    await taps()
    await strokes()
    await fast_stroke()
    await walk_after_roll()
    await interrupt_route()
    await opposite_direction()
    print("09/Touch failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func taps() -> void:
    click(screen("Nose"))
    await frames(12)
    check(weight("AmberL", "LookLeft") > 0.5 and weight("AmberR", "LookRight") > 0.5, "eyes converge")
    await frames(60)
    for side in ["L", "R"]:
        var tip := part("Sprout" + side)
        var before := tip.global_position - part("Head").global_position
        var other := part("SproutR" if side == "L" else "SproutL")
        var head := part("Head")
        var offset := head.to_local(tip.global_position)
        var opposite := head.to_local(other.global_position)
        var peak := 0.0
        var opposite_peak := 0.0
        click(screen("Sprout" + side))
        for frame in 8:
            await process_frame
            peak = maxf(peak, offset.distance_to(head.to_local(tip.global_position)))
            opposite_peak = maxf(opposite_peak, opposite.distance_to(head.to_local(other.global_position)))
        check(peak > opposite_peak + 0.1, "only selected feeler springs " + side)
        check((tip.global_position - part("Head").global_position).distance_to(before) > 0.08, "spring " + side)
        await frames(60)

func strokes() -> void:
    var head := screen("Head", 0.21)
    stroke(head)
    await frames(60)
    check(weight("AmberL", "Blink") > 0.55 and weight("HappyMouth", "Smile") > 0.5, "contented face")
    button(head, false)
    await frames(35)
    var back := screen("Body04", 0.25)
    stroke(back)
    await frames(60)
    check(part("Foot03L").global_position.y < 0.2 and router.CurrentIntent == 4, "stroke survives still hand")
    await frames(180)
    check(part("Foot03L").global_position.y > 0.57, "long stroke rolls over")
    move(screen("Body03"))
    await frames(18)
    check(router.CapturedId == pet.get_instance_id(), "same gesture on belly")
    button(screen("Body03"), false)
    await frames(125)
    check(part("Foot03L").global_position.y < 0.2, "returns independently")
    stroke(screen("Body03", -0.07))
    await frames(78)
    check(part("Foot03R").global_position.y > 0.57, "side tickle rolls over")
    var paw := part("Foot03R").global_position
    await frames(9)
    check(part("Foot03R").global_position.distance_to(paw) > 0.035, "feet kick")
    button(screen("Body03"), true, MOUSE_BUTTON_RIGHT)
    button(screen("Body03"), false)
    await frames(125)
    check(router.CapturedId == 0 and part("Foot03R").global_position.y < 0.2, "cancel returns to ground")

func fast_stroke() -> void:
    var head := screen("Head", 0.18)
    stroke(head)
    button(head, false)
    await frames(10)
    check(weight("HappyMouth", "Smile") > 0.3, "one-frame stroke acknowledged")
    await frames(60)

func walk_after_roll() -> void:
    var point := screen("Body03", -0.08)
    stroke(point)
    await frames(80)
    button(point, false)
    check(part("Foot03R").global_position.y > 0.57, "still on back")
    var start := pet.position
    # Straight route with no initial turn around the bush.
    click(cam.unproject_position(Vector3(-1.6, 0, 0.71)))
    await frames(23)
    check(pet.position == start, "feet first, then travel")
    await frames(55)
    check(part("Foot03R").global_position.y < 0.2 and pet.position.distance_to(start) > 0.04, "honor pending goal")
    pet.get_node("Travel").Stop()

func interrupt_route() -> void:
    var marker := pet.get_node("../Destination") as Node3D
    click(cam.unproject_position(Vector3(-3.9, 0, -1.6)))
    await frames(55)
    check(marker.visible, "route started")
    var point := screen("Head", 0.15)
    stroke(point)
    var start := pet.global_position
    await frames(40)
    check(not marker.visible and pet.global_position == start, "stroking stops route")
    root.focus_exited.emit()
    root.focus_entered.emit()
    button(point, false)
    await frames(60)
    check(router.CapturedId == 0 and weight("HappyMouth", "Smile") < 0.1, "focus loss releases stroke")

func opposite_direction() -> void:
    var marker := pet.get_node("../Destination") as Node3D
    click(cam.unproject_position(Vector3(3.2, 0, -0.65)))
    for i in 740:
        await process_frame
        if not marker.visible:
            break
    await frames(90)
    check(part("Body01").global_position.x > part("Body05").global_position.x, "turned around")
    var point := screen("Body04", -0.07)
    stroke(point)
    await frames(82)
    var center := part("Body04").global_position
    var feet := (part("Foot04L").global_position + part("Foot04R").global_position) / 2
    check(feet.y > center.y and feet.z > center.z, "belly exposed towards camera on reverse route")
    button(point, false)
    await frames(6)
    var belly := screen("Body04")
    stroke(belly)
    await frames(84)
    check(part("Foot04R").global_position.y > 0.52, "belly accepts a fresh tickle")
    button(belly, false)
