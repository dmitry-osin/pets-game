# Run at 60 fps with a fresh marked Pets-test-<case>19-* folder.
# Cases: apple (three launches), mug and preview (two), arrow, doors, dry, circuit and local (one each).
extends SceneTree

var path: String
var world: Node
var route: Node
var kitchen: Node
var atlas: Node
var folder: String
var failures := 0
var camera: Camera3D
var head: Node3D

func _initialize() -> void:
    run.call_deferred()

var suite := "02-19/Transfer"
var captures := {}
var active_seed := {}

func check(ok: bool, label: String) -> void:
    if ok: return
    failures += 1
    printerr("FAIL ", suite, "/", label)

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
    # The writer replaces the file atomically. Retry an unavailable handle, never parse an open error.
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
    atlas = world.get_node("WorldMap")
    head = world.get_node("Target").find_child("Head", true, false)
    # Legacy drivers use an empty argument to distinguish the first interaction from a restart.
    if folder.contains("-active03-"):
        check(previous.get("Version")==23 and previous.Life.Phase==4, "active 0.3 world")
        if FileAccess.file_exists(folder.path_join(".first-active")):
            active_seed = previous
            previous = {}
    await exercise(previous)
    for label in captures:
        captures[label].save_png(folder.path_join(label+".png"))
    print(suite," failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func exercise(previous: Dictionary) -> void:
    if folder.contains("apple19"):
        await apple_trip(previous)
    elif folder.contains("preview19"):
        await preview_trip(previous)
    elif folder.contains("mug19"):
        await mug_trip(previous)
    elif folder.contains("dry19"):
        await dry_trip()
    elif folder.contains("doors19"):
        await doors()
    elif folder.contains("circuit19"):
        await circuit()
    elif folder.contains("arrow19"):
        await arrow_trip()
    else:
        await local_only()

func shot(label: String) -> void:
    if DisplayServer.get_name() == "headless": return
    await RenderingServer.frame_post_draw
    # Encoding a PNG synchronously can push a real-time gesture past its threshold.
    captures[label] = root.get_texture().get_image()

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
    check(atlas.Opened, "map opens")
    click(atlas.Point(place))
    await travel(place)

func point(node: Node3D) -> Vector2:
    return camera.unproject_position(node.global_position)

func apple_at(room: Node) -> Node3D:
    var items := room.find_children("Apple*", "Node3D", true, false)
    for apple in items:
        if apple.get_parent().name == "Basket": return apple
    return null

func saved(place: int, flying: bool, selection: int) -> Dictionary:
    for i in 245:
        OS.delay_msec(9)
        await process_frame
        var state := read_save()
        if state.is_empty() or !state.has("Transfer"): continue
        if state.Route.Target.Place == place and state.Route.InTransit == flying and (
                state.Transfer if flying else state.Choice) == selection: return state
    check(false, "waiting for committed state "+str([place,flying,selection]))
    return {}

func preview_trip(previous: Dictionary) -> void:
    var meadow := world.get_node("Meadow")
    var fruit := meadow.get_node("Basket/Apple1") as Node3D
    if previous.is_empty():
        click(point(fruit))
        press("Map")
        await frames(30)
        check(atlas.Opened and !route.InTransit, "browse is not a trip")
    else:
        check(!atlas.Opened and route.Current == 5 and !route.InTransit, "resume at origin")
        check(fruit.position.y > meadow.get_node("Basket/Willow/Seat0").position.y + .05, "same selection")
    var data := await saved(5, false, 2)
    if !data.is_empty():
        check(!data.Ate and data.Basket.Outside.is_empty() and data.Basket.Counts[12] == "3", "no preview withdrawal")
    if !previous.is_empty():
        click(point(fruit))
        await frames(5)
        press("Map")
        await frames(24)
        check(atlas.Opened and !atlas.has_node("Diorama/TravelItem"), "cancel removes miniature")

func apple_trip(previous: Dictionary) -> void:
    var meadow := world.get_node("Meadow")
    var bedroom := world.get_node("Layout/Bedroom")
    if previous.is_empty():
        var fruit := meadow.get_node("Basket/Apple1") as Node3D
        click(point(fruit))
        press("Map")
        await frames(26)
        var mini := atlas.get_node_or_null("Diorama/TravelItem") as Node3D
        check(mini != null and mini.visible, "selected apple on map")
        await shot("map-apple")
        click(atlas.get_node("Back").get_global_rect().get_center())
        await frames(28)
        check(!atlas.Opened and !route.InTransit and route.Current == 5, "cancel map")
        check(fruit.position.y > meadow.get_node("Basket/Willow/Seat0").position.y + .05, "reservation retained")
        press("Map")
        await frames(20)
        click(atlas.Point(0))
        paused = true
        var pending := await saved(0, true, 2)
        if !pending.is_empty():
            check(!pending.Ate and pending.Basket.Outside.is_empty() and pending.Basket.Counts[12] == "3", "no early consumption")
        return
    var item := apple_at(bedroom)
    check(route.Current == 0 and item != null, "bedroom after interrupted trip")
    if !item: return
    check(item.global_position.y > .26 and item.get_node("Whole").visible, "whole and selected")
    await shot("bedroom")
    var data := await saved(0, false, 5)
    if data.is_empty(): return
    check(!data.Ate and data.Basket.Outside.size() == 1 and data.Basket.Counts[12] == "2", "one apple arrived")
    if previous.Route.InTransit: return
    click(point(head))
    await frames(91)
    check(item.get_node("Bite1").visible, "explicit second click feeds")
    click(point(item))
    await frames(80)
    click(point(item))
    press("Map")
    await frames(25)
    await shot("map-bite")
    check(atlas.get_node("Diorama/TravelItem").find_child("Bite1", true, false).visible, "bitten miniature")
    click(atlas.Point(2))
    await travel(2)
    var studio := world.get_node("Layout/Studio")
    var moved := apple_at(studio)
    check(apple_at(bedroom) == null and moved != null, "no duplicate after second trip")
    if !moved: return
    check(moved.get_node("Bite1").visible and moved.global_position.y > .26, "bite and selection survive")
    var landed := await saved(2, false, 5)
    if !landed.is_empty():
        check(landed.Basket.Outside[0].Id == data.Basket.Outside[0].Id and landed.Basket.Outside[0].Remaining == 3, "identity")
    click(point(moved))
    await frames(8)
    check(moved.global_position.y < .23, "cancel beside pet")

func mug_trip(previous: Dictionary) -> void:
    var meadow := world.get_node("Meadow")
    var studio := world.get_node("Layout/Studio")
    if previous.is_empty():
        click(mug(meadow))
        press("Map")
        await frames(25)
        await shot("map-mug")
        click(atlas.Point(2))
        await travel(2)
    var cup := studio.get_node_or_null("Cup")
    check(cup != null and cup.visible and !meadow.get_node("Cup").visible, "single travelling mug")
    if !cup or !cup.visible: return
    check(cup.Level == 1 and cup.get_node("Mug").global_position.y > .30, "no automatic sip")
    await shot("studio")
    var data := await saved(2, false, 1)
    if previous.is_empty() or data.is_empty(): return
    click(point(head))
    await frames(80)
    click(mug(studio))
    await frames(75)
    check(cup.Level == .75 and cup.visible, "one deliberate sip")
    await map_to(1)
    check(!cup.visible and kitchen.get_node("Cup").visible and cup.Level == .75, "unused mug returns with water")
    var seat := kitchen.get_node("Furniture/PantryTable/MugSeat") as Node3D
    check(kitchen.get_node("Cup/Mug").global_position.is_equal_approx(seat.global_position), "on first kitchen table")

func arrow_trip() -> void:
    var meadow := world.get_node("Meadow")
    click(point(meadow.get_node("Basket/Apple1")))
    press("Next")
    await travel(0)
    var apple := apple_at(world.get_node("Layout/Bedroom"))
    check(apple != null and apple.get_node("Whole").visible, "click arrow with selected fruit")
    if !apple: return
    press("Previous")
    await travel(5)
    check(apple_at(world.get_node("Layout/Bedroom")) == null, "remove from old room")
    var data := await saved(5, false, 5)
    if !data.is_empty(): check(!data.Ate and data.Basket.Outside.size() == 1, "no automatic feeding")

func dry_trip() -> void:
    var meadow := world.get_node("Meadow")
    click(mug(meadow))
    await map_to(2)
    click(point(head))
    await frames(470)
    var cup := kitchen.get_node("Cup")
    check(cup.visible and cup.Level == 0, "empty mug back in kitchen")
    await map_to(5)
    check(meadow.get_node("PlayArea/Obstacles/Cup").disabled, "no invisible cup after drinking away")
    await map_to(1)
    click(mug(kitchen))
    await map_to(0)
    check(cup.visible and cup.Level == 0 and !world.get_node("Layout/Bedroom/Cup").visible,
        "empty mug stays behind without blocking travel")

func doors() -> void:
    var house := world.get_node("HouseView")
    click(mug(world.get_node("Meadow")))
    await map_to(0)
    press("Home")
    await frames(65)
    check(house.Choosing, "overview with selected mug")
    if !house.Choosing: return
    click(house.RoomPoint(2))
    await travel(2)
    check(world.get_node("Layout/Studio/Cup").visible, "overview delivers mug")
    click(house.PassagePoint("Arch"))
    await travel(1)
    check(kitchen.get_node("Cup").visible and kitchen.get_node("Cup").Level == 1, "arch delivers mug")
    await saved(1, false, 1)

func circuit() -> void:
    var meadow := world.get_node("Meadow")
    click(point(meadow.get_node("Basket/Apple2")))
    press("Next")
    await frames(12)
    press("Next")
    await frames(12)
    press("Next")
    await travel(2)
    check(!kitchen.get_node("Basket/Willow").visible, "passing kitchen is not a visit")
    var start := await saved(2, false, 5)
    if start.is_empty(): return
    for target in [3, 4, 5, 0, 1]:
        await map_to(target)
        var current := await saved(target, false, 5)
        if current.is_empty(): return
        var outside: Array = current.Basket.Outside
        check(!current.Ate and outside.size() == 1 and outside[0].Place == target and
            outside[0].Id == start.Basket.Outside[0].Id, "same apple through all six places")
    check(kitchen.get_node("Basket/Willow").visible, "only the final visit moves basket")

func local_only() -> void:
    var ball := world.get_node("Meadow/Ball") as Node3D
    click(point(ball))
    await frames(60)
    await map_to(1)
    check(ball.get_parent().name == "Meadow" and !kitchen.has_node("Ball"), "ball stays on meadow")
    check(kitchen.get_node("Cup").visible and kitchen.get_node("Basket/Willow").visible, "free supplies")
