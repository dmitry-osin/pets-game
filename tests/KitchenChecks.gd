# Two launches at 60 fps per fresh marked Pets-test-<case>18-* folder.
# Cases: free, trip, carry, empty, stop, close.
extends SceneTree

var path: String
var world: Node
var route: Node
var kitchen: Node
var sink: Node
var folder: String
var failures := 0
var camera: Camera3D
var cup: Node
var head: Node3D

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    failures += 1
    printerr("FAIL 02-18/", label)

func frames(count: int) -> void:
    for i in count:
        await process_frame

func click(at: Vector2) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)

func read_save() -> Dictionary:
    # On Windows a test reader can prevent the writer's atomic rename.
    if current_scene != null and current_scene.get_node("Saves").get("Writing"): return {}
    var file := FileAccess.open(path, FileAccess.READ)
    if file == null: return {}
    var body := file.get_as_text()
    file.close()
    var parsed := JSON.new()
    if parsed.parse(body) != OK or !(parsed.data is Dictionary):
        check(false, "invalid saved JSON")
        return {}
    return parsed.data

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    folder = args[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")):
        quit(2)
        return
    root.mode = Window.MODE_WINDOWED
    path = folder.path_join("world/world.json")
    var exists := FileAccess.file_exists(path)
    var previous := read_save()
    if exists and previous.is_empty():
        quit(2)
        return
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(90)
    if previous.is_empty():
        click(Vector2(400,340))
    else:
        click(current_scene.get_node("Start/Continue").get_global_rect().get_center())
    await frames(110)
    camera = current_scene.get_node("World/Camera")
    world = current_scene.get_node("World")
    route = world.get_node("Travel")
    kitchen = world.get_node("Layout/Kitchen")
    sink = kitchen.get_node("Sink")
    head = world.get_node("Target").find_child("Head", true, false)
    cup = kitchen.get_node("Cup")
    if folder.contains("trip18") or folder.contains("free18"):
        await partial(previous, folder.contains("trip18"))
    elif folder.contains("stop18") or folder.contains("close18"):
        await interrupt_fill(previous, folder.contains("stop18"))
    elif !previous.is_empty() and folder.contains("carry18"):
        check(previous.Choice == 5 and route.Current == 1, "selected loose kitchen fruit restored")
        var loose := kitchen.get_node("Basket/Apple4") as Node3D
        check(loose.get_node("Bite1").visible and loose.global_position.y > .26, "bite and local selection")
        click(camera.unproject_position(loose.global_position))
        await frames(30)
        check(absf(loose.global_position.x) < 4.5 and loose.global_position.y < .24, "cancel after restart")
        await map_to(5)
        check(world.get_node("Meadow/Basket/Apple4/Bite1").visible, "original meadow bite unchanged")
    elif !previous.is_empty():
        check(previous.Cup.AtSink and previous.Cup.Portions == 2, "committed partial fill on disk")
        check(route.Current == 1 and sink.Docked and !sink.Running and cup.Level == .5, "resume without stream")
        click(at("TapLeaf/Press"))
        await frames(94)
        check(!sink.Running and cup.Level == 1, "full and closed")
        await shot("full")
    elif folder.contains("carry18"):
        await carry()
    else:
        await empty()
    check(!current_scene.get_node("Saves/SaveNotice").visible, "no storage error")
    print("02-18/Kitchen failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func shot(label: String) -> void:
    if DisplayServer.get_name() == "headless": return
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(folder.path_join(label+".png"))

func at(id: String) -> Vector2:
    return camera.unproject_position(kitchen.get_node("Furniture/Daisy/"+id).global_position)

func mug(place: Node) -> Vector2:
    return camera.unproject_position(place.get_node("Cup/Mug").global_position)

func press(id: String) -> void:
    var button := current_scene.get_node("WorldHud/"+id) as BaseButton
    check(button.is_visible_in_tree(), "visible "+id)
    click(button.get_global_rect().get_center())

func travel(target: int) -> void:
    for i in 200:
        await process_frame
        if !route.InTransit and route.Current == target and !world.get_node("HouseView").Opened and !world.get_node("WorldMap").Opened: break
    await frames(10)
    check(!route.InTransit and route.Current == target, "travel to "+str(target))

func map_to(place: int) -> void:
    press("Map")
    await frames(23)
    var atlas := world.get_node("WorldMap")
    check(atlas.Opened, "map opens")
    if place == 1: await shot("map")
    click(atlas.Point(place))
    await travel(place)

func basket_home(count := 3) -> void:
    check(!world.get_node("Meadow/Basket/Willow").visible and !world.get_node("Meadow/Cup").visible,
        "no duplicate in meadow")
    check(kitchen.get_node("Basket/Willow").visible and cup.visible, "supplies on kitchen side")
    check(kitchen.get_node("Basket").find_children("Apple*", "Node3D", false, false).size() == count, "real remaining stock")

func empty() -> void:
    var meadow := world.get_node("Meadow")
    click(mug(meadow))
    click(camera.unproject_position(head.global_position))
    var hint := world.get_node("Wish/View")
    # The house invitation was interrupted by the first click. Its quiet time still applies.
    await frames(475)
    check(!hint.TapHint and cup.Level == 0, "empty mug waits for shared quiet")
    current_scene._process(22)
    for i in 475:
        await process_frame
        if hint.TapHint and hint.get_node("Cloud").visible: break
    check(cup.Level == 0 and cup.visible and !meadow.get_node("Cup").visible, "empty before home")
    check(hint.TapHint and meadow.get_node("Basket/Willow").visible, "optional tap cloud")
    var first_tap := Engine.get_process_frames()
    await frames(600)
    check(!hint.TapHint and cup.Level == 0 and route.Current == 5, "no forced travel")
    # Advance ordinary time only. A single 80 s step in a random rest would
    # halve hunger gain and shift the food reminder into the tap window.
    var activity := world.get_node("Target/Activity")
    for i in 900:
        if activity.Current == "Idle": break
        await process_frame
    check(activity.Current == "Idle", "ordinary interval before the next request")
    current_scene._process(80)
    var food_seen := false
    for i in 4900:
        await process_frame
        if hint.Prompt == "Food": food_seen = true
        if hint.TapHint and hint.get_node("Cloud").visible: break
    check(food_seen, "food can be requested while the tap reminder waits")
    check((Engine.get_process_frames() - first_tap) / 60.0 + 80 >= 125, "five seconds plus tap reminder delay")
    await frames(25)
    check(hint.TapHint and cup.Level == 0 and route.Current == 5, "ignoring never refills or moves the pet")
    await shot("hint")
    click(hint.get_node("Cloud").get_global_rect().get_center())
    await travel(1)
    if route.Current != 1: return
    basket_home()
    check(route.CanReturn and cup.Level == 0, "return before filling")
    await frames(45)
    await shot("first")
    press("Return")
    await travel(5)
    check(!route.CanReturn and cup.Level == 0, "original location")
    await map_to(1)
    basket_home()
    click(at("TapLeaf/Press"))
    await frames(570)
    check(sink.Running, "stream stays open before ten seconds")
    click(at("Dock"))
    await frames(45)
    check(sink.Running and cup.Level == 0, "playing resets idle and never fills undocked cup")
    await frames(565)
    check(!sink.Running, "idle stop")
    click(mug(kitchen))
    click(at("Dock"))
    await frames(20)
    check(sink.Docked and !sink.Running, "two-click installation requires opening")
    click(at("TapLeaf/Press"))
    await frames(65)
    check(sink.Running and cup.Level == .25, "one whole portion")
    await shot("pour")
    paused = true
    await frames(60)
    check(sink.Running and cup.Level == .25, "pause preserves flow")
    paused = false
    click(at("TapLeaf/Press"))
    await frames(35)
    check(cup.Level == .5 and !sink.Running, "manual stop completes second portion")
    click(at("TapLeaf/Press"))
    await frames(10)
    await map_to(5)
    check(!sink.Running and cup.Level == .5, "leave discards only unfinished portion")
    await map_to(1)
    check(sink.Docked and !sink.Running and cup.Level == .5, "return to sink")
    for i in 150:
        OS.delay_msec(6)
        await process_frame
        var data := read_save()
        if data.get("Cup", {}).get("AtSink", false) and data.Cup.Portions == 2 and data.Route.Origin.Place == 1 and !data.Route.InTransit: return
    check(false, "waiting for kitchen save")

func carry() -> void:
    var meadow := world.get_node("Meadow")
    var snack := meadow.get_node("Basket/Apple1") as Node3D
    click(camera.unproject_position(snack.global_position))
    click(camera.unproject_position(head.global_position))
    await frames(92)
    click(camera.unproject_position(snack.global_position))
    await frames(70)
    check(snack.get_node("Bite1").visible, "meadow bite")
    click(mug(meadow))
    await map_to(1)
    basket_home(2)
    var model := cup.get_node("Mug") as Node3D
    check(model.global_position.y < 1 and cup.Level == 1, "held cup beside pet")
    await shot("carried")
    click(at("Dock"))
    await frames(20)
    check(sink.Docked, "selection retained across entry")
    click(mug(kitchen))
    click(camera.unproject_position(Vector3(.5,0,1.9)))
    await frames(20)
    check(!sink.Docked, "take from sink")
    var event := InputEventMouseButton.new()
    event.position = mug(kitchen)
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = true
    root.push_input(event,true)
    var drag := InputEventMouseMotion.new()
    drag.position = at("Dock")
    drag.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(drag,true)
    event.position = drag.position
    event.pressed = false
    root.push_input(event,true)
    await frames(25)
    check(sink.Docked and !sink.Running and cup.Level == 1, "drag installation")
    var apple := kitchen.get_node("Basket/Apple1") as Node3D
    click(camera.unproject_position(apple.global_position))
    click(camera.unproject_position(head.global_position))
    await frames(92)
    check(apple.get_node("Bite1").visible, "eat at table")
    click(camera.unproject_position(apple.global_position))
    await frames(70)
    click(camera.unproject_position(apple.global_position))
    for i in 200:
        OS.delay_msec(10)
        await process_frame
        var data := read_save()
        if data.get("Choice", 0) == 5 and data.Basket.Outside.size() == 2: return
    check(false, "save selection after the meal")


func interrupt_fill(previous: Dictionary, manual: bool) -> void:
    var expected := 2 if manual else 1
    if !previous.is_empty():
        check(sink.Docked and !sink.Running and cup.Level == expected*.25, "only committed water after exit")
        click(mug(kitchen))
        click(camera.unproject_position(head.global_position))
        await frames(250)
        check(!sink.Docked and cup.Level == 0, "drink in the kitchen")
        click(mug(kitchen))
        click(at("Dock"))
        await frames(22)
        click(at("TapLeaf/Press"))
        for portion in range(1,5):
            await frames(45)
            check(cup.Level == .25*portion and sink.Running == (portion < 4), "three-second fill "+str(portion))
        return
    var meadow := world.get_node("Meadow")
    click(mug(meadow))
    click(camera.unproject_position(head.global_position))
    await frames(438)
    await map_to(1)
    click(mug(kitchen))
    click(at("Dock"))
    await frames(20)
    click(at("TapLeaf/Press"))
    await frames(72)
    check(cup.Level == .25 and sink.Running, "1.2 seconds")
    if manual: click(at("TapLeaf/Press"))
    paused = true
    for i in 200:
        OS.delay_msec(6)
        await process_frame
        var data := read_save()
        if data.get("Cup", {}).get("AtSink", false) and data.Cup.Portions == expected: return
    check(false, "synchronous stop before close")


func partial(previous: Dictionary, held: bool) -> void:
    if previous.is_empty():
        var meadow := world.get_node("Meadow")
        click(mug(meadow))
        click(camera.unproject_position(head.global_position))
        for i in 145:
            await process_frame
            if cup.Level < 1: break
        click(mug(meadow))
        await frames(90)
        check(cup.Level == .75, "one sip before kitchen")
        if held: click(mug(meadow))
        press("Map")
        await frames(23)
        click(world.get_node("WorldMap").Point(1))
        paused = true
        for i in 180:
            OS.delay_msec(6)
            await process_frame
            var data := read_save()
            if !data.is_empty() and data.Route.InTransit and data.Route.Target.Place == 1:
                check((data.Transfer == 1) == held and data.Cup.Portions == 3, "committed travel with water")
                return
        check(false, "trip not saved")
        return
    basket_home()
    check(route.Current == 1 and !route.InTransit and cup.Level == .75, "saved destination reached")
    var mug_at: Vector3 = cup.get_node("Mug").global_position
    var seat: Vector3 = kitchen.get_node("Furniture/PantryTable/MugSeat").global_position
    check(mug_at.is_equal_approx(seat) == !held, "only free cup on table")
    if !held: click(mug(kitchen))
    click(at("Dock"))
    await frames(25)
    check(sink.Docked and !sink.Running, "install after interrupted journey")
    click(at("TapLeaf/Press"))
    await frames(47)
    check(cup.Level == 1 and !sink.Running, "one missing portion")
    check(world.get_node("Meadow/PlayArea/Obstacles/Cup").disabled and
        world.get_node("Meadow/PlayArea/Obstacles/Basket").disabled, "free former footprints")
