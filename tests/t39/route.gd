# Autoload in the disposable release copy only. No global pointer or keyboard events.
extends Node

var tree: SceneTree
var root: Window
var main: Node
var world: Node
var route: Node
var atlas: Node
var house: Node
var camera: Camera3D
var saves: Node
var folder: String
var mode: String
var section := "first"
var phase := "intro"
var laps := 0
var days := 0
var active := 0.0
var prior := 0.0
var last := 0
var writing := false
var frames_file: FileAccess
var events: FileAccess
var next_memory := 0
var stopped := false
var pipelines := PackedInt64Array()

func _ready() -> void:
    tree = get_tree()
    root = tree.root
    process_mode = Node.PROCESS_MODE_ALWAYS
    mode = ProjectSettings.get_setting("t39/mode")
    var args := OS.get_cmdline_user_args()
    if args.size() != 1 or not args[0].begins_with("--pets-test-root="):
        tree.quit(2)
        return
    folder = args[0].trim_prefix("--pets-test-root=")
    # Main._enter_tree has already committed the egg. The runner checks freshness before launch.
    if not FileAccess.file_exists(folder.path_join(".pets-test")) or not FileAccess.file_exists(folder.path_join(".pets-v23")):
        tree.quit(2)
        return
    frames_file = FileAccess.open(folder.path_join("frames.csv"), FileAccess.WRITE)
    events = FileAccess.open(folder.path_join("events.csv"), FileAccess.WRITE)
    frames_file.store_line("ms,us,section,phase,writing,active,days,laps")
    events.store_line("ms,epoch_ms,event,active,video_bytes,nodes")
    RenderingServer.frame_post_draw.connect(first_draw, CONNECT_ONE_SHOT)
    await tree.process_frame
    main = tree.current_scene
    world = main.get_node("World")
    camera = world.get_node("Camera")
    route = world.get_node("Travel")
    atlas = world.get_node("WorldMap")
    house = world.get_node("HouseView")
    saves = main.get_node("Saves")
    if mode != "rehearse":
        print("T39 display ", root.size, " render ", root.get_texture().get_size(),
              " gpu ", RenderingServer.get_video_adapter_name(), " fps ", Engine.max_fps)
        await check_display()
        root.focus_exited.connect(func(): fail("focus lost"))
        await require(root.has_focus(), "focus")
    tree.process_frame.connect(sample)
    await run_route()

func check_display() -> void:
    await require(root.size == Vector2i(1280,800) and root.get_texture().get_size() == Vector2(2560,1600), "resolution")
    await require(Engine.max_fps == 60 and DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED, "timing")
    await require(world.Detail==2 and main.get_node("Nest").Phase==0, "shadows and initial egg")
    print("T39 shadows=", world.Detail, " blur=", camera.get("_blur"))
    await require(camera.get("_blur")==true, "blur")

func first_draw() -> void:
    print("T39 first draw ms ", Time.get_ticks_msec())

func fail(label: String) -> void:
    if stopped: return
    stopped = true
    print("T39 FAIL ", section, "/", phase, " ", label)
    frames_file.flush()
    events.flush()
    tree.quit(1)

func require(condition: bool, label: String) -> void:
    if not condition:
        fail(label)
        await root.tree_exiting

func mark(label: String) -> void:
    events.store_line("%d,%d,%s,%.6f,%d,%d" % [Time.get_ticks_msec(),
        roundi(Time.get_unix_time_from_system()*1000), label, active,
        Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED), tree.get_node_count()])
    events.flush()
    frames_file.flush()

func sample() -> void:
    if stopped: return
    if main.get_node("Pause/Panel").visible:
        fail("manual pause")
        return
    var now := Time.get_ticks_usec()
    if mode == "smoke":
        var counts := PackedInt64Array([
            Performance.get_monitor(Performance.PIPELINE_COMPILATIONS_CANVAS),
            Performance.get_monitor(Performance.PIPELINE_COMPILATIONS_MESH),
            Performance.get_monitor(Performance.PIPELINE_COMPILATIONS_SURFACE),
            Performance.get_monitor(Performance.PIPELINE_COMPILATIONS_DRAW),
            Performance.get_monitor(Performance.PIPELINE_COMPILATIONS_SPECIALIZATION)])
        if counts != pipelines or (last and now-last>33330):
            print("T39 pipelines ",phase," ms=",now/1000," frame_us=",now-last if last else 0," totals=",counts)
            pipelines = counts
    var t: float = world.ActiveSeconds
    if phase not in ["intro","egg","hatch","naming","sleep","waking"]:
        active += maxf(0, t - prior)
    prior = t
    var saving: bool = saves.Writing
    if last:
        frames_file.store_line("%d,%d,%s,%s,%d,%.6f,%d,%d" % [now / 1000, now-last,
            section, phase, int(saving or writing), active, days, laps])
    writing = saving
    last = now
    if now >= next_memory:
        next_memory = now + 2000000
        mark("sample")

