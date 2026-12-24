extends "../SpringChecks.gd"

func exercise(previous: Dictionary) -> void:
    suite = "49/Overflow"
    var initial: Array = previous.Basket.Outside
    var dest := int(initial[0].Place)
    var limit: int = [3,6,3,8,14,6][dest]
    check(initial.size()==limit and initial[0].Kind==13 and initial[0].Remaining==1, "full destination")
    var origin := world.get_node("Meadow") if dest==1 else kitchen
    if !await open(origin): return
    click(panel.ApplePoint)
    await frames(4)
    await map_to(dest)
    var saves := current_scene.get_node("Saves")
    for i in 240:
        await process_frame
        OS.delay_msec(8)
        # A concurrent reader can prevent the writer from replacing world.json on Windows.
        if saves.Writing: continue
        if saves.get_node("SaveNotice").visible:
            check(false, "save blocked: "+saves.get_node("SaveNotice/Board/Detail").text)
            return
        var data := read_save()
        if data.is_empty() or data.Route.InTransit or data.Route.Origin.Place!=dest: continue
        if data.Basket.Counts[13]!="1": continue
        check(data.Basket.Counts[12]=="2", "one apple taken")
        var items: Array = data.Basket.Outside
        check(items.size()==limit, "limit after transfer")
        if items.size()!=limit: return
        for index in range(1,limit):
            check(items[index-1].Id==initial[index].Id, "only the oldest fruit returned")
        var last: Dictionary = items.back()
        check(last.Place==dest and last.Kind==12 and last.Remaining==4, "incoming apple")
        check(data.Choice==5+limit-1, "transferred apple stays selected")
        print("T17 place=", dest, " outside=", items.size(), " choice=", data.Choice)
        return
    check(false, "returned pear and saved destination")
