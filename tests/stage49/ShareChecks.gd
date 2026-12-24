extends "../TreatChecks.gd"

func exercise(previous: Dictionary) -> void:
    suite = "49/Share"
    if folder.contains("sour49"):
        room = world.get_node("Meadow")
        var nose = world.get_node("Target").find_child("ButtonNose", true, false)
        nose_rest = nose.position.z
        var lemon: Node3D
        if previous.Basket.Outside.is_empty():
            if !await open(room): return
            click(panel.Point(7))
            lemon = room.get_node("Basket").Chosen
            click(point(head))
            await frames(78)
            check(lemon.Remaining==2 and nose.position.z-nose_rest>.01815,"first reaction")
            click(point(lemon))
            await frames(104)
            for i in 200:
                OS.delay_msec(8)
                await process_frame
                var d = read_save()
                if d.get("Choice", -1)==0 and d.Basket.Outside.size()==1 and d.Basket.Outside[0].Remaining==2: return
            check(false,"saved bite")
        else:
            lemon = room.get_node("Basket").find_child("Lemon*", false, false)
            check(lemon!=null and lemon.Remaining==2,"lemon restored")
            if !lemon: return
            click(point(lemon))
            click(point(head))
            await frames(78)
            check(lemon.Remaining==1 and nose.position.z-nose_rest<.00815,"second bite without sour")
        return
    await map_to(3)
    room = world.get_node("Layout/Pots")
    if !await open(room): return
    check(panel.AppleCount=="3","initial")
    click(panel.ApplePoint)
    var fruit = room.get_node("Basket").Chosen
    click(point(head))
    for i in 170:
        await process_frame
        if fruit.Remaining==3: break
    check(fruit.Remaining==3,"bite")
    click(point(fruit))
    await frames(92)
    click(point(fruit))
    click(body(room))
    await frames(42)
    if !await open(room): return
    check(panel.AppleCount=="3","back in pots")
    click(Vector2(160, 115))
    await frames(9)
    await map_to(1)
    if !await open(kitchen): return
    check(panel.AppleCount=="3","kitchen stock")
    click(panel.ApplePoint)
    await frames(3)
    fruit = kitchen.get_node("Basket").Chosen
    check(fruit.Kind==12 and fruit.Remaining==4,"whole apple")
    click(camera.unproject_position(Vector3(2.0, 0, 1.3)))
    await frames(48)
    await map_to(4)
    if !await open(world.get_node("Layout/Orchard")): return
    check(panel.AppleCount=="2","orchard stock")
