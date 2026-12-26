extends "BirthChecks.gd"

# Ignore real desktop hover while injecting the deterministic path, including focus changes.
class FlightInput extends Node:
    var scripted := false
    func _input(e: InputEvent) -> void:
        if e is InputEventMouseMotion and !scripted:
            get_viewport().set_input_as_handled()

var guard: FlightInput
var scene: Node
var flower_tree: Node
var selected := 1
var split := false
var stop_at := 6
var clock_day: float
var cut := false
var geometry: RefCounted

func record_pose(phase: int) -> void:
    if split or DisplayServer.get_name()=="headless" or OS.get_environment("PETS_CHECK_WINGS")!="1": return
    if !geometry: geometry=preload("flight/Wings.gd").new()
    await RenderingServer.frame_post_draw
    geometry.sample(scene.get_node("Metamorphosis"),phase,scene.Seconds,folder)

func exercise(previous: Dictionary) -> void:
    scene = nest.get_node("Change")
    flower_tree = world.get_node("Layout/Grove/Scenery/WonderTree")
    selected = 2 if folder.contains("-dew") else 3 if folder.contains("-star") else 1
    split = folder.contains("-shell03-") or folder.contains("cut03-")
    var entry := int(previous.Life.Phase)
    if entry==4:
        await frames(90)
        check(flower_tree.Lit,"ready")
        await shot("garden")
        if folder.contains("picture03-"):
            await finish_drawing(previous.Draft.Id)
            return
        if folder.contains("branch03-"):
            await try_branches()
            return
        click(scene.Point(selected))
        await flush()
        check(nest.Phase==4 and scene.Selected==selected,"preview")
        await shot("preview")
        # Simulate delayed delivery of the successful write result.
        saves.set_process(false)
        click(scene.Point(4))
        await frames(15)
        check(saves.Writing and scene.Seconds==0 and !nest.Music,"wait for publication before cocoon")
        saves.set_process(true)
        await flush()
        check(nest.Phase==6,"confirmed")
        if nest.Phase!=6: return
    else:
        stop_at = entry+1
        check(nest.Phase==entry and scene.Selected==selected,"restored phase")
        if entry!=12: check(scene.Seconds<3,"resume current segment only")
    var state := read_save()
    clock_day=state.ActiveSeconds
    var decision: String=state.Life.Change.Decision
    check(state.Life.Color==previous.Life.Color and state.Life.Change.Branch==selected,"branch preserves color")
    for phase in range(maxi(6,entry),13):
        if nest.Phase!=phase:
            check(false,"expected phase "+str(phase)+" got "+str(nest.Phase))
            return
        await flush()
        state=read_save()
        check(state.Life.Phase==phase and state.Life.Change.Decision==decision,"durable boundary "+str(phase))
        check(state.ActiveSeconds==clock_day and state.Pet.Day==15,"ordinary day frozen")
        if phase==12:
            await flying(entry==12)
            return
        if phase in [8,10]:
            await wait_touch(phase)
        else:
            await sequence(phase)
        if cut: return

func finish_drawing(id: String) -> void:
    click(scene.Point(1))
    await flush()
    click(scene.Point(5))
    await flush()
    check(read_save().Draft.Id==id and scene.Selected==0,"cancel keeps drawing")
    click(scene.Point(2))
    await flush()
    await shot("draft")
    click(scene.Point(6))
    for i in 400:
        await process_frame
        OS.delay_msec(6)
        if !saves.Blocked and !saves.Writing and read_save().Draft==null: break
    var saved:=read_save()
    check(saved.Draft==null and saved.Catalog.Originals.has(id) and nest.Phase==4,"drawing in old album")
    click(scene.Point(4))
    await flush()
    check(nest.Phase==6 and read_save().Catalog.Originals.count(id)==1,"single original")

