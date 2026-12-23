# Isolated --fixed-fps 60 worlds. Use fresh pick26-, drag26-, clock26- and water26- roots.
# Run water26- a second time to verify the remaining seconds after loading.
extends "SpringChecks.gd"

var grove: Node3D
var room: Node3D

func tree(i: int) -> Node3D:
    return grove.get_node("AppleTree" if i==0 else "PearTree")

func slot(i: int, j: int) -> Node3D:
    return tree(i).get_node("Slot"+str(j))

func base(i: int) -> Vector2:
    return camera.unproject_position(tree(i).to_global(Vector3(0,.64,.34)))

func exercise(previous: Dictionary) -> void:
    suite = "02-26/Orchard"
    room = world.get_node("Layout/Orchard")
    grove = room.get_node("Scenery")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    if !tree(0).has_node("Slot7") or !tree(1).has_node("Slot5"):
        check(false,"independent tree slots")
        return
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(15)
    if folder.contains("stages26-"):
        check(tree(0).get_node("Bud0").visible and tree(1).get_node("Bud0").visible,"buds")
        check(tree(0).get_node("Blossom1").visible and tree(1).get_node("Blossom1").visible,"flowers")
        for i in 2:
            check(slot(i,2).scale.x<slot(i,3).scale.x and slot(i,3).scale.x<slot(i,4).scale.x,"sizes")
            var green: Color = slot(i,2).get_node("Whole").get_active_material(0).albedo_color
            var ripe: Color = slot(i,4).get_node("Whole").get_active_material(0).albedo_color
            check(green.g>green.r and green.r<ripe.r*.6,"skin changes")
        var blush: Color = slot(0,3).get_node("Whole").get_active_material(0).albedo_color
        check(blush.g>.65 and blush.r>.75,"apple turns golden before red")
        await shot("stages")
        press("Map")
        await frames(28)
        await shot("map")
        var miniature := atlas.get_node("Diorama/Orchard/Scenery")
        check(miniature.get_node("PearTree/Blossom1").visible,"flower on map")
        check(miniature.has_node("PicnicBasket/Treat0"),"shared basket on blanket")
        return
    if !previous.is_empty():
        check(route.Current==4 and can.Portions==1,"restored garden")
        var elapsed: float = previous.Orchard.Pears[0]-grove.Remaining(1,0)
        # TransferChecks waits 110 frames after Continue, plus 15 to settle a visible window.
        var active_frames := 110 if DisplayServer.get_name()=="headless" else 125
        check(abs(elapsed-active_frames/60.0)<.025 and grove.Remaining(1,0)>50,"only active frames elapsed")
        var green: Color = slot(1,0).get_node("Whole").get_active_material(0).albedo_color
        var ripe: Color = slot(1,1).get_node("Whole").get_active_material(0).albedo_color
        check(green.g>green.r and green.r<ripe.r*.6,"independent pear skins")
        check(slot(1,0).visible and slot(1,0).scale.x<slot(1,1).scale.x*.57,"small green pear")
        var pear_time: float = grove.Remaining(1,0)
        if can.Selected: click(handle())
        click(point(slot(1,0)))
        await frames(4)
        check(grove.Remaining(1,0)<=pear_time and slot(1,0).visible,"green pear cannot be picked")
        await shot("resumed")
        check(slot(0,0).visible and !slot(0,1).visible,"two apple ages")
        return
    await map_to(4)
    for i in 2:
        for j in (8 if i==0 else 6):
            check(slot(i,j).visible and root.get_visible_rect().grow(-22).has_point(point(slot(i,j))),"initial fruit")
    await shot("orchard")
    if folder.contains("refresh26-"):
        click(handle())
        click(base(1))
        await frames(67)
        check(can.Portions==3 and tree(1).get_node("Spray0").visible,"refresh spark")
        await shot("spark")
        await frames(51)
        check(tree(1).get_node("Spray2").visible,"refresh drops")
        await shot("refresh")
        await frames(30)
        for j in 6:
            check(slot(1,j).visible and grove.Remaining(1,j)==0,"no shake on refresh")
    elif folder.contains("meal26-"):
        click(point(apple_at(room)))
        click(point(head))
        await frames(7)
        await collect(1,0)
    elif folder.contains("overlap26-"):
        button(handle(),true)
        move(body(room,true),true)
        button(body(room,true),false)
        await frames(7)
        check(can.Portions==4,"drag to basket saves water")
    elif folder.contains("handle26-"):
        click(handle())
        await open(room,true)
        check(can.Portions==4,"basket handle is not a tree")
    elif folder.contains("clock26-"):
        await clock_case()
    elif folder.contains("water26-"):
        await water_case()
    else:
        await picking(folder.contains("drag26-"))

