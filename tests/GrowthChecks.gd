# Synthetic ages branched from morning03 with its genuine birth page. Use only marked roots.
extends "NightChecks.gd"

var tree_view: Node
var map_tree: Node
var nest_view: Node
var life: Dictionary

func stable() -> Dictionary:
    for i in 200:
        await process_frame
        OS.delay_msec(4)
        var data := read_save()
        if data.has("Life"): return data
    check(false,"unpublished")
    return {}

func exercise(previous: Dictionary) -> void:
    suite = "03-04/"+mode
    if !FileAccess.file_exists(folder.path_join(".pets-v23")) or previous.get("Version")!=23:
        check(false,"expected isolated 23")
        return
    bind_bed()
    night = room.get_node("Night")
    hud = current_scene.get_node("WorldHud")
    tree_view = world.get_node("Layout/Grove/Scenery/WonderTree")
    map_tree = atlas.get_node("Diorama/Grove/WonderTree")
    nest_view = current_scene.get_node("Nest")
    life = previous.Life
    var day := int(previous.Pet.Day)
    move(Vector2(160,700))
    check(pet.AgeDay==day and tree_view.Stage==int(previous.Pet.Stage)-1 and map_tree.Stage==tree_view.Stage,"age and tree")
    if mode=="body03" or mode=="spring03":
        await forms(day)
        return
    if mode=="field03":
        if life.Readiness.Day==10:
            check(!life.Readiness.Invited,"still waiting after restart")
            await change_invitation(day)
        else:
            await meadow_care()
        return
    if mode=="bud03":
        await buds()
        return
    if mode in ["rainbow03","floral03","stars03"]:
        suite="03-06/"+mode
        await map_to(5)
        var toy:Node3D=world.get_node("Meadow/Ball")
        var home:=toy.global_position
        check(toy.Style==life.Rewards.Wear.Ball and toy.get_node("RedBall/StarBall").material_override!=null,"equipped ball")
        await shot("meadow")
        click(camera.unproject_position(home))
        await frames(25)
        check(toy.global_position.distance_to(home)>.55,"rolls")
        await frames(190)
        await map_to(0)
        check(lamp.get_node("Moon").visible and bed.get_node("../LeafRug").visible,"room equipped")
        await switch_light()
        check(lamp.get_node("Stars").visible,"moon switch")
        await shot("lamp")
        await walk()
        await show_tray()
        await bite()
        await sip()
        await pull()
        await until_time(1.6)
        check(quilt.get_blend_shape_value(0)>.99 and quilt.get_active_material(1) is ShaderMaterial and quilt.get_active_material(1).shader.resource_path=="res://gifts/Pattern.gdshader","flower quilt covers")
        await shot("tucked")
        await until_time(8)
        await frames(50)
        var wake:=await stable()
        check(wake.Pet.Day==16 and wake.Life.Rewards.Wear==life.Rewards.Wear,"kept on waking")
        return
    if mode=="postpone03":
        suite = "03-05/"+mode
        var change:=nest_view.get_node("Change")
        await frames(90)
        click(change.Point(2))
        await frames(6)
        var picked:=await stable()
        check(change.Selected==2 and picked.Life.Phase==4,"preview remains playable")
        click(change.Point(5))
        await frames(8)
        await stable()
        check(change.Selected==0 and tree_view.Lit,"cancel keeps readiness")
        await map_to(0)
        await walk()
        await show_tray()
        await bite()
        await sip()
        await pull()
        await until_time(8)
        await frames(60)
        check(pet.AgeDay==16 and tree_view.Lit and !nest_view.Music,"ordinary morning after cancellation")
        await map_to(6)
        await frames(36)
        var saves:=current_scene.get_node("Saves")
        for i in 200:
            if !saves.Writing: break
            OS.delay_msec(4)
            await process_frame
        check(!saves.Writing and !saves.Blocked,"garden transition published")
        click(change.Point(3))
        await frames(8)
        await stable()
        check(change.Selected==3 and nest_view.Phase==4 and hints.Prompt!="Change","fresh preview after return")
        return
    if mode=="later03":
        check(tree_view.Lit and !previous.Ate and !previous.Drank and day==15,"ready before breakfast")
        await map_to(0)
        await walk()
        await pull()
        await frames(42)
        check(table.visible and night.Seconds==0,"care needed for sleep")
        return
    if mode=="cancel03" and life.Readiness.Invited:
        await frames(250)
        check(tree_view.Lit and hints.Prompt!="Change","one invitation after restart")
        return
    if previous.Bed.Stage==4:
        check(night.Seconds>7.7 and night.Seconds<8 and night.Magic==(day==3),"resumed waking only")
        await frames(30)
        var saved := await stable()
        check(saved.Pet.Day==day and saved.DaysLived==day-1 and !saved.Ate and !saved.Drank,"single dawn")
        if mode=="ready03": await change_invitation(day)
        return
    await map_to(0)
    await walk()
    check(!tree_view.Lit,"locked before care")
    await show_tray()
    if mode=="cancel03" or mode=="before03":
        await sip()
        check(!tree_view.Lit,"water only")
        await bite()
    else:
        await bite()
        check(!tree_view.Lit,"food only")
        await sip()
    var fed := await state_after(true,true,true)
    if fed.is_empty(): return
    check(fed.Life.Readiness.Day==(10 if day>=10 else 0) and !fed.Life.Readiness.Invited,"care transaction")
    check(tree_view.Lit==(day>=10) and hints.Prompt!="Change","no bedside interruption")
    if mode in ["cancel03","invite03"]:
        click(camera.unproject_position(Vector3(2,0,1.3)))
        await frames(45)
        await change_invitation(day)
        return
    await pull()
    move(Vector2(160,700))
    await frames(6)
    if night.Seconds==0:
        check(false,"cover")
        return
    await until_time(1.6)
    await shot("tucked")
    if DisplayServer.get_name()!="headless": await check_back_covered()
    await until_time(5.3)
    var dawn := await checkpoint_at(3)
    if dawn.is_empty(): return
    check(dawn.Pet.Day==day,"dawn before growth")
    await until_time(6.39)
    var magic := day in [2,5,8]
    check(night.Magic==magic and nest_view.Music==magic and pet.AgeDay==day+1,"wake type")
    check(nest_view.MusicCue==("M03" if magic else ""),"only magic wake scored")
    if magic: check(nest_view.CurrentCue=={2:"N09",5:"N10",8:"N11"}[day],"growth narration")
    await shot("stretch")
    key(KEY_SPACE)
    var cut := await checkpoint_at(4)
    if cut.is_empty(): return
    var held: float = pet.BodySize
    var clock: float = night.Seconds
    await frames(16)
    check(paused and pet.BodySize==held and night.Seconds==clock,"paused stretch")
    check(cut.Pet.Day==day+1 and cut.DaysLived==day and !cut.Ate and !cut.Drank,"durable age")
    if mode in ["age03","ready03"]: return
    key(KEY_SPACE)
    await until_time(8)
    if magic:
        check(nest_view.CurrentCue=={2:"N09",5:"N10",8:"N11"}[day],"do not cut off the last word on wake")
    await frames(35)
    check(!nest_view.Music and !night.Magic and !tree_view.Lit and pet.position.y<.03,"normal morning")
    if magic: check(pet.BodySize>held,"smooth reveal")
    await shot("awake")