func try_branches() -> void:
    var tip: Vector2 = scene.Point(1)
    mouse(tip,true)
    drag(tip+Vector2(70,0))
    mouse(tip,false)
    await flush()
    check(nest.Phase==4 and scene.Selected==0,"drag is not confirmation")
    click(tip)
    await flush()
    check(nest.Phase==3,"unnamed pet offered flowers before confirmation")
    click(nest.Point(5))
    await frames(8)
    await flush()
    check(nest.CurrentCue=="N13","branch advice after declining name")
    for i in [3,2,1]:
        click(scene.Point(i))
        await flush()
        click(scene.Point(i))
        await flush()
        check(nest.Phase==4 and scene.Selected==i,"change without committing")
    click(scene.Point(5))
    await flush()
    check(scene.Selected==0 and flower_tree.Lit and pet.visible,"cancel")
    click(scene.Point(3))
    await flush()
    check(nest.Phase==4 and scene.Selected==3 and read_save().Life.Change.NameOffered,"offered once")
    await shot("hint-return")
    var back := current_scene.get_node("WorldHud/Return") as Control
    check(back.is_visible_in_tree() and !back.get_global_rect().grow(69*minf(scene.size.x/1100,scene.size.y/740)).has_point(scene.Point(5)),"separate cancel and travel")
    var button: Vector2 = scene.Point(4)
    mouse(button,true)
    cancel_at(button)
    mouse(button,false)
    await flush()
    check(nest.Phase==4 and scene.Selected==0,"right button cancels held check")
    if nest.Phase!=4: return
    click(scene.Point(3))
    await flush()
    click(scene.Point(4))
    await flush()
    check(nest.Phase==6 and read_save().Life.Change.Branch==3,"separate confirmation")

func cancel_at(at: Vector2) -> void:
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.position=at
        event.button_index=MOUSE_BUTTON_RIGHT
        event.pressed=down
        root.push_input(event,true)

func check_leaf() -> void:
    if DisplayServer.get_name()=="headless": return
    var pad := scene.get_node("Metamorphosis/LeafCradle") as Node3D
    var actor := scene.get_node("Metamorphosis/FirstButterfly") as Node3D
    var blade := pad.find_children("*","MeshInstance3D",true,false)[0] as MeshInstance3D
    var inv := blade.global_transform.affine_inverse()
    var faces := blade.mesh.get_faces()
    var front := INF
    var rear := INF
    var belly := INF
    var count := 0
    for part in actor.find_children("*","MeshInstance3D",true,false):
        var foot := part.name.begins_with("Foot")
        if !(foot or part.name.begins_with("Plush")) or !part.visible: continue
        var model := part as MeshInstance3D
        var surface := model.bake_mesh_from_current_skeleton_pose() as Mesh if model.skin else model.mesh
        var points: PackedVector3Array = (inv*model.global_transform)*surface.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
        var low := points[0]
        for p in points:
            if p.y<low.y: low=p
        var top := -INF
        for i in range(0,faces.size(),3):
            var hit = Geometry3D.segment_intersects_triangle(low+Vector3.UP,low-Vector3.UP,faces[i],faces[i+1],faces[i+2])
            if hit!=null: top=maxf(top,hit.y)
        var gap := low.y-top
        if !foot:
            belly=minf(belly,gap)
        else:
            count+=1
            if part.name.begins_with("Foot01"): front=minf(front,gap)
            if part.name.begins_with("Foot05"): rear=minf(rear,gap)
            check(gap>=-.005 and gap<.085,"paw above blade "+str(part.name))
    print("R04 t=",scene.Seconds," front=",front," rear=",rear," belly=",belly)
    check(count==8 and front<.042 and rear<.042 and belly>=0 and belly<.12,"support during curl")

func wing_roots() -> void:
    var actor := scene.get_node("Metamorphosis/FirstButterfly")
    var chest := actor.get_node("Body/ButterflyThoraxR") as MeshInstance3D
    if !chest.is_visible_in_tree(): return
    var bounds := chest.get_aabb().grow(.001)
    for pair in ["LeftWings","RightWings"]:
        var wing := actor.get_node(pair) as Node3D
        check(bounds.has_point(chest.to_local(wing.global_position)),"wing anchored during growth "+pair)

