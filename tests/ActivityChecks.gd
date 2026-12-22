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
        printerr("FAIL 18/", label)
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


var main: Node
var play: Node
var activity: Node
var cup: Node
var apple: Node3D
var ball: Node3D
var head: Node3D

func fresh() -> void:
    if is_instance_valid(main):
        main.queue_free()
        await frames(2)
    # Keep one packed scene alive across the nine independent instances.
    main = preload("res://app/Main.tscn").instantiate()
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    cup = main.get_node("World/Meadow/Cup")
    apple = main.get_node("World/Meadow/Basket/Apple1")
    ball = main.get_node("World/Meadow/Ball")
    head = pet.find_child("Head",true,false)
    play = pet.get_node("BallPlay")
    activity = pet.get_node_or_null("Activity")
    await frames(30)

func run() -> void:
    root.size = Vector2i(1280,800)
    seed(1801)
    await fresh()
    check(activity != null, "initiative in meadow")
    if activity:
        await quiet()
        await fresh()
        await early()
        await fresh()
        await late()
        await fresh()
        await drink()
        await fresh()
        await belly_serve()
        await fresh()
        await sip_serve()
        await fresh()
        await catch_invite()
        await fresh()
        await next_apple()
        await fresh()
        await close_and_cancel()
    print("18/Activity failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func quiet() -> void:
    var seen := []
    var fruit := apple.global_position
    var initial := pet.position
    var rolled := false
    var returned := false
    var foot := pet.find_child("Foot02L", true, false) as Node3D
    # Food becomes due after two ordinary minutes, independently of the solo cycle.
    for i in 11500:
        await frames(1)
        if activity.Current != "Idle" and not seen.has(activity.Current):
            seen.append(activity.Current)
        if activity.Current == "Belly" and foot.global_position.y > 0.45:
            rolled = true
        if rolled and foot.global_position.y < 0.15:
            returned = true
        if returned and seen.size() >= 9 and play.Hits >= 2:
            break
    print("18/quiet ", seen, " hits=", play.Hits)
    for act in ["Survey","Sniff","Rest","Belly","Invite","Solo","Explore","Apple","Water"]:
        check(seen.has(act), "free activity " + act)
    check(rolled and returned, "actual roll and recovery")
    check(play.Hits >= 2 and initial.distance_to(pet.position)>0.3,"spontaneous exchange and exploration")
    check(cup.Level == 1 and apple.global_position.is_equal_approx(fruit),"no automatic meal")

func wait_for(part: String) -> bool:
    for i in 1600:
        if play.Activity == part:
            return true
        await frames(1)
    return false

func early() -> void:
    check(await wait_for("Chase"),"approach for invitation")
    var point := cam.unproject_position(head.global_position + Vector3.UP*0.1)
    button(point, true)
    move(point + Vector2(26,0))
    var here := pet.position
    await frames(65)
    check(play.Activity=="Idle" and router.CapturedId==pet.get_instance_id(),"direct touch wins")
    check(here.distance_to(pet.position)<0.001 and play.Hits==0,"no delayed approach")
    button(point,false)

func late() -> void:
    check(await wait_for("Wait"),"invitation reaches ball")
    paused = true
    var where := ball.position
    await frames(230)
    check(play.Activity=="Wait" and ball.position==where,"wait freezes on pause")
    paused = false
    await frames(128)
    click(cam.unproject_position(apple.global_position))
    await frames(540)
    check(play.Activity=="Idle" and play.Hits==1 and activity.Current=="WatchItem","apple cancels solo")
    check(cup.Level==1,"no spontaneous sip")
    var meadow := main.get_node("World")
    main.remove_child(meadow)
    main.add_child(meadow)
    await frames(40)
    check(play.Hits==1 and activity.Current=="WatchItem","no stale request on re-entry")

func drink() -> void:
    var mug := cup.get_node("Mug") as Node3D
    click(cam.unproject_position(mug.global_position))
    click(cam.unproject_position(head.global_position))
    for i in 100:
        if cup.Level < 1:
            break
        await frames(1)
    var point := cam.unproject_position(head.global_position) + Vector2.UP * 30
    button(point,true)
    OS.delay_msec(535)
    await frames(28)
    check(pet.position.y > 0.15 and cup.Level==0.75,"finish one sip before lift")
    button(point,false)
    await frames(140)
    check(cup.Level==0.75 and play.Hits==0,"no unconfirmed second sip")

func belly_serve() -> void:
    var foot := pet.find_child("Foot02L", true, false) as Node3D
    for i in 4200:
        if activity.Current == "Belly" and foot.global_position.y > 0.53:
            break
        await frames(1)
    check(activity.Current == "Belly", "offer belly")
    var hits: int = play.Hits
    click(cam.unproject_position(ball.global_position))
    await frames(3)
    check(play.Activity != "Idle", "serve survives getting back on feet")
    check(await wait_for("Wait") and play.Hits == hits + 1, "reply to serve during belly offer")

func sip_serve() -> void:
    var mug := cup.get_node("Mug") as Node3D
    click(cam.unproject_position(mug.global_position))
    click(cam.unproject_position(head.global_position))
    for i in 100:
        if cup.Level < 1:
            break
        await frames(1)
    click(cam.unproject_position(ball.global_position))
    await frames(3)
    check(play.Activity != "Idle", "serve survives swallow")
    check(await wait_for("Wait") and play.Hits==1 and cup.Level==0.75, "one sip then one return")

func catch_invite() -> void:
    check(await wait_for("Wait"),"wait before catch")
    var point := cam.unproject_position(ball.global_position)
    button(point, true)
    await frames(15)
    check(ball.IsHeld and activity.Current == "Direct", "held ball supersedes invitation")
    button(point, false)

func next_apple() -> void:
    click(cam.unproject_position(apple.global_position))
    click(cam.unproject_position(head.global_position))
    await frames(420)
    check(not is_instance_valid(apple), "finished first apple")
    main._process(420.0)
    for i in 4700:
        if activity.Current == "Apple":
            return
        await frames(1)
    check(false, "notice a replacement apple")

func close_and_cancel() -> void:
    await frames(90)
    cam.SetClose(true)
    var start := pet.position
    await frames(1040)
    check(activity.Current == "Idle" and pet.position == start and play.Hits==0, "quiet in close view")
    cam.SetClose(false)
    await frames(75)
    var mug := cup.get_node("Mug") as Node3D
    click(cam.unproject_position(mug.global_position))
    click(cam.unproject_position(head.global_position))
    for i in 100:
        if cup.Level < 1:
            break
        await frames(1)
    click(cam.unproject_position(ball.global_position))
    await frames(2)
    click(cam.unproject_position(apple.global_position))
    await frames(200)
    check(activity.Current == "WatchItem" and play.Hits==0 and cup.Level==0.75, "new selection cancels pending serve")
