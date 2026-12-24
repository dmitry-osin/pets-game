extends "../WorldClockChecks.gd"

func run() -> void:
    var folder = OS.get_cmdline_user_args()[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")):
        quit(2)
        return
    path = folder.path_join("world/world.json")
    var bad = folder.contains("bad49")
    var previous = {} if bad or folder.contains("rescue49") else read_save()
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(90)
    if bad:
        var notice = current_scene.get_node("Saves/SaveNotice")
        check(notice.visible and notice.get_node("Board/Detail").text.contains("копии"),"read error")
        if failures==0: print("PASS invalid notified")
        press("Saves/SaveNotice/Board/Action")
    elif folder.contains("rescue49"):
        check(current_scene.get_node("Pause/Panel/Settings/Recovered").visible,"notification")
        check(current_scene.get_node("Start").visible,"start")
        check(read_save().get("Revision", -1)==expected_revision(folder),"restored revision")
        print("49/Restore failures=", failures)
        quit(1 if failures else 0)
        return
    elif folder.contains("replay49"):
        press("Start/Replay")
        await frames(740)
        check(current_scene.get_node("Start").visible and previous==read_save(),"full replay")
        press("Start/Replay")
        await frames(85)
        click(Vector2(400, 340))
        await frames(70)
        check(current_scene.get_node("Start").visible and previous==read_save(),"skip replay")
        print("49/Replay failures=", failures)
        quit(1 if failures else 0)
        return
    elif previous.is_empty():
        var initial = await saved_after(0)
        press("Pause/Clock")
        await frames(30)
        var saved = await saved_after(initial.Revision)
        check(paused and saved.ActiveSeconds==0 and current_scene.get_node("World/Greeting").visible,"greeting saved")
        press("Pause/Panel/Exit")
        await frames(25)
        if failures==0: print("PASS exit from intro")
        press("Pause/Panel/Confirm/Accept")
    else:
        press("Start/Continue")
        await frames(60)
        check(current_scene.get_node("World/Greeting").visible,"resumed")
        await frames(670)
        check(!current_scene.get_node("World/Greeting").visible and current_scene.get_node("World").ActiveSeconds>0,"play")
        check((await saved_after(previous.Revision)).Mode!=previous.Mode,"saved after greeting")
        print("49/Resume failures=", failures)
        quit(1 if failures else 0)
        return
    for i in 500:
        await process_frame
        OS.delay_msec(8)
    printerr("FAIL did not exit")
    quit(1)

func expected_revision(at: String) -> int:
    return FileAccess.get_file_as_string(at.path_join("expected.txt")).to_int()
