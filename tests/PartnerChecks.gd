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
        printerr("FAIL 17/", label)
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

var ball: CharacterBody3D
var red: Node3D
var home: Vector3
var main: Node

func run() -> void:
    root.size = Vector2i(1280,800)
    await fresh()
    var player := pet.find_child("AnimationPlayer",true,false) as AnimationPlayer
    for clip in ["BallNose","BallHead","BallPaws","BallPop","BallCheer","BallPeek","BallClimb"]:
        check(player.has_animation(clip),clip)
    play = pet.get_node_or_null("BallPlay")
    check(play != null,"ball partner")
    if play:
        await rally()
        await fresh()
        await catch_and_pause()
        await fresh()
        await returns()
        await fresh()
        await pursuit()
        await fresh()
        await reenter()
    print("17/Partner failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

var play: Node

func center() -> Vector2:
    return cam.unproject_position(red.global_position)

# At the midpoint of each smoothstep skin blend, the rear bone's weight
# increases by 1.5 / blend width per metre. A reversed tangent folds the skin.
const BACK := Vector3(0.81, 0, -0.58643)
const SIDE := Vector3(0.58643, 0, 0.81)
const CUTS := [-0.205, -0.038, 0.14, 0.322]
const MODEL_SCALE := 2.34
const WEIGHT_SLOPE := 1.5 / (0.158 * MODEL_SCALE)

func inner_tangent(a: Transform3D, b: Transform3D, cut: float) -> float:
    var joint := Vector3(0.093, 0.46, -0.138) + BACK * (cut * MODEL_SCALE)
    var along := (a.basis * BACK + b.basis * BACK) * 0.5
    var axis := along.normalized()
    var compression := (b * joint - a * joint).dot(axis)
    compression -= absf((b.basis * SIDE - a.basis * SIDE).dot(axis)) * 0.39
    return along.length() + compression * WEIGHT_SLOPE

func rally() -> void:
    var rig := pet.find_child("Skeleton3D", true, false) as Skeleton3D
    var bodies: Array[Node3D] = []
    var bind: Array[Transform3D] = []
    var paws: Array[Node3D] = []
    for i in range(1, 6):
        var id := "Body%02d" % i
        bodies.append(pet.find_child(id, true, false))
        bind.append(rig.get_bone_global_rest(rig.find_bone(id)).affine_inverse())
        if i != 3:
            for side in ["L", "R"]:
                paws.append(pet.find_child("Foot%02d%s" % [i, side], true, false))
    var tangent := 1.0
    var spacing := 1.0
    click(center())
    var clips := []
    var nose := pet.find_child("Nose",true,false) as Node3D
    var best := 10.0
    var after_pop := Vector3.ZERO
    var explored := false
    for i in 1550:
        await frames(1)
        var front := bodies[0].global_transform * bind[0]
        for j in CUTS.size():
            var rear := bodies[j+1].global_transform * bind[j+1]
            tangent = minf(tangent, inner_tangent(front, rear, CUTS[j]))
            front = rear
        for j in range(2, paws.size()):
            spacing = minf(spacing, paws[j-2].global_position.distance_to(paws[j].global_position))
        if play.Clip != "" and not clips.has(play.Clip):
            clips.append(play.Clip)
        if play.Activity == "Celebrate":
            after_pop = pet.position
        if play.Activity == "Explore" and after_pop.distance_to(pet.position)>0.40:
            explored = true
        if i < 160:
            best = minf(best, nose.global_position.distance_to(ball.position))
        if i == 159:
            check(play.Hits == 1,"one gentle return")
    print("17/turn min tangent=", tangent, " paw spacing=", spacing)
    check(tangent > 0, "inner skin stays ordered through the ball turn")
    check(spacing >= 0.24, "neighbouring paws stay apart through the ball turn")
    check(explored, "moves away when invitation is ignored")
    print("17/solo ",clips," nose=",best)
    check(clips.has("BallNose") and best < 0.53,"click meets nose")
    check(clips.has("BallCheer") and clips.has("BallPeek") and clips.has("BallClimb") and clips.has("BallPop"),"solo sequence")
    check(play.Hits == 2 and play.Activity == "Idle","returns to exploring")
    click(center())
    check(await until_phase("Wait",650) and play.Hits==3,"second rally from new pose")
    var apple := main.get_node("World/Meadow/Basket/Apple1") as Node3D
    click(cam.unproject_position(apple.global_position))
    await frames(240)
    check(play.Hits==3 and play.Activity=="Idle","selected fruit beats invitation")

func fresh() -> void:
    if is_instance_valid(main):
        main.queue_free()
        await frames(2)
    main = load("res://app/Main.tscn").instantiate()
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    ball = main.get_node("World/Meadow/Ball")
    red = ball.get_node("RedBall")
    await frames(30)
    home = ball.global_position
    play = pet.get_node_or_null("BallPlay")

func until_phase(phase: String, limit := 180) -> bool:
    for i in limit:
        if play.Activity == phase:
            return true
        await frames(1)
    return false

func catch_and_pause() -> void:
    click(center())
    check(await until_phase("WindUp"),"prepare nose")
    key(KEY_SPACE)
    await frames(15)
    check(paused and play.Hits == 0,"suspend wind-up")
    key(KEY_SPACE)
    var grip := center()
    button(grip,true)
    await frames(50)
    check(ball.IsHeld and play.Activity == "Watch" and play.Hits == 0,"catch cancels contact")
    move(grip+Vector2(100,-50))
    await frames(50)
    check(play.Hits == 0 and ball.IsHeld,"watch without taking ball")
    key(KEY_ESCAPE)
    button(grip,false)
    await frames(40)
    check(play.Hits == 0 and play.Activity == "Idle" and ball.velocity == Vector3.ZERO,"no delayed strike")

func toss() -> void:
    var start := center()
    button(start,true)
    var end := cam.unproject_position(Vector3(3.38,0.94,1.35))
    move(end+Vector2(185,0))
    OS.delay_msec(75)
    move(end+Vector2(185,0))
    OS.delay_msec(3)
    button(end,false)

func returns() -> void:
    var hits := 0
    for clip in ["BallHead","BallPaws"]:
        toss()
        check(await until_phase("WindUp"),"fast approach")
        check(play.Clip == clip,clip)
        await frames(30)
        hits+=1
        check(play.Hits == hits,"single contact " + clip)
        await frames(150)
    toss()
    check(await until_phase("WindUp"),"prepare interception")
    ball.position = Vector3(3.2,0.43,-1.7)
    ball.velocity = Vector3.ZERO
    await frames(26)
    check(play.Hits == hits,"no remote strike")
    check(await until_phase("WindUp",720),"catch up to stopped ball")
    check(play.Clip == "BallNose","slowed ball gets a gentle reply")

func pursuit() -> void:
    var p := center()
    button(p,true)
    OS.delay_msec(525)
    await frames(12)
    button(p,false)
    await frames(29)
    var eye := pet.find_child("SoftFaceL",true,false) as MeshInstance3D
    check(eye.get_blend_shape_value(eye.find_blend_shape_by_name("LookUp")) > 0.12,"eyes follow a high ball")
    check(ball.position.y > 1.8 and play.Activity == "Rally","follow pop")
    await frames(185)
    check(pet.position.length() < 0.01 and play.Hits == 0,"watch a vertical pop")
    button(center(),true)
    var end := cam.unproject_position(Vector3(0,0.94,-1.7))
    move(end-Vector2(45,0))
    OS.delay_msec(75)
    move(end-Vector2(45,0))
    OS.delay_msec(3)
    button(end,false)
    check(await until_phase("Chase",260),"chase a rolling ball")
    var start := pet.position
    for i in 200:
        await frames(1)
        if pet.position.distance_to(start)>0.08:
            break
    check(play.Activity=="Chase" and pet.position.distance_to(start)>0.05,"chase moves")
    var head := pet.find_child("Head",true,false) as Node3D
    p = cam.unproject_position(head.global_position+Vector3.UP*0.1)
    button(p,true)
    move(p+Vector2(24,0))
    await frames(12)
    start = pet.position
    await frames(60)
    check(router.CapturedId==pet.get_instance_id() and play.Activity == "Idle" and pet.position.distance_to(start)<0.001,"stroke stops chase")
    button(p,false)

func reenter() -> void:
    click(center())
    check(await until_phase("WindUp"),"prepare before removal")
    var meadow := main.get_node("World")
    main.remove_child(meadow)
    main.add_child(meadow)
    await frames(60)
    check(play.Activity == "Idle" and play.Hits == 0,"no stale shot on reentry")
