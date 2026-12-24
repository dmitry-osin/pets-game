extends "../SpringChecks.gd"

func refill(previous: Dictionary) -> void:
    await super.refill(previous)
    if previous.Can.Docked or failures>0: return
    key(KEY_SPACE)
    for i in 200:
        OS.delay_msec(8)
        await process_frame
        var data = read_save()
        if data.has("Can") and data.Can.Docked and data.Can.Portions==can.Portions: return
    check(false,"saved during fill")
