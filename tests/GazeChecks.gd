# Build and import the project first. Run at 60 fixed frames per second.
extends SceneTree

var failures := 0
var pet: Node3D
var cam: Camera3D
var face: Node
var nose: Node3D
var iris: MeshInstance3D

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 07/", label)
        failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

func hover(point: Vector2) -> void:
    var event := InputEventMouseMotion.new()
    event.position = point
    root.push_input(event, true)

func weight(mesh: MeshInstance3D, key: String) -> float:
    return mesh.get_blend_shape_value(mesh.find_blend_shape_by_name(key))

func run() -> void:
    root.size = Vector2i(1280, 800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    face = pet.get_node_or_null("Face")
    nose = pet.find_child("Nose", true, false)
    iris = pet.find_child("SoftFaceL", true, false)
    var gaze := pet.get_node_or_null("Gaze")
    check(gaze != null and face != null, "gaze and expression controllers")
    check(iris.find_blend_shape_by_name("LookRight") >= 0, "directional eyes")
    check(iris.find_blend_shape_by_name("Blink") >= 0, "blink")
    if failures == 0:
        await exercise(main.get_node("World/PointerRouter"), gaze)
    print("07/Gaze failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func exercise(router: Node, gaze: Node) -> void:
    var start := pet.transform
    var intent: int = router.CurrentIntent
    var twin := load("res://leaf/Leaf.tscn").instantiate() as Node3D
    root.add_child(twin)
    twin.hide()
    twin.get_node("Gaze").set_process_unhandled_input(false)
    var head := pet.find_child("Head", true, false) as Node3D
    var base := twin.find_child("Head", true, false) as Node3D
    var tip := pet.find_child("SproutL", true, false) as Node3D
    var resting := twin.find_child("SproutL", true, false) as Node3D
    var mouth := pet.find_child("SoftFaceR", true, false) as MeshInstance3D
    hover(Vector2(15, 15))
    await frames(12)
    check(head.global_transform.is_equal_approx(base.global_transform), "far pointer")
    var point := cam.unproject_position(nose.global_position) + Vector2(110, 0)
    hover(point)
    await frames(5)
    check(weight(iris, "LookRight") > 0.1, "early eye movement")
    check(tip.global_position.distance_to(resting.global_position) > 0.01, "early feelers")
    check(head.global_position.distance_to(base.global_position) < 0.001, "head waits")
    await frames(7)
    check(weight(mouth, "Surprise") > 0.8, "surprise")
    await frames(24)
    check(head.global_position.y > base.global_position.y + 0.03, "head rises")
    check(head.global_basis.x.distance_to(base.global_basis.x) > 0.15, "head turns")
    var blink := 0.0
    var before := base.global_position
    for i in 220:
        hover(point)
        await process_frame
        blink = maxf(blink, weight(iris, "Blink"))
    check(blink > 0.95, "natural blink")
    check(weight(iris, "LookRight") < 0.01, "interest fades without moving pointer")
    check(head.global_position.distance_to(base.global_position) < 0.001, "base pose restored")
    check(head.global_position.distance_to(before) > 0.005, "breathing continues")
    twin.queue_free()
    await check_sniff(mouth)
    await check_exit(gaze)
    check(pet.transform == start and router.CurrentIntent == intent and router.CapturedId == 0, "passive hover")
    await check_capture(router)
    await check_steady_eyes()

func check_sniff(mouth: MeshInstance3D) -> void:
    var button := nose.get_parent() as Node3D
    var rest := button.position
    hover(cam.unproject_position(nose.global_position))
    var pulses := 0
    var smile := 0.0
    var sniffing := false
    for i in 170:
        await process_frame
        var moved := button.position.distance_to(rest) > 0.01
        if moved and not sniffing:
            pulses += 1
            check(i >= 16, "sniff after approach")
        sniffing = moved
        smile = maxf(smile, weight(mouth, "Smile"))
    check(pulses == 2 and button.position == rest, "one double sniff")
    check(smile > 0.9, "smile")

func check_exit(gaze: Node) -> void:
    var point := cam.unproject_position(nose.global_position)
    var last := nose.global_position
    var max_step := 0.0
    for i in 100:
        hover(point + Vector2(115 * cos(i * PI / 6), 0))
        await process_frame
        max_step = maxf(max_step, last.distance_to(nose.global_position))
        last = nose.global_position
    check(max_step < 0.04, "no jumps across center")
    var brow := pet.find_child("SoftFaceL", true, false) as MeshInstance3D
    check(weight(brow, "Lift") > 0.4, "tracking across face")
    gaze.notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
    await frames(35)
    check(weight(brow, "Lift") < 0.01, "leaving window")
    hover(point + Vector2(-105, 0))
    await frames(12)
    paused = true
    var pose := nose.global_transform
    await frames(20)
    check(nose.global_transform == pose, "pause holds pose")
    paused = false
    await frames(42)
    check(weight(brow, "Lift") < 0.01, "no stale pointer after pause")

func check_capture(router: Node) -> void:
    var point := cam.unproject_position(nose.global_position)
    var button := nose.get_parent() as Node3D
    var rest := button.position
    hover(point)
    await frames(3)
    var press := InputEventMouseButton.new()
    press.button_index = MOUSE_BUTTON_LEFT
    press.pressed = true
    press.position = point
    root.push_input(press, true)
    var drag := InputEventMouseMotion.new()
    drag.position = Vector2(40, 50)
    drag.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(drag, true)
    check(router.CapturedId == pet.get_instance_id(), "gesture keeps ownership")
    await frames(20)
    check(button.position == rest, "capture cancels pending sniff")
    press.pressed = false
    press.position = drag.position
    root.push_input(press, true)

# Keep attention on the same side through a complete blink, then reverse.
func check_steady_eyes() -> void:
    var previous := 0.0
    var jump := 0.0
    var blink := false
    var held := true
    for i in 360:
        var side := 1 if i < 320 else -1
        hover(cam.unproject_position(nose.global_position) + Vector2(100 * side, 0))
        await process_frame
        var x := weight(iris, "LookRight") - weight(iris, "LookLeft")
        jump = maxf(jump, absf(x - previous))
        previous = x
        if i > 24 and i < 320 and weight(iris, "Blink") > 0.9:
            blink = true
            held = held and x > 0.6
    print("07/eye step=", jump)
    check(blink and held, "blink does not recenter a held gaze")
    check(jump < 0.13 and previous < -0.6, "smooth reversal still follows the pointer")