func sequence(phase: int) -> void:
    var duration := 7 if phase==11 else 10
    var paused_once := false
    var voiced := false
    for i in 800:
        if nest.Phase!=phase: break
        if phase==7 and i%15==0: wing_roots()
        if phase in [6,9] and !voiced and nest.CurrentCue==("N14" if phase==6 else "N16"):
            voiced=true
            var line:=load("res://audio/narration/"+nest.CurrentCue+".wav") as AudioStream
            check(scene.Seconds+line.get_length()+.1<duration,"narration fits phase "+str(phase))
        if phase==6 and i in [275,296,310,320,340,355,375,395,415,435,455]:
            if DisplayServer.get_name()!="headless": await RenderingServer.frame_post_draw
            check_leaf()
            if i in [296,320,375,435]: await shot("cradle-"+str(i))
        if (phase==6 and i in [460,490,520,550,580]) or (phase==7 and i%25==0) or \
                (phase==9 and i%16==0) or (phase==11 and i%12==0):
            await record_pose(phase)
        if i==12: click(Vector2(170,340))
        if i in [90,290,540]: await shot("phase-"+str(phase)+"-"+str(i))
        if scene.Seconds>=3 and !paused_once:
            paused_once=true
            space()
            await frames(4)
            var held: float=scene.Seconds
            check(paused and nest.Music,"paused with music event")
            check(nest.MusicCue=={6:"M04",7:"M05",9:"M06",11:"M07"}[phase],"score for phase "+str(phase))
            await frames(15)
            check(scene.Seconds==held,"time frozen")
            await flush()
            space()
            await frames(3)
            check(!paused,"resume")
            if split and phase==stop_at:
                cut=true
                return
        if scene.Seconds>=duration-.04: check(nest.Phase==phase,"full duration")
        await process_frame
    print("segment ",phase," elapsed ",scene.Seconds)
    if phase in [6,9]: check(voiced,"narrated phase "+str(phase))
    check(nest.Phase==phase+1,"timed exit "+str(phase))
    check(scene.Seconds>=duration-.03 or scene.Seconds<.05,"duration "+str(phase))
    await flush()

func wait_touch(phase: int) -> void:
    check(!nest.Music,"wait silent")
    mouse(Vector2(50,300),true)
    mouse(scene.Point(8),false)
    click(Vector2(140,310))
    await frames(3610 if DisplayServer.get_name()=="headless" else 210)
    check(nest.Phase==phase and !nest.Music,"wait without timeout")
    await record_pose(phase)
    await shot("wait-"+str(phase))
    if split and phase==stop_at:
        cut=true
        return
    var at: Vector2=scene.Point(8)
    mouse(at,true)
    cancel_at(at)
    mouse(at,false)
    await flush()
    check(nest.Phase==phase,"right button cancels pending touch")
    click(scene.Point(8))
    await flush()
    check(nest.Phase==phase+1,"tap "+str(phase))

func move_cursor(at: Vector2) -> void:
    var motion := InputEventMouseMotion.new()
    motion.position=at
    guard.scripted=true
    root.push_input(motion,true)
    guard.scripted=false

func flying(resumed: bool) -> void:
    await frames(30)
    check(!scene.get_node("Metamorphosis/Chrysalis").visible,"no shell after flight or reload")
    check(!nest.Music and flower_tree.Memories==1 and !flower_tree.Lit,"one permanent flower")
    await shot("orbit-end")
    if split and !resumed: return
    guard=FlightInput.new()
    current_scene.add_child(guard)
    move_cursor(Vector2(-90,230))
    if !resumed and folder.contains("-flight03-") and DisplayServer.get_name()=="headless":
        await frames(222)
        check(nest.CurrentCue=="H11","autopilot does not teach manual flight")
    else: await frames(60)
    for i in 40:
        move_cursor(Vector2(640,350)+Vector2.RIGHT.rotated(i*.14)*255)
        await process_frame
    move_cursor(Vector2(205,288))
    await frames(8)
    check(scene.TrailLength>0,"rapid movement trail")
    check(nest.CurrentCue!="H11","manual movement dismisses flight advice")
    await shot("follow")
    move_cursor(scene.Point(10))
    await frames(96)
    check(scene.Landed,"flower landing")
    var butterfly := scene.get_node("Metamorphosis/FirstButterfly") as Node3D
    var flower := flower_tree.get_node("../LandingLeft") as Node3D
    var feet := butterfly.find_children("ButterflyFoot*","MeshInstance3D",true,false)
    check(feet.size()==2,"both landing feet")
    for foot in feet:
        var box: AABB = foot.global_transform*foot.get_aabb()
        var gap := box.position.y-flower.global_position.y-.223
        print("R06 landing ",gap)
        check(gap>=-.038 and gap<=.077,"feet on daisy")
    if !resumed: await record_pose(12)
    await shot("landing")
    click(scene.Point(8))
    await frames(4)
    check(scene.Waving and !scene.Boxes,"flap")
    await frames(3600 if DisplayServer.get_name()=="headless" else 145)
    check(!scene.Landed and nest.Phase==12 and !nest.Music,"independent flight")
    click(scene.Point(9))
    await flush()
    await frames(2)
    check(scene.Boxes and !scene.Waving and read_save().Life.Phase==13,"published gift offer")
    await shot("boxes")
    click(scene.Point(5))
    await flush()
    await frames(2)
    guard.queue_free()
    check(!scene.Boxes and nest.Phase==12 and read_save().ActiveSeconds==clock_day,"return to flight")
