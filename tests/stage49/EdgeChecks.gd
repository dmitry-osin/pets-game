extends "../EdgeTransferChecks.gd"

func wait_ms(duration: int) -> void:
    if duration!=680:
        await super.wait_ms(duration)
        return
    var start = Time.get_ticks_msec()
    while Time.get_ticks_msec()-start < 790:
        OS.delay_msec(1)
        await process_frame
    print("OBS early release ", Time.get_ticks_msec()-start)
    check(!route.InTransit and Time.get_ticks_msec()-start<800,"790ms release")
