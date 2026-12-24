# --fixed-fps 60, fresh marked root. Use rally30- and pace30- roots for additional cases.
extends "SpringChecks.gd"

var pet: Node3D
var activity: Node
var tree: AnimationTree

func weight(mesh_name: String, shape: String) -> float:
    var mesh := pet.find_child(mesh_name, true, false) as MeshInstance3D
    return mesh.get_blend_shape_value(mesh.find_blend_shape_by_name(shape))

func step(seconds: float, expected: float, label: String) -> void:
    var before: float = world.Fatigue
    current_scene._process(seconds)
    var change: float = world.Fatigue - before
    check(absf(change-expected)<.00001, label+" delta="+str(change))

func rest(clip: String) -> bool:
    # HintView measures its three-second glance in active world time. Freezing
    # that clock while waiting for the next idle pose blocks LeafActivity.
    var running := current_scene.is_processing()
    current_scene.set_process(true)
    var found := await wait_for_pose(clip)
    current_scene.set_process(running)
    return found

func wait_for_pose(clip: String) -> bool:
    for i in 1150:
        await process_frame
        if activity.Current != "Rest": continue
        await frames(3)
        var node := tree.tree_root.get_node("Settle") as AnimationNodeAnimation
        if node.animation == clip and tree.get("parameters/Stop/active"): return true
    check(false, "missing " + clip + " during " + activity.Current)
    return false

func exercise(_previous: Dictionary) -> void:
    suite = "02-30/Energy"
    pet = world.get_node("Target")
    activity = pet.get_node("Activity")
    tree = pet.get_node("Motion")
    var player := pet.get_node("Model/AnimationPlayer") as AnimationPlayer
    for clip in ["StretchYawn","CurlUp","Carry","Nuzzle","Giggle"]:
        check(player.has_animation(clip),clip)
    current_scene.set_process(false)
    if folder.contains("rally30-"):
        await after_rally()
        return
    if folder.contains("pace30-"):
        await compare_pace()
        return
    step(423,423,"ordinary day")
    var initial := head.global_position
    await shot("fresh")
    if !await rest("StretchYawn"): return
    await frames(47)
    check(head.global_position.y > initial.y+.04, "stretch")
    await shot("stretch")
    await frames(88)
    check(weight("SoftFaceR","Surprise")>.7 and weight("SoftFaceL","Blink")>.8, "yawn")
    await shot("yawn")
    step(4,-1,"independent rest")
    var ball := world.get_node("Meadow/Ball")
    var play := pet.get_node("BallPlay")
    click(point(ball))
    await frames(5)
    check(activity.Current!="Rest" and play.Activity!="Idle", "immediate rally")
    step(120,600-world.Fatigue,"cap before evening")
    await frames(15)
    check(weight("SoftFaceR","Surprise")<.2, "awake during play")
    await shot("ball")
    var at := point(head)+Vector2.UP*8
    button(at,true)
    move(at+Vector2.RIGHT*20,true)
    await frames(9)
    step(60,-60,"pet instead of ball")
    button(at,false)
    await frames(36)
    var side := camera.unproject_position(pet.find_child("Body03",true,false).global_position - Vector3.UP*.07)
    button(side,true)
    move(side+Vector2.RIGHT*22,true)
    await frames(9)
    step(40,60,"tickle")
    button(side,false)
    if !await rest("CurlUp"): return
    await frames(80)
    check(head.global_position.y < initial.y-.10 and weight("SoftFaceL","Blink")>.8,"curl and slow blink")
    await shot("curl")
    step(1,-.25,"recovery without cutting off curl")
    check(activity.Current=="Rest","finish current gesture")
    move(point(head))
    await frames(4)
    var opening := weight("SoftFaceL","Blink")
    check(activity.Current!="Rest" and opening>.05 and opening<.99,"eyes open smoothly on approach")
    await frames(19)
    check(activity.Current!="Rest" and !tree.get("parameters/Stop/active"),"pointer interrupts")
    await shot("alert")
    press("Map")
    await frames(24)
    step(90,0,"frozen on map")
    click(atlas.SpringPoint())
    await frames(9)
    step(.1,0,"map transfer keeps the clock stopped")
    await travel(3)
    await frames(30)
    var life := world.get_node("Layout/Spring/Life")
    click(point(life.get_node("Fish1")))
    await frames(6)
    check(life.WatchingFish,"fish")
    step(60,-30,"fish recovery")
    await shot("watch")
    click(point(life.get_node("Frog")))
    await frames(6)
    step(.5,.5,"frog is ordinary observation")
    press("Previous")
    await frames(7)
    check(route.Moving, "walking from spring")
    step(.1,.125,"active crossing")
    await travel(3)

func after_rally() -> void:
    var play := pet.get_node("BallPlay")
    click(point(world.get_node("Meadow/Ball/RedBall")))
    for i in 1550:
        await process_frame
        if play.Activity == "Explore":
            await frames(3)
            step(1,1,"ordinary exploration after ball")
            return
    check(false,"missing exploration after ball")

func compare_pace() -> void:
    var reference := -1
    for load_seconds in [0,180,420,600]:
        var main := load("res://app/Main.tscn").instantiate() as Node
        root.add_child(main)
        main.set_process(false)
        await frames(10)
        var stage := main.get_node("World")
        main._process(load_seconds)
        var motion := stage.get_node("Target/Travel")
        var arrivals := []
        motion.Arrived.connect(func(): arrivals.append(true))
        var aim := Vector3(-4.15,0,-1.7)
        motion.GoTo(aim)
        var elapsed := 0
        while arrivals.is_empty() and elapsed < 900:
            await process_frame
            elapsed += 1
        check(!arrivals.is_empty(),"arrive under load "+str(load_seconds))
        if reference<0: reference = elapsed
        check(elapsed==reference,"same travel time at "+str(load_seconds))
        print("02-30/pace ",load_seconds," -> ",elapsed)
        main.queue_free()
        await frames(3)
