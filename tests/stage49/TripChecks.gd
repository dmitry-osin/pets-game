extends "../PictureChecks.gd"

# PictureChecks fills all three rooms. This trip hangs one picture in the bedroom.
func check_copy(house: Node, id: String, label: String) -> void:
    var frame := house.get_node("Interior/BedroomSet/Frame")
    check(frame.Artwork==id and frame.is_visible_in_tree(), label+" Bedroom")
    check(frame.get_node("Paper").material_override.albedo_texture!=null, label+" paper Bedroom")
    var pictures = read_save().Pictures
    check(pictures.Kitchen==null and pictures.Studio==null, "other rooms untouched")

func exercise(previous: Dictionary) -> void:
    suite = "49/MutedTrip"
    check(AudioServer.is_bus_mute(0),"muted")
    var active := previous.has("Life")
    var start := 6 if folder.contains("-old03-") else 9 if folder.contains("-large03-") else 0
    if active:
        check(previous.Version==23 and previous.Life.Phase==4,"active generation")
        if DisplayServer.get_name()!="headless":
            root.mode = Window.MODE_WINDOWED
            await frames(4)
            var size := Vector2i(1024,640) if start==0 else Vector2i(1600,900) if start==9 else Vector2i(1280,800)
            root.size = size
            await frames(24)
            print("trip day=",previous.Pet.Day," size=",root.size)
            check(root.size==size,"requested window size")
    if !previous.is_empty() and (!active or previous.DaysLived!=start):
        check(previous.DaysLived==start+1 and previous.Pictures.Bedroom==previous.Catalog.Originals[0] and previous.Garden.Second.Kind==1 and previous.Can.Portions==3,"morning save")
        return
    move(Vector2(155, 700))
    meadow = world.get_node("Meadow")
    click(point(apple_at(meadow)))
    click(point(head))
    await frames(78)
    click(mug(meadow))
    click(point(head))
    await frames(94)
    click(point(head))
    await frames(75)
    for k in 2:
        for direction in [1, -1]:
            for i in (8 if active else 7):
                var spring: bool = !route.AtSpring and route.Current==(3 if direction==1 else 4)
                var dest = route.Current if spring else posmod(route.Current+direction, 7 if active else 6)
                press("Next" if direction==1 else "Previous")
                await travel(dest)
                check(route.AtSpring==spring,"one stop per arrow")
                if failures: return
    press("Next")
    await frames(8)
    press("Previous")
    await travel(5)
    await map_to(3)
    var fields = world.get_node("Layout/Pots/Scenery")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    var chest = fields.get_node("Chest")
    var soil = camera.unproject_position(fields.get_node("Pot2").global_position+Vector3.UP*.91)
    click(camera.unproject_position(chest.global_position+Vector3.UP*.6))
    await frames(21)
    click(chest.PacketPoint(1))
    click(soil)
    await frames(5)
    click(handle())
    click(soil)
    await frames(155)
    check(can.Portions==3,"water")
    if can.Selected: click(handle())
    await frames(24)
    await map_to(2)
    easel = world.get_node("Layout/Studio/Scenery/Easel")
    palette = easel.get_node("Tools/Palette")
    canvas = easel.get_node("Canvas")
    finish = easel.get_node("Tools/FinishDrawing")
    placement_view = world.get_node("Album/Placement")
    if !await enter(): return
    await sunshine()
    await show_choices()
    choice(1)
    var data = await wait_for_save(1, false)
    if data.is_empty(): return
    check(data.Ate and data.Drank,"breakfast")
    await frames(76)
    click(placement_view.RoomPoint(0))
    await frames(65)
    click(placement_view.ConfirmPoint())
    await frames(90)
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
        if read_save().get("DaysLived", 0)==start+1: break
    check(read_save().get("DaysLived", 0)==start+1,"next day")
    check(AudioServer.is_bus_mute(0),"still muted")
