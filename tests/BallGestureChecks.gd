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
        printerr("FAIL 15/", label)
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

const CANCEL := 0
const ROLL := 1
const POP := 2
const PLACE := 3
const THROW := 4

var ball: Node3D
var red: Node3D
var mesh: MeshInstance3D
var clock: Control
var start: Vector2
var rest: Transform3D
var actions: Array[int] = []
var velocity: Vector2
var release_point: Vector2

func resolved(action: int, point: Vector2, speed: Vector2) -> void:
    actions.append(action)
    velocity = speed
    release_point = point

func expect(action: int, label: String) -> void:
    print("15/", label, " ", actions, " velocity=", velocity)
    check(actions.size() == 1 and actions[0] == action, label)
    check(router.CapturedId == 0 and mesh.material_overlay == null, "end " + label)
    if action != THROW:
        check(velocity == Vector2.ZERO, "no throw " + label)
    actions.clear()

func run() -> void:
    root.size = Vector2i(1280,800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    ball = main.get_node("World/Meadow/Ball")
    red = ball.get_node("RedBall")
    mesh = red.get_node("StarBall")
    clock = main.get_node("Pause/Clock")
    await frames(30)
    check(ball.has_signal("Resolved"), "ball receives routed gestures")
    if ball.has_signal("Resolved"):
        ball.connect("Resolved", resolved)
        rest = red.transform
        start = cam.unproject_position(ball.global_position)
        await matrix()
        await cancel()
        await selection(main)
    print("15/BallGesture failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func matrix() -> void:
    button(start,true)
    check(router.CapturedId == ball.get_instance_id() and mesh.material_overlay != null, "highlight")
    check(actions.is_empty(), "press does not roll")
    button(start+Vector2(3,0),false)
    expect(ROLL,"click")
    button(start,true)
    move(start+Vector2(4,1))
    OS.delay_msec(515)
    await frames(16)
    check(red.scale.y < rest.basis.get_scale().y * 0.94 and red.position.y > 0.08, "raised and squeezed")
    check(actions.is_empty(), "hold waits for release")
    button(start,false)
    expect(POP,"jitter and hold")
    await frames(25)
    start = cam.unproject_position(red.global_position)
    var to := cam.unproject_position(Vector3(2.5,0.43,-1.3))
    button(start,true)
    move(to)
    await frames(3)
    check(ball.IsHeld and cam.unproject_position(red.global_position).distance_to(to)<2,"immediate drag without hold")
    OS.delay_msec(910)
    await frames(12)
    check(cam.unproject_position(red.global_position).distance_to(to) < 2, "follows pointer")
    check(red.scale.is_equal_approx(rest.basis.get_scale()), "no squeeze after moving")
    button(to,false)
    expect(PLACE,"drag and wait")
    check(release_point.is_equal_approx(to), "place at release")
    await frames(25)
    start = cam.unproject_position(red.global_position)
    to = cam.unproject_position(Vector3(2.2,0.43,1.2))
    var edge := Vector2(26,0)
    button(start+edge,true)
    move(to+edge)
    await frames(3)
    check(ball.IsHeld and cam.unproject_position(red.global_position).distance_to(to)<2,"immediate edge grip")
    OS.delay_msec(100)
    button(to+edge,false)
    expect(PLACE,"edge grip")
    check(release_point.distance_to(to) < 1, "preserve visible center at release")
    await frames(25)
    start = cam.unproject_position(red.global_position)
    to = start + Vector2(-150,-80)
    button(start,true)
    OS.delay_msec(515)
    await frames(16)
    move(to)
    move(start)
    OS.delay_msec(530)
    await frames(15)
    check(red.scale.is_equal_approx(rest.basis.get_scale()), "never re-arm after moving")
    button(start,false)
    expect(PLACE,"move after hold and return")
    await frames(25)
    start = cam.unproject_position(red.global_position)
    button(start,true)
    move(start + Vector2(0,-65))
    button(start + Vector2(0,-115),false)
    expect(THROW,"fast release")
    check(velocity.y < -0.85 and absf(velocity.x) < 0.001, "last direction")
    await frames(25)
    start = cam.unproject_position(red.global_position)
    button(start,true)
    var hours := clock.get_global_rect().get_center()
    move(hours)
    button(hours,false)
    expect(THROW,"across clock")
    check(not paused and not pet.get_node("../Destination").visible, "no secondary action")
    await frames(25)

func cancel() -> void:
    for source in ["escape","right","pause","focus"]:
        start = cam.unproject_position(red.global_position)
        button(start,true)
        var p := cam.unproject_position(Vector3(2.5,0.43,-1.3) if source in ["escape","pause"] else Vector3(2.2,0.43,1.2))
        move(p)
        match source:
            "escape": key(KEY_ESCAPE)
            "right":
                button(p,true,MOUSE_BUTTON_RIGHT)
                button(p,false,MOUSE_BUTTON_RIGHT)
            "pause":
                key(KEY_SPACE)
                check(paused and red.transform.is_equal_approx(rest), "no frozen capture")
                key(KEY_SPACE)
            "focus":
                root.focus_exited.emit()
                root.focus_entered.emit()
        button(p,false)
        await frames(4)
        expect(CANCEL,source)
        check(not paused and red.transform.is_equal_approx(rest), "restore " + source)
        start = cam.unproject_position(red.global_position)
        click(start)
        expect(ROLL,"fresh after " + source)

func selection(main: Node) -> void:
    var apple := main.get_node("World/Meadow/Basket/Apple1") as Node3D
    var home := apple.global_position
    click(cam.unproject_position(home))
    button(start,true)
    check(apple.global_position.is_equal_approx(home), "release apple reservation")
    move(cam.unproject_position(pet.global_position + Vector3.UP))
    button(cam.unproject_position(pet.global_position + Vector3.UP),false)
    expect(THROW,"across pet")
    check(not pet.get_node("../Destination").visible and pet.position == Vector3.ZERO, "only ball reacted")
