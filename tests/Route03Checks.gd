extends "WorldLayoutChecks.gd"

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size()!=1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    var folder := args[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")) or !FileAccess.file_exists(folder.path_join(".pets-v23")):
        quit(2)
        return
    root.size = Vector2i(1280,800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(90)
    if DisplayServer.get_name() != "headless": shots = folder
    var button := current_scene.get_node("Start/Continue") as BaseButton
    tap(button.get_global_rect().get_center())
    await frames(110)
    world = current_scene.get_node("World")
    travel = world.get_node("Travel")
    camera = world.get_node("Camera")
    pet = world.get_node("Target")
    head = pet.find_child("Head",true,false)
    layout = world.get_node("Layout")
    check(travel.Current == 0 and layout.has_node("Grove"), "migrated bedroom and grove")
    if !failures:
        addresses.append("Grove")
        check_paths()
        if folder.contains("oldtrip03"):
            var state: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("world/world.json")))
            check(!travel.InTransit and !state.Route.InTransit and state.Route.Origin.Place==0,"old destination retained")
            check(state.Version==23 and state.Route.Visits==127,"no visit in passing")
        elif folder.contains("map03"):
            await map_trip()
        else:
            await ring(0 if folder.contains("dry03") else 4)
    print("03-02/Route stops=",stops.size()," peak=",peak," failures=",failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func tap(at: Vector2) -> void:
    mouse(at,true)
    mouse(at,false)

func ring(portions: int) -> void:
    var can := layout.get_node("Spring/Can")
    check(can.Portions == portions,"water fixture")
    travel.Stopped.connect(func(location, spring, first): stops.append([location,spring,first]))
    var pages := [0,1,2,3,-1,4,5,6]
    for side in [1,-1]:
        for i in range(1,17):
            var target: int = pages[wrapi(side*i,0,8)]
            var spring := target == -1
            if spring: target = 3 if side==1 else 4
            var before := stops.size()
            key(side)
            check(travel.InTransit and travel.Target==target,"arrow "+str([side,i,target]))
            await follow("")
            check(stops.size()==before+1 and stops[-1]==[target,spring,before==6],"visit "+str(stops))
            check(travel.AtSpring==spring and travel.Current==target and can.Portions==portions,"bank and water")
            check(layout.Resolve(target).global_position.is_zero_approx(),"centered")
            check(layout.Resolve(6).can_process()==(target==6),"active grove only")
            if target==2: check(!layout.Resolve(6).visible,"distant grove hidden")
            if failures>4: return
        var count := stops.size()
        laps = 0
        previous_x = layout.Resolve(5).position.x
        for i in 16:
            key(side)
            for j in 9:
                await process_frame
                track_wrap()
        await follow("lap",1100)
        check(stops.size()==count+1 and travel.Current==0 and laps==side*2 and longest_hold<3,"rapid double lap")
    key(-1)
    await frames(33)
    key(1)
    await follow("")
    check(travel.Current==0,"reverse near grove")
    for step in [6,5]:
        key(-1)
        await follow("")
        check(travel.Current==step,"walk to meadow")
    for target in [1,5]:
        check(travel.Shortcut()>0,"shortcut")
        await follow("",240)
        check(travel.Current==target,"direct kitchen trip")

func map_trip() -> void:
    var atlas := world.get_node("WorldMap")
    var hud := current_scene.get_node("WorldHud")
    tap(hud.get_node("Map").get_global_rect().get_center())
    await frames(28)
    for size in [Vector2i(1024,768),Vector2i(1440,650),Vector2i(1280,800)]:
        root.size = size
        await frames(7)
        for i in 7:
            var at: Vector2 = atlas.Point(i)
            check(root.get_visible_rect().has_point(at) and atlas.Hit(at)==i,"target "+str([size,i]))
        var lens := atlas.get_node("Diorama/Camera") as Camera3D
        var crown := lens.unproject_position(Vector3(16, 8.6, -14.5))*Vector2(root.size)/Vector2(lens.get_viewport().size)
        check(atlas.Hit(crown)==6,"upper crown on map")
        for z in [-7.5,-6.2,-4.5,-2.5]:
            var edge := lens.unproject_position(Vector3(16,.25,z))*Vector2(root.size)/Vector2(lens.get_viewport().size)
            check(atlas.Hit(edge)==(6 if z < -5.5 else 5),"grove / meadow edge "+str([size,z,atlas.Hit(edge)]))
        check(atlas.Hit(atlas.SpringPoint())==7,"distinct spring")
    tap(atlas.Point(6))
    await frames(125)
    check(travel.Current==6 and !atlas.Opened,"map arrival")
    var tree := layout.get_node("Grove/Scenery/WonderTree")
    check(tree.has_node("Nest") and tree.get_node("Memory").get_child_count()==8,"nest and memory")
    await shot("grove")
    await handle_pet()
    tap(hud.get_node("Map").get_global_rect().get_center())
    await frames(24)
    await preload("WorldMapChecks.gd").verify_lift(self,atlas,6)
    tap(atlas.SpringPoint())
    await frames(122)
    check(travel.AtSpring and !atlas.Opened, "spring is not grove")
    var trip: int = travel.Confirm(6,2)
    check(trip!=0 and travel.Arrive(trip) and travel.CanReturn,"hint to grove")
    await frames(8)
    check(hud.get_node("Return").is_visible_in_tree(),"return control available")
    tap(hud.get_node("Return").get_global_rect().get_center())
    await frames(125)
    check(travel.AtSpring and !travel.CanReturn,"return to spring")
