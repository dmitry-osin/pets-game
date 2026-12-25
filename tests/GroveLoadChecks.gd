extends "StoryChecks.gd"

# T37. Warm up once, then compare the same three trips without stalling the renderer.
var memory: Node
var tree_view: Node
var lap := 0
var trace: FileAccess
var phase := "entry"
var last := 0

func flush() -> void:
    await frames(3)
    for i in 300:
        if !saves.Writing: return
        await process_frame
    check(false,"writer busy")

func mark(label: String, ms := 0.0) -> void:
    var views := books.find_children("*","SubViewport",true,false).size()
    print("LOAD ", JSON.stringify({"lap":lap,"event":label,"epoch_ms":roundi(Time.get_unix_time_from_system()*1000),
        "ms":ms,"views":views,"nodes":get_node_count(),
        "video":Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED),
        "pipelines":Performance.get_monitor(Performance.PIPELINE_COMPILATIONS_SURFACE)}))

func sample() -> void:
    var now := Time.get_ticks_usec()
    if last:
        trace.store_line("%d,%s,%d" % [lap,phase,now-last])
    last=now

func exercise(previous: Dictionary) -> void:
    books=nest.get_node("Library/Books")
    tree_view=world.get_node("Layout/Grove/Scenery/WonderTree")
    check(root.has_focus() and root.size==Vector2i(1280,800) and root.get_texture().get_size()==Vector2(2560,1600),"window")
    check(Engine.max_fps==60 and DisplayServer.window_get_vsync_mode()==DisplayServer.VSYNC_DISABLED,"timing")
    check(world.Detail==2 and world.get_node("Camera").get("_blur")==true,"graphics")
    root.focus_exited.connect(func(): check(false,"focus lost"),CONNECT_ONE_SHOT)
    trace=FileAccess.open(folder.path_join("load.csv"),FileAccess.WRITE)
    trace.store_line("lap,phase,us")
    process_frame.connect(sample)
    if folder.contains("-orbitload03-"):
        await flight()
    else:
        memory=nest.get_node("Memories")
        await frames(100)
        check(previous.Life.Story.Generation==1001 and previous.Life.Rewards.Places.size()==24,"archive and garden")
        for i in 4:
            lap=i
            await trip()
            if failures: break
    process_frame.disconnect(sample)
    trace.close()

func tap(id: int) -> void:
    click(memory.Point(id))
    await flush()

func page(id: int) -> void:
    click(books.Point(id))
    await frames(1)
    for i in 300:
        if !books.Loading and !saves.Writing: return
        await process_frame
    check(false,"book timeout")

func trip() -> void:
    phase="garden"
    check(memory.Friends==8 and memory.Branch==0,"eight favorites")
    mark("start")
    await tap(3)
    check(memory.Branch==125 and tree_view.Memories==8,"last branch")
    await tap(31)
    await frames(74)
    check(memory.Guest==1000 and memory.Friends==9,"full garden")
    mark("full")
    await tap(8)
    check(memory.Reading==1000,"cloud")
    phase="book"
    var start := Time.get_ticks_usec()
    await page(1)
    check(books.Generation==1000 and books.Mode==2,"last butterfly")
    mark("open",(Time.get_ticks_usec()-start)/1000.0)
    await page(36)
    await page(20)
    await page(7)
    phase="replay"
    await frames(100)
    check(books.Playing and books.Action==52,"change replay")
    mark("replay")
    for i in 2700:
        if !books.Playing: break
        await process_frame
    check(!books.Playing,"complete transformation")
    phase="return"
    await page(2)
    await page(2)
    await frames(12)
    check(books.Mode==0 and memory.Reading==1000 and memory.Branch==125,"return to flower")
    check(books.find_children("*","SubViewport",true,false).is_empty(),"release memory player")
    await tap(5)
    await tap(6)
    await tap(20)
    await frames(75)
    check(memory.Friends==9 and memory.Guest==985 and memory.Branch==124,"replace visitor")
    await tap(8)
    await page(1)
    check(books.Generation==985 and books.Mode==2,"other volume")
    await page(2)
    await tap(5)
    await tap(5)
    await frames(25)
    phase="map"
    press("WorldHud/Map")
    await frames(60)
    var atlas := world.get_node("WorldMap")
    check(atlas.Opened,"map")
    mark("map")
    # Re-selecting this same garden keeps the guest. Leave it before the next lap.
    click(atlas.Point(5))
    await frames(200)
    await flush()
    check(world.get_node("Travel").Current==5 and memory.Guest==0,"visitor left")
    press("WorldHud/Map")
    await frames(60)
    click(atlas.Point(6))
    await frames(220)
    await flush()
    check(!atlas.Opened and world.get_node("Travel").Current==6,"back to grove")
    mark("end")

func flight() -> void:
    var director := nest.get_node("Change")
    check(nest.Phase==11,"orbit at entry")
    phase="orbit"
    mark("orbit")
    for i in 600:
        if nest.Phase==12: break
        await process_frame
    check(nest.Phase==12,"flight")
    phase="fly"
    mark("flight")
    var trail := 0
    for i in 300:
        var e := InputEventMouseMotion.new()
        e.position=root.get_visible_rect().size*.5+Vector2.RIGHT.rotated(i*.14)*490
        root.push_input(e,true)
        await process_frame
        trail=maxi(trail,director.TrailLength)
    check(trail>0 and !director.Landed and nest.Phase==12,"cursor flight")
    await flush()
    check(read_save().Life.Phase==12,"durable flight")
    mark("end")
