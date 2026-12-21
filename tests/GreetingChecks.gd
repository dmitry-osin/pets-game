# Run at --fixed-fps 60 after build and import.
extends SceneTree

var failures := 0
var meadow: Node
var greeting: Node
var camera: Camera3D
var model: Node3D
var voice: AudioStreamPlayer
var router: Node
var home: Transform3D
var wide: float
var focus: float
var finishes := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 26/", label)

func frames(count: int) -> void:
    for i in count:
        await process_frame

func button(point: Vector2, down: bool, index := MOUSE_BUTTON_LEFT) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = index
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func click(point: Vector2, index := MOUSE_BUTTON_LEFT) -> void:
    button(point, true, index)
    button(point, false, index)

func start() -> void:
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    meadow = current_scene.get_node("World")
    greeting = meadow.get_node("Greeting")
    camera = meadow.get_node("Camera")
    model = meadow.get_node("Target/Model")
    router = meadow.get_node("PointerRouter")
    voice = meadow.get_node("Target/Voice")
    home = camera.transform
    wide = camera.fov
    focus = camera.attributes.dof_blur_far_distance
    finishes = 0
    greeting.visibility_changed.connect(func(): finishes += 1)
    check(greeting.visible and not model.visible and not router.can_process(), "reveal locks gameplay")

func run() -> void:
    root.size = Vector2i(1280, 800)
    for frame in [1, 125, 150, 265, 398, 505]:
        await start()
        await frames(frame)
        check(greeting.visible and not router.can_process(), "input locked at %d" % frame)
        var point := camera.unproject_position(Vector3(1.2, 0, -0.5))
        if frame == 265:
            point = camera.unproject_position(meadow.get_node("Meadow/Ball").global_position)
        click(point)
        await playable()
        print("26/Skip frame ", frame)
    await start()
    await uninterrupted()
    await playable()
    print("26/Greeting failures=", failures)
    quit(1 if failures else 0)

func uninterrupted() -> void:
    var point := Vector2(420, 325)
    click(point, MOUSE_BUTTON_RIGHT)
    button(point, true)
    var motion := InputEventMouseMotion.new()
    motion.position = point + Vector2(80, 0)
    motion.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(motion, true)
    button(point, false)
    check(greeting.visible, "right button and drag are not clicks")
    button(point, true)
    click(point, MOUSE_BUTTON_RIGHT)
    button(point, false)
    check(greeting.visible, "cancel held skip")
    button(point, true)
    button(current_scene.get_node("Pause/Clock").get_global_rect().get_center(), false)
    check(not paused and greeting.visible, "drag onto pause stays in the scene")
    await frames(50)
    check(not meadow.get_node("MeadowAudio/brush").playing, "no contact before emergence")
    check(meadow.get_node("MeadowAudio/song").playing, "bird calls in opening")
    await frames(83)
    check(model.visible and meadow.get_node("Meadow/Foliage/Rustle").playing, "bush stirs")
    var player := model.get_node("AnimationPlayer") as AnimationPlayer
    check(player.current_animation == &"GreetingPeek", "peeking")
    button(point, true)
    root.focus_exited.emit()
    await frames(6)
    root.focus_entered.emit()
    button(point, false)
    check(not paused and greeting.visible, "focus cancels pending skip")
    await check_walk(player)
    check(player.current_animation == &"GreetingWave" and camera.fov < wide, "closer wave")
    check(voice.playing and voice.stream.resource_path.contains("hello_"), "voice at wave")
    var paw := model.find_child("Foot01L", true, false) as Node3D
    var head := model.find_child("Head", true, false) as Node3D
    var left := camera.unproject_position(paw.global_position).x
    check(paw.global_position.y > 0.84 and left < camera.unproject_position(head.global_position).x - 40, "raised paw beside cheek")
    click(current_scene.get_node("Pause/Clock").get_global_rect().get_center())
    var time: float = greeting.Elapsed
    var pose := paw.global_transform
    var shot := camera.transform
    # The former backdrop point now belongs to the circular restart arrow.
    click(Vector2(50, 325))
    var panel := current_scene.get_node("Pause/Panel")
    check(paused and not panel.get_node("Confirm").visible, "backdrop cannot skip or open a dialog")
    click(panel.get_node("Restart").get_global_rect().get_center())
    check(panel.get_node("Confirm").visible, "restart during greeting requires consent")
    click(panel.get_node("Confirm/Cancel").get_global_rect().get_center())
    await frames(36)
    check(paused and voice.stream_paused and greeting.Elapsed == time, "menu pauses time and greeting")
    check(paw.global_transform.is_equal_approx(pose) and camera.transform == shot, "pose and camera frozen")
    click(current_scene.get_node("Pause/Panel/Resume").get_global_rect().get_center())
    check(not paused and greeting.visible, "resume is not skip")
    await frames(136)
    check(greeting.visible and greeting.Elapsed > 8.7, "return before the ninth second")
    await frames(14)

