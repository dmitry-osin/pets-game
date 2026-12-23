# Same isolated two-launch fixture as WorldClockChecks. Use a fresh marked folder.
extends "WorldClockChecks.gd"

func sun() -> DirectionalLight3D:
    return current_scene.get_node("World/Meadow/Sun")

func shot(label: String) -> void:
    if DisplayServer.get_name() == "headless": return
    root.mode = Window.MODE_WINDOWED
    root.size = Vector2i(1280,800)
    await frames(6)
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(path.get_base_dir().get_base_dir().path_join(label+".png"))

func first_visit() -> void:
    # Wait for both publications even when the headless clock outruns disk I/O.
    var intro := await saved_after(0)
    if intro.is_empty(): return
    click(Vector2(400,340))
    await frames(120)
    var initial := await saved_after(intro.Revision)
    if initial.is_empty(): return
    current_scene._process(606.0)
    await frames(15)
    space()
    var saved := await saved_after(initial.Revision)
    if saved.is_empty(): return
    check(paused and saved.ActiveSeconds > 606, "evening saved")
    print("02-29/dusk saved ", saved.ActiveSeconds)

func return_visit(previous: Dictionary) -> void:
    var title := current_scene.get_node("Start")
    var direction := sun().rotation
    check(title.visible and sun().light_color.b < 0.6, "title uses saved sunset")
    await shot("title")
    press("Start/Replay")
    await frames(78)
    check(absf(sun().rotation_degrees.x + 42.5) < 0.01 and sun().light_color.b > 0.6, "isolated morning")
    click(Vector2(400,340))
    var map_key := InputEventAction.new()
    map_key.action = "world_map"
    map_key.pressed = true
    root.push_input(map_key,true)
    check(!current_scene.get_node("World/PointerRouter").can_process() and !current_scene.get_node("World/WorldMap").Opened, "no map between skip and title")
    await frames(64)
    check(title.visible and previous == read_save() and direction.is_equal_approx(sun().rotation), "evening restored after replay")
    press("Start/Continue")
    await frames(90)
    check(!title.visible and direction.is_equal_approx(sun().rotation), "continue in same light")
    var world := current_scene.get_node("World")
    var atlas := world.get_node("WorldMap")
    var route := world.get_node("Travel")
    for place in [3,4,0,2]:
        press("WorldHud/Map")
        await frames(27)
        click(atlas.Point(place))
        await frames(163)
        check(route.Current == place and !route.InTransit and direction.is_equal_approx(sun().rotation), "evening travel to "+str(place))
        await shot(["bedroom","","studio","pots","orchard"][place])
    print("02-29/returned ",previous.ActiveSeconds)
