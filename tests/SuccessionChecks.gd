extends "RewardChecks.gd"

func rebind() -> void:
    await frames(12)
    world = current_scene.get_node("World")
    nest = current_scene.get_node("Nest")
    pet = world.get_node("Target")
    change = nest.get_node("Change")

func exercise(previous: Dictionary) -> void:
    change = nest.get_node("Change")
    if folder.contains("-next03-"):
        await next_egg(previous)
    else:
        await visitors(previous)
    print("03-07/Succession failures=",failures)

func stroke() -> void:
    var p: Vector2 = nest.EggPoint
    mouse(p,true)
    drag(p+Vector2(45,0))
    drag(p-Vector2(45,0))
    mouse(p,false)
    await flush()

func check_gift_flight() -> void:
    var cradle := world.get_node("Layout/Grove/Scenery/WonderTree/Nest")
    var shell := cradle.get_node("Egg") as Node3D
    var parent := cradle.get_node("EggGift/FirstButterfly") as Node3D
    var parts: Array[MeshInstance3D] = []
    for part in parent.find_children("*","MeshInstance3D",true,false):
        if part.name.begins_with("Butterfly"): parts.append(part)
    check(parts.size()==7,"both wings, chest and four limbs")
    var gap := INF
    var count := 0
    for i in 390:
        await process_frame
        if !is_instance_valid(parent) or !shell.visible: continue
        count += 1
        # A separating plane normal to the line from the shell to each transformed mesh box.
        # Sample in nest coordinates so camera framing cannot hide penetration.
        var inv: Transform3D = cradle.global_transform.affine_inverse()
        var radius := shell.scale.x
        gap = minf(gap,parent.position.distance_to(shell.position)-.26-.62*radius)
        for part in parts:
            var xf := inv * part.global_transform
            var bounds := part.get_aabb()
            var delta := xf*bounds.get_center()-shell.position
            var axis := delta.normalized()
            var extent := (xf.basis.transposed()*axis).abs().dot(bounds.size)*.5
            var local := shell.basis.transposed()*axis
            var support := (local*Vector3(.46,.62,.46)).length()
            gap = minf(gap,delta.length()-extent-support)
        if i in [125,165,205,245,285,325,355]: await shot("gift-"+str(i))
    print("egg gift samples=",count," minimum clearance=",gap)
    check(count>160 and gap>0,"egg gift clearance")

