# T27 uses wall time for the writer, even with a fixed simulation step.
extends "../SpringChecks.gd"

var pet: Node3D
var ball: CharacterBody3D
var router: Node
var loupe: BaseButton
var saves: Node

func exercise(previous: Dictionary) -> void:
    suite = "49/Saving"
    pet = world.get_node("Target")
    ball = world.get_node("Meadow/Ball")
    router = world.get_node("PointerRouter")
    loupe = world.get_node("Loupe/Button")
    saves = current_scene.get_node("Saves")
    if !previous.is_empty():
        await resumed(previous)
        return
    # At fixed FPS the simulation may reach the meadow before the first
    # asynchronous publication is visible on disk.
    for i in 250:
        if !saves.Writing and read_save().get("Mode",-1)==1: break
        OS.delay_msec(8)
        await process_frame
    check(read_save().get("Mode",-1)==1, "initial meadow committed")
    if failures: return
    move(Vector2(155,700))
    await frames(10)
    if folder.contains("saveclock49-"):
        await schedule()
        return
    if folder.contains("loupe49-"):
        click(loupe.get_global_rect().get_center())
        await frames(80)
        check(loupe.get_node("Minus").visible, "close view before pause")
    elif folder.contains("holdpet49-"):
        var at := point(head)
        button(at,true)
        OS.delay_msec(535)
        await frames(26)
        move(camera.unproject_position(Vector3(2,0,-1)),true)
        await frames(50)
        check(router.CapturedId==pet.get_instance_id() and pet.position.y>1, "held pet")
    elif folder.contains("stroke49-"):
        var at := point(head)+Vector2.UP*8
        button(at,true)
        move(at+Vector2.RIGHT*20,true)
        await frames(60)
        check(router.CapturedId==pet.get_instance_id() and router.CurrentIntent==4, "stroke in progress")
        var face := pet.find_child("SoftFaceR",true,false) as MeshInstance3D
        check(face.get_blend_shape_value(face.find_blend_shape_by_name("Smile"))>.5, "smiling before pause")
    elif folder.contains("ballhand49-"):
        await hold_ball()
    else:
        var start := point(ball.get_node("RedBall"))
        button(start,true)
        move(start+Vector2(0,-65),true)
        button(start+Vector2(0,-115),false)
        await frames(9)
        check(!ball.IsHeld and ball.velocity.length()>.1, "moving ball")
    var landing := Vector2(ball.position.x,ball.position.z)
    if ball.IsHeld:
        # The hand follows a higher plane than the drop point on the pointer ray.
        var screen := camera.unproject_position(Vector3(2.5,.43,-1.3))
        var drop: Vector3 = Plane(Vector3.UP,ball.get_node("Shape").shape.radius).intersects_ray(
            camera.project_ray_origin(screen),camera.project_ray_normal(screen))
        landing = Vector2(drop.x,drop.z)
    var data := await pause_save()
    if data.is_empty(): return
    check(router.CapturedId==0 and !ball.IsHeld, "capture released")
    check(data.Mode==(2 if folder.contains("loupe49-") else 1), "saved view")
    if folder.contains("ball"):
        var recorded := Vector2(data.Ball.X,data.Ball.Z)
        print("T27 landing=",landing," recorded=",recorded)
        check(recorded.distance_to(landing)<.05, "current ball landing")
    if folder.contains("holdpet49-"):
        check(data.Position.X>1.0, "nearest ground after carrying")

func resumed(data: Dictionary) -> void:
    check(route.Current==5 and !paused and router.CapturedId==0, "meadow without capture")
    check(loupe.get_node("Minus").visible==folder.contains("loupe49-"), "same magnification")
    check(pet.position.y<.05, "grounded")
    var saved_pet := Vector2(data.Position.X,data.Position.Z)
    check(Vector2(pet.position.x,pet.position.z).distance_to(saved_pet)<.05, "pet at saved position")
    var saved_ball := Vector2(data.Ball.X,data.Ball.Z)
    var radius: float = ball.get_node("Shape").shape.radius
    for i in 30:
        check(absf(ball.position.y-radius)<.01, "ball grounded")
        check(!ball.IsHeld and ball.velocity.length()<.01, "no replayed throw")
        check(Vector2(ball.position.x,ball.position.z).distance_to(saved_ball)<.02, "ball at saved position")
        await process_frame

func pause_save() -> Dictionary:
    var prior := read_save()
    if prior.is_empty():
        check(false, "expected initial save")
        return {}
    var start := Time.get_ticks_msec()
    key(KEY_SPACE)
    check(paused, "paused")
    for i in 250:
        OS.delay_msec(8)
        await process_frame
        if saves.Writing: continue
        var data := read_save()
        if data.get("Revision",0)>prior.Revision:
            var ms := Time.get_ticks_msec()-start
            print("T27 pause_ms=",ms," revision=",data.Revision)
            check(ms<1000, "paused save before quiet interval")
            check(data.ActiveSeconds>0, "saved active time")
            return data
    check(false, "save on pause")
    return {}

func hold_ball() -> void:
    var start := point(ball.get_node("RedBall"))
    button(start,true)
    move(camera.unproject_position(Vector3(2.5,.43,-1.3)),true)
    await frames(15)
    check(ball.IsHeld and router.CapturedId==ball.get_instance_id(), "ball in hand")

func schedule() -> void:
    var frozen := await pause_save()
    if frozen.is_empty(): return
    var idle := Time.get_ticks_msec()
    while Time.get_ticks_msec()-idle<31000:
        OS.delay_msec(20)
        await process_frame
        if saves.Writing:
            check(false, "write while paused")
            return
    check(read_save()==frozen, "unchanged for 31 seconds")
    key(KEY_SPACE)
    await frames(4)
    check(!paused, "resumed for continuous drag")
    var started := Time.get_ticks_msec()
    await hold_ball()
    var tick := 0
    var data := {}
    while Time.get_ticks_msec()-started<33000:
        if tick%12==0:
            var z := -.8 if tick%24==0 else .8
            move(camera.unproject_position(Vector3(2.5,.43,z)),true)
        tick += 1
        await process_frame
        OS.delay_msec(15)
        if saves.Writing: continue
        data = read_save()
        if data.get("Revision",0)>frozen.Revision: break
    var elapsed := Time.get_ticks_msec()-started
    print("T27 periodic_ms=",elapsed," idle_revision=",frozen.Revision)
    check(ball.IsHeld and elapsed>=29900 and elapsed<31000, "periodic write during drag")
    check(data.get("Revision",0)==frozen.Revision+1 and data.Ball!=frozen.Ball, "one changed snapshot")
    if failures: return
    var end := camera.unproject_position(Vector3(2.1,.43,1.3))
    move(end,true)
    OS.delay_msec(200)
    button(end,false)
    var released := Time.get_ticks_msec()
    while Time.get_ticks_msec()-released<3000:
        await process_frame
        OS.delay_msec(10)
        if saves.Writing: continue
        var last := read_save()
        if last.get("Revision",0)<=data.Revision: continue
        var delay := Time.get_ticks_msec()-released
        print("T27 burst_ms=",delay)
        check(delay>=1000 and delay<=2000, "write after quiet interval")
        check(!ball.IsHeld and Vector2(last.Ball.X,last.Ball.Z).distance_to(
            Vector2(ball.position.x,ball.position.z))<.02, "last position retained")
        return
    check(false, "missing burst save")
