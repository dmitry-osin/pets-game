# Three launches in a fresh marked history37- directory. Two for prefix37-, trip37- and art37-.
# quiet37-: two runs to exercise a burst with no boundary or immediate result.
# damage37-: corrupt the test draft after launch 1, then its backup after launch 2. Run twice more.
extends "EaselChecks.gd"

func shortcut(code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.pressed = down
        event.keycode = code
        event.ctrl_pressed = true
        root.push_input(event,true)

func flush_at_pause() -> void:
    key(KEY_SPACE)
    await frames(3)
    for i in 300:
        if !current_scene.get_node("Saves").get("Writing"): break
        await process_frame
        OS.delay_msec(6)
    var data := read_save()
    check(paused and data.get("Draft")!=null and data.Draft.AtEasel,"saved draft at pause")

func exercise(previous: Dictionary) -> void:
    suite = "02-37/Draft"
    if previous.is_empty(): await map_to(2)
    easel = world.get_node("Layout/Studio/Scenery/Easel")
    palette = easel.get_node("Tools/Palette")
    canvas = easel.get_node("Canvas")
    if folder.contains("quiet37-"):
        if previous.is_empty():
            if !await enter(): return
            click(palette.ToolPoint(9))
            for i in 12:
                click(paper(.15+.04*i,.3))
                await process_frame
            var start := Time.get_ticks_msec()
            while Time.get_ticks_msec()-start < 4000:
                await process_frame
                OS.delay_msec(8)
                var sample := read_save()
                if sample.get("Draft")!=null and sample.Draft.AtEasel:
                    var elapsed := Time.get_ticks_msec()-start
                    print("Burst ms=",elapsed)
                    check(elapsed>=1000 and elapsed<2200,"save after quiet interval")
                    return
            check(false,"no autosave")
        else:
            check(easel.Opened and easel.Actions==12 and palette.InkIndex==6 and canvas.InkAt(.59,.3)==6,
                "complete burst returns after relaunch")
        return
    if folder.contains("art37-"):
        if previous.is_empty():
            if !await enter(): return
            await sunshine()
            click(palette.ToolPoint(11))
            click(paper(.43,.43))
            check(canvas.InkAt(.43,.43)==-1, "erase eye")
            click(palette.ToolPoint(15))
            for i in 300:
                await process_frame
                OS.delay_msec(8)
                var sample := read_save()
                if sample.get("Draft")!=null and sample.Draft.AtEasel: return
            check(false, "undo writes automatically")
        else:
            check(easel.Opened and canvas.InkAt(.43,.43)==6, "restore eye and position")
            click(palette.ToolPoint(16))
            check(canvas.InkAt(.43,.43)==-1, "redo erasing on relaunch")
            click(palette.ToolPoint(15))
            click(palette.ToolPoint(6))
            move(paper(.913,.84))
            await frames(10)
            await shot("restored")
        return
    if folder.contains("damage37-"):
        if previous.is_empty():
            if !await enter(): return
            click(paper(.4,.6))
        else:
            var notice := current_scene.get_node("Pause/Panel/Settings/Recovered") as Label
            check(easel.Opened,"world still playable")
            var saved_id: String = previous.Draft.Id.replace("-","")
            var backup := FileAccess.open(folder.path_join("world/art/"+saved_id+".backup"),FileAccess.READ)
            var lost := backup.get_length() == 3
            backup.close()
            check(notice.visible==lost,"warning only after both copies are lost")
            if lost:
                check(notice.text.contains("рисунок") and canvas.InkAt(.4,.6)==-1,"adult notice for lost work")
                click(paper(.7,.5))
            else:
                check(canvas.InkAt(.4,.6)==0 or canvas.InkAt(.7,.5)==0,"recovery or new work")
        await flush_at_pause()
        return
    if folder.contains("trip37-"):
        if previous.is_empty():
            if !await enter(): return
            click(paper(.4,.6))
            key(KEY_ESCAPE)
            await frames(60)
            press("Next")
            await frames(5)
            check(route.InTransit,"transition started")
            key(KEY_SPACE)
            var moving := await saved(3,true,0)
            check(moving.get("Draft")!=null,"retained in transit")
        else:
            check(previous.Route.InTransit and route.Current==3,"restored at pots")
            check(canvas.InkAt(.4,.6)==0,"paint after travel resume")
            await map_to(2)
            if await enter():
                check(canvas.InkAt(.4,.6)==0,"mark retained in studio")
                await flush_at_pause()
        return
    if previous.is_empty():
        if !await enter(): return
        click(palette.ToolPoint(0))
        click(palette.ToolPoint(7))
        if folder.contains("prefix37-"):
            button(paper(.12,.2),true)
            move(paper(.46,.2),true)
            await flush_at_pause()
            return
        for i in 51: click(paper(.06+i*.017,.55))
        shortcut(KEY_Z)
        check(canvas.InkAt(.91,.55)==-1 and easel.Actions==50,"keyboard undo")
        if easel.Actions!=50: return
        for i in 49: shortcut(KEY_Z)
        check(easel.Actions==1 and canvas.InkAt(.06,.55)==4 and canvas.InkAt(.077,.55)==-1,"foundation")
        click(palette.ToolPoint(15))
        check(easel.Actions==1,"disabled undo")
        click(palette.ToolPoint(16))
        for i in 17: shortcut(KEY_Y)
        check(easel.Actions==19 and canvas.InkAt(.366,.55)==4 and canvas.InkAt(.383,.55)==-1,"redo part")
        click(palette.ToolPoint(13))
        await shot("redo")
        await flush_at_pause()
        return
    check(route.Current==2 and easel.Opened and !easel.Drawing,"resume without mouse capture")
    if !easel.Opened: return
    if folder.contains("prefix37-"):
        check(easel.Actions==1 and canvas.InkAt(.33,.2)==4,"one interrupted line")
        click(paper(.86,.2))
        check(canvas.InkAt(.68,.2)==-1,"no bridge after restart")
        shortcut(KEY_Z)
        shortcut(KEY_Z)
        check(canvas.InkAt(.33,.2)==-1,"undo prefix")
        await flush_at_pause()
        key(KEY_SPACE)
        await frames(3)
        key(KEY_ESCAPE)
        await frames(70)
        var camera := world.get_node("Camera") as Camera3D
        check(!easel.Opened and is_equal_approx(camera.rotation_degrees.x,-24.5)
            and is_equal_approx(camera.fov,40.1),"leave restored easel with gameplay lens")
        return
    elif canvas.InkAt(.2,.8)==3:
        check(palette.InkIndex==3 and palette.Thickness==0,"persistent brush")
        shortcut(KEY_Y)
        check(canvas.InkAt(.91,.55)==-1 and canvas.InkAt(.2,.8)==3,"no stale redo")
        click(palette.ToolPoint(15))
        check(canvas.InkAt(.2,.8)==-1,"wooden undo")
        click(palette.ToolPoint(16))
        check(canvas.InkAt(.2,.8)==3,"wooden redo")
    else:
        check(palette.InkIndex==8 and palette.Thickness==2,"restore sponge")
        check(canvas.InkAt(.366,.55)==4 and canvas.InkAt(.383,.55)==-1,"saved position")
        for i in 32: shortcut(KEY_Y)
        check(canvas.InkAt(.91,.55)==4,"redo to last")
        shortcut(KEY_Z)
        click(palette.ToolPoint(6))
        check(palette.Thickness==0,"brush under sponge")
        click(paper(.2,.8))
        shortcut(KEY_Y)
        check(canvas.InkAt(.91,.55)==-1,"branch")
        await shot("branch")
    await flush_at_pause()