func next_egg(old: Dictionary) -> void:
    var entry := int(old.Life.Phase)
    if entry == 12:
        await frames(190)
        await tap(9)
        check(read_save().Pictures.Bedroom == null and read_save().Catalog == old.Catalog, "walls reset")
        await tap(20)
        await frames(60)
        await tap(24)
        await tap(26)
        await frames(140)
        await tap(25)
        await frames(110)
        await tap(23)
        await frames(100)
        await tap(26)
        if !phase(18): return
        await shot("closing")
        await tap(5)
        await frames(340)
        await flush()
        await rebind()
        if !phase(19): return
        check(read_save().Life.Story.Generation == 2 and !pet.visible, "next egg committed before dust")
        await frames(125)
        check(nest.MusicCue=="M09","egg dust music")
        await shot("dust")
        return
    var state := read_save()
    check(state.Life.Story == old.Life.Story and state.Life.Color == old.Life.Color and state.Life.Preferences == old.Life.Preferences,"same next pet")
    check(state.Life.Rewards == old.Life.Rewards and state.Life.Rewards.Wear.Ball != 0,"gift kept")
    check(state.Catalog == old.Catalog and state.Catalog.Originals.size() > 0,"gallery kept")
    if entry == 19:
        check(!pet.visible and state.Cup.Portions == 1 and state.Can.Portions==2 and state.Garden.First.Kind==null
            and state.Orchard.Apples[0]==45 and state.Basket.Counts[0]=="7", "no early reset")
        await check_gift_flight()
        await flush()
        if !phase(1): return
        await stroke()
        await stroke()
        check(nest.Steps == 2, "two cracks")
        await shot("cracks")
        await memory_tap(1)
        await shot("sun")
        await memory_tap(9)
        var album := world.get_node("Album")
        check(album.Opened, "drawing album between generations")
        click(album.BackPoint())
        await flush()
        await frames(24)
        check(!album.Opened, "return to sunshine")
        await memory_tap(4)
        check(read_save().Life.Rewards.Editing,"editor after closing album")
        await memory_tap(40)
        await memory_tap(70)
        await memory_tap(26)
        check(read_save().Life.Rewards.Places.size()==1, "arranged flower in between")
        check(!pet.visible and read_save().ActiveSeconds == 0, "no care in the garden")
        return
    if entry == 1:
        check(nest.Steps == 2, "no auto hatch")
        await memory_tap(2)
        await stroke()
        if !phase(2): return
        await frames(640)
        await flush()
        await rebind()
        if !phase(3): return
        check(nest.CurrentCue=="N05","naming help after generation refresh")
        var born := read_save()
        check(born.Can.Site==0 and born.Garden.First.Kind==0 and born.Orchard.Apples[0]==0
            and born.Basket.Counts[0]=="0" and born.Basket.Counts[12]=="3","new supplies only on birth")
        check(born.DaysLived==old.DaysLived,"profile nights preserved")
        check(born.Pet.Day==1 and born.Cup.Portions>1 and born.ActiveSeconds==0 and born.Draft==null, "new morning")
        check(born.Life.Rewards==old.Life.Rewards and born.Skills==old.Skills, "garden and skills")
        click(nest.Point(5))
        await flush()
        await frames(60)
        await shot("morning")
        return
    check(entry==4 and nest.Phase==4 and pet.visible and state.Pet.Day==1,"second morning continues")

func memory_tap(id: int) -> void:
    click(nest.get_node("Memories").Point(id))
    await flush()
    await frames(4)

func garden_clearance(tree: Node) -> void:
    var friends := tree.get_node("Friends")
    var min_gap := INF
    var initial := pet.position
    for i in 240:
        # Move through the lower row of the previous flight path and back.
        if i>=60: pet.position=initial+Vector3.RIGHT*sin((i-60)*TAU/180.0)*1.25
        await process_frame
        for actor in friends.get_children():
            var center: Vector3=actor.global_position
            var delta := center-pet.global_position
            if Vector2(delta.x,delta.z).length() < 1.45:
                min_gap=minf(min_gap,delta.y-1.95-actor.scale.x*1.35)
    pet.position=initial
    print("R06 clearance above Leaf ",min_gap)
    check(min_gap>=0 and min_gap<INF,"friends clear moving Leaf")

