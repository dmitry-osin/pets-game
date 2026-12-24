extends "../PotChecks.gd"

func exercise(previous: Dictionary) -> void:
    suite = "49/MixedNight"
    fields = world.get_node("Layout/Pots/Scenery")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    chest = fields.get_node("Chest")
    if !previous.is_empty():
        check(previous.DaysLived==1 and PackedInt32Array(previous.Garden.First.Slots)==PackedInt32Array([3, 2, 3]),"two ripe after night")
        await map_to(3)
        check(bed(0).get_node("Slot0").visible and bed(0).get_node("Plant/Bloom1").visible and bed(0).get_node("Slot2").visible,"bloom")
        if at_bank():
            click(handle())
            await travel(3)
            check(route.AtSpring,"collect at spring")
            press("Previous")
            await travel(3)
        if !can.Selected: click(handle())
        click(soil(0))
        var last := await until_saved("First", 0, 1)
        if !last.is_empty(): check(PackedInt32Array(last.Garden.First.Slots)==PackedInt32Array([3, 3, 3]),"third ripe")
        return
    move(Vector2(155, 700))
    var meadow = world.get_node("Meadow")
    click(point(apple_at(meadow)))
    click(point(head))
    await frames(78)
    click(mug(meadow))
    click(point(head))
    await frames(94)
    click(point(head))
    await frames(75)
    await map_to(3)
    for i in 2:
        if can.Selected: click(handle())
        click(point(bed(0).get_node("Slot"+str(i))))
        await frames(3)
        click(handle())
        click(soil(0))
        await frames(155)
    var mixed := await until_saved("First", 0, 2)
    if !mixed.is_empty(): check(PackedInt32Array(mixed.Garden.First.Slots)==PackedInt32Array([3, 2, 3]),"mixed")
    if can.Selected: click(handle())
    await frames(10)
    await map_to(0)
    var b = world.get_node("Layout/Bedroom/Scenery/Bed")
    click(camera.unproject_position(b.to_global(Vector3(-.25, .84, .12))))
    for i in 1300:
        await process_frame
        if b.get_node("Model/Pillow").position.y<-.09: break
    await frames(50)
    click(camera.unproject_position(b.to_global(Vector3(1.19, 1, .26))))
    click(point(head))
    await frames(580)
    for i in 200:
        OS.delay_msec(8)
        await process_frame
        if read_save().get("DaysLived", 0)==1: break
    check(read_save().get("DaysLived", 0)==1,"next day")