func ticks(count: int) -> void:
    for i in count: await tree.process_frame

func until(test: Callable, label: String, limit := 420) -> void:
    for i in limit:
        if test.call(): return
        if mode=="rehearse" and saves.Writing: OS.delay_msec(3)
        await tree.process_frame
    await require(false, label)

func button(at: Vector2, down: bool) -> void:
    var e := InputEventMouseButton.new()
    e.position = at
    e.button_index = MOUSE_BUTTON_LEFT
    e.pressed = down
    root.push_input(e, true)

func click(at: Vector2) -> void:
    button(at, true)
    button(at, false)

func move(at: Vector2, held := false) -> void:
    var e := InputEventMouseMotion.new()
    e.position = at
    e.button_mask = MOUSE_BUTTON_MASK_LEFT if held else 0
    root.push_input(e, true)

func key(code: Key, ctrl := false) -> void:
    for down in [true, false]:
        var e := InputEventKey.new()
        e.keycode = code
        e.ctrl_pressed = ctrl
        e.pressed = down
        root.push_input(e, true)

func point(node: Node3D) -> Vector2:
    return camera.unproject_position(node.global_position)

func hud(id: String) -> void:
    click(main.get_node("WorldHud/" + id).get_global_rect().get_center())

func arrive(place: int) -> void:
    await until(func(): return route.Current == place and not route.InTransit and not atlas.Opened and not house.Opened, "arrival " + str(place), 600)
    await ticks(12)

func travel(place: int, spring := false) -> void:
    phase = "spring" if spring else "map" + str(place)
    hud("Map")
    await ticks(26)
    await require(atlas.Opened, "open map")
    click(atlas.SpringPoint() if spring else atlas.Point(place))
    await arrive(place)
    await require(route.AtSpring == spring, "spring destination")

func saved() -> Dictionary:
    if saves.Writing: return {}
    var file := FileAccess.open(folder.path_join("world/world.json"), FileAccess.READ)
    if not file: return {}
    var state = JSON.parse_string(file.get_as_text())
    return state if state is Dictionary else {}

func durable(count: int) -> void:
    for i in 300:
        if mode == "rehearse": OS.delay_msec(4)
        await ticks(2)
        var state := saved()
        if state.has("Catalog") and state.Catalog.Originals.size() == count and not tree.paused:
            return
    await require(false, "saved drawings " + str(count))

func garden() -> void:
    await grow_and_visit()
    await shake_trees()

func grow_and_visit() -> void:
    await travel(3)
    phase = "harvest"
    var pots := world.get_node("Layout/Pots")
    var fields := pots.get_node("Scenery")
    var chest := fields.get_node("Chest")
    var can := world.get_node("Layout/Spring/Can")
    var soil := []
    for i in 4:
        var pot := fields.get_node("Pot" + str(i+1))
        soil.append(camera.unproject_position(pot.global_position + Vector3.UP*.91))
    click(point(fields.get_node("Pot1/Slot0")))
    if mode=="smoke": print("T39 picked ms=",Time.get_ticks_msec())
    click(camera.unproject_position(pots.get_node("Basket").to_global(Vector3(0,1.02,-.26))))
    await ticks(20)
    await require(not fields.get_node("Pot1/Slot0").visible, "harvest")
    phase = "plant"
    for i in range(1,4):
        click(camera.unproject_position(chest.global_position + Vector3.UP*.6))
        if mode=="smoke": print("T39 opened ms=",Time.get_ticks_msec())
        await ticks(24)
        await require(chest.Opened, "packets")
        click(chest.PacketPoint([0,2,7,10][i]))
        click(soil[i])
        if mode=="smoke": print("T39 sown ms=",Time.get_ticks_msec())
        await ticks(6)
        await require(not chest.Opened, "sow")
    phase = "water"
    click(camera.unproject_position(can.global_position + Vector3.UP*.36))
    for i in 4:
        click(soil[i])
        if mode=="smoke": print("T39 poured ms=",Time.get_ticks_msec())
        await ticks(8)
        await require(can.Portions == 3-i, "pour " + str(i))
    await ticks(165)
    await travel(3, true)
    await ticks(40)
    var pond := world.get_node("Layout/Spring/Life")
    for actor in ["Fish1", "Frog", "Dragonfly"]:
        click(point(pond.get_node(actor)))
        await ticks(4)
        await require(pond.Focus == actor, actor)
        await ticks(90)

