# --fixed-fps 60. Fresh worlds draw35-, watch35-, land35-, visit35-, request35-, route35-. Run resume35- twice.
extends "NeedsChecks.gd"

var flies: Node3D
var router: Node
var pet: Node3D

func fly(i: int) -> Node3D:
    return flies.get_node("Firefly"+str(i))

func exercise(previous: Dictionary) -> void:
    suite = "02-35/Fireflies"
    current_scene.set_process(false)
    meadow = world.get_node("Meadow")
    pet = world.get_node("Target")
    router = world.get_node("PointerRouter")
    flies = world.get_node_or_null("Fireflies")
    check(flies!=null,"evening insects in world")
    if !flies: return
    if !previous.is_empty():
        check(previous.ActiveSeconds>=600 and flies.visible,"evening resumes")
        check(!flies.Watching and !flies.Held and flies.TrailCount==0 and router.CapturedId==0,"no persisted gesture")
        return
    move(Vector2(160,700))
    var request := folder.contains("request35-")
    await step(570 if request else 595)
    check(!flies.visible and !flies.Watching,"daytime")
    await step(31 if request else 5)
    await frames(46)
    check(flies.visible and !flies.Watching,"evening alone is not rest")
    if folder.contains("route35-"):
        await interrupt_route()
    elif request:
        hints = world.get_node("Wish/View")
        cloud = hints.get_node("Cloud")
        var prompt: String = hints.Prompt
        check(prompt!="" and cloud.visible,"visible request")
        await frames(1300)
        expect(prompt)
        check(flies.Perch=="","do not interrupt a request")
    elif folder.contains("visit35-"):
        await step(6)
        for i in 4800:
            if flies.Perch!="": break
            await process_frame
        check(flies.Perch=="Nose" and !flies.Watching,"spontaneous visit is not a rest gesture")
        await frames(130)
        check(flies.Perch=="","automatic departure")
    elif folder.contains("resume35-"):
        button(point(fly(0)),true)
        move(Vector2(550,210),true)
        move(Vector2(760,240),true)
        await frames(2)
        check(flies.Held and flies.TrailCount>0,"active stroke before saving")
        key(KEY_SPACE)
        for i in 150:
            await process_frame
            OS.delay_msec(6)
            if read_save().get("ActiveSeconds",0)>=600: return
        check(false,"evening saved")
    elif folder.contains("watch35-"):
        await watch()
    elif folder.contains("land35-"):
        await land()
    else:
        await draw_pattern()

func interrupt_route() -> void:
    var marker := world.get_node("Destination")
    click(camera.unproject_position(Vector3(1.6,0,1.95)))
    await frames(30)
    var at := pet.global_position
    check(marker.visible,"directed walk")
    button(point(fly(1)),true)
    var nose := pet.find_child("Nose",true,false) as Node3D
    move(point(nose),true)
    await frames(32)
    check(flies.Watching and !marker.visible and pet.global_position.distance_to(at)<.03,"guided flight interrupts walking")
    button(point(nose),false)
    await frames(23)
    check(flies.Perch=="Nose","land after walking")
    var house := world.get_node("HouseView")
    click(house.PassagePoint("House"))
    await frames(7)
    check(house.Opened and !flies.visible and flies.TrailCount==0,"cutaway clears effect "+str(house.Opened))

func draw_pattern() -> void:
    await shot("evening")
    var start := point(fly(0))
    click(start)
    await frames(6)
    check(flies.Watching and flies.Flash>0 and !flies.Held,"flash")
    await shot("flash")
    await frames(55)
    check(point(fly(0)).distance_to(start)>40,"fly away")
    button(point(fly(1)),true)
    await frames(4)
    check(flies.Held and router.CapturedId==fly(1).get_instance_id(),"background capture")
    var extent := root.get_visible_rect().size
    var pos := Vector2.ZERO
    for i in 95:
        var a := TAU*i/94
        pos = extent*Vector2(.5+.26*sin(a),.325-.15*sin(2*a))
        move(pos,true)
        await process_frame
    check(flies.TrailCount>40 and flies.Held and point(fly(1)).distance_to(pos)<4,"follow and trace")
    check(!route.InTransit and route.Current==5,"no swipe")
    await shot("pattern")
    var arrow: Vector2 = current_scene.get_node("WorldHud/Next").get_global_rect().get_center()
    move(arrow,true)
    await frames(8)
    OS.delay_msec(850)
    move(arrow,true)
    button(arrow,false)
    await frames(8)
    check(!route.InTransit and route.Current==5 and !flies.Held,"no transfer at arrow")
    await map_to(3)
    check(!flies.visible and !flies.Watching and router.CapturedId==0 and flies.TrailCount==0,"map clears trace")
    await map_to(5)
    check(flies.visible and !flies.Held,"evening again")
    button(point(fly(0)),true)
    move(Vector2(355,310),true)
    key(KEY_ESCAPE)
    await frames(4)
    check(!paused and !flies.Held and router.CapturedId==0,"cancel")
    button(point(fly(2)),true)
    move(Vector2(930,400),true)
    key(KEY_SPACE)
    await frames(5)
    check(paused and !flies.Held and router.CapturedId==0,"pause releases")
    key(KEY_SPACE)
    await frames(150)
    check(flies.TrailCount==0 and !flies.Watching,"trail fades")

func watch() -> void:
    click(point(apple_at(meadow)))
    click(point(head))
    await frames(78)
    click(mug(meadow))
    click(point(head))
    await frames(78)
    click(point(head))
    await frames(68)
    button(point(fly(1)),true)
    await frames(10)
    check(flies.Watching and flies.Held,"explicit observation")
    var before: float = world.Fatigue
    await step(60)
    check(absf(world.Fatigue-before+30)<.001,"one minute observation")
    key(KEY_SPACE)
    for i in 150:
        await process_frame
        OS.delay_msec(6)
        var data := read_save()
        if data.has("Prompts") and data.ActiveSeconds>650:
            check(data.Ate and data.Drank and data.Prompts.Thirst==30 and data.Prompts.Hunger==30,"both clocks half")
            return
    check(false,"saved observation")

func land() -> void:
    for part in ["Nose","SproutL","SproutR"]:
        var target := pet.find_child(part,true,false) as Node3D
        button(point(fly(0)),true)
        move(point(target),true)
        await frames(5)
        button(point(target),false)
        await frames(24)
        check(flies.Perch==part,"land "+part)
        move(Vector2(130,100))
        await shot(part)
        if part=="Nose":
            for eye in ["SoftFaceL","SoftFaceR"]:
                var mesh := pet.find_child(eye,true,false) as MeshInstance3D
                var shape := "LookLeft" if eye=="SoftFaceL" else "LookRight"
                check(mesh.get_blend_shape_value(mesh.find_blend_shape_by_name(shape))>.5,"converge "+eye)
        var p := point(target)
        button(p,true)
        await frames(2)
        check(router.CapturedId==pet.get_instance_id() and !flies.Held and flies.Perch=="","pet takes priority "+part)
        button(p,false)
        await frames(92)
