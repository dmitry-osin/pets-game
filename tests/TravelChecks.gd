# Build and import first. Run with --fixed-fps 60 or 120 and --quit-after 19200.
extends SceneTree

var failures := 0
var arrivals := 0
var pet: Node3D
var camera: Camera3D
var marker: Node3D
var travel: Node
var area: Node3D
var ball: Node3D

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 08/", label)

func click(point: Vector3) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        event.position = camera.unproject_position(point)
        root.push_input(event, true)

func run() -> void:
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
    root.size = Vector2i(1280, 800)
    var meadow := main.get_node("World")
    pet = meadow.get_node("Target")
    camera = meadow.get_node("Camera")
    area = meadow.get_node("Meadow/PlayArea")
    ball = meadow.get_node("Meadow/Ball")
    travel = pet.get_node_or_null("Travel")
    marker = meadow.get_node_or_null("Destination")
    for i in 5: await physics_frame
    var before := pet.global_position
    click(Vector3(-4.15, 0, -1.7))
    check(before == pet.global_position, "click cannot teleport")
    check(travel != null and travel.has_method("GoTo") and travel.has_signal("Arrived"), "travel API")
    check(marker != null and marker.visible, "active destination")
    if failures == 0:
        travel.Arrived.connect(func(): arrivals += 1)
        await exercise()
    print("08/Travel failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

const FLAT := Vector3(1, 0, 1)
var bodies: Array[Node3D] = []
var feet: Array[Node3D] = []
var contact := {}
var last := {}
var props: Array[Node3D] = []
var min_clear := INF
var worst_slip := 0.0
var worst_step := 0.0
var contacts := 0
var lifted := 0
var frame_margin := INF
var hits := 0
var shortest := INF
var bent := 0.0
var head: Node3D
var nose: Node3D
var max_yaw := 0.0
var max_yaw_step := 0.0
var last_yaw := 0.0
var last_look := Vector3.ZERO
var max_head_step := 0.0
var last_turn := 0.0
var max_turn_change := 0.0
var min_face_lead := INF
var iris: MeshInstance3D

func exercise() -> void:
    for i in range(1, 6):
        bodies.append(pet.find_child("Body0" + str(i), true, false))
    head = pet.find_child("Head", true, false)
    nose = pet.find_child("Nose", true, false)
    iris = pet.find_child("SoftFaceL", true, false)
    last_yaw = neck_yaw()
    process_frame.connect(sample_render)
    for foot in pet.find_children("Foot*", "MeshInstance3D", true, false):
        feet.append(foot)
        contact[foot] = foot.global_position.y
    props.assign(area.get_node("Obstacles").get_children())
    props.append(ball)
    check(marker.global_position.distance_to(Vector3(-4.15, 0, -1.7)) < 0.01, "beyond bush")
    await finish()
    check(arrivals == 1, "arrival emitted once")
    check(bent > 0.2, "tail follows the curve")
    await check_survey()
    check(not travel.is_physics_processing(), "inspection ends")
    travel.GoTo(Vector3(1.3, 0, -1))
    await frames(120)
    check(bodies[0].global_position.x > bodies[1].global_position.x, "head leads out of U-turn")
    await finish()
    travel.GoTo(Vector3(-4.15, 0, -1.7))
    await finish()
    travel.GoTo(Vector3(3.2, 0, -1.2))
    await frames(42)
    var paused_at := pet.global_transform
    var frozen := bodies[0].global_transform
    paused = true
    for i in 12: await physics_frame
    check(pet.global_transform == paused_at and bodies[0].global_transform == frozen, "pause holds pose")
    paused = false
    var old := marker.position
    click(Vector3(1.6, 0, 1.95))
    check(marker.visible and marker.position.distance_to(old) > 2.0, "redirect during turn")
    check(pet.get_node("..").find_children("Destination*", "", false, false).size() == 1, "one marker")
    await finish()
    check(arrivals == 4, "superseded route cannot arrive")
    travel.GoTo(Vector3(3.5, 0, -1))
    await frames(50)
    travel.Stop()
    var stopped := pet.position
    await frames(125)
    check(pet.position == stopped and arrivals == 4 and not marker.visible, "cancel")
    travel.GoTo(Vector3(NAN, 0, 0))
    check(not marker.visible, "invalid target")
    root.size = Vector2i(1280, 720)
    travel.GoTo(Vector3(4.49, 0, 2.59))
    check(marker.position.distance_to(Vector3(4.2, 0, 2.3)) < 0.001, "safe edge")
    await finish()
    root.size = Vector2i(1024, 768)
    travel.GoTo(Vector3(-4.2, 0, 2.3))
    check(marker.visible and marker.position.distance_to(Vector3(-4.2, 0, 2.3)) > 0.1, "isolated pocket")
    await finish()
    travel.GoTo(Vector3(-2.55, 0, -0.85))
    check(marker.position.distance_to(Vector3(-2.55, 0, -0.85)) >= 1.4099, "unavailable bush centre")
    await finish()
    check(arrivals == 7, "all replacements reached")
    for goal in [Vector3(0.19, 0, -0.675), Vector3(-3.667, 0, 0.423), Vector3(1.652, 0, 0.794)]:
        travel.GoTo(goal)
        await finish()
        await frames(12)
    check(shortest > 0.20, "tail does not bunch up in the corner")
    # Reverse on the centre line, then look around with the camera behind the neck.
    for goal in [Vector3(0, 0, 2.2), Vector3(0, 0, -2.2)]:
        travel.GoTo(goal)
        await finish()
        if goal.z > 0:
            await check_survey_interruption()
        else:
            await frames(100)
        check(not travel.is_physics_processing(), "inspection ends on either side")
        await check_hover()
    process_frame.disconnect(sample_render)
    print("08/neck yaw=", rad_to_deg(max_yaw), " step=", rad_to_deg(max_yaw_step), " head step=", rad_to_deg(max_head_step))
    check(max_yaw < deg_to_rad(75), "nose stays between the shoulders")
    check(max_yaw_step < deg_to_rad(9), "no neck snap or wrap at a reversal")
    print("08/face lead=", min_face_lead)
    check(min_face_lead > .05, "cheeks stay in front of the chest when looking sideways")
    print("08/turn change=", rad_to_deg(max_turn_change))
    check(max_head_step < deg_to_rad(3.2), "continuous head direction in world space")
    check(max_turn_change < deg_to_rad(1), "no abrupt changes of angular speed")
    var meadow := pet.get_parent()
    var main := meadow.get_parent()
    # A route near the fence can start a chirp just before shutdown.
    var chirp := meadow.get_node("Meadow/Visitors/Chirp") as AudioStreamPlayer3D
    var deadline := Time.get_ticks_msec() + 1500
    while chirp.playing and Time.get_ticks_msec() < deadline:
        OS.delay_msec(12)
        await process_frame
    check(not chirp.playing, "bird chirp ends")
    main.remove_child(meadow)
    main.add_child(meadow)
    click(Vector3(3.2, 0, -1.0))
    check(marker.visible, "ground click after scene re-entry")
    travel.Stop()
    print("08/shortest=", shortest)
    print("08/clearance=", min_clear, " slip=", worst_slip, " step=", worst_step, " frame margin=",frame_margin, " hits missed=", hits)
    check(min_clear > -0.001, "segment clearance")
    check(worst_step < 0.085, "continuous turns")
    check(frame_margin > 0, "head and tail framed")
    check(contacts > 1000 and lifted > 1000 and worst_slip < 0.001, "planted feet stay put")
    check(hits == 0, "visible segments own presses")

func frames(count: int) -> void:
    for i in count:
        await physics_frame
        sample()

func finish() -> void:
    var goal := marker.global_position
    for i in 1350:
        await frames(1)
        if i % 45 == 0:
            check_tail_pick()
        if not marker.visible:
            break
    check(not marker.visible, "route completed")
    check((bodies[0].global_position * FLAT).distance_to(goal) < 0.10, "front reaches target")

func check_tail_pick() -> void:
    var event := InputEventMouseButton.new()
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = true
    var tip := bodies[3].global_position.direction_to(bodies[4].global_position)
    event.position = camera.unproject_position(bodies[4].global_position + tip * 0.22)
    root.push_input(event, true)
    var router := pet.get_node("../PointerRouter")
    if router.CapturedId != pet.get_instance_id():
        hits += 1
    var cancel := InputEventMouseButton.new()
    cancel.button_index = MOUSE_BUTTON_RIGHT
    cancel.pressed = true
    root.push_input(cancel, true)
    event.pressed = false
    root.push_input(event, true)

func horizontal_look() -> float:
    return iris.get_blend_shape_value(iris.find_blend_shape_by_name("LookRight")) \
        - iris.get_blend_shape_value(iris.find_blend_shape_by_name("LookLeft"))

func check_survey() -> void:
    var low := 0.0
    var high := 0.0
    for i in 100:
        await frames(1)
        low = minf(low, horizontal_look())
        high = maxf(high, horizontal_look())
    print("08/survey range=", low, " to ", high)
    check(low < -0.10 and high > 0.10, "survey still looks both ways")
    check(maxf(-low, high) < 0.55, "gentle survey without darting to extremes")

func check_survey_interruption() -> void:
    var motion := InputEventMouseMotion.new()
    motion.position = camera.unproject_position(nose.global_position) + Vector2(90, 0)
    root.push_input(motion, true)
    var peak := 0.0
    for i in 30:
        await frames(1)
        peak = maxf(peak, horizontal_look())
    check(peak > 0.35, "a hover takes priority over the automatic survey")
    pet.get_node("Gaze").notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
    await frames(70)

func check_hover() -> void:
    for side in [-1, 1]:
        var start := camera.unproject_position(nose.global_position)
        var before := start.x - camera.unproject_position(head.global_position).x
        var motion := InputEventMouseMotion.new()
        motion.position = start + Vector2(90 * side, 0)
        root.push_input(motion, true)
        await frames(42)
        var after := camera.unproject_position(nose.global_position).x - camera.unproject_position(head.global_position).x
        check((after - before) * side > 3, "turn toward pointer on screen " + str(side))
        pet.get_node("Gaze").notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
        await frames(55)

# Measure the visible head after the turn, gaze and skeleton modifiers have run.
func neck_yaw() -> float:
    var axis := (bodies[0].global_position - bodies[1].global_position) * FLAT
    var look := (nose.global_position - head.global_position) * FLAT
    return axis.signed_angle_to(look, Vector3.UP)

# Physics-only sampling misses alternating holds and jumps on fast displays.
# Compare the angular speed in degrees per 60 Hz interval at both render rates.
func sample_render() -> void:
    if paused:
        return
    var look := (nose.global_position - head.global_position) * FLAT
    var neck := head.global_position - bodies[0].global_position
    min_face_lead = minf(min_face_lead, neck.dot(look.normalized()))
    if not last_look.is_zero_approx():
        var turn := last_look.signed_angle_to(look, Vector3.UP) / (60.0 * head.get_process_delta_time())
        max_head_step = maxf(max_head_step, absf(turn))
        max_turn_change = maxf(max_turn_change, absf(turn - last_turn))
        last_turn = turn
    last_look = look

func sample() -> void:
    var yaw := neck_yaw()
    max_yaw = maxf(max_yaw, absf(yaw))
    max_yaw_step = maxf(max_yaw_step, absf(yaw - last_yaw))
    last_yaw = yaw
    var size := root.get_visible_rect().size
    var front := bodies[0].global_position * FLAT
    var tail := bodies[4].global_position * FLAT
    var middle := bodies[2].global_position * FLAT
    bent = maxf(bent, middle.distance_to(Geometry3D.get_closest_point_to_segment(middle, front, tail)))
    for i in bodies.size():
        var pos := bodies[i].global_position
        if i > 0:
            shortest = minf(shortest, ((pos - bodies[i - 1].global_position) * FLAT).length())
        if last.has(i):
            worst_step = maxf(worst_step, pos.distance_to(last[i]))
        last[i] = pos
        var pixel := camera.unproject_position(pos)
        frame_margin = minf(frame_margin, minf(minf(pixel.x, pixel.y), minf(size.x - pixel.x, size.y - pixel.y)))
        for prop in props:
            var r: float = 0.43 if prop == ball else prop.shape.radius
            var gap := ((pos - prop.global_position) * FLAT).length() - r
            min_clear = minf(min_clear, gap - [0.42, 0.39, 0.41, 0.38, 0.33][i])
    for foot in feet:
        var point := foot.global_position
        if last.has(foot) and point.y <= contact[foot] + 0.0001 and last[foot].y <= contact[foot] + 0.0001:
            contacts += 1
            worst_slip = maxf(worst_slip, point.distance_to(last[foot]))
        elif point.y > contact[foot] + 0.015:
            lifted += 1
        last[foot] = point
