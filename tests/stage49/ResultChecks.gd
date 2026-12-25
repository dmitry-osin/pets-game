# Check a sequence of actual publications, rather than only the last save at quit.
extends "../GalleryChecks.gd"

var writer: Node
var snapshot := {}
var started: int
var start_frame: int

func exercise(_previous: Dictionary) -> void:
    suite = "49/Results"
    writer = current_scene.get_node("Saves")
    move(Vector2(155,700))
    await frames(10)
    if folder.contains("draw49-"):
        await drawing()
    elif folder.contains("levels49-"):
        await sound_levels()
    elif folder.contains("fill49-"):
        await filling()
    else:
        await care_results()

func begin_action() -> void:
    started = Time.get_ticks_msec()
    start_frame = Engine.get_process_frames()

func committed(label: String, condition: Callable, burst := false) -> bool:
    for i in 550:
        await process_frame
        OS.delay_msec(5)
        if writer.Writing: continue
        var data := read_save()
        if data.get("Revision",0)<=snapshot.get("Revision",0) or !condition.call(data): continue
        snapshot = data
        var delay := Time.get_ticks_msec()-started
        print("T27 ",label," revision=",data.Revision," frames=",Engine.get_process_frames()-start_frame," ms=",delay)
        if burst: check(delay>=1000 and delay<=2000, label+" quiet interval")
        else: check(delay<1000, label+" published before quiet interval")
        return true
    check(false, "not committed: "+label)
    return false

func care_results() -> void:
    meadow = world.get_node("Meadow")
    click(point(apple_at(meadow)))
    begin_action()
    click(point(head))
    if !await committed("bite", func(s): return s.Ate and s.Basket.Outside.size()==1): return
    await frames(80)
    click(mug(meadow))
    begin_action()
    click(point(head))
    if !await committed("sip", func(s): return s.Drank and s.Cup.Portions<4): return
    await frames(94)
    click(point(head))
    await frames(75)
    begin_action()
    await map_to(3)
    if !await committed("arrive", func(s): return !s.Route.InTransit and s.Route.Origin.Place==3): return
    var fields := world.get_node("Layout/Pots/Scenery")
    var chest := fields.get_node("Chest")
    var soil := camera.unproject_position(fields.get_node("Pot2").global_position+Vector3.UP*.91)
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    begin_action()
    click(point(fields.get_node("Pot1/Slot0")))
    if !await committed("pick", func(s): return s.Garden.First.Slots[0]!=3): return
    click(camera.unproject_position(chest.global_position+Vector3.UP*.6))
    await frames(24)
    click(chest.PacketPoint(1))
    begin_action()
    click(soil)
    if !await committed("sow", func(s): return s.Garden.Second.Kind==1): return
    await frames(8)
    click(handle())
    begin_action()
    click(soil)
    if !await committed("water", func(s): return s.Can.Portions==3 and s.Garden.Second.Slots[0]>0): return
    await frames(155)
    if can.Selected: click(handle())
    click(camera.unproject_position(chest.global_position+Vector3.UP*.6))
    await frames(24)
    click(chest.PacketPoint(8))
    begin_action()
    click(soil)
    await committed("replace", func(s): return s.Garden.Second.Kind==8 and s.Can.Portions==3)

func filling() -> void:
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    await dock(true)
    var tap := point(bank.get_node("Bank/TapLeaf"))
    begin_action()
    click(tap)
    if !await committed("portion", func(s): return s.Can.Portions==1 and s.Can.Docked): return
    await frames(8)
    begin_action()
    click(tap)
    await committed("top_up", func(s): return s.Can.Portions==2 and !bank.Running)

func drawing() -> void:
    await map_to(2)
    easel = world.get_node("Layout/Studio/Scenery/Easel")
    palette = easel.get_node("Tools/Palette")
    canvas = easel.get_node("Canvas")
    finish = easel.get_node("Tools/FinishDrawing")
    book = world.get_node("Album")
    gallery = book.get_node("Gallery")
    if !await enter(): return
    var discovers: bool = !active_seed.is_empty() and active_seed.Life.Preferences.Activity==0
    if discovers:
        # A first mark discovers a preference only for a pet that loves drawing.
        begin_action()
        click(paper(.2,.4))
        if !await committed("first mark", first_mark): return
    for i in 4:
        click(paper(.3+.08*i,.4))
        await frames(3)
    begin_action()
    if !await committed("paint", func(s): return s.Draft!=null and s.Draft.AtEasel and (!discovers or changed_draft(s)),true): return
    click(palette.ToolPoint(11))
    click(paper(.3,.4))
    begin_action()
    if !await committed("erase", func(s): return changed_draft(s),true): return
    begin_action()
    click(palette.ToolPoint(15))
    if !await committed("undo", func(s): return changed_draft(s)): return
    check(canvas.InkAt(.3,.4)==0, "undo erased dot")
    begin_action()
    click(palette.ToolPoint(16))
    if !await committed("redo", func(s): return changed_draft(s)): return
    check(canvas.InkAt(.3,.4)==-1, "redo erasing")
    await show_choices(true)
    begin_action()
    choice(4)
    if !await committed("clear", func(s): return changed_draft(s) and easel.Actions==0): return
    click(palette.ToolPoint(0))
    click(paper(.32,.33))
    await show_choices()
    begin_action()
    choice(1)
    if !await committed("publish", func(s): return s.Draft==null and s.Catalog.Originals.size()==1): return
    var id: String = snapshot.Catalog.Originals[0]
    var placement := book.get_node("Placement")
    await frames(80)
    click(placement.RoomPoint(0))
    await frames(65)
    begin_action()
    click(placement.ConfirmPoint())
    if !await committed("frame", func(s): return s.Pictures.Bedroom==id): return
    await frames(85)
    press("Album")
    await frames(35)
    if !book.Pages:
        click(book.TabPoint())
        await frames(40)
    click(book.WorkPoint(0))
    await wait_image(id)
    begin_action()
    click(gallery.HeartPoint())
    await committed("favorite", func(s): return s.Catalog.Favorites==[id])

func first_mark(data: Dictionary) -> bool:
    return data.Draft!=null and data.Draft.AtEasel and data.Life.Journal.Frames.any(func(f): return f.Action==26)

func changed_draft(data: Dictionary) -> bool:
    return data.Draft!=null and data.Draft.Id!=snapshot.Draft.Id

func sound_levels() -> void:
    key(KEY_SPACE)
    await frames(32)
    var panel := current_scene.get_node("Pause/Panel")
    var gear: Vector2 = panel.get_node("Gear").get_global_rect().get_center()
    move(gear)
    button(gear,true)
    var start := Time.get_ticks_msec()
    while Time.get_ticks_msec()-start<2200:
        await process_frame
        OS.delay_msec(10)
    button(gear,false)
    var slider := panel.get_node("Settings/Leaf/Slider") as HSlider
    check(paused and slider.is_visible_in_tree(), "settings on pause")
    snapshot = read_save()
    if snapshot.is_empty():
        check(false, "pause save missing")
        return
    var revision: int = snapshot.Revision
    for level in [74,66,54]:
        slider.value = level
        await frames(3)
        OS.delay_msec(90)
    begin_action()
    slider.value = 38
    if !await committed("levels",func(s): return s.Audio.Leaf.Percent==38,true): return
    check(snapshot.Revision==revision+1, "one save for slider changes")
