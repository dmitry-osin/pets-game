extends SceneTree

var failures := 0
var world: Node
var house: Node
var route: Node
var shots := ""

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if !ok:
        printerr("FAIL 02-13/",label)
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
    house = world.get_node_or_null("HouseView")
    var cottage := world.get_node("Meadow/House") as Node3D
    var camera := world.get_node("Camera") as Camera3D
    var door := camera.unproject_position(cottage.global_position+Vector3.UP*0.68)
    await shot("home")
    var hover := InputEventMouseMotion.new()
    hover.position = camera.unproject_position(Vector3(2.025,0.75,-3.85))
    root.push_input(hover,true)
    check(house.Hovered!="House","foreground shrub has priority")
    click(door)
    await frames(33)
    await shot("facade")
    await frames(18)
    await shot("opening")
    await frames(44)
    check(house != null and house.Choosing, "front door must reveal three rooms")
    if house != null: await exercise(main,door)
    print("02-13/House failures=",failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func exercise(main: Node, door: Vector2) -> void:
    var home := main.get_node("WorldHud/Home") as BaseButton
    check(house.Seen and route.Current == 5 and !route.InTransit and !home.visible,"overview is not a room")
    await shot("rooms")
    click(Vector2(50,600),MOUSE_BUTTON_RIGHT)
    await frames(28)
    check(!house.Opened and route.Current==5,"cancel without visit")
    click(door)
    await frames(37)
    check(house.Choosing,"short repeat")
    click(house.RoomPoint(1))
    await frames(34)
    check(route.Current==1,"destination must be visible under fading cutaway")
    await shot("approach")
    await frames(31)
    check(route.Current==1 and home.is_visible_in_tree(),"kitchen")
    await shot("kitchen")
    var held := InputEventMouseButton.new()
    held.button_index = MOUSE_BUTTON_LEFT
    held.position = home.get_global_rect().get_center()
    held.pressed = true
    root.push_input(held,true)
    var key := InputEventKey.new()
    key.keycode = KEY_RIGHT
    key.pressed = true
    root.push_input(key,true)
    key.pressed = false
    root.push_input(key,true)
    held.position = Vector2(640,400)
    held.pressed = false
    root.push_input(held,true)
    check(!route.InTransit,"held home owns input")
    if route.InTransit: return
    click(home.get_global_rect().get_center())
    await frames(37)
    check(house.Choosing,"inside overview")
    click(house.RoomPoint(0))
    await frames(65)
    check(route.Current==0,"bedroom")
    await shot("bedroom")
    await passage("Stairs",1)
    await passage("Exit",5)
    check(!home.is_visible_in_tree(),"outside button")
    house.OpenRoom(2,2)
    await frames(20)
    check(!house.Choosing and route.Target==2,"addressed entry")
    await frames(100)
    check(route.Current==2 and route.CanReturn,"studio from hint")
    await shot("studio")
    await passage("Veranda",3)
    await passage("Steps",2)
    await passage("Arch",1)
    await passage("Arch",2)
    root.size = Vector2i(1024,768)
    await frames(5)
    click(home.get_global_rect().get_center())
    await frames(38)
    check(house.Choosing and root.get_visible_rect().has_point(house.RoomPoint(2)), "4:3 room framing")
    await shot("compact")
    root.size = Vector2i(850,760)
    await frames(6)
    var lens := house.get_node("Diorama/Camera") as Camera3D
    check(lens.size >= 30.99*root.size.y/root.size.x,"window resize during overview")
    click(house.RoomPoint(2))
    await frames(55)
    check(!house.Opened and route.Current==2, "current room")

    root.size = Vector2i(1280,800)
    await frames(6)
    click(main.get_node("WorldHud/Previous").get_global_rect().get_center())
    await arrival()
    check(route.Current==1 and !house.Opened, "leaf takes studio to kitchen")
    await swipe(Vector2(1175,130),-0.21)
    await arrival()
    check(route.Current==2 and !house.Opened, "background swipe returns to studio")

func arrival() -> void:
    for i in 150:
        if !route.InTransit: break
        await process_frame
    check(!route.InTransit, "arrival within budget")
    await frames(4)

func mouse(point: Vector2, down: bool, index := MOUSE_BUTTON_LEFT) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = index
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func move(point: Vector2) -> void:
    var event := InputEventMouseMotion.new()
    event.button_mask = MOUSE_BUTTON_MASK_LEFT
    event.position = point
    root.push_input(event, true)

func swipe(start: Vector2, width: float) -> void:
    mouse(start, true)
    var end := start + Vector2(width * root.size.x, 0)
    for i in 5:
        move(start.lerp(end, (i + 1) / 5.0))
        await frames(2)
    mouse(end, false)

func passage(id: String, expected: int) -> void:
    var at: Vector2 = house.PassagePoint(id)
    var motion := InputEventMouseMotion.new()
    motion.position = at
    root.push_input(motion,true)
    await frames(10)
    check(house.Hovered==id,"passage hover "+id)
    click(at)
    var sample := false
    for i in 200:
        if !route.InTransit: break
        if !sample and route.Progress>=0.5:
            sample = true
            if id in ["Stairs","Steps","Veranda"]:
                var clip := "SlideLeaf" if id == "Veranda" else "StepStair"
                check(world.get_node("Target/Motion").get("parameters/PassageShot/active")==true,"active clip "+id)
                check(world.get_node("Target/Motion").get("CrossingClip")==clip,"route pose "+id)
            await shot(id)
        await process_frame
    await frames(6)
    check(route.Current==expected and !route.InTransit, "passage "+id)
