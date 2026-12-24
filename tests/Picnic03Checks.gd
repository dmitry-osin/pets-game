extends "EdgeTransferChecks.gd"

func exercise(previous: Dictionary) -> void:
    suite = "03-02/Picnic"
    var grove := world.get_node_or_null("Layout/Grove")
    check(grove != null and !grove.has_node("Ball"), "grove without a second ball")
    if !grove: return
    var meadow := world.get_node("Meadow")
    hud = current_scene.get_node("WorldHud")
    right = hud.get_node("Next").get_global_rect().get_center()
    if folder.contains("picnicfull03"):
        await overflow(grove)
        return
    if folder.contains("leaf03"):
        await carry_leaf(grove)
        return
    if previous.Version == 22:
        var apple := apple_at(meadow)
        check(route.Current==5 and apple!=null and apple.get_node("Bite1").visible,"bitten apple")
        if !apple: return
        mouse(point(apple),true)
        drag(right)
        await wait_ms(475)
        check(!route.InTransit and hud.get_node("EdgeRing").visible,"edge preview")
        drag(Vector2(640,140))
        await frames(10)
        check(!route.InTransit and !hud.get_node("EdgeRing").visible,"withdraw before confirmation")
        space()
        mouse(right,false)
        await frames(10)
        check(paused,"cancel held fruit")
        space()
        await frames(45)
        var stable := await saved(5,false,5)
        if stable.is_empty(): return
        check(stable.Basket.Counts==previous.Basket.Counts and stable.Basket.Outside.size()==2,"cancel preserves stock")
        check(stable.Basket.Outside[0].Id==previous.Basket.Outside[0].Id and stable.Basket.Outside[0].Remaining==3,"cancel keeps bite")
        press("Next")
        paused = true
        var pending := await saved(6,true,5)
        if !pending.is_empty():
            check(pending.Basket.Outside==stable.Basket.Outside and !pending.Ate,"original inventory until arrival")
        return

    var fruit := apple_at(grove)
    check(previous.Route.InTransit and route.Current==6 and !route.InTransit,"resume in grove")
    check(fruit!=null and apple_at(meadow)==null,"unique apple")
    if !fruit: return
    var arrived := await saved(6,false,5)
    if arrived.is_empty(): return
    check(fruit.get_node("Bite1").visible and arrived.Basket.Outside[-1].Id==previous.Basket.Outside[0].Id,"bite and identity")
    check(!arrived.Ate and !arrived.Drank and arrived.Route.Visits==255,"no automatic care")
    await shot("apple")
    click(point(head))
    await frames(91)
    check(fruit.get_node("Bite2").visible,"one more bite")
    click(point(fruit))
    await frames(85)
    await map_to(5)
    var berry := meadow.get_node("Basket").find_child("Strawberry*",false,false) as Node3D
    check(berry!=null,"berry in meadow")
    if !berry: return
    click(point(berry))
    press("Map")
    await frames(28)
    check(atlas.has_node("Diorama/TravelItem"),"selected berry on map")
    await shot("berry-map")
    click(atlas.Point(6))
    await travel(6)
    var snack := await saved(6,false,6)
    if snack.is_empty(): return
    check(snack.Ate and !snack.Drank and snack.Basket.Outside.size()==2,"food mark only")
    check(snack.Basket.Outside[0].Remaining==2 and snack.Basket.Outside[1].Id==previous.Basket.Outside[1].Id,"both fruits accounted for")
    click(point(head))
    await frames(430)
    await map_to(1)
    click(mug(kitchen))
    await map_to(6)
    var cup := grove.get_node("Cup")
    check(cup.visible and cup.Level==.25 and !kitchen.get_node("Cup").visible,"one last sip")
    await shot("cup")
    click(mug(grove))
    await frames(40)
    check(cup.visible and cup.Level==.25 and !kitchen.get_node("Cup").visible,"cancel leaves water beside pet")
    await map_to(1)
    check(!cup.visible and kitchen.get_node("Cup").visible and cup.Level==.25,"unused water returns")
    click(mug(kitchen))
    press("Previous")
    await travel(0)
    press("Previous")
    await travel(6)
    check(cup.visible and cup.Level==.25,"cup by arrows")
    click(point(head))
    await frames(210)
    check(!cup.visible and kitchen.get_node("Cup").visible and cup.Level==0,"empty mug returned")
    await map_to(5)
    press("Next")
    await travel(6)
    var result := await saved(6,false,0)
    if result.is_empty(): return
    check(result.Ate and result.Drank and result.Cup.Portions==0 and result.Basket.Outside.size()==1,"care on re-entry")
    check(result.Basket.Outside[0].Place==6 and result.Basket.Outside[0].Remaining==2,"apple stays")
    # The first confirmed apple bite reveals exactly one previously unknown preference.
    var expected: Dictionary = previous.Life.duplicate(true)
    var discovery: String = snack.Life.Discoveries.Food
    check(!expected.Preferences.FoodDiscovered and discovery!=expected.Discoveries.Food and discovery.length()==36,"first favorite bite")
    expected.Preferences.FoodDiscovered = true
    expected.Discoveries.Food = discovery
    var journal: Dictionary=result.Life.Journal
    check(expected.Journal==null and journal.Story==expected.Story and journal.Works.is_empty(),"picnic journal owner")
    check(journal.Frames.size()==3 and snack.Life.Journal.Frames==journal.Frames.slice(0,1),"first bite retained")
    check(journal.Frames[0].Id==discovery and (int(journal.Frames[0].Marks)&(1<<24))!=0,"discovery recorded with apple")
    for i in journal.Frames.size():
        var frame: Dictionary=journal.Frames[i]
        check(i<3 and frame.Action==[18,6,20][i] and frame.Place.Place==6 and frame.Day==7 and frame.Number==i+1,"picnic memory "+str(i))
    expected.Journal=journal
    check(result.Life==expected and result.Can==previous.Can and result.Ball==previous.Ball,"identity and local toys")

