# Run twice at 60 fps with the same marked directory. Keep fatigue different from elapsed time.
extends "WorldClockChecks.gd"

func first_visit() -> void:
    var intro := await saved_after(0)
    if intro.is_empty(): return
    click(Vector2(400,340))
    await frames(120)
    var world := current_scene.get_node("World")
    var initial := await saved_after(intro.Revision)
    if initial.is_empty(): return
    current_scene._process(440.25)
    var ball: Node3D = world.get_node("Meadow/Ball/RedBall")
    click(world.get_node("Camera").unproject_position(ball.global_position))
    await frames(4)
    current_scene._process(20)
    var before: float = world.Fatigue
    space()
    var saved := await saved_after(initial.Revision)
    if saved.is_empty(): return
    await frames(75)
    check(paused and world.Fatigue == before, "pause")
    check(absf(saved.Fatigue-before)<.00001 and saved.Fatigue > saved.ActiveSeconds+9, "save actual effort")
    print("02-30/pause ", saved.Fatigue, " at ",saved.ActiveSeconds)

func return_visit(previous: Dictionary) -> void:
    check(current_scene.get_node("Start").visible, "start")
    press("Start/Replay")
    await frames(90)
    click(Vector2(400,340))
    await frames(70)
    check(current_scene.get_node("Start").visible and previous == read_save(), "isolated replay")
    press("Start/Continue")
    var world := current_scene.get_node("World")
    check(absf(world.Fatigue-previous.Fatigue)<.00001,"restored before first frame")
    await frames(60)
    space()
    var saved := await saved_after(previous.Revision)
    if saved.is_empty(): return
    check(paused and absf(saved.Fatigue-previous.Fatigue-1)<.00001,"only one ordinary second")
    print("02-30/return ", previous.Fatigue," -> ",saved.Fatigue)
