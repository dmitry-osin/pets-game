extends "../EnergyChecks.gd"

func exercise(_previous: Dictionary) -> void:
    suite = "49/Rest"
    pet = world.get_node("Target")
    activity = pet.get_node("Activity")
    tree = pet.get_node("Motion")
    var last := ""
    var yawn := false
    var curl := false
    var view = world.get_node("Wish/View")
    current_scene._process(423.0)
    for i in 20500:
        await process_frame
        var clip = tree.tree_root.get_node("Settle").animation
        var state = activity.Current+"/"+view.Prompt+"/"+view.Interest+"/"+str(clip)
        if state!=last:
            print("OBS ", i," ", state, " fatigue=", world.Fatigue)
            last = state
        if activity.Current=="Rest" and tree.get("parameters/Stop/active"):
            if clip==&"StretchYawn" and !yawn:
                await frames(135)
                print("OBS yawn ", weight("SoftFaceR","Surprise")," blink=", weight("SoftFaceL","Blink"))
                yawn = weight("SoftFaceR","Surprise")>.7 and weight("SoftFaceL","Blink")>.8
            if clip==&"CurlUp" and yawn:
                curl = true
                break
    check(yawn,"visible yawn")
    check(curl,"curl at limit")