func visitors(old: Dictionary) -> void:
    check(nest.has_node("Memories"),"visitors and branch controls")
    if !nest.has_node("Memories"): return
    var m := nest.get_node("Memories")
    var tree := world.get_node("Layout/Grove/Scenery/WonderTree")
    await frames(90)
    await flush()
    if folder.contains("-buds"):
        var count := int(old.Life.Story.Generation)-1
        await memory_tap(3)
        var last := ceili(count/8.0)
        check(m.Branch==last and tree.Memories==(count-1)%8+1, "full or partial branch")
        if count==9: await shot("ninth")
        if last>1:
            await memory_tap(6)
            check(tree.Memories==8 and m.Branch==last-1,"earlier group still intact")
            if count==9: await shot("first-eight")
            await memory_tap(7)
        await memory_tap(20)
        check(read_save().Life.Visitors.Focus==8*(last-1)+1,"first on selected branch")
        return
    if folder.contains("-crown03-"):
        check(old.Life.Story.Generation==1001,"archive size")
        await archive(m,tree)
        return
    if old.Life.get("Visitors") != null:
        check(m.Reading==9 and m.Branch==2 and m.Guest==9, "open on the same book after restart")
        await memory_tap(11)
        await shot("replace")
        await memory_tap(5)
        check(m.Friends==9 and m.Guest==9, "cancel full replacement")
        await memory_tap(11)
        await memory_tap(12)
        var hearts: Array = read_save().Life.Visitors.Hearts
        check(m.Friends==8 and m.Guest==0 and PackedInt64Array(hearts)==PackedInt64Array([9,2,3,4,5,6,7,8]), "replace, no double")
        await memory_tap(5)
        check(m.Branch==2 and m.Reading==0 and read_save().Life.Visitors.Focus==9,"same flower")
        await memory_tap(21)
        check(m.Friends==9 and m.Guest==10,"other visitor")
        await memory_tap(5)
        await frames(20)
        press("WorldHud/Map")
        await frames(45)
        var atlas := world.get_node("WorldMap")
        click(atlas.Point(5))
        await frames(220)
        await flush()
        check(read_save().Route.Origin.Place==5 and read_save().Life.Visitors.Guest==0, "map departure clears visitor")
        return
    check(m.Friends==8, "eight originals")
    await garden_clearance(tree)
    await memory_tap(74)
    await frames(64)
    var caller := tree.get_node("Friends/Friend3") as Node3D
    var pos := root.get_camera_3d().unproject_position(caller.global_position)
    var unit_at_flower := minf(m.size.x/1100.0,m.size.y/740.0)
    check(read_save().Life.Visitors.Focus==3 and pos.distance_to(m.Point(8))>130*unit_at_flower,"cloud clear of visitor")
    await shot("flower-visit")
    await frames(270)
    await memory_tap(32)
    await memory_tap(35)
    check(read_save().Life.Rewards.Wear.Ball==2,"previously earned toy available to new pet")
    drag(m.Point(3))
    await frames(8)
    check(m.Highlighted and m.Guest==0, "hover without inviting")
    await shot("friends")
    await memory_tap(3)
    check(m.Branch==2 and m.Guest==0, "zoom first")
    await shot("twig")
    await memory_tap(21)
    await frames(65)
    await memory_tap(8)
    check(m.Reading==10 and m.Caption=="Листочек","same name, different story")
    await memory_tap(5)
    for id in [21,20,20]:
        await memory_tap(id)
        check(m.Friends==9 and m.Guest==id-11, "distinct guests by ID, never cloned")
    check(tree.has_node("Friends/Friend10"),"previous visitor flies away before replacement")
    await frames(74)
    check(!tree.has_node("Friends/Friend10") and tree.has_node("Friends/Friend9"),"new guest arrives")
    var unit := minf(m.size.x/1100.0,m.size.y/740.0)
    for id in [6,20,21]:
        check(m.Point(8).distance_to(m.Point(id))>112*unit,"cloud clear of arrows and flower targets")
    await shot("cloud")
    await memory_tap(8)
    check(m.Reading==9 and m.Guest==9 and m.Caption=="Листочек", "book keeps visitor")
    await shot("reading")

func archive(m: Node,tree: Node) -> void:
    for lap in 10:
        var start := Time.get_ticks_usec()
        await memory_tap(3)
        check(m.Branch==125 and tree.Memories==8,"last eight")
        await memory_tap(6)
        check(m.Branch==124 and tree.Memories==8, "previous group")
        await memory_tap(7)
        await memory_tap(31)
        await frames(65)
        check(m.Guest==1000 and m.Friends==9, "last owner")
        await memory_tap(8)
        check(m.Reading==1000 and m.Caption=="Листочек","right history")
        await memory_tap(5)
        check(m.Branch==125 and world.get_node("Travel").Current==6,"return to branch")
        await memory_tap(5)
        await frames(30)
        print("07/archive lap=",lap," ms=",(Time.get_ticks_usec()-start)/1000.0,
            " static_bytes=",OS.get_static_memory_usage()," objects=",Performance.get_monitor(Performance.OBJECT_COUNT),
            " nodes=",Performance.get_monitor(Performance.OBJECT_NODE_COUNT)," friends=",m.Friends)
        check(tree.Memories<=8 and m.Branch==0, "bounded crown")
