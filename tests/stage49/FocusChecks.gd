# Real, separate native window. Never send input to another application.
extends "../SpringChecks.gd"

var away: Window
var lost_at := 0
var back_at := 0

func exercise(_previous: Dictionary) -> void:
    suite = "49/Focus"
    if DisplayServer.get_name()=="headless" or !root.has_focus():
        check(false, "requires a focused desktop window")
        return
    root.gui_embed_subwindows = false
    away = Window.new()
    away.title = "T28 · Проверка паузы"
    away.visible = false
    away.size = Vector2i(320,120)
    away.process_mode = Node.PROCESS_MODE_ALWAYS
    root.add_child(away)
    root.focus_exited.connect(func(): lost_at = Time.get_ticks_msec())
    root.focus_entered.connect(func(): back_at = Time.get_ticks_msec())
    for duration in [29000,30100,1000]:
        var manual: bool = duration==1000
        if manual: key(KEY_SPACE)
        else:
            button(point(head),true)
            await frames(4)
            check(world.get_node("PointerRouter").CapturedId!=0,"captured before focus loss")
        await interrupt(duration, manual)
        if failures: break
    away.queue_free()

func interrupt(duration: int, manual: bool) -> void:
    lost_at = 0
    back_at = 0
    var revision: int = read_save().Revision
    away.show()
    away.grab_focus()
    await frames(10)
    if !away.has_focus() or root.has_focus() or !paused or lost_at==0:
        check(false, "native focus did not leave the game")
        return
    var stamp: float = world.ActiveSeconds
    if !manual:
        var saved := {}
        var saves := current_scene.get_node("Saves")
        while Time.get_ticks_msec()-lost_at<1000:
            if !saves.Writing:
                saved = read_save()
                if saved.get("Revision",0)>revision: break
            await process_frame
        var delay := Time.get_ticks_msec()-lost_at
        print("T28 saved by ms=",delay)
        check(saved.get("Revision",0)>revision and delay<1000, "boundary save before quiet interval")
    while Time.get_ticks_msec()-lost_at<duration:
        if !paused or !away.has_focus():
            check(false, "focus changed before deadline")
            return
        await process_frame
    check(world.ActiveSeconds==stamp, "world stopped")
    root.grab_focus()
    await frames(5)
    away.hide()
    await frames(3)
    var elapsed := back_at-lost_at
    print("T28 away_ms=",elapsed," paused=",paused," manual=",manual)
    check(root.has_focus() and elapsed>=duration and elapsed<duration+900, "focus interval")
    check(paused==(manual or duration>=30000), "correct resumption")
    check(world.ActiveSeconds-stamp<.5, "no time added for absence")
    check(world.get_node("PointerRouter").CapturedId==0, "capture released")
    if !manual: button(point(head),false)
    if paused: key(KEY_SPACE)
    await frames(15)
    check(!paused and world.ActiveSeconds>stamp, "back in play")
