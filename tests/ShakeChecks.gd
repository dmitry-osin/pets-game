# Isolated --fixed-fps 60 worlds, one fresh Pets-test-<case>27-* folder per case.
# Run restart twice, with the same folder.
extends "OrchardChecks.gd"

func loose() -> Array:
    var items := []
    for item in room.get_node("Basket").get_children():
        if (item.name.begins_with("Apple") or item.name.begins_with("Pear")) and int(str(item.name))>3:
            items.append(item)
    return items

func shake(i: int, strength: int) -> void:
    var p := base(i)
    button(p,true)
    if strength>1:
        move(p+Vector2.RIGHT*115,true)
        await frames(10)
        check(abs(tree(i).rotation.z)>.02,"trunk follows hand")
        check(loose().is_empty(),"wait for release")
        await shot("pull")
    if strength>2:
        move(p+Vector2.LEFT*115,true)
        await frames(12)
    button(p,false)
    await frames(4)

func exercise(previous: Dictionary) -> void:
    suite = "02-27/Shake"
    room = world.get_node("Layout/Orchard")
    grove = room.get_node("Scenery")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    if DisplayServer.get_name()!="headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(15)
    # Seed reserved with three berry kinds plus a pear; full with 14 loose apples, first selected.
    if folder.contains("reserved27-"):
        if !await open(room,true): return
        click(panel.Point(13))
        await frames(3)
        click(base(0))
        await frames(30)
        var data := await saved(4,false,31)
        check(!data.is_empty() and !data.Basket.Outside.is_empty(),"pear reservation survives")
        return
    if folder.contains("full27-"):
        click(base(0))
        await frames(120)
        var data := {}
        for frame in 140:
            data = read_save()
            if data.has("Orchard") and data.Orchard.Apples[0]>0: break
            OS.delay_msec(9)
            await process_frame
        check(data.has("Orchard") and data.Choice==5 and data.Orchard.Apples[0]>0,"harvest committed")
        check(!data.is_empty() and data.Basket.Outside.size()==14,"full orchard")
        if !data.is_empty():
            check(data.Basket.Outside[0].Id==previous.Basket.Outside[0].Id and
                data.Basket.Outside[1].Id!=previous.Basket.Outside[1].Id,"protect selected, evict oldest free")
        return
    if !previous.is_empty():
        check(route.Current==4 and loose().size()==previous.Basket.Outside.size(),"resume count")
        for item in loose(): check(item.position.y<.45,"no replay")
        await frames(50)
        var data := read_save()
        check(data.Basket.Outside==previous.Basket.Outside,"same ids and coordinates")
        return
    await map_to(4)
    if folder.contains("burst27-"):
        # All slots can be in flight if the next press arrives before the first physics tick.
        for j in 8: click(base(0))
        for j in 6: click(base(1))
        check(loose().size()==14,"all airborne")
        var p := point(apple_at(room))
        button(p,true)
        move(p+Vector2(20,65),true)
        await frames(6)
        var data := {}
        for frame in 140:
            data = read_save()
            if !data.is_empty() and data.Basket.Outside.size()==14 and data.Basket.Outside[13].Kind==12: break
            OS.delay_msec(9)
            await process_frame
        check(!data.is_empty() and data.Choice==0 and data.Basket.Outside.size()==14 and
            data.Basket.Outside[13].Kind==12 and data.Basket.Counts[12]=="3","safe snapshot during extraction")
        button(p+Vector2(20,65),false)
        await frames(150)
        var apples := room.get_node("Basket").find_children("Apple*","Node3D",false,false)
        var pears := room.get_node("Basket").find_children("Pear*","Node3D",false,false)
        check(apples.size()+pears.size()==17,"no phantom fruit")
        return
    var i := 1 if folder.contains("pull27-") else 0
    var strength := 2 if i==1 else (1 if folder.contains("click27-") else 3)
    if folder.contains("cancel27-"):
        var p := base(0)
        button(p,true)
        move(p+Vector2.RIGHT*140,true)
        await frames(10)
        key(KEY_SPACE)
        await frames(6)
        button(p,false)
        key(KEY_SPACE)
        await frames(90)
        check(loose().is_empty() and slot(0,0).visible,"pause cancels without harvest")
        return
    var before := slot(i,0).scale.x
    await shake(i,strength)
    var n := loose().size()
    check(n>=strength and n<=strength+1 and route.Current==4,"single harvest "+str(n))
    if n==0: return
    var first: Node3D = loose()[0]
    check(first.scale.x>before*.86,"smooth transition from crown")
    var start := first.global_position
    check(start.y>1.3 and !slot(i,0).visible,"detached above ground")
    await frames(14)
    await shot("fall")
    check(first.global_position.y<start.y and abs(first.rotation.x)>.01,"fall and spin")
    if folder.contains("restart27-"):
        for frame in 35:
            var data := read_save()
            if !data.is_empty() and data.Basket.Outside.size()==n:
                check(first.global_position.y>.5 and data.Orchard.Apples[0]>59,"saved while airborne")
                return
            OS.delay_msec(10)
            await process_frame
        check(false,"no detach snapshot")
    elif folder.contains("leave27-"):
        await map_to(2)
        await map_to(4)
        check(loose().size()==n and first.global_position.y<.45,"return at rest")
    elif folder.contains("select27-"):
        click(point(first))
        await frames(100)
        var data := await saved(4,false,5)
        check(!data.is_empty() and data.Basket.Outside.size()==n,"same fruit selected after flight")
        check(first.scale.is_equal_approx(Vector3.ONE) and first.global_position.y<.55,"no midair selection")
        click(body(room,true))
        await frames(15)
        check(loose().size()==n-1,"second click returns caught fruit")
    elif folder.contains("catch27-"):
        var p := point(first)
        button(p,true)
        var held := first.global_position
        await frames(7)
        check(first.global_position.is_equal_approx(held),"grab freezes flight")
        move(p+Vector2(70,170),true)
        move(body(room,true),true)
        button(body(room,true),false)
        await frames(105)
        check(loose().size()==n-1,"catch and return once")
        for frame in 140:
            var data := read_save()
            if !data.is_empty() and data.Basket.Counts[12]=="4" and data.Basket.Outside.size()==n-1:
                return
            OS.delay_msec(9)
            await process_frame
        check(false,"saved caught fruit")
    else:
        var bounce := false
        var squash := false
        var y := first.global_position.y
        var impact := Vector3.ZERO
        for frame in 110:
            await process_frame
            var pos := first.global_position
            check(pos.y>.08 and abs(pos.x)<4.8 and abs(pos.z)<3,"bounds")
            if pos.y>y+.001: bounce = true
            if first.scale.y<first.scale.x*.88:
                if !squash: impact = pos
                squash = true
            y = pos.y
        check(bounce and squash and first.scale.is_equal_approx(Vector3.ONE),"bounce and settle")
        var travel_after := first.global_position.distance_to(impact)
        check(travel_after<1.0 if i==1 else travel_after>1.0,"short pear wobble or long apple roll")
        if can.visible:
            for item in loose():
                var offset: Vector3 = item.global_position-can.global_position
                check(Vector2(offset.x,offset.z).length()>.9,"clear of watering can")
        await shot("landed")
        if folder.contains("play27-"):
            var rests := loose().map(func(f): return f.global_position)
            var sniffed := false
            var nudged := false
            for frame in 900:
                await process_frame
                if world.get_node("Target/Activity").Current=="Sniff": sniffed = true
                for j in n:
                    if loose()[j].global_position.distance_to(rests[j])>.21: nudged = true
                if nudged:
                    await shot("play")
                    break
            check(sniffed and nudged and loose().size()==n,"sniff and nudge")
        elif folder.contains("rock27-"):
            for count in 9:
                click(base(0))
                await frames(105)
            check(loose().size()==8 and route.Current==4,"only ripe fruit")
            for j in 8: check(grove.Remaining(0,j)>0,"no double harvest")
