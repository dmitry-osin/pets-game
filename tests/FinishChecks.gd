# Fresh marked roots at 60 fps. leave38-, book38-, house38-, fail38- need two launches.
# clear38- checks cancellation and explicit confirmation, small38- checks pause hit areas.
extends "EaselChecks.gd"

var finish: Control
var request := ""
var requests := 0

func placement(id: String) -> void:
    requests += 1
    request = id

func choice(index: int) -> void:
    click(finish.ButtonPoint(index))

func show_choices(clear := false) -> void:
    click(palette.ToolPoint(18 if clear else 17))
    await frames(26)
    check(finish.visible and finish.Clearing==clear, "open preview")

func wait_for_save(count: int, open: bool) -> Dictionary:
    for i in 350:
        await process_frame
        OS.delay_msec(6)
        var data := read_save()
        if !data.has("Catalog") or data.Catalog.Originals.size()!=count: continue
        if open and data.Draft==null: continue
        if data.Draft!=null and data.Draft.AtEasel!=open: continue
        if !paused: return data
    check(false,"durable result")
    return {}

func exercise(previous: Dictionary) -> void:
    suite = "02-38/Finish"
    if previous.is_empty(): await map_to(2)
    easel = world.get_node("Layout/Studio/Scenery/Easel")
    palette = easel.get_node("Tools/Palette")
    canvas = easel.get_node("Canvas")
    finish = easel.get_node_or_null("Tools/FinishDrawing")
    check(finish!=null,"finish panel")
    if !finish: return
    easel.PlacementRequested.connect(placement)
    if !previous.is_empty():
        check(route.Current==2 and !easel.Opened,"return to studio")
        if folder.contains("house38-"):
            check(world.get_node("Album/Placement").visible,"resume published work in house")
            key(KEY_ESCAPE)
            await frames(10)
            check(!world.get_node("Album").Opened,"leave placement without confirmation")
        if !await enter(): return
        if folder.contains("leave38-"):
            check(easel.Actions>0 and canvas.InkAt(.43,.43)==6 and previous.Catalog.Originals.is_empty(),"kept draft")
            shortcut_redo()
            check(canvas.InkAt(.43,.43)==-1,"redo after leave")
        else:
            check(previous.Draft==null and previous.Catalog.Originals.size()==1,"only one entry")
            check(easel.Actions==0 and canvas.InkAt(.43,.43)==-1 and requests==0,"fresh paper, no repeated choice")
            click(paper(.3,.3))
            key(KEY_SPACE)
            for i in 250:
                await process_frame
                OS.delay_msec(5)
                var sample := read_save()
                if sample.get("Draft")!=null:
                    check(sample.Draft.Id!=previous.Catalog.Originals[0],"new id")
                    return
            check(false,"next drawing")
        return
    if !await enter(): return
    if folder.contains("small38-"):
        root.size=Vector2i(800,500)
        await frames(10)
        var clock: Rect2 = current_scene.get_node("Pause/Clock").get_global_rect()
        check(root.size==Vector2i(800,500),"small window")
        for index in [15,16,18]:
            check(!clock.grow(24).has_point(palette.ToolPoint(index)), "pause separate "+str(index))
        click(Vector2(685,45))
        await frames(3)
        check(paused and !finish.visible,"clock over clear")
        return
    # A pointer refresh without a pressed button must not put a stray line into the original.
    button(paper(.15,.16),true)
    move(paper(.16,.16),true)
    move(paper(.16,.72))
    button(paper(.16,.16),false)
    check(canvas.InkAt(.16,.5)==-1,"ignore hovering while held")
    click(palette.ToolPoint(15))
    await sunshine()
    click(palette.ToolPoint(11))
    click(paper(.43,.43))
    click(palette.ToolPoint(15))
    var before: int = easel.Actions
    check(canvas.InkAt(.43,.43)==6,"eye restored")
    if folder.contains("clear38-"):
        await show_choices(true)
        await shot("clear")
        button(finish.ButtonPoint(4),true)
        key(KEY_SPACE)
        await frames(3)
        check(paused and finish.visible,"pause during confirmation")
        key(KEY_SPACE)
        await frames(5)
        button(finish.ButtonPoint(4),false)
        check(!paused and finish.visible and easel.Actions==before,"no confirmation on resumed release")
        var repeat: Vector2 = finish.ButtonPoint(5) - Vector2(0, root.size.y*.0625)
        check(easel.PaperRect().has_point(repeat),"cancel button over paper")
        click(repeat)
        click(repeat)
        check(!finish.visible and easel.Actions==before,"cancel clear")
        shortcut_redo()
        check(canvas.InkAt(.43,.43)==-1,"cancel leaves redo")
        await show_choices(true)
        key(KEY_ESCAPE)
        check(!paused and !finish.visible and easel.Opened,"escape stays")
        await show_choices(true)
        var confirm: Vector2 = finish.ButtonPoint(4) - Vector2(0, root.size.y*.0625)
        click(confirm)
        click(confirm)
        await frames(4)
        check(!finish.visible and easel.Actions==0 and canvas.InkAt(.49,.43)==-1,"confirmed clear")
        click(palette.ToolPoint(15))
        check(canvas.InkAt(.49,.43)==-1,"history reset")
        await wait_for_save(0,true)
        return
    await show_choices()
    click(paper(.11,.35))
    shortcut_redo()
    check(canvas.InkAt(.43,.43)==6 and easel.Actions==before,"modal protects paint")
    await shot("choice")
    var brush: Vector2 = finish.ButtonPoint(2)-Vector2(0,root.size.y*.0625)
    click(brush)
    click(brush)
    check(!finish.visible and easel.Opened and easel.Actions==before,"continue with history")
    await show_choices()
    if folder.contains("leave38-"):
        choice(3)
        await frames(65)
        check(!easel.Opened,"leave")
        await wait_for_save(0,false)
        return
    var home := folder.contains("house38-")
    if folder.contains("fail38-"):
        await fail_then_retry(before)
    else:
        choice(1 if home else 0)
        choice(1 if home else 0)
    var saved_work := await wait_for_save(1,false)
    if saved_work.is_empty(): return
    await frames(84)
    check(!easel.Opened and !finish.visible and easel.Actions==0 and saved_work.Draft==null,"published once")
    check(requests==int(home) and (!home or request==saved_work.Catalog.Originals[0]),"placement only after success")
    var id: String = saved_work.Catalog.Originals[0].replace("-","")
    for kind in [".original",".reserve"]:
        check(FileAccess.file_exists(folder.path_join("world/art/"+id+kind)),"saved "+kind)

