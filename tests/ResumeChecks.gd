# Four independent processes. A failed write must never expose an uncommitted reward.
extends "RewardChecks.gd"

func exercise(previous: Dictionary) -> void:
    change = nest.get_node("Change")
    var entry := int(previous.Life.Phase)
    check(read_save().Life.Rewards==previous.Life.Rewards,"same ledger at restart")
    match entry:
        12:
            await frames(190)
            await tap(9)
            if !phase(13): return
            var at: Vector2 = change.Point(20)
            mouse(at,true)
            space()
            await frames(8)
            check(paused,"manual pause at boxes")
            space()
            mouse(at,false)
            await flush()
            if !phase(13): return
            await retry(20,14)
            check(read_save().Life.Rewards.Grants.size()==1,"single grant")
        14:
            await frames(90)
            await tap(23)
            if !phase(15): return
            await frames(155)
            await tap(25)
            if !phase(16): return
            await frames(120)
            await retry(23,17)
            check(read_save().Life.Rewards.Grants[0].Photo!=null,"one portrait")
        17:
            await frames(145)
            await tap(26)
            if !phase(18): return
            await retry(5,19)
        19:
            await frames(410)
            await flush()
            if !phase(1): return
            var life = read_save().Life
            check(life.Story.Generation==2 and life.Story==previous.Life.Story and
                life.Color==previous.Life.Color and life.Preferences==previous.Life.Preferences and
                life.Rewards==previous.Life.Rewards,"same egg and grant")
        _: check(false,"unexpected resume "+str(entry))
    print("resume03 ",entry," -> ",read_save().Life.Phase)

func retry(id: int, expected: int) -> void:
    var notice := saves.get_node("SaveNotice")
    await flush()
    var before := read_save()
    if OS.get_name()!="Windows" or !FileAccess.file_exists(folder.path_join(".pets-test")):
        check(false,"marked Windows world required")
        return
    check(FileAccess.set_read_only_attribute(path,true)==OK,"protect test world")
    click(change.Point(id))
    for i in 550:
        if notice.visible: break
        await process_frame
        OS.delay_msec(3)
    check(FileAccess.set_read_only_attribute(path,false)==OK,"restore writable test world")
    await frames(10)
    check(notice.visible and paused and read_save()==before,"previous revision intact "+str(expected))
    if !notice.visible: return
    click(notice.get_node("Board/Action").get_global_rect().get_center())
    await flush()
    await frames(20)
    nest=current_scene.get_node("Nest")
    change=nest.get_node("Change")
    check(!paused and !notice.visible,"retry resumes")
    phase(expected)
