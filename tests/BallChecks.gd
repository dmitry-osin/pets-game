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
        printerr("FAIL 16/", label)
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
    main = load("res://app/Main.tscn").instantiate()
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    ball = main.get_node("World/Meadow/Ball")
    red = ball.get_node("RedBall")
    await frames(30)
    home = ball.global_position
    await outcomes()
    await flight()
    await obstacles()
    await held_edges()
    await far_edge()
    await route()
    await carry()
    print("16/Ball failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func center() -> Vector2:
    return cam.unproject_position(red.global_position)

func outcomes() -> void:
    click(center())
    await frames(25)
    check(ball.global_position.distance_to(home) > 0.6, "click rolls")
    await frames(190)
    var held := center()
    button(held,true)
    OS.delay_msec(535)
    await frames(12)
    button(held,false)
    await frames(20)
    check(ball.global_position.y > 1.15, "pop")
    await frames(200)
    var goal := Vector3(2.5,0.43,-1.3)
    var point := cam.unproject_position(goal)
    button(center(),true)
    move(point)
    OS.delay_msec(120)
    button(point,false)
    await frames(55)
    check(ball.global_position.distance_to(goal) < 0.035, "place at release")


func reset_ball(at: Vector3) -> void:
    ball.velocity = Vector3.ZERO
    ball.global_position = at
    await frames(15)

func flight() -> void:
    await reset_ball(home)
    var shadow := main.get_node("World/Meadow/BallShadow") as MeshInstance3D
    var shape := ball.get_node("Shape") as CollisionShape3D
    var mesh := red.get_node("StarBall") as MeshInstance3D
    var spin := mesh.quaternion
    var size := mesh.get_aabb().size
    check(size.is_equal_approx(Vector3.ONE * 0.86) and mesh.mesh.get_surface_count() == 1, "model scale/material")
    ball.Apply(2,Vector3.ZERO)
    await frames(17)
    var position := ball.position
    var velocity: Vector3 = ball.velocity
    check(velocity.y > 0 and red.scale.y > 1, "rising stretch")
    check(shadow.visible and shadow.position.y < 0.02 and shadow.transparency > 0.12, "air shadow")
    key(KEY_SPACE)
    await frames(20)
    check(paused and ball.position == position and ball.velocity == velocity, "pause mid-flight")
    key(KEY_SPACE)
    await frames(1)
    check(not paused and ball.position.y > position.y, "resume flight")
    var peaks: Array[float] = []
    var up := true
    var squashed := false
    for i in 200:
        await frames(1)
        if up and ball.velocity.y <= 0:
            peaks.append(ball.position.y)
        up = ball.velocity.y > 0
        squashed = squashed or red.scale.y < 0.94
    print("16/peaks ", peaks)
    check(peaks.size() >= 3 and peaks[0] > peaks[1] and peaks[1] > peaks[2], "decay")
    check(squashed and shape.shape is SphereShape3D and is_equal_approx(shape.shape.radius,0.43)
        and shape.global_basis.get_scale().is_equal_approx(Vector3.ONE), "squash keeps sphere")
    check(ball.velocity == Vector3.ZERO and absf(ball.position.y-0.43)<0.003, "rest")
    ball.Apply(4,Vector3(2,4,0))
    await frames(12)
    var grab := center()
    button(grab,true)
    await frames(3)
    check(not spin.is_equal_approx(mesh.quaternion), "spin")
    position = ball.position
    await frames(25)
    check(ball.IsHeld and position.y > 0.6 and ball.position == position and ball.velocity == Vector3.ZERO, "catch flight")
    var goal := Vector3(1.95,0.43,-1.45)
    var point := cam.unproject_position(goal)
    move(point)
    await frames(4)
    check(center().distance_to(point)<2, "caught ball follows")
    key(KEY_SPACE)
    button(point,false)
    check(paused and not ball.IsHeld, "interrupt held")
    key(KEY_SPACE)
    await frames(30)
    check(ball.position.distance_to(goal) < 0.04 and ball.velocity == Vector3.ZERO, "interrupt places once")

func obstacles() -> void:
    for trial in [
        ["corner",Vector3(3.0,0.43,1.3),Vector3(30,8,24)],
        ["wall",Vector3(3.1,0.43,0),Vector3(22,9,0)],
        ["basket",Vector3(-3.15,0.43,-0.2),Vector3(0,0,4)],
        ["cup",Vector3(-1.85,0.43,0.35),Vector3(0,0,4)],
        ["bush",Vector3(-2.55,0.43,0.25),Vector3(0,0,-4)],
        ["top",Vector3(-3.15,1.7,1.3),Vector3.DOWN],
        ["high",home,Vector3(0,99,0)]]:
        await reset_ball(trial[1])
        ball.Apply(4,trial[2])
        var bounded := true
        var rebound := false
        var peak := 0.0
        for i in 250:
            await frames(1)
            var p := ball.position
            peak = maxf(peak,p.y)
            bounded = bounded and absf(p.x) <= 4.071 and absf(p.z) <= 2.171 and p.y <= 2.851 and p.y >= 0.429
            rebound = rebound or (ball.velocity.dot(trial[2]) < -0.5 and ball.velocity.length() < trial[2].length())
        print("16/",trial[0]," end=",ball.position," peak=",peak," velocity=",ball.velocity)
        check(bounded, "bounds " + trial[0])
        if trial[0] not in ["top","high"]:
            check(rebound, "reflect " + trial[0])
        check(ball.velocity == Vector3.ZERO and absf(ball.position.y-0.43)<0.003,"settled " + trial[0])
        var point := center()
        button(point,true)
        check(ball.IsHeld, "reachable " + trial[0])
        key(KEY_ESCAPE)
        button(point,false)
        await frames(15)

func held_edges() -> void:
    await reset_ball(home)
    ball.Apply(2,Vector3.ZERO)
    await frames(28)
    var grab := center()
    button(grab,true)
    var before := ball.position
    move(grab+Vector2(14,0))
    await frames(3)
    check(ball.IsHeld and center().distance_to(grab+Vector2(14,0)) < 2, "short drag near apex")
    check(ball.position.distance_to(before) < 0.35,"short drag stays near caught height")
    key(KEY_ESCAPE)
    button(grab,false)
    await frames(20)
    var behind := cam.unproject_position(Vector3(-0.83,0.43,-0.89))
    button(center(),true)
    move(behind)
    OS.delay_msec(110)
    button(behind,false)
    await frames(60)
    var last := center()
    button(last,true)
    check(ball.IsHeld, "recover from behind leaf")
    if ball.IsHeld:
        key(KEY_ESCAPE)
    button(last,false)
    await frames(30)

func route() -> void:
    await reset_ball(home)
    var destination := Vector3(3,0,-1)
    click(cam.unproject_position(destination))
    var marker := main.get_node("World/Destination") as Node3D
    check(marker.visible,"travel started")
    button(center(),true)
    var point := cam.unproject_position(destination + Vector3.UP*0.43)
    move(point)
    OS.delay_msec(110)
    button(point,false)
    await frames(30)
    check(marker.visible and marker.position.distance_to(destination)>1.05, "walk accounts for new ball position")
    await frames(700)
    var head := pet.find_child("Head",true,false) as Node3D
    check(not marker.visible and ((head.global_position-ball.position)*Vector3(1,0,1)).length()>0.91,"destination clear")

func far_edge() -> void:
    await reset_ball(Vector3(1.533752,1.5,1.107942))
    ball.Apply(4,Vector3(7.269176,5.307725,6.916021))
    await frames(244)
    var point := center()
    button(point,true)
    check(ball.IsHeld, "long diagonal remains accessible")
    if ball.IsHeld:
        key(KEY_ESCAPE)
    button(point,false)
    await frames(20)

func carry() -> void:
    await reset_ball(home)
    var head := pet.find_child("Head",true,false) as Node3D
    var pickup := cam.unproject_position(head.global_position + Vector3.UP*0.1)
    button(pickup,true)
    OS.delay_msec(530)
    await frames(35)
    check(pet.position.y>1.0, "picked up pet")
    ball.Apply(4,Vector3(-3.2,0,0))
    await frames(135)
    var front := pet.find_child("Body01",true,false) as Node3D
    var target := (ball.position - (front.global_position-pet.position))*Vector3(1,0,1)
    var point := cam.unproject_position(target)
    move(point)
    await frames(40)
    button(point,false)
    await frames(90)
    check(((front.global_position-ball.position)*Vector3(1,0,1)).length()>1.0,"carry avoids moved ball")
