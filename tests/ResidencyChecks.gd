# Godot .NET, fresh marked --pets-test-root per run. Use the same window and
# --audio-driver Dummy for both builds. Wall intervals require a real renderer.
# Run again on the same save for Continue. Use soak46- in a fresh directory
# name for twelve laps at --fixed-fps 60 --quit-after 12000.
extends SceneTree

var world: Node
var route: Node
var layout: Node
var atlas: Node
var house: Node
var pointer: Node
var saves: Node
var voices: int
var failures := 0
var stops := []
var stage := ""
var last := 0
var timings := PackedInt64Array()
var writing := PackedByteArray()
var lap := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    failures += 1
    if failures<12: printerr("FAIL 02-46/",label)

func sample() -> void:
    var now := Time.get_ticks_usec()
    if last:
        timings.append(now-last)
        writing.append(1 if saves.Writing else 0)
    last = now

func mark(label: String) -> void:
    if !stage.is_empty():
        print("frames ",lap," ",stage," ",timings," ",writing)
    timings.clear()
    writing.clear()
    stage = label

func memory() -> void:
    print("memory ",lap," ",Time.get_ticks_msec()," ",OS.get_static_memory_usage()," ",
        Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED)," ",get_node_count()," ",
        Performance.get_monitor(Performance.OBJECT_RESOURCE_COUNT)," ",
        Performance.get_monitor(Performance.PHYSICS_3D_ACTIVE_OBJECTS))

func frames(n: int) -> void:
    for i in n: await process_frame

func click(at: Vector2) -> void:
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event,true)

func arrived(place: int) -> void:
    for i in 270:
        if !route.InTransit and !atlas.Opened and !house.Opened: break
        if route.Moving: check(!pointer.can_process(),"input during movement")
        await process_frame
    check(route.Current==place and !route.InTransit and pointer.can_process(),"arrive "+str(place))
    for index in 6:
        check(layout.Resolve(index).can_process()==(place==index),"only destination active")
    check(layout.Resolve(place).is_visible_in_tree(),"visible "+str(place))
    await frames(7)

func cross(place: int) -> void:
    mark("map"+str(place))
    var start := Time.get_ticks_usec()
    atlas.Open()
    print("open ",lap," map ",Time.get_ticks_usec()-start)
    await frames(18)
    check(atlas.Opened,"map visible")
    atlas.Choose(place)
    await arrived(place)

func circuit() -> void:
    stops.clear()
    mark("reverse")
    var stale: int = route.Page(1)
    await frames(10)
    route.Page(1)
    await frames(7)
    route.Page(-1)
    check(stale>0 and !route.Arrive(stale),"reject stale arrival")
    await arrived(0)
    mark("house")
    var start := Time.get_ticks_usec()
    house.OpenHome()
    print("open ",lap," house ",Time.get_ticks_usec()-start)
    for i in 130:
        if house.Choosing: break
        await process_frame
    check(house.Choosing,"cutaway")
    click(house.RoomPoint(1))
    await arrived(1)
    await cross(4)
    mark("pages")
    for i in 3: route.Page(-1)
    await arrived(1)
    await cross(5)
    check(stops==[0,1,4,1,5],"no intermediate visits "+str(stops))
    mark("idle")
    await frames(28)
    mark("")
    check(world.get_node("WorldAudio").get_child_count()==voices,"bounded audio players")
    memory()

func bind_world() -> void:
    world = current_scene.get_node("World")
    route = world.get_node("Travel")
    layout = world.get_node("Layout")
    atlas = world.get_node("WorldMap")
    house = world.get_node("HouseView")
    pointer = world.get_node("PointerRouter")
    voices = world.get_node("WorldAudio").get_child_count()
    route.Stopped.connect(func(place, _spring, _first): stops.append(place))

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size()!=1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    var folder := args[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")):
        quit(2)
        return
    var resume := FileAccess.file_exists(folder.path_join("world/world.json"))
    seed(4601)
    print("pid46 ",OS.get_process_id()," ",Time.get_ticks_msec())
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    saves = current_scene.get_node("Saves")
    if DisplayServer.get_name()!="headless":
        root.mode = Window.MODE_WINDOWED
        await frames(3)
        root.size = Vector2i(1280,800)
        root.content_scale_size = Vector2i(2560,1600)
        root.content_scale_mode = Window.CONTENT_SCALE_MODE_VIEWPORT
        DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
        Engine.max_fps = 60
    else:
        root.size = Vector2i(1280,800)
    print("setup46 ",Time.get_ticks_msec())
    await frames(90)
    print("ready46 ",Time.get_ticks_msec()," window ",root.size," viewport ",root.get_visible_rect().size,
        " texture ",root.get_texture().get_size()," vsync ",DisplayServer.window_get_vsync_mode()," cap ",Engine.max_fps)
    if resume:
        var title_world := current_scene.get_node("World")
        check(title_world.has_node("WorldMap/Diorama/Orchard/Scenery/AppleTree/Slot7"),"prepared on title")
        var start := Time.get_ticks_usec()
        click(current_scene.get_node("Start/Continue").get_global_rect().get_center())
        var elapsed := Time.get_ticks_usec()-start
        await process_frame
        check(is_instance_valid(title_world) and current_scene.get_node("World")==title_world,"resume prepared world")
        print("resume46 ",elapsed," ",Time.get_ticks_usec()-start)
    else:
        click(Vector2(400,340))
    bind_world()
    await frames(75)
    check(route.Current==5,"route starts on meadow")
    check(world.get_node("Loupe").visible and world.get_node("Wish").visible,"interaction layers restored")
    check(world.get_node("Meadow/Ball").is_visible_in_tree() and world.get_node("Meadow/Visitors").can_process(),"meadow restored")
    check(atlas.has_node("Diorama/Orchard/Scenery/AppleTree/Slot7"),"orchard prepared before first click")
    check(house.has_node("Diorama/House/Interior/StudioSet/ArtStand"),"studio prepared before first click")
    memory()
    process_frame.connect(sample)
    var count := 12 if folder.contains("soak46-") else 3
    var steady := 0
    for i in range(1,2 if resume else count+1):
        lap = i
        await circuit()
        if lap==2: steady = get_node_count()
        if lap>2: check(get_node_count()==steady,"no extra nodes on repeat")
        if failures>0: break
    process_frame.disconnect(sample)
    print("02-46/Residency failures=",failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)