func meadow_care() -> void:
    meadow = world.get_node("Meadow")
    click(point(apple_at(meadow)))
    click(point(head))
    await frames(78)
    check(!tree_view.Lit,"apple alone")
    click(mug(meadow))
    # A hidden hint layer stands in for a cloud that could not be placed.
    hints.hide()
    click(point(head))
    await frames(94)
    click(point(head))
    for i in 480:
        if hints.Prompt=="Change": break
        await process_frame
    check(tree_view.Lit and hints.Prompt=="Change" and !cloud.is_visible_in_tree(),"hidden invitation")
    key(KEY_SPACE)
    await frames(16)
    var saved := await stable()
    check(saved.Ate and saved.Drank and saved.Life.Readiness.Day==10,"meadow care")
    check(!saved.Life.Readiness.Invited,"hidden does not count")

func change_invitation(day: int) -> void:
    for i in 540:
        if hints.Prompt=="Change": break
        await process_frame
    check(tree_view.Lit and map_tree.Lit and hints.Prompt=="Change" and cloud.visible,"free invitation day "+str(day))
    if hints.Prompt!="Change": return
    await shot("invite")
    var saved := await stable()
    check(saved.Life.Readiness.Invited and saved.Life.Readiness.Day==10,"one receipt")
    if mode=="invite03":
        check(nest_view.CurrentCue=="N12","tree narration starts")
        for i in 310:
            if hints.Prompt!="Change": break
            await process_frame
        await frames(3)
        check(hints.Prompt!="Change" and nest_view.CurrentCue=="N12","speech allowed past invitation timeout")
        return
    click(cloud.get_global_rect().get_center())
    await travel(6)
    check(route.Current==6 and tree_view.Lit and hints.Prompt!="Change","garden without transformation")
    await frames(36)
    await shot("ready")
    press("Map")
    await frames(26)
    await shot("butterfly")
    click(atlas.Point(5))
    await travel(5)
    await frames(150)
    check(tree_view.Lit and hints.Prompt!="Change","no replay")