func check_walk(player: AnimationPlayer) -> void:
    var front := model.find_child("Body01", true, false) as Node3D
    var back := model.find_child("Body02", true, false) as Node3D
    var tail := model.find_child("Body05", true, false) as Node3D
    var foot := model.find_child("Foot01L", true, false) as Node3D
    var crown := meadow.get_node("Meadow/PlayArea/Obstacles/Bush/Crown") as MeshInstance3D
    var bounds := crown.global_transform * crown.get_aabb()
    check(bounds.end.y > 1.48, "cover above the crouching pet")
    check(foot.global_position.y >= 0.0, "starts on the grass")
    await frames(100)
    var start := front.global_position
    await frames(36)
    var straight := front.global_position
    check(straight.x - start.x > 0.45 and absf(straight.z - start.z) < 0.25, "straight exit")
    check(player.current_animation == &"GreetingCrawl", "crawl")
    var min_alignment := 1.0
    var farthest := straight.x
    var last := straight
    for i in 12:
        await frames(6)
        var now := front.global_position
        var movement := (now - last) * Vector3(1, 0, 1)
        var facing := (now - back.global_position) * Vector3(1, 0, 1)
        if movement.length() > 0.07:
            min_alignment = minf(min_alignment, movement.normalized().dot(facing.normalized()))
        farthest = maxf(farthest, now.x)
        last = now
    check(min_alignment > 0.70, "forward along the arc, minimum cosine %.3f" % min_alignment)
    check(farthest > 0.1 and front.global_position.z > straight.z + 1.0, "turn toward viewer")
    check(tail.global_position.z < front.global_position.z, "tail follows the turn")
    await frames(53)

func playable() -> void:
    check(not greeting.visible and greeting.Elapsed == 9 and router.can_process(), "playable immediately")
    check(model.visible and model.transform.is_equal_approx(Transform3D.IDENTITY), "restored pet")
    check(meadow.get_node("Target/Motion").active and not model.get_node("AnimationPlayer").is_playing(), "animation control")
    check(camera.transform == home and is_equal_approx(camera.fov, wide), "camera restored")
    check(is_equal_approx(camera.attributes.dof_blur_far_distance, focus), "lens restored")
    check(not voice.playing and not meadow.get_node("Meadow/Foliage/Rustle").playing, "greeting stopped")
    var crown := meadow.get_node("Meadow/PlayArea/Obstacles/Bush/Crown") as MeshInstance3D
    check(is_zero_approx(crown.get_instance_shader_parameter("shake")), "bush settled after skip")
    check(meadow.get_node("Meadow/Cup").Level == 1, "full cup")
    var basket := meadow.get_node("Meadow/Basket")
    for slot in 3:
        var apple := basket.get_node("Apple%d" % (slot + 1))
        var seat := basket.get_node("Willow/Seat%d" % slot)
        check(apple.global_position.is_equal_approx(seat.global_position) and apple.get_node("Whole").visible, "whole apple in basket")
    await frames(96)
    check(finishes == 1 and camera.transform == home and not voice.playing, "one finish, no late movement or voice")
    check(router.CapturedId == 0 and not meadow.get_node("Destination").visible, "no click through")
    check(meadow.get_node("Meadow/Ball").position.is_equal_approx(Vector3(2.2, 0.43, 1.2)), "stationary ball")
    var point := camera.unproject_position(model.find_child("Head", true, false).global_position)
    button(point, true)
    check(router.CapturedId == meadow.get_node("Target").get_instance_id(), "pet reachable")
    button(point, false)
    click(camera.unproject_position(Vector3(1.2, 0, -0.5)))
    check(meadow.get_node("Destination").visible, "new click moves pet")