func shake_trees() -> void:
    await travel(4)
    phase = "orchard"
    for id in ["AppleTree","PearTree"]:
        var trunk := world.get_node("Layout/Orchard/Scenery/" + id)
        var at := camera.unproject_position(trunk.to_global(Vector3(0,.64,.34)))
        button(at,true)
        move(at + Vector2.RIGHT*115,true)
        await ticks(10)
        await require(absf(trunk.rotation.z) > .02, id)
        button(at,false)
        await ticks(80)

func draw() -> void:
    await travel(2)
    var easel := world.get_node("Layout/Studio/Scenery/Easel")
    var palette := easel.get_node("Tools/Palette")
    var finish := easel.get_node("Tools/FinishDrawing")
    for n in range(1,7):
        phase = "draw" + str(n)
        click(point(easel.get_node("Canvas")))
        await ticks(65)
        await require(easel.Opened, "enter easel")
        var paper: Rect2 = easel.PaperRect()
        click(palette.ToolPoint(2))
        for j in 5:
            click(palette.ToolPoint(3+(n+j)%7))
            for i in 38:
                var x := float(i)/37
                var at := paper.position + paper.size * Vector2(.13+x*.74,.56+.064*j-.39*sin(x*PI*(n-1)))
                if i == 0: button(at, true)
                else: move(at, true)
                if i == 37: button(at, false)
                await ticks(1)
        await require(easel.Actions == 5, "five strokes")
        var actions: int = easel.Actions
        key(KEY_Z,true)
        await ticks(4)
        await require(easel.Actions == actions-1, "undo")
        key(KEY_Y,true)
        await require(easel.Actions == actions, "redo")
        click(palette.ToolPoint(17))
        await ticks(30)
        await require(finish.visible, "finish")
        click(finish.ButtonPoint(0 if n <= 5 else 3))
        await durable(mini(n,5))
        await until(func(): return not easel.Opened, "publish")
        await ticks(18)
    await until(func(): return saved().get("Draft") != null, "draft")

func album() -> void:
    phase = "album"
    var book := world.get_node("Album")
    var gallery := book.get_node("Gallery")
    var placement := book.get_node("Placement")
    hud("Album")
    await ticks(45)
    await require(book.Opened, "open")
    if not book.Pages:
        click(book.TabPoint())
        await ticks(45)
    await require(book.Works == 4, "spread")
    key(KEY_RIGHT)
    await ticks(45)
    await require(book.Index == 1 and book.Works == 1, "last page")
    key(KEY_LEFT)
    await ticks(45)
    await require(book.Index == 0, "first page")
    click(book.WorkPoint(0))
    await until(func(): return gallery.visible and gallery.Loaded, "gallery")
    await ticks(34)
    phase = "placement"
    for room in 3:
        click(gallery.HousePoint())
        await ticks(42)
        click(placement.RoomPoint(room))
        await ticks(62)
        await require(placement.Selected == room, "room " + str(room))
        click(placement.ConfirmPoint())
        await ticks(68)
        await require(not placement.visible and gallery.visible, "frame")
    key(KEY_ESCAPE)
    await ticks(35)
    click(book.BackPoint())
    await ticks(20)
    await require(not book.Opened, "close album")

func navigate() -> void:
    phase = "reverse"
    await require(route.Page(1) > 0, "forward")
    await ticks(10)
    await require(route.Page(1) > 0, "continue")
    await ticks(7)
    await require(route.Page(-1) > 0, "reverse")
    await arrive(6)
    await require(route.Page(1) > 0, "bedroom after grove")
    await arrive(0)
    phase = "house"
    house.OpenHome()
    await until(func(): return house.Choosing, "cutaway")
    click(house.RoomPoint(1))
    await arrive(1)
    phase = "fast"
    for i in 8:
        await require(route.Page(-1) > 0, "fast lap")
    await require(route.InTransit, "fast lap started")
    await arrive(1)
    await travel(5)

func circuit() -> void:
    section = "lap" + str(laps+1)
    for direction in [1,-1]:
        phase = "forward" if direction == 1 else "back"
        for i in 8:
            var spring: bool = !route.AtSpring and route.Current==(3 if direction==1 else 4)
            var target: int = route.Current if spring else posmod(route.Current + direction,7)
            await require(route.Page(direction) > 0, "page")
            await arrive(target)
            await require(route.AtSpring==spring, "spring page")
    await navigate()
    await album()
    phase = "rest"
    await ticks(240)
    await durable(5)
    laps += 1
    mark("lap" + str(laps))
    print("T39 ", section, " active ", active)
    section = "between"
    await ticks(120)