func forms(day: int) -> void:
    var model := pet.get_node("Model") as Node3D
    var rig := model.find_child("Skeleton3D",true,false) as Skeleton3D
    var plush := model.find_child("Plush01",true,false) as MeshInstance3D
    var face := model.find_child("SoftFaceL",true,false) as MeshInstance3D
    check(rig.get_bone_count()==21 and plush.get_blend_shape_count()==3 and face.get_blend_shape_count()==13,"shared rig")
    var old_color: Color = pet.Body
    for tint in 3:
        pet.SetVariant(tint)
        for age in range(1,11):
            pet.SetAge(age,1.0)
            await frames(2)
            check(pet.AgeDay==age and head.global_position.is_finite(),"pose")
            if tint==0 and age in [1,7,10]:
                var tail := pet.find_child("Body05",true,false) as Node3D
                var delta: Vector3 = pet.get_node("Travel").Tail-tail.global_position
                check(Vector2(delta.x,delta.z).length()<.09,"tail offset day "+str(age)+" "+str(delta))
            if age==7:
                check(model.scale.is_equal_approx(Vector3.ONE) and !rig.get_node("Growth").active,"neutral rig")
                for i in 3: check(plush.get_blend_shape_value(i)==0,"neutral shape")
            if tint==0 or age in [1,4,7,10]:
                await shot("body-"+str(tint)+"-"+str(age))
            if mode=="body03" and DisplayServer.get_name()!="headless":
                if tint==0: await portraits(age)
                if age in [1,4,7,10]: await close_face(age,tint,face)
    pet.SetVariant(int(life.Color))
    pet.SetAge(day,1.0)
    check(pet.Body.is_equal_approx(old_color),"palette restored")
    await frames(30)
    var at := point(head)
    button(at,true)
    move(at+Vector2(28,0),true)
    await frames(6)
    check(world.get_node("PointerRouter").CurrentIntent==4,"early movement strokes")
    button(at+Vector2(28,0),false)
    await frames(32)
    var ball := world.get_node("Meadow/Ball/RedBall") as Node3D
    for age in [1,7,10]:
        pet.SetAge(age,1.0)
        await frames(6)
        var guard := await lift_pet()
        var dest := point(ball)
        move(dest,true)
        await frames(35)
        button(dest,false)
        guard.queue_free()
        await frames(110)
        for i in range(1,6):
            var body := pet.find_child("Body0"+str(i),true,false) as Node3D
            var gap := body.global_position-ball.global_position
            check(Vector2(gap.x,gap.z).length()>.65,"clear of ball "+str(age))
        await shot("land-"+str(age))
    pet.SetAge(day,1.0)
    await map_to(0)
    await carry(at_bed(Vector3(0,.8,0)))
    check(pillow.position.y<-.09,"placement")
    await shot("pillow")
    await show_tray()
    await bite()
    await sip()
    await pull()
    await until_time(1.8)
    await shot("covered")
    if DisplayServer.get_name()!="headless": await check_back_covered()
    await until_time(8)
    await frames(20)
    check(pet.AgeDay==day+1 and pet.position.y<.03,"awake")

func close_face(age: int, tint: int, face: MeshInstance3D) -> void:
    var lens := Camera3D.new()
    current_scene.add_child(lens)
    lens.set_orthogonal(1.75,.05,30)
    lens.make_current()
    var centre := head.global_position
    lens.look_at_from_position(centre+Vector3(-.76,.38,.65)*4.6,centre,Vector3.UP)
    await frames(3)
    if expression(face,"Blink")>.01: await frames(15)
    await shot("close-%d-%d" % [age,tint])
    if age==7 and tint==2:
        await follow_pointer(lens,face)
    camera.make_current()
    lens.queue_free()

func expression(face: MeshInstance3D, key: String) -> float:
    return face.get_blend_shape_value(face.find_blend_shape_by_name(key))

