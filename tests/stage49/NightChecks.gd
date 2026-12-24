extends "../NightChecks.gd"

func exercise(previous: Dictionary) -> void:
    await super.exercise(previous)
    if !previous.is_empty() or failures>0: return
    await frames(30)
    click(current_scene.get_node("Pause/Panel/Exit").get_global_rect().get_center())
    await frames(25)
    var ok = current_scene.get_node("Pause/Panel/Confirm/Accept")
    check(ok.is_visible_in_tree(),"confirm night exit")
    if !failures: print("PASS night exit")
    click(ok.get_global_rect().get_center())
    for i in 400:
        OS.delay_msec(8)
        await process_frame
    check(false,"exit timed out")
