# Run three times with --fixed-fps 60 and the same fresh, marked --pets-test-root.
extends SceneTree

enum Place { BEDROOM, KITCHEN, STUDIO, POTS, ORCHARD, MEADOW }
enum Source { MANUAL, MAP, HINT, RETURN }
var failures := 0
var path: String
var stops := []

func _initialize() -> void:
    node_added.connect(watch)
    run.call_deferred()

func watch(node: Node) -> void:
    if node.name == "Travel" and node.get_parent().name == "World":
        node.Stopped.connect(func(place, spring, first): stops.append([place, spring, first]))

func check(ok: bool, label: String) -> void:
    if ok: return
    printerr("FAIL 02-10/", label)
    failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

func click(point: Vector2) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = point
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)

func saved() -> Dictionary:
    # A Windows replace can briefly deny a concurrent open. Poll again
    # without trying to parse an empty string as a completed checkpoint.
    var file := FileAccess.open(path,FileAccess.READ)
    if !file: return {}
    var data := file.get_as_text()
    file.close()
    return JSON.parse_string(data)

func wait_for_route(target: int, pending: bool, depth: int) -> Dictionary:
    for i in 200:
        if current_scene.get_node("Saves").Writing:
            OS.delay_msec(8)
            await process_frame
            continue
        var route: Dictionary = saved().get("Route", {})
        if !route.is_empty() and route.Target.Place == target and route.InTransit == pending and route.ReturnPath.size() == depth:
            return route
        OS.delay_msec(8)
        await process_frame
    check(false, "missing route on disk "+str([target,pending,depth]))
    return {}

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    var folder := args[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")):
        quit(2)
        return
    path = folder.path_join("world/world.json")
    var previous := saved()
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(90)
    var travel = current_scene.get_node("World/Travel")
    check(travel.Confirm(Place.KITCHEN, Source.MAP) == 0 and stops.is_empty(), "intro or start changed route")
    if previous.is_empty():
        click(Vector2(400, 340))
        await frames(15)
        await redirect(travel)
    else:
        check(previous == saved(), "title advanced pending trip")
        click(current_scene.get_node("Start/Continue").get_global_rect().get_center())
        await frames(65)
        travel = current_scene.get_node("World/Travel")
        if previous.Route.InTransit:
            await resume_trip(travel)
        else:
            await return_path(travel)
    print("02-10/Route stops=", stops, " failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func redirect(travel: Node) -> void:
    var old := []
    for place in [Place.BEDROOM, Place.KITCHEN, Place.BEDROOM, Place.KITCHEN, Place.BEDROOM, Place.MEADOW]:
        old.append(travel.Confirm(place, Source.MANUAL))
    var last: int = travel.Confirm(Place.ORCHARD, Source.MANUAL)
    check(last > 0 and !old.has(0), "confirmation blocked")
    if last == 0: return
    for ticket in old:
        check(!travel.Arrive(ticket), "outdated arrival")
    var pointer := current_scene.get_node("World/PointerRouter")
    check(!pointer.can_process() and !current_scene.get_node("World/Wish/View").is_processing(), "gameplay during travel")
    click(current_scene.get_node("World/Camera").unproject_position(Vector3(-4.15, 0, -1.7)))
    check(!current_scene.get_node("World/Destination").visible, "ground click during travel")
    paused = true
    check(!travel.Arrive(last) and travel.Confirm(Place.POTS, Source.MANUAL) == 0, "paused trip changed")
    await frames(5)
    paused = false
    check(travel.Current == Place.MEADOW and travel.Target == Place.ORCHARD and stops.is_empty(), "early stop")
    var route := await wait_for_route(Place.ORCHARD, true, 0)
    check(!route.is_empty() and route.Visits == 1 << Place.MEADOW, "visited in passing")
    # Quit without calling Arrive, leaving the last confirmation on disk.

func resume_trip(travel: Node) -> void:
    check(stops == [[Place.ORCHARD, false, true]] and travel.Current == Place.ORCHARD, "wrong restored stop")
    print("02-10/after interruption ", stops)
    var route := await wait_for_route(Place.ORCHARD, false, 0)
    check(!route.is_empty() and route.Visits == (1 << Place.MEADOW | 1 << Place.ORCHARD), "intermediate visit")
    check(travel.Arrive(travel.Confirm(Place.MEADOW, Source.MAP)), "back to meadow")
    check(travel.Arrive(travel.Confirm(Place.POTS, Source.HINT)) and travel.CanReturn, "first hint step")
    var trip: int = travel.ConfirmSpring(Place.POTS, Source.HINT)
    check(travel.Arrive(trip) and !travel.Arrive(trip) and travel.AtSpring, "spring visit")
    check(stops.size() == 4 and travel.CanReturn, "duplicate stop or no return")
    await wait_for_route(Place.POTS, false, 2)
    var pet := current_scene.get_node("World/Target") as Node3D
    pet.position = Vector3(1.65,0,1.3)
    var loupe := current_scene.get_node("World/Loupe/Button") as BaseButton
    for i in 100:
        if !loupe.disabled: break
        await process_frame
    check(!loupe.disabled, "loupe available in garden")
    click(loupe.get_global_rect().get_center())
    await frames(80)
    root.focus_exited.emit()
    for i in 100:
        if saved().Mode == 2: break
        OS.delay_msec(8)
        await process_frame
    check(saved().Mode == 2, "close view outside meadow not saved")

func return_path(travel: Node) -> void:
    check(stops.is_empty() and travel.AtSpring and travel.CanReturn, "lost history or repeated entry")
    var restored := current_scene.get_node("World/Target") as Node3D
    check(restored.position.distance_to(Vector3(1.65,0,1.3))<0.03 and !current_scene.get_node("WorldHud").visible, "pose and close view in garden")
    click(current_scene.get_node("World/Loupe/Button").get_global_rect().get_center())
    await frames(80)
    check(travel.Arrive(travel.ReturnStep()) and travel.Current == Place.POTS and !travel.AtSpring, "return to pots")
    check(travel.Arrive(travel.ReturnStep()) and !travel.CanReturn and travel.ReturnStep() == 0, "return to origin")
    check(stops == [[Place.POTS, false, false], [Place.MEADOW, false, false]], "repeat visits")
    check(current_scene.get_node("World/PointerRouter").can_process(), "input still blocked")
    await wait_for_route(Place.MEADOW, false, 0)
    var pet := current_scene.get_node("World/Target") as Node3D
    var before := pet.global_position
    click(current_scene.get_node("World/Camera").unproject_position(Vector3(-4.15, 0, -1.7)))
    check(current_scene.get_node("World/Destination").visible, "missing destination after return")
    await frames(60)
    check(before.distance_to(pet.global_position) > 0.1, "pet did not follow click after return")
    check(travel.Arrive(travel.Confirm(Place.POTS, Source.HINT)), "second hint chain")
    check(travel.Arrive(travel.ConfirmSpring(Place.POTS, Source.HINT)), "second spring")
    await wait_for_route(Place.POTS, false, 2)
    check(travel.ConfirmSpring(Place.POTS, Source.MAP) == 0 and travel.CanReturn, "no-op lost return path")
    var manual: int = travel.Confirm(Place.MEADOW, Source.MANUAL)
    check(travel.Arrive(manual) and !travel.CanReturn and travel.ReturnStep() == 0, "manual trip kept history")
    check(stops.size() == 5 and !stops[3][2], "repeat spring treated as new")
    await wait_for_route(Place.MEADOW, false, 0)
