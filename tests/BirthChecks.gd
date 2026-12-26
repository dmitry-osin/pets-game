extends "WorldClockChecks.gd"

var folder: String
var nest: Node
var world: Node
var pet: Node3D
var saves: Node

func check(ok: bool, label: String) -> void:
    if ok: return
    printerr("FAIL 03-03/", label)
    failures += 1

func mouse(at: Vector2, down: bool) -> void:
    var e := InputEventMouseButton.new()
    e.position = at
    e.button_index = MOUSE_BUTTON_LEFT
    e.pressed = down
    root.push_input(e,true)

func drag(at: Vector2) -> void:
    var e := InputEventMouseMotion.new()
    e.position = at
    e.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(e,true)

func flush() -> void:
    await frames(3)
    for i in 200:
        if !saves.Writing: return
        OS.delay_msec(8)
        await process_frame
    check(false,"writer busy")

func shot(label: String) -> void:
    if DisplayServer.get_name()=="headless": return
    await RenderingServer.frame_post_draw
    check(root.get_texture().get_image().save_png(folder.path_join(label+".png"))==OK,label)

func observe_nest() -> void:
    await frames(36)
    var times: Array[float] = []
    var last := Time.get_ticks_usec()
    for i in 60:
        await process_frame
        var now := Time.get_ticks_usec()
        times.append((now-last)/1000.0)
        last = now
    if DisplayServer.get_name()=="headless": return
    times.sort()
    print("R02 window=",root.size," median_ms=",times[29]," p95_ms=",times[56]," max_ms=",times[59],
        " draws=",Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME),
        " primitives=",Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))

