extends "../BedChecks.gd"

var injected := false

func exercise(previous: Dictionary) -> void:
    await super.exercise(previous)
    if previous.is_empty():
        check(injected, "desktop hover injected during carry")

func frames(count: int) -> void:
    if count==34 and !injected and world and world.get_node("PointerRouter").CapturedId==pet.get_instance_id():
        injected = true
        await super.frames(5)
        var hover := InputEventMouseMotion.new()
        hover.position = Vector2(1280,1330)
        hover.button_mask = 0
        root.push_input(hover,true)
        await super.frames(count-5)
    else:
        await super.frames(count)