func collect(i: int, j: int, drag := false) -> void:
    var at := point(slot(i,j))
    if drag:
        button(at,true)
        move(at+Vector2(12,21),true)
        move(body(room,true),true)
        button(body(room,true),false)
    else:
        click(at)
        click(body(room,true))
    await frames(5)
    check(!slot(i,j).visible and tree(i).get_node("Bud"+str(j)).visible,"pick "+str([i,j]))

func picking(drag: bool) -> void:
    for i in 2:
        for j in (8 if i==0 else 6):
            await collect(i,j,drag)
            if failures: return
    await shot("picked")
    for frame in 160:
        var data := read_save()
        if data.has("Orchard") and data.Basket.Counts[12]=="11" and data.Basket.Counts[13]=="6":
            check(data.Basket.Outside.is_empty() and data.Can.Portions==4,"stock")
            return
        OS.delay_msec(9)
        await process_frame
    check(false,"fourteen stored")

func clock_case() -> void:
    await collect(0,0)
    await frames(205)
    await collect(1,0)
    key(KEY_SPACE)
    var left: float = grove.Remaining(0,0)
    await frames(100)
    check(paused and grove.Remaining(0,0)==left,"pause")
    key(KEY_SPACE)
    press("Map")
    await frames(28)
    left = grove.Remaining(0,0)
    await frames(95)
    check(atlas.Opened and grove.Remaining(0,0)==left,"map freezes trees")
    check(atlas.get_node("Diorama/Orchard/Scenery/AppleTree/Bud0").visible,"map bud")
    await shot("map")
    click(atlas.Point(2))
    await travel(2)
    await frames(3600)
    check(grove.Remaining(0,0)==0 and grove.Remaining(1,0)>17,"different clocks in studio")
    await map_to(4)
    check(slot(0,0).visible and grove.Remaining(1,0)>0,"return without reset")
    await frames(1900)
    check(grove.Remaining(1,0)==0 and slot(1,0).visible,"ripe pear")

func water_case() -> void:
    await collect(0,0)
    await collect(1,0)
    click(handle())
    click(base(0))
    await frames(35)
    check(can.Portions==3 and grove.Remaining(0,0)<30 and grove.Remaining(1,0)>88,"one portion")
    check(can.get_node("Model").rotation.z > 1, "can stays tilted while watering tree")
    await shot("pour")
    click(point(slot(0,6)))
    await frames(153)
    check(can.Portions==2 and slot(0,0).visible and slot(0,6).visible,"second watering")
    click(handle())
    await collect(0,1)
    button(handle(),true)
    move(base(1),true)
    await frames(175)
    button(base(1),false)
    await frames(5)
    check(can.Portions==1 and grove.Remaining(1,0)>50 and grove.Remaining(1,0)<60,"hold over pear")
    check(grove.Remaining(0,1)>55,"new apple gets no extra water")
    await shot("mixed")
    for frame in 145:
        var data := read_save()
        if data.has("Orchard") and data.Can.Portions==1:
            check(data.Orchard.Apples[0]==0 and data.Orchard.Pears[0]>50,"joint save")
            return
        OS.delay_msec(8)
        await process_frame
    check(false,"watering saved")