func shortcut_redo() -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.pressed=down
        event.keycode=KEY_Y
        event.ctrl_pressed=true
        root.push_input(event,true)

func fail_then_retry(before: int) -> void:
    if !folder.get_file().begins_with("Pets-test-fail38-") or !FileAccess.file_exists(folder.path_join(".pets-test")):
        check(false,"isolated storage required")
        return
    # Block only the second image path. The current draft and first copy can still be flushed.
    var data := await wait_for_save(0,true)
    var id: String = data.Draft.Id.replace("-","")
    var blocked := folder.path_join("world/art/"+id+".reserve")
    check(DirAccess.make_dir_absolute(blocked)==OK,"reserve unavailable")
    choice(0)
    var notice := current_scene.get_node("Saves/SaveNotice")
    for i in 300:
        if notice.visible: break
        await process_frame
        OS.delay_msec(6)
    check(paused and notice.visible and easel.Actions==before and canvas.InkAt(.43,.43)==6,"keep live drawing")
    var retry := read_save()
    check(retry.Draft.Id==data.Draft.Id and retry.Catalog.Originals.is_empty(),"keep durable drawing")
    check(DirAccess.remove_absolute(blocked)==OK,"restore writable storage")
    if notice.visible: click(notice.get_node("Board/Action").get_global_rect().get_center())
