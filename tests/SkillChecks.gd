# --fixed-fps 60. Run learn43- and night43- twice in separate marked worlds.
# Single runs: miss43-, click43-, motion43-, bank43-, play43-.
extends "NightChecks.gd"

func exercise(previous: Dictionary) -> void:
    suite = "02-43/"+mode
    bind_bed()
    meadow = world.get_node("Meadow")
    if mode=="play43":
        await play_freely()
        return
    if mode=="night43":
        if !previous.is_empty():
            check(previous.DaysLived==1 and hints.LearnedCount==2,"skills at sunrise after restart")
            return
        night = room.get_node("Night")
        hud = current_scene.get_node("WorldHud")
        move(Vector2(160,700))
        await map_to(0)
        await walk()
        await sleep_now(0)
        await finish_day(1)
        check(hints.LearnedCount==2,"skills survive the night")
        return
    if mode=="bank43":
        await map_to(3)
        bank = world.get_node("Layout/Spring")
        click(camera.unproject_position(bank.to_global(Vector3(0,1.15,0))))
        await travel(3)
        check(route.AtSpring,"at spring")
        click(camera.unproject_position(bank.to_global(Vector3(-3.82,0,3.8))))
        await travel(3)
        check(!route.AtSpring,"back at pots")
        click(point(world.get_node("Layout/Pots/Scenery/Pot1/Slot0")))
        await frames(4)
        click(point(head))
        for i in 200:
            await process_frame
            OS.delay_msec(6)
            var data := read_save()
            if data.get("Ate",false):
                check(data.Skills.FeedClick.Count==1,"first save records the bite and skill together")
                return
        check(false,"no bite on disk")
        return
    if mode in ["miss43","motion43","click43"]:
        await difficulty()
        return
    if !previous.is_empty():
        check(hints.LearnedCount==1 and previous.has("Skills"),"restore click feeding")
        if !previous.has("Skills"): return
        check(previous.Skills.FeedClick.Count==3 and previous.Skills.FeedClick.Solo,"three meals")
        check(previous.Skills.FeedDrag.Count==0,"drag still new")
        var mouth := pet.find_child("Mouth",true,false) as Node3D
        button(point(apple_at(meadow)),true)
        move(point(mouth),true)
        await frames(77)
        button(point(mouth),false)
        await frames(85)
        var data := await flush_skills()
        check(data.get("FeedDrag",{}).get("Count")==1 and data.FeedClick.Count==3,"drag after restart")
        return
    for i in 3:
        var apple := apple_at(meadow)
        if !apple:
            check(false,"available apple")
            return
        click(point(apple))
        click(point(head))
        if i==0:
            await frames(420)
        else:
            await frames(74)
            click(point(head))
            await frames(80)
        var skills := await flush_skills()
        if skills.is_empty(): return
        check(skills.FeedClick.Count==i+1 and skills.FeedClick.Solo,"one success per meal "+str(i+1))
        key(KEY_SPACE)
        await frames(6)

func flush_skills() -> Dictionary:
    key(KEY_SPACE)
    for i in 120:
        OS.delay_msec(6)
        await process_frame
        var data := read_save()
        if data.has("Skills"): return data.Skills
    check(false,"skills on disk")
    return {}

