extends "../EnergyChecks.gd"

func rest(clip: String) -> bool:
    current_scene.set_process(true)
    var ok = await super.rest(clip)
    current_scene.set_process(false)
    return ok
