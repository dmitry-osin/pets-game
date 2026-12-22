# Run with Godot .NET --headless --fixed-fps 60 --path game --script <absolute path>.
extends SceneTree

var failures := 0
var arrivals := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 02-08/", label)

func frames(n: int) -> void:
    for i in n: await process_frame

func button(at: Vector2, down: bool) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = MOUSE_BUTTON_LEFT
    event.position = at
    event.pressed = down
    root.push_input(event, true)

func click(at: Vector2) -> void:
    button(at, true)
    button(at, false)

func move(at: Vector2, held := false) -> void:
    var event := InputEventMouseMotion.new()
    event.position = at
    if held: event.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(event, true)

func pause_key() -> void:
    for down in [true, false]:
        var key := InputEventKey.new()
        key.keycode = KEY_SPACE
        key.pressed = down
        root.push_input(key, true)

func run() -> void:
    root.size = Vector2i(1280,800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    var stage := main.get_node_or_null("World")
    check(stage != null and stage.has_method("Activate"), "no location switch")
    if stage and stage.has_method("Activate"):
        await exercise(main, stage)
    print("02-08/Location failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func make_room() -> Node3D:
    var room := Node3D.new()
    room.set_script(load("res://world/LocationView.cs"))
    room.name = "Room"
    var area := NavigationRegion3D.new()
    area.name = "PlayArea"
    area.set_script(load("res://meadow/PlayArea.cs"))
    room.add_child(area)
    var floor_body := StaticBody3D.new()
    floor_body.name = "Floor"
    area.add_child(floor_body)
    var surface := CollisionShape3D.new()
    surface.name = "Surface"
    var box := BoxShape3D.new()
    box.size = Vector3(7,0.3,4)
    surface.shape = box
    surface.position.y = -0.15
    floor_body.add_child(surface)
    return room

func exercise(main: Node, stage: Node) -> void:
    var meadow := stage.get_node("Meadow")
    var room := make_room()
    var area := room.get_node("PlayArea")
    var pet := stage.get_node("Target") as Node3D
    var camera := stage.get_node("Camera") as Camera3D
    var pointer := stage.get_node("PointerRouter")
    var travel := pet.get_node("Travel")
    travel.Arrived.connect(func(): arrivals += 1)
    var ball := meadow.get_node("Ball") as Node3D
    var play := pet.get_node("BallPlay")
    var lens := stage.get_node("Loupe/Button") as BaseButton
    var hand := main.get_node("Hand")
    await frames(10)
    var session: int = stage.Session
    check(session > 0, "session attached")
    await interrupt_actions(stage, room, meadow, camera, pet)
    for cycle in 2:
        var transition: int = stage.Transition
        click(camera.unproject_position(ball.global_position))
        await frames(2)
        check(play.Activity != "Idle", "ball interaction")
        stage.Activate(room)
        await frames(4)
        check(stage.Session == session and stage.Transition == transition+1, "transition identity")
        check(!meadow.is_inside_tree() and room.is_inside_tree(), "inactive place detached")
        check(pointer.CapturedId == 0 and play.Activity == "Idle", "no stale capture or shot")
        check(!stage.get_node("MeadowAudio/wind").playing, "outdoor ambience stopped")
        check(root.get_camera_3d() == camera and main.get_node("Hand") == hand, "shared camera and cursor")
        var before := arrivals
        var at := camera.unproject_position(Vector3(2.4 if cycle == 0 else -2.4, 0, -1.15))
        button(at, true)
        check(pointer.CapturedId == area.get_instance_id(), "current floor owns press")
        button(at, false)
        check(stage.get_node("Destination").visible, "new floor receives click")
        check(stage.get_node("MeadowAudio/spark").playing, "room destination audio")
        for i in 700:
            await process_frame
            if arrivals > before: break
        check(arrivals == before+1, "one arrival")
        await frames(80)
        await handle_pet(stage, meadow, camera, pet, pointer, cycle == 0)
        check(!lens.disabled, "loupe available")
        click(lens.get_global_rect().get_center())
        await frames(65)
        check(lens.get_node("Minus").visible, "room close-up")
        var position := pet.position
        click(camera.unproject_position(Vector3.ZERO))
        await frames(10)
        check(pet.position == position and !stage.get_node("Destination").visible, "no close-up route")
        stage.Activate(meadow)
        await frames(6)
        check(!room.is_inside_tree() and meadow.is_inside_tree(), "back on meadow")
        check(stage.get_node("Target")==pet and stage.get_node("PointerRouter")==pointer, "one pet and router")
        check(stage.Session==session and stage.Transition==transition+2, "same session")
        check(stage.get_node("MeadowAudio/wind").playing, "meadow ambience resumed")
        check(ball.velocity.is_zero_approx(), "no roll resumed")
        check(meadow.get_node("Visitors").can_process(), "visitors active again")
        check(!lens.get_node("Minus").visible, "lens reset")
    var apple := meadow.get_node("Basket/Apple2")
    click(camera.unproject_position(apple.global_position))
    click(camera.unproject_position(pet.find_child("Head",true,false).global_position))
    await frames(80)
    check(apple.get_node("Bite1").visible, "one bite on return")
    stage.Activate(room)
    var activity := pet.get_node("Activity")
    var hints := stage.get_node("Wish/View")
    var visitors := meadow.get_node("Visitors/Bee") as Node3D
    var previous := visitors.position
    for i in 3000:
        await process_frame
        if hints.Prompt in ["Water", "Food", "Tap"]:
            check(false, "unavailable prompt " + hints.Prompt)
            break
        if activity.Current in ["Invite", "Solo", "Observe", "Apple", "Water"]:
            check(false, "unavailable activity " + activity.Current)
            break
    check(visitors.position == previous, "inactive visitors frozen")
    stage.Activate(meadow)
    await frames(4)
    check(apple.get_node("Bite1").visible, "meal stays interrupted")
    for i in 300:
        if hints.Prompt == "Water": break
        await process_frame
    check(hints.Prompt == "Water" and hints.get_node("Cloud").visible, "deferred water on return")

func interrupt_actions(stage: Node, room: Node, meadow: Node, camera: Camera3D, pet: Node3D) -> void:
    var iris := pet.find_child("SoftFaceL", true, false) as MeshInstance3D
    var nose := pet.find_child("Nose", true, false) as Node3D
    var apple := meadow.get_node("Basket/Apple1") as Node3D
    click(camera.unproject_position(apple.global_position))
    await frames(12)
    stage.Activate(room)
    await frames(25)
    for side in [-1, 1]:
        move(camera.unproject_position(nose.global_position) + Vector2(110 * side, 0))
        await frames(30)
        var shape := "LookRight" if side > 0 else "LookLeft"
        check(iris.get_blend_shape_value(iris.find_blend_shape_by_name(shape)) > 0.1, "released gaze " + shape)
    stage.Activate(meadow)
    await frames(10)
    var paw := pet.find_child("PawL",true,false).get_parent() as Node3D
    var other := pet.find_child("PawR",true,false).get_parent() as Node3D
    click(camera.unproject_position(meadow.get_node("Cup/Mug").global_position))
    click(camera.unproject_position(pet.find_child("Head",true,false).global_position))
    await frames(53)
    check(!paw.position.is_zero_approx(), "holding mug")
    stage.Activate(room)
    await frames(3)
    check(paw.position.is_zero_approx() and other.position.is_zero_approx(), "paws released immediately")
    stage.Activate(meadow)
    await frames(10)
    var ball := meadow.get_node("Ball") as CharacterBody3D
    var learned: int = stage.get_node("Wish/View").LearnedCount
    click(camera.unproject_position(ball.global_position))
    stage.Activate(room)
    await frames(4)
    stage.Activate(meadow)
    await frames(5)
    check(ball.velocity.is_zero_approx(), "queued roll discarded")
    check(stage.get_node("Wish/View").LearnedCount == learned, "no stale learning")
    pet.get_node("Travel").GoTo(Vector3(-3.9,0,1.9))
    await frames(600)
    var previous := pet.position
    stage.Activate(room)
    check(previous.distance_to(pet.position) > 0.3, "pet relocated to smaller surface")
    var foot := pet.find_child("Foot02L",true,false) as Node3D
    var body := pet.find_child("Body02",true,false) as Node3D
    for i in 3:
        await process_frame
        check(foot.global_position.distance_to(body.global_position) < 0.65, "no stretched step")
    stage.Activate(meadow)
    await frames(30)

func handle_pet(stage: Node, meadow: Node, camera: Camera3D, pet: Node3D, pointer: Node, pause: bool) -> void:
    var head := pet.find_child("Head",true,false) as Node3D
    var point := camera.unproject_position(head.global_position)
    button(point, true)
    move(point + Vector2(26,0), true)
    await frames(12)
    check(pointer.CapturedId == pet.get_instance_id() and pointer.CurrentIntent == 4, "stroke on new surface")
    button(point + Vector2(26,0), false)
    await frames(25)
    point = camera.unproject_position(head.global_position)
    button(point, true)
    OS.delay_msec(530)
    await frames(35)
    check(pet.position.y > 0.4 and stage.get_node("LandingShadow").visible, "lift and shadow")
    var goal := camera.unproject_position(Vector3(0,0,2.4))
    move(goal, true)
    await frames(30)
    if pause:
        pause_key()
        stage.Activate(meadow)
        check(paused and !meadow.is_inside_tree() and pointer.CapturedId == 0, "pause blocks switch and cancels")
        pause_key()
    button(goal, false)
    await frames(125)
    check(pet.position.y == 0 and !stage.get_node("LandingShadow").visible, "landed")
    check(absf(head.global_position.z) < 1.6, "landing inside smaller room")
