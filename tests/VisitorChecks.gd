# Run against Main at 60 fixed frames per second after build and import.
extends SceneTree

const MAIN := preload("res://app/Main.tscn")
var failures := 0
var pet: Node3D
var cam: Camera3D
var router: Node

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 22/", label)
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

func click(point: Vector2) -> void:
    button(point, true)
    button(point, false)


var main: Node
var activity: Node
var cup: Node
var apple: Node3D
var head: Node3D

# The audio mixer runs on wall time even during accelerated simulation.
func finish_sound() -> void:
    var player := visitors.get_node("Chirp") as AudioStreamPlayer3D
    var until := Time.get_ticks_msec() + 1500
    while player.playing and Time.get_ticks_msec() < until:
        OS.delay_msec(12)
        await process_frame
    check(not player.playing, "chirp ends")

func fresh(start := Vector3.ZERO) -> void:
    if is_instance_valid(main):
        await finish_sound()
        main.queue_free()
        await frames(2)
    main = MAIN.instantiate()
    main.get_node('World/Target').position = start
    root.add_child(main)
    visitors = main.get_node('World/Meadow/Visitors')
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    cup = main.get_node("World/Meadow/Cup")
    apple = main.get_node("World/Meadow/Basket/Apple1")
    head = pet.find_child("Head",true,false)
    activity = pet.get_node_or_null("Activity")
    await frames(30)

var visitors: Node3D

func meet(kind: String) -> Node3D:
    visitors.Replay(kind)
    await frames(144)
    return visitors.get_node(kind)

func point(actor: Node3D) -> Vector2:
    var height: float = {"Ladybug": 0.16, "Bee": 0.04, "Bird": 0.53}[actor.name]
    return cam.unproject_position(actor.global_position + Vector3.UP * height)

func greet(actor: Node3D) -> void:
    var where := point(actor)
    button(where, true)
    check(router.CapturedId == actor.get_instance_id(), actor.name + " owns click")
    button(where, false)
    check(visitors.Responding, actor.name + " reacts")

func ladybug() -> void:
    await fresh()
    var bug := await meet("Ladybug")
    var start := bug.position
    await frames(81)
    check(bug.position.distance_to(start) > 0.05, "walk on grass")
    greet(bug)
    await frames(40)
    var cover = bug.find_child("LadybugShellL", true, false)
    check(activity.Current == "Observe" and cover.rotation.y > 0.6, "watch ladybug opening wings")
    check(visitors.get_node("../../MeadowAudio/wings").global_position.distance_to(start) < 0.5, "wing sound at ladybug departure")
    var midway := bug.position
    paused = true
    await frames(8)
    check(bug.position == midway, "pause in flight")
    paused = false
    await frames(101)
    check(bug.position.y > 0.4 and cover.rotation.y == 0, "fold wings on flower")
    var first := bug.position
    greet(bug)
    await frames(140)
    check(first.distance_to(bug.position) > 1, "another plant on repeated click")

func bee() -> void:
    await fresh()
    var guest := await meet("Bee")
    var start := guest.position
    var prev := guest.rotation.y
    greet(guest)
    var jump := 0.0
    var left := 0.0
    var right := 0.0
    for i in 136:
        await process_frame
        jump = maxf(jump, absf(guest.rotation.y - prev))
        prev = guest.rotation.y
        left = minf(left, guest.position.x - start.x)
        right = maxf(right, guest.position.x - start.x)
        if i == 42:
            check(activity.Current == "Observe", "free pet follows bee")
            var buzz := visitors.get_node("../../MeadowAudio/bee") as AudioStreamPlayer3D
            check(buzz.playing and buzz.global_position.distance_to(guest.global_position) < 0.14, "buzz follows bee")
    check(jump < 0.18, "bee banks smoothly")
    check(left < -0.75 and right > 0.75 and guest.position.distance_to(start) < 0.15, "bee loops back")
    await frames(150)
    check(guest.position.distance_to(start) > 0.6, "resumes visiting flowers")

func bird() -> void:
    await fresh()
    var guest := await meet("Bird")
    var perch := guest.position
    var chirp := visitors.get_node("Chirp") as AudioStreamPlayer3D
    check(perch.y > 1 and perch.y < 1.15 and not chirp.playing, "sits on fence")
    greet(guest)
    await frames(3)
    check(chirp.playing, "chirps on click")
    check(chirp.global_position.is_equal_approx(visitors.to_global(perch)), "chirp at the bird's perch")
    check(activity.Current == "Observe", "bird visible from centre")
    await frames(70)
    check(guest.position.y > perch.y + 1, "takes off")
    await frames(80)
    check(not guest.visible and activity.Current != "Observe", "expired flight")
    await frames(126)
    check(visitors.ActiveName == "Bird", "debug repeats chosen guest")
    await fresh(Vector3(-3.7, 0, -2.25))
    await meet("Bird")
    check(visitors.get_node("Chirp").playing, "nearby pet startles bird")