func carry_leaf(grove: Node) -> void:
    var router := world.get_node("PointerRouter")
    var pet := world.get_node("Target") as Node3D
    mouse(point(head),true)
    await wait_ms(285)
    await frames(26)
    check(pet.position.y>.4,"lift on meadow")
    var started := Time.get_ticks_msec()
    drag(right)
    await wait_ms(480)
    check(!route.InTransit and hud.get_node("EdgeRing").visible,"leaf preview")
    await edge_confirm(started)
    check(route.InTransit and route.Target==6,"leaf edge confirmation")
    if !route.InTransit:
        mouse(right,false)
        return
    await travel(6)
    await frames(28)
    check(router.CapturedId==pet.get_instance_id() and pet.position.y>.4,"held after arrival")
    drag(Vector2(root.size)*.55)
    await frames(16)
    mouse(Vector2(root.size)*.55,false)
    await frames(75)
    check(router.CapturedId==0 and absf(pet.position.y)<.01 and route.Current==6,"single landing")
    mouse(point(head),true)
    await wait_ms(290)
    var back: Vector2 = hud.get_node("Previous").get_global_rect().get_center()
    started = Time.get_ticks_msec()
    drag(back)
    await edge_confirm(started)
    check(route.InTransit and route.Target==5,"reverse edge confirmed")
    mouse(back,false)
    await travel(5)
    check(router.CapturedId==0 and absf(pet.position.y)<.01,"release during travel leaves no capture")
    check(!grove.get_node("Basket/Willow").visible and !grove.get_node("Cup").visible,"no second pantry")
    press("Map")
    await frames(25)
    click(atlas.SpringPoint())
    await frames(125)
    var can := world.get_node("Layout/Spring/Can") as Node3D
    click(camera.unproject_position(can.global_position+Vector3.UP*.36))
    await frames(12)
    check(can.Selected,"can selected at spring")
    await map_to(6)
    check(!can.visible and !can.Selected and can.Portions==4,"watering can left at spring")
    var state := await saved(6,false,0)
    if !state.is_empty(): check(state.Can.Site==3 and state.Basket.Outside.size()==2,"objects unchanged")

func edge_confirm(started: int) -> void:
    while !route.InTransit and Time.get_ticks_msec()-started < 1200:
        OS.delay_msec(6)
        await process_frame
    var elapsed := Time.get_ticks_msec()-started
    print(suite," hold_ms=",elapsed," current=",route.Current," target=",route.Target,
        " ring=",hud.get_node("EdgeRing").visible," captured=",world.get_node("PointerRouter").CapturedId)
    check(elapsed>=800 and route.InTransit,"hold through 800 ms")

func overflow(grove: Node) -> void:
    var ids := []
    for i in 7:
        await map_to(1)
        var apple := apple_at(kitchen)
        check(apple!=null,"stock for delivery "+str(i))
        if !apple: return
        click(point(apple))
        await map_to(6)
        var count := mini(i+1,6)
        var state := await saved(6,false,4+count)
        if state.is_empty(): return
        var outside: Array = state.Basket.Outside
        check(outside.size()==count and int(state.Basket.Counts[12])+count==7,"seven apples accounted for")
        if outside.size()!=count: return
        var id: String = outside[-1].Id
        check(!ids.has(id),"new held item")
        ids.append(id)
        if i==6: ids.pop_front()
        for j in count:
            check(outside[j].Id==ids[j] and outside[j].Place==6,"only oldest free apple returned")
        var models := grove.get_node("Basket").find_children("Apple*","Node3D",false,false)
        check(models.size()==count,"no extra models")
        click(point(grove.get_node("Basket").Chosen))
        await frames(26)
    await shot("full")
