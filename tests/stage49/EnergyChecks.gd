extends "../EnergyChecks.gd"

func rest(clip: String) -> bool:
    var before: float = world.ActiveSeconds
    var running := current_scene.is_processing()
    var ok = await super.rest(clip)
    check(world.ActiveSeconds>before, "world clock advances until "+clip)
    check(current_scene.is_processing()==running, "restore manual clock after "+clip)
    return ok