func follow_pointer(lens: Camera3D, face: MeshInstance3D) -> void:
    var nose := pet.find_child("Nose",true,false) as Node3D
    var start := lens.unproject_position(nose.global_position)
    var directions := [Vector2.LEFT,Vector2.RIGHT,Vector2.LEFT,Vector2.UP,Vector2.DOWN]
    var previous := 0.
    # Finish a blink first to avoid a random closure during the vertical sweep.
    pet.get_node("Face").React("Blink")
    await frames(16)
    for i in directions.size():
        var target: Vector2 = start + directions[i]*490.
        # Stay clear of the magnifying glass, which consumes hover events.
        if i >= 3: target.y = root.get_visible_rect().size.y * (.16 if i==3 else .88)
        move(target)
        await frames(26)
        var horizontal := expression(face,"LookRight") - expression(face,"LookLeft")
        var vertical := expression(face,"LookUp") - expression(face,"LookDown")
        print("gaze ",i," ",horizontal," ",vertical)
        if i < 3:
            check(absf(horizontal)>.1 and (i==0 or horizontal*previous<0),"horizontal gaze "+str(i))
            previous = horizontal
        else:
            check(vertical*directions[i].y < -.1,"vertical gaze "+str(i))
        await shot("gaze-"+str(i))
    move(start)
    pet.get_node("Face").React("Smile")
    await frames(15)
    check(expression(face,"Smile")>.8,"smile")
    await shot("gaze-smile")
    pet.get_node("Face").React("Blink")
    await frames(6)
    check(expression(face,"Blink")>.8,"blink")
    await shot("gaze-blink")
    await frames(15)
    check(expression(face,"Blink")<.1,"reopen")
    await shot("gaze-open")
    move(Vector2(160,700))

func portraits(age: int) -> void:
    var lens := Camera3D.new()
    current_scene.add_child(lens)
    lens.set_orthogonal(2.55,.05,30)
    lens.make_current()
    var centre := pet.global_position + Vector3.UP*.85
    for side in [true,false]:
        var direction := Vector3(.484,.18,.875) if side else Vector3(-.76,.38,.65)
        lens.look_at_from_position(centre+direction*4.6,centre,Vector3.UP)
        await frames(2)
        await shot(("side-" if side else "front-")+str(age))
    camera.make_current()
    lens.queue_free()

func measure_tree() -> void:
    if DisplayServer.get_name()=="headless": return
    await frames(36)
    var times: Array[float] = []
    var last := Time.get_ticks_usec()
    for i in 60:
        await process_frame
        var now := Time.get_ticks_usec()
        times.append((now-last)/1000.0)
        last=now
    times.sort()
    print("R03 window=",root.size," median_ms=",times[29]," p95_ms=",times[56]," max_ms=",times[59],
        " draws=",Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME),
        " primitives=",Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))

func buds() -> void:
    check(!tree_view.Lit and tree_view.get_node("Star").visible,"visible but locked")
    await map_to(6)
    await measure_tree()
    await shot("branches")
    for day in [1,3,6,9,10]:
        tree_view.Present(life.Story.ProfileId,1,day,0,false,false)
        await frames(8)
        check(tree_view.Stage==mini(3,int(day/3)) and tree_view.Memories==0,"tree stage")
        await shot("tree-"+str(day))
    press("Map")
    await frames(40)
    for day in [1,3,6,9]:
        map_tree.Present(life.Story.ProfileId,1,day,0,false,false)
        await frames(8)
        check(atlas.Opened and map_tree.Stage==mini(3,int(day/3)),"map stage")
        await shot("map-tree-"+str(day))
    click(atlas.Point(6))
    await travel(6)
    for j in 2: tree_view.Present(life.Story.ProfileId,1,10,0,true,true)
    check(tree_view.Memories==1 and !tree_view.Lit,"first permanent")
    tree_view.Present(life.Story.ProfileId,2,1,1,false,false)
    await frames(5)
    check(tree_view.Memories==2 and tree_view.Stage==3,"second bud on adult tree")
    await shot("bud")
    for day in [10,15]:
        tree_view.Present(life.Story.ProfileId,2,day,1,true,false)
        await frames(3)
        check(tree_view.Memories==2,"no duplicate")
    for j in 2: tree_view.Present(life.Story.ProfileId,2,15,1,true,true)
    await frames(5)
    check(tree_view.Memories==2 and tree_view.get_node("Memory/Bud1").get_child_count()==1,"second permanent")
    await shot("memory")