func inspect_shell(color: int) -> void:
    var cradle := world.get_node("Layout/Grove/Scenery/WonderTree/Nest")
    var egg := cradle.get_node("Egg")
    var top := egg.find_child("EggTop",true,false) as MeshInstance3D
    var bottom := egg.find_child("EggBottom",true,false) as MeshInstance3D
    check(top!=null and bottom!=null and cradle.find_child("MossNest",true,false)!=null,"nest and caps")
    if !top or !bottom: return
    var ivory := top.get_surface_override_material(0) as ShaderMaterial
    check(ivory!=null and ivory==bottom.get_surface_override_material(0),"matching shell")
    if !ivory: return
    var palette := [Color("99d344"),Color("35ba96"),Color("f29d39")]
    var actual: Color = ivory.get_shader_parameter("accent")
    check(actual.is_equal_approx(palette[color]),"saved color")
    check(is_equal_approx(ivory.get_shader_parameter("cracked"),1.0 if nest.Steps==2 else 0.0),"saved crack")
    if nest.Steps==0 and folder.contains("hatch03") and DisplayServer.get_name()!="headless":
        for i in palette.size():
            ivory.set_shader_parameter("accent",palette[i])
            await frames(2)
            await shot("palette-"+str(i))
        ivory.set_shader_parameter("accent",actual)

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size()!=1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    folder = args[0].trim_prefix("--pets-test-root=")
    var greeting := folder.contains("greet03")
    if !FileAccess.file_exists(folder.path_join(".pets-test")) or (!greeting and !FileAccess.file_exists(folder.path_join(".pets-v23"))):
        quit(2)
        return
    path = folder.path_join("world/world.json")
    var previous := read_save()
    root.size = Vector2i(1280,800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(100)
    if !previous.is_empty():
        press("Start/Continue")
        await frames(70)
    if greeting:
        await imported_greeting(previous)
        print("03-03/Birth failures=",failures)
        await preload("AudioDrain.gd").finish(self)
        quit(1 if failures else 0)
        return
    nest = current_scene.get_node_or_null("Nest")
    world = current_scene.get_node("World")
    pet = world.get_node("Target")
    saves = current_scene.get_node("Saves")
    check(nest!=null and world.get_node("Travel").Current==6,"birth in grove")
    if nest:
        await flush()
        await exercise(previous)
        await flush()
    print("03-03/Birth failures=",failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func imported_greeting(previous: Dictionary) -> void:
    saves = current_scene.get_node("Saves")
    if previous.is_empty():
        await flush()
        check(read_save().Version==22 and current_scene.get_node("World/Greeting").visible,"legacy greeting")
        var marker := FileAccess.open(folder.path_join(".pets-v23"),FileAccess.WRITE)
        marker.close()
        return
    check(current_scene.get_node("World/Greeting").visible,"resume legacy greeting")
    click(Vector2(400,340))
    await frames(100)
    check(current_scene.has_node("Nest") and !current_scene.get_node("World/Greeting").visible,"imported card controller")
    await flush()

func exercise(previous: Dictionary) -> void:
    var silent := folder.contains("quiet03")
    var interrupted := folder.contains("egg03") or folder.contains("flight03")
    var state := read_save()
    if previous.is_empty():
        check(nest.Phase==0 and nest.Music!=silent and !pet.visible,"flight")
        check(state.Version==23 and state.Life.Phase==0 and state.Life.Egg.Steps==0,"profile before reveal")
        check(nest.CurrentCue==("" if silent else "N01"),"intro narration")
        await shot("flight")
        if interrupted:
            var offsets := {"houseflight03":245, "gardenflight03":430, "treeflight03":765, "closeflight03":990}
            for label in offsets:
                if folder.contains(label): await frames(offsets[label])
            check(nest.Phase==0 and read_save().ActiveSeconds==0,"interrupted flight")
            return
        var hover := InputEventMouseMotion.new()
        hover.position = nest.Point(7)
        root.push_input(hover,true)
        await frames(15)
        var glove := current_scene.get_node("Hand/Glove") as Control
        check((glove.position+glove.pivot_offset).distance_to(hover.position)<2,"hand follows cursor")
        click(nest.Point(7))
        await frames(3)
        var at: float = nest.IntroTime
        await frames(30)
        check(nest.IntroTime==at,"frozen frame")
        if folder.contains("intro03"):
            await shot("skip")
            click(Vector2(50,150))
            await frames(4)
            check(nest.IntroTime>at,"outside resumes")
            click(nest.Point(7))
            await frames(4)
            at = nest.IntroTime
            for down in [true,false]:
                var key := InputEventKey.new()
                key.keycode = KEY_ESCAPE
                key.pressed = down
                root.push_input(key,true)
            await frames(4)
            check(!paused and nest.IntroTime>at,"escape resumes")
            click(nest.Point(7))
            click(nest.Point(8))
            await frames(275)
            check(nest.IntroTime>at and nest.Phase==0,"resume")
            await shot("house")
            await frames(230)
            await shot("garden")
            await frames(280)
            await shot("roots")
            await frames(365)
        else:
            click(nest.Point(9))
        await flush()
        check(nest.Phase==1 and !nest.Music and nest.Steps==0,"same nest")
        if folder.contains("intro03"): return
    else:
        check(state.Life.Story==previous.Life.Story and state.Life.Color==previous.Life.Color and state.Life.Preferences==previous.Life.Preferences,"same egg")
        check(nest.Phase==maxi(previous.Life.Phase,1) and nest.IntroTime==0,"no replay")
        if interrupted:
            check(!pet.visible and nest.Steps==0 and state.ActiveSeconds==0,"no pet timers")
            return
    if nest.Phase==1:
        await observe_nest()
        await shot("egg" if nest.Steps==0 else "resumed-egg")
        await inspect_shell(state.Life.Color)
        var p: Vector2 = nest.EggPoint
        click(p)
        mouse(p,true)
        drag(p+Vector2(2,1))
        space()
        await frames(6)
        check(paused,"pause")
        space()
        await frames(5)
        drag(p+Vector2(47,0))
        mouse(p,false)
        await flush()
        var start: int = state.Life.Egg.Steps
        check(nest.Steps==start,"tap jitter pause")
        for i in range(start,3):
            mouse(p,true)
            drag(p+Vector2(45,0))
            drag(p-Vector2(45,0))
            mouse(p,false)
            await flush()
            check(nest.Steps==i+1 and read_save().Life.Egg.Steps==i+1,"distinct stroke "+str(i))
            if i==0: await shot("warmth")
            if i==1:
                await shot("cracks")
                if folder.contains("hatch03"): return
        check(nest.Phase==2 and read_save().Life.Phase==2,"third stroke")
        if folder.contains("hatch03"): return
    if nest.Phase==2:
        var opening := preload("nest/Opening.gd").new()
        var capture := (folder.contains("hatch03") and DisplayServer.get_name()!="headless"
            and OS.get_environment("PETS_CHECK_SHELL")=="1")
        if capture: opening.begin(world,pet,folder)
        await frames(60)
        await shot("lift")
        await frames(20)
        await shot("opening")
        await frames(33)
        await shot("first-look")
        await frames(28)
        await shot("peek")
        await frames(28)
        await shot("roll")
        await frames(21)
        await shot("emerge")
        await frames(54)
        await shot("jump")
        if capture: opening.finish()
        await frames(151)
        await shot("wave")
        await frames(215)
        await flush()
        state = read_save()
        check(nest.Phase==3 and state.Pet.Day==1 and state.Life.FirstPage!="" and state.ActiveSeconds==0,"birth")
        if folder.contains("hatch03") or folder.contains("name03"): return
    if nest.Phase!=3:
        check(false,"expected naming")
        return
    var page: String = read_save().Life.FirstPage
    for i in [1,2,3,3]:
        click(nest.Point(i))
        await frames(10)
        check(nest.CurrentCue==("" if silent else "N0"+str(i+5)),"requested name")
        check(nest.Candidate==i and read_save().Life.Name==0,"preview")
    await shot("choice")
    click(nest.Point(5))
    await flush()
    await frames(90)
    check(read_save().Life.Name==0 and nest.Phase==4 and nest.Morning,"later")
    check(nest.CurrentCue==("" if silent else "N22"),"morning cue")
    await shot("morning")
    var pointer := world.get_node("PointerRouter")
    var head := pet.find_child("Head",true,false) as Node3D
    var camera := world.get_node("Camera") as Camera3D
    var at := camera.unproject_position(head.global_position)
    mouse(at,true)
    drag(at+Vector2(28,0))
    await frames(6)
    check(pointer.CapturedId==pet.get_instance_id() and pointer.CurrentIntent==4,"stroke at nest")
    mouse(at+Vector2(28,0),false)
    await frames(25)
    at = camera.unproject_position(head.global_position)
    mouse(at,true)
    OS.delay_msec(270)
    await frames(42)
    check(pet.position.y>.4,"pick up after birth")
    mouse(at,false)
    await frames(120)
    check(absf(pet.position.y)<.01 and pointer.CapturedId==0,"released")
    await flush()
    click(nest.Point(6))
    await flush()
    click(nest.Point(2))
    click(nest.Point(4))
    await flush()
    check(read_save().Life.Name==2 and read_save().Life.FirstPage==page,"confirm same story")
    click(nest.Point(6))
    await flush()
    click(nest.Point(1))
    click(nest.Point(5))
    await flush()
    check(read_save().Life.Name==2 and nest.Phase==4,"keep name")
    click(nest.Point(6))
    await flush()
    var choices: Array=read_save().Life.Guidance.Lessons.filter(func(l): return l.Key=="N05")
    check(choices.size()==1 and choices[0].Skill.Count==1,"cancelled rename is not a new success")
    click(nest.Point(3))
    click(nest.Point(4))
    await flush()
    check(read_save().Life.Name==3 and read_save().Life.FirstPage==page,"rename")
    await frames(145)
    var route := world.get_node("Travel")
    check(route.Current==6 and !route.InTransit and pet.visible,"stay at nest")
    if folder.contains("name03"):
        space()
        await frames(12)
        press("Pause/Panel/Start")
        await frames(10)
        press("Pause/Panel/Confirm/Accept")
        for i in 200:
            if current_scene.get_node("Start").visible: break
            OS.delay_msec(6)
            await process_frame
        await frames(75)
        check(current_scene.get_node("Start").visible and !current_scene.has_node("Nest"),"back to menu")
        press("Start/Continue")
        await frames(150)
        nest = current_scene.get_node_or_null("Nest")
        check(nest!=null and nest.Phase==4 and nest.Morning and read_save().Life.Name==3,"resume named")
        if !nest: return
        world = current_scene.get_node("World")
        route = world.get_node("Travel")
        press("WorldHud/Map")
        await frames(28)
        var atlas := world.get_node("WorldMap")
        click(atlas.Point(5))
    else:
        press("WorldHud/Previous")
    await frames(245)
    check(route.Current==5 and !nest.Morning and nest.CurrentCue!="N22","choose meadow")
    await shot("meadow")
    check(world.get_node("Wish/View").Prompt=="Home","first house invitation")
    var ball := world.get_node("Meadow/Ball/RedBall") as Node3D
    var lens := world.get_node("Camera") as Camera3D
    var where := lens.unproject_position(ball.global_position)
    mouse(where,true)
    OS.delay_msec(535)
    await frames(12)
    mouse(where,false)
    await frames(20)
    check(ball.global_position.y>1.15,"pop at meadow")
    await frames(175)
    await flush()
    check(read_save().Life.Preferences.ToyDiscovered,"pet cheered at child pop")