func play_freely() -> void:
    for i in 4:
        var hand_at := point(head)+Vector2.UP*17
        button(hand_at,true)
        move(hand_at+Vector2.RIGHT*20,true)
        await frames(10)
        button(hand_at,false)
        await frames(8)
    await frames(165)
    check(hints.Stage=="None" and hints.LearnedCount==1,"repeated petting")
    var ball := meadow.get_node("Ball")
    for i in 3:
        var from := point(ball)
        button(from,true)
        var to := from+Vector2.LEFT*45
        move(to,true)
        await frames(10)
        button(to,false)
        await frames(20)
    await frames(175)
    check(hints.Stage=="None" and hints.LearnedCount==1,"playing with ball physics")
    await map_to(1)
    var tap := kitchen.get_node("Furniture/Daisy/TapLeaf/Press")
    for i in 6:
        click(point(tap))
        await frames(15)
    await frames(165)
    check(hints.Stage=="None" and hints.LearnedCount==1,"free water play")
    await map_to(2)
    var stand := world.get_node("Layout/Studio/Scenery/Easel")
    click(point(stand.get_node("Canvas")))
    await frames(65)
    var tools := stand.get_node("Tools/Palette")
    check(stand.Opened,"easel open")
    for i in 4:
        click(tools.ToolPoint(11+i%3))
        click(stand.PaperRect().get_center())
    await frames(175)
    check(hints.Stage=="None" and hints.LearnedCount==1 and tools.InkIndex==8,"sponge play")

func difficulty() -> void:
    var hand := hints.get_node("Hand") as TextureRect
    var mouth := pet.find_child("Mouth",true,false) as Node3D
    for i in 3:
        click(point(apple_at(meadow)))
        key(KEY_ESCAPE)
        await frames(6)
    await frames(160)
    check(!hand.visible and hints.Stage=="None","cancellation is not a miss")
    for i in 5:
        var apple := apple_at(meadow)
        if i==2:
            click(point(apple))
            click(point(apple))
        if mode=="click43":
            click(point(apple))
            click(point(head)+Vector2.LEFT*root.get_visible_rect().size.y*.1025)
            await frames(7)
            if i<4: check(hints.Stage=="None","no early click correction")
            continue
        var near := point(mouth)+Vector2(12,0)
        button(point(apple),true)
        check(world.get_node("PointerRouter").CapturedId==apple.get_instance_id(),"fruit remains reachable")
        move(near,true)
        await frames(3)
        button(near,false)
        await frames(7)
        if i<4: check(hints.Stage=="None","no early correction")
    check(hints.Stage=="Highlight","help after third near miss")
    if mode=="motion43":
        for i in 175:
            move(Vector2(170+i,680))
            await process_frame
        check(!hand.visible,"no demonstration while exploring")
        return
    await shot("target")
    await frames(83)
    check(hints.Stage=="Sparkles","sparkles before hand")
    await shot("sparks")
    await frames(110)
    check(hints.Stage=="Demo" and hand.visible and hand.mouse_filter==Control.MOUSE_FILTER_IGNORE,"passive hand")
    if DisplayServer.get_name()!="headless" and mode=="miss43":
        var cursor := current_scene.get_node("Hand/Glove")
        check(!cursor.is_visible_in_tree() or cursor.modulate.a<.2,"avoid overlapping gloves at the mouth")
    await shot("gesture")
    check(hints.LearnedCount==0 and !world.get_node("PointerRouter").CapturedId,"no synthetic action")
    if mode=="click43":
        click(point(apple_at(meadow)))
        click(point(head))
        await frames(87)
        var learned := await flush_skills()
        if !learned.is_empty(): check(learned.FeedClick.Count==1 and !learned.FeedClick.Solo,"guided clicks")
        return
    button(point(apple_at(meadow)),true)
    check(!hand.visible,"gesture stops instantly")
    await frames(2)
    if DisplayServer.get_name()!="headless":
        var active := current_scene.get_node("Hand/Glove")
        var fading := current_scene.get_node("Hand/Previous")
        var opacity: float = active.modulate.a+(fading.modulate.a if fading.visible else 0)
        check(opacity>.35,"real cursor restored during pose transition")
    move(point(mouth),true)
    await frames(78)
    button(point(mouth),false)
    await frames(190)
    check(!hand.visible and hints.LearnedCount==1,"success clears assistance")
    var skills := await flush_skills()
    if !skills.is_empty(): check(skills.FeedDrag.Count==1 and !skills.FeedDrag.Solo,"guided success")
