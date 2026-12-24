extends SceneTree

var failures := 0
var world: Node
var atlas: Node
var hud: Node
var route: Node
var shots := ""

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if !ok:
        printerr("FAIL 02-14/",label)
        failures += 1

func frames(n: int) -> void:
    for i in n: await process_frame

func click(at: Vector2, button := MOUSE_BUTTON_LEFT) -> void:
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.button_index = button
        event.pressed = down
        root.push_input(event,true)

func shot(label: String) -> void:
    if shots.is_empty(): return
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(shots.path_join(label+".png"))

func run() -> void:
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        for arg in OS.get_cmdline_user_args():
            var folder := arg.trim_prefix("--pets-test-root=")
            if FileAccess.file_exists(folder.path_join(".pets-test")): shots = folder
        await frames(5)
    root.size = Vector2i(1280,800)
    await frames(42)
    world = main.get_node("World")
    route = world.get_node("Travel")
    hud = main.get_node("WorldHud")
    atlas = world.get_node_or_null("WorldMap")
    check(atlas != null and hud.has_node("Map"),"map button and scene")
    if atlas: await exercise()
    print("02-14/WorldMap failures=",failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func key(code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.physical_keycode = code
        event.pressed = down
        root.push_input(event,true)

func press(id: String) -> void:
    var button := hud.get_node(id) as BaseButton
    check(button.is_visible_in_tree(),"visible "+id)
    click(button.get_global_rect().get_center())

func show_map() -> void:
    press("Map")
    await frames(24)
    check(atlas.Opened and !hud.visible,"map owns input")
    check(atlas.Here==route.Current,"pet location")

func hover_here() -> void:
    await verify_lift(self, atlas, route.Current)

static func verify_lift(driver: SceneTree, atlas: Node, here: int) -> void:
    var leaf := atlas.get_node("Diorama/Leaf") as Node3D
    var path: String = ["House/Interior/BedroomSet","House/Interior/KitchenSet",
        "House/Interior/StudioSet","Pots","Orchard","Meadow","Grove"][here]
    var floor_node := atlas.get_node("Diorama/"+path) as Node3D
    var base := floor_node.global_position.y
    var feet := Vector3(0,.16,1.65) if here<3 else Vector3(0,.27,3.8)
    var hover := InputEventMouseMotion.new()
    hover.position = atlas.Point(here)
    driver.root.push_input(hover,true)
    await driver.frames(18)
    driver.check(atlas.Hovered==here and floor_node.global_position.y>base,"raised current place "+str(here))
    for i in 38:
        driver.check(leaf.global_position.distance_to(floor_node.to_global(feet))<.125,"feet follow "+str(here))
        if i==22: await driver.shot("here-"+str(here))
        await driver.process_frame
    hover.position = Vector2(4,4)
    driver.root.push_input(hover,true)
    await driver.frames(15)
    driver.check(is_equal_approx(floor_node.global_position.y,base) and leaf.global_position.distance_to(floor_node.to_global(feet))<.125,"settle after hover")

func exercise() -> void:
    await show_map()
    await shot("atlas")
    await hover_here()
    check(atlas.Hit(Vector2(120,676))==-1,"back leaf excludes pots")
    var sizes := [Vector2i(1024,768),Vector2i(1440,650),Vector2i(1280,800)]
    if DisplayServer.get_name()=="headless": sizes.push_front(Vector2i(3840,1600))
    for size in sizes:
        root.size = size
        await frames(6)
        for i in 6:
            var at: Vector2 = atlas.Point(i)
            check(root.get_visible_rect().has_point(at) and atlas.Hit(at)==i,"target "+str([size,i]))
        var buffer: Vector2i = atlas.get_node("Diorama").size
        check(buffer.x*buffer.y <= 2560*1600 and absf(buffer.aspect()-size.aspect())<.005,"bounded map with same aspect")
        if size.x==1024: await shot("compact")
    var hover := InputEventMouseMotion.new()
    hover.position = atlas.Point(4)
    root.push_input(hover,true)
    await frames(15)
    check(atlas.Hovered==4,"orchard hover")
    await shot("hover")
    click(hover.position,MOUSE_BUTTON_WHEEL_UP)
    key(KEY_RIGHT)
    check(!route.InTransit and atlas.Opened,"wheel and key blocked")
    key(KEY_SPACE)
    await frames(4)
    check(paused and atlas.Opened,"pause covers map")
    key(KEY_SPACE)
    await frames(5)
    key(KEY_ESCAPE)
    await frames(16)
    check(!paused and !atlas.Opened and route.Current==5,"escape closed only map")
    key(KEY_M)
    await frames(20)
    click(atlas.Point(1),MOUSE_BUTTON_RIGHT)
    await frames(18)
    check(!atlas.Opened and route.Current==5 and !world.get_node("HouseView").Seen,"cancel without visit")
    for i in [1,2,0,3,4,5]:
        await show_map()
        if route.Current!=5: await hover_here()
        click(atlas.Point(i))
        check(route.InTransit and route.Target==i,"one tap confirms "+str(i))
        var count := 0
        while (atlas.Opened or route.InTransit or world.get_node("HouseView").Opened) and count<135:
            count+=1
            if count==30 and i==1:
                check(world.get_node("HouseView").Opened and !world.get_node("HouseView").Choosing,"first address reveals house")
                await shot("direct")
            if count==37 and i==3: await shot("trip")
            await process_frame
        check(count>=59 and count<=121 and route.Current==i,"duration and arrival "+str([i,count]))
        await frames(5)
    check(world.get_node("HouseView").Seen,"addressed entry")
    await hint_path()
    await show_map()
    click(atlas.get_node("Back").get_global_rect().get_center())
    await frames(20)
    check(route.CanReturn and route.AtSpring and !atlas.Opened,"cancel keeps return path")
    press("Return")
    await frames(124)
    check(route.Current==3 and !route.AtSpring and route.CanReturn,"spring to pots")
    await shot("return")
    key(KEY_ESCAPE)
    check(!paused and route.InTransit, "escape takes return step")
    if paused:
        key(KEY_SPACE)
        press("Return")
    await frames(124)
    check(route.Current==5 and !route.CanReturn and !hud.get_node("Return").visible,"last step")
    await hint_path()
    await show_map()
    click(atlas.Point(4))
    await frames(122)
    check(route.Current==4 and !route.CanReturn,"map clears path")

func hint_path() -> void:
    check(route.Arrive(route.Confirm(3,2)),"hint to pots")
    check(route.Arrive(route.ConfirmSpring(3,2)),"hint to spring")
    await frames(8)
    check(hud.get_node("Return").visible,"return leaf")