func evening() -> void:
    section = "night" + str(days+1)
    phase = "fireflies"
    var flies := world.get_node("Fireflies")
    await ticks(60)
    await require(flies.visible, "nightfall")
    var fly := flies.get_node("Firefly1")
    button(point(fly),true)
    await ticks(4)
    await require(flies.Held, "firefly capture")
    for i in 95:
        var a := TAU*i/94
        move(root.get_visible_rect().size*Vector2(.5+.26*sin(a),.325-.15*sin(2*a)),true)
        await ticks(1)
    await require(flies.TrailCount > 40, "trail")
    button(point(fly),false)
    await ticks(32)
    await tuck_in()
    await until(func(): return world.ActiveSeconds < 60, "sunrise", 950)
    phase = "waking"
    await ticks(225)
    await durable(5)
    days += 1
    await until(func(): return saved().get("DaysLived",0) == days, "morning save")
    await require(saved().Pet.Day==days+1 and saved().Life.Phase==4, "one morning per night")
    mark("morning" + str(days))
    await travel(5)

func tuck_in() -> void:
    await travel(0)
    phase = "bed"
    var room := world.get_node("Layout/Bedroom")
    var bed := room.get_node("Scenery/Bed")
    var head := world.get_node("Target").find_child("Head",true,false)
    click(camera.unproject_position(bed.to_global(Vector3(-.25,.84,.12))))
    await until(func(): return bed.get_node("Model/Pillow").position.y < -.09, "walk", 1300)
    await ticks(42)
    var edge := camera.unproject_position(bed.to_global(Vector3(1.19,1,.26)))
    click(edge)
    click(point(head))
    await ticks(42)
    await require(room.get_node("Tray").visible, "tray")
    var food: Node3D
    for item in room.get_node("Basket").get_children():
        if item is Node3D and item.visible and item.get("Remaining") != null:
            food = item
            break
    await require(food != null, "food")
    click(point(food))
    await ticks(6)
    click(point(head))
    await ticks(78)
    click(point(head))
    await ticks(55)
    click(point(room.get_node("BedCup/Mug")))
    click(point(head))
    await ticks(78)
    click(point(head))
    await ticks(55)
    phase = "sleep"
    click(edge)
    click(point(head))
    move(Vector2(160,700))
    await until(func(): return room.get_node("Night").Seconds > 0, "tuck")

func birth() -> void:
    var nest := main.get_node("Nest")
    await require(nest.Phase==0 and route.Current==6, "first flight")
    await until(func(): return nest.Phase==1 and not saves.Writing, "intro", 2000)
    phase = "egg"
    await ticks(100)
    for i in 3:
        var p: Vector2 = nest.EggPoint
        var stroke := root.get_visible_rect().size.y*.05
        button(p,true)
        move(p+Vector2.RIGHT*stroke,true)
        move(p-Vector2.RIGHT*stroke,true)
        button(p,false)
        await ticks(28)
        await until(func(): return nest.Steps==i+1 and not saves.Writing, "stroke "+str(i+1))
    phase = "hatch"
    await until(func(): return nest.Phase==3 and not saves.Writing, "hatch", 900)
    phase = "naming"
    await ticks(25)
    click(nest.Point(1))
    await ticks(55)
    click(nest.Point(4))
    await until(func(): return nest.Phase==4 and world.ActiveSeconds>.1 and not saves.Writing, "morning")
    await require(saved().Life.Name==1 and saved().Pet.Day==1, "first name")
    mark("intro_end")
    phase = "grove"
    await ticks(90)
    hud("Previous")
    await arrive(5)
    await ticks(50)

func run_route() -> void:
    await birth()
    await garden()
    if mode != "smoke":
        await draw()
        await travel(5)
        await navigate()
        await album()
        mark("baseline")
        for day in 3:
            if mode == "rehearse":
                for repeat in 2: await circuit()
                # Only the headless diagnostic may advance a synthetic day.
                await require(DisplayServer.get_name() == "headless", "diagnostic only")
                main._process(601.0)
                await ticks(8)
            else:
                while world.ActiveSeconds < 600:
                    await circuit()
            await evening()
        await require(days == 3 and active >= 1800, "three days")
    await ticks(10)
    mark("end")
    stopped = true
    print("T39 DONE ", mode)
    tree.quit(0)