func meal(kind: String, drink: bool) -> void:
    await fresh()
    var guest := await meet(kind)
    var treat: Node3D = cup.get_node("Mug") if drink else apple
    click(cam.unproject_position(treat.global_position))
    click(cam.unproject_position(head.global_position))
    await frames(12)
    var where := point(guest)
    button(where, true)
    button(where, true, MOUSE_BUTTON_RIGHT)
    button(where, false)
    check(not visitors.Responding, "cancel visitor")
    greet(guest)
    await frames(63)
    check(activity.Current != "Observe", kind + " meal wins")
    check(cup.Level < 1 if drink else apple.get_node("Bite1").visible, kind + " portion completes")
    await frames(110)
    check(activity.Current != "Observe", "no delayed observation")

func priority() -> void:
    seed(1801)
    await fresh()
    var hints := main.get_node("World/Wish/View")
    # The world now offers the ball after 50 seconds of quiet play.
    main._process(51.0)
    await frames(3)
    visitors.Replay("Bird")
    for i in 290:
        if hints.Stage == "Demo" and hints.WishName == "Invite":
            break
        await process_frame
    check(hints.Stage == "Demo" and hints.WishName == "Invite", "invitation visible")
    greet(visitors.get_node("Bird"))
    await frames(3)
    check(hints.Stage == "None" and hints.Prompt == "", "dismiss ball demo")

    # The autonomous invitation has its own schedule, independent of the hint.
    seed(1801)
    await fresh()
    for i in 2000:
        if pet.get_node("BallPlay").Activity == "Wait":
            break
        await process_frame
    check(activity.Current == "Invite", "autonomous invitation")
    var bird_guest := await meet("Bird")
    greet(bird_guest)
    await frames(3)
    check(activity.Current == "Invite", "preserve invitation")
    for i in 600:
        if pet.get_node("BallPlay").Activity == "Around":
            break
        await process_frame
    check(activity.Current == "Solo", "autonomous ball game")
    await finish_sound()
    visitors.Replay("Bee")
    await frames(116)
    var guest := visitors.get_node("Bee")
    print("22/solo ", activity.Current, " ", pet.position, " ", guest.position)
    greet(guest)
    await frames(6)
    check(activity.Current == "Observe", "observation before solo play")

func close_view() -> void:
    await fresh()
    var guest := await meet("Bee")
    var body := guest.find_child("BeeBody", true, false) as MeshInstance3D
    cam.SetClose(true)
    await frames(60)
    visitors.set_physics_process(false)
    guest.global_position = head.global_position + cam.global_basis.z * 1.6
    await frames(2)
    check(body.transparency > 0.99, "no visitor over face")
    cam.SetClose(false)
    await frames(60)
    check(body.transparency == 0, "visitor visible again")

func rotation() -> void:
    await fresh()
    var seen := []
    for i in 5600:
        await process_frame
        var live := 0
        for kind in ["Ladybug", "Bee", "Bird"]:
            if visitors.get_node(kind).visible:
                live += 1
        if live > 1:
            check(false, "overlapping visitors")
            break
        if visitors.ActiveName != "" and not seen.has(visitors.ActiveName):
            seen.append(visitors.ActiveName)
        if seen.size() == 3:
            break
    print("22/natural ", seen)
    check(seen == ["Ladybug", "Bee", "Bird"], "spaced arrivals")

func child_pop() -> void:
    await fresh()
    var guest := await meet("Bee")
    var ball := main.get_node("World/Meadow/Ball/RedBall") as Node3D
    var centre := cam.unproject_position(ball.global_position)
    button(centre, true)
    OS.delay_msec(525)
    await frames(2)
    button(centre, false)
    var play := pet.get_node("BallPlay")
    for i in 180:
        if play.Activity == "Celebrate":
            break
        await process_frame
    check(play.Activity == "Celebrate", "cheer for child's pop")
    greet(guest)
    await frames(5)
    check(play.Activity == "Celebrate" and activity.Current == "Direct", "finish cheering for child")

func run() -> void:
    root.size = Vector2i(1280,800)
    await child_pop()
    await rotation()
    await ladybug()
    await bee()
    await bird()
    for kind in ["Ladybug", "Bee", "Bird"]:
        await meal(kind, false)
    await meal("Bee", true)
    await priority()
    await close_view()
    await finish_sound()
    main.queue_free()
    for i in 12:
        OS.delay_msec(12)
        await process_frame
    print("22/Visitors failures=", failures)
    quit(1 if failures else 0)
