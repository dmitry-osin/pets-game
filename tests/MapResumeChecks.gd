# Run twice with --fixed-fps 60 --script ... -- --pets-test-root=<fresh marked temp folder>.
# The second launch uses the first launch's save. Never run against a live profile.
extends SceneTree

# Include watch14 or ignore14 in the test directory name for alternate paths.
var path: String
var shots := ""
var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    printerr("FAIL 02-14/", label)
    failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

func space() -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event, true)

func click(point: Vector2) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = point
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)

func press(node: String) -> void:
    var button := current_scene.get_node(node) as BaseButton
    check(button.is_visible_in_tree() and !button.disabled, "unavailable " + node)
    click(button.get_global_rect().get_center())

func read_save() -> Dictionary:
    if !FileAccess.file_exists(path): return {}
    return JSON.parse_string(FileAccess.get_file_as_string(path))

func saved_after(revision: int) -> Dictionary:
    for i in 200:
        var data := read_save()
        if data.get("Revision", -1) > revision: return data
        OS.delay_msec(8)
        await process_frame
    check(false, "timed out waiting for save")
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
    var previous := read_save()
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    if DisplayServer.get_name() != "headless":
        shots = folder
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
    await frames(90)
    if previous.is_empty():
        await first_visit()
    else:
        await return_visit(previous)
    print("02-14/MapResume failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func shot(label: String) -> void:
    if shots.is_empty(): return
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(shots.path_join(label+".png"))

func first_visit() -> void:
    var view := current_scene.get_node("World/Wish/View")
    if !OS.get_cmdline_user_args()[0].contains("watch14"):
        click(Vector2(400,340))
    for i in 740:
        if view.get("Inviting")==true: break
        await process_frame
    await frames(37)
    check(view.get("Inviting")==true and view.get_node("Cloud").visible,"home invitation")
    if view.get("Inviting")!=true: return
    var eye := current_scene.get_node("World/Target").find_child("SoftFaceL",true,false) as MeshInstance3D
    var upward := eye.get_blend_shape_value(eye.find_blend_shape_by_name("LookUp"))
    check(upward>0.08, "invitation looks up "+str(upward))
    await shot("invitation")
    if path.contains("ignore14"):
        press("WorldHud/Next")
        await frames(170)
        check(!view.Inviting and current_scene.get_node("World/Travel").Current==0,"ignore invitation")
        press("WorldHud/Map")
        await frames(22)
        var rev: int = (await saved_after(-1)).Revision
        space()
        var saved := await saved_after(rev)
        for i in 12:
            if saved.Route.Origin.Place==0 and !saved.Route.InTransit: break
            saved = await saved_after(saved.Revision)
        check(!saved.Route.InTransit and !saved.HouseSeen,"browse without choosing")
        return
    press("World/Wish/View/Cloud")
    await frames(92)
    var house := current_scene.get_node("World/HouseView")
    check(house.Choosing,"invitation opens general view")
    click(house.RoomPoint(1))
    await frames(70)
    var travel := current_scene.get_node("World/Travel")
    check(travel.Current==1 and travel.CanReturn,"invitation adds return step")
    await shot("homeward")
    press("WorldHud/Map")
    await frames(28)
    await shot("kitchen")
    var current := await saved_after(-1)
    for i in 200:
        if current.Route.Origin.Place==1 and !current.Route.InTransit: break
        current = await saved_after(current.Revision)
    var before: int = current.Revision
    space()
    check(paused and current_scene.get_node("World/WorldMap").Opened, "pause on map")
    var begin := await saved_after(before)
    space()
    await frames(150)
    space()
    var frozen := await saved_after(begin.Revision)
    print("map ",current_scene.get_node("World/WorldMap").Opened," snapshots ",[begin.Revision, begin.ActiveSeconds, frozen.Revision, frozen.ActiveSeconds, frozen.Route.Origin.Place])
    check(frozen.ActiveSeconds==begin.ActiveSeconds and frozen.Route.Origin.Place==1,"map advanced day")
    space()
    await frames(12)
    var atlas := current_scene.get_node("World/WorldMap")
    click(atlas.Point(4))
    await frames(5)
    space()
    for i in 80:
        var data := read_save()
        if data.Route.InTransit and data.Route.Target.Place==4: return
        OS.delay_msec(8)
        await process_frame
    check(false,"confirmed map destination not saved")

func return_visit(previous: Dictionary) -> void:
    var ignored := path.contains("ignore14")
    check(previous.Route.InTransit!=ignored,"pending trip")
    await shot("title")
    press("Start/Continue")
    await frames(70)
    var travel := current_scene.get_node("World/Travel")
    check(travel.Current==(0 if ignored else 4) and !travel.InTransit and !travel.CanReturn,"restart at orchard")
    check(!current_scene.get_node("World/WorldMap").Opened,"did not restore unconfirmed UI")
