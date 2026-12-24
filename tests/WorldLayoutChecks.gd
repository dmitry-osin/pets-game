# Godot .NET --fixed-fps 60. Embedded world, no personal save.
extends SceneTree

var addresses := ["Bedroom", "Kitchen", "Studio", "Pots", "Orchard", "Meadow"]
var failures := 0
var world: Node
var layout: Node
var travel: Node
var camera: Camera3D
var pet: Node3D
var head: Node3D
var stops := []
var shots := ""
var laps := 0
var previous_x := 0.0
var still := 0
var longest_hold := 0
var ground := {}
var planted := {}
var slide := 0.0
var supports := 0
var peak := 0.0
var peak_turn := 0.0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    if failures < 12: printerr("FAIL 02-12/", label)
    failures += 1

func frames(n: int) -> void:
    for i in n: await process_frame

func key(direction: int) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_RIGHT if direction > 0 else KEY_LEFT
        event.pressed = down
        root.push_input(event,true)

func mouse(at: Vector2, down: bool) -> void:
    var e := InputEventMouseButton.new()
    e.position = at
    e.button_index = MOUSE_BUTTON_LEFT
    e.pressed = down
    root.push_input(e,true)

func move(at: Vector2) -> void:
    var e := InputEventMouseMotion.new()
    e.position = at
    e.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(e,true)

func shot(label: String) -> void:
    if shots.is_empty(): return
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(shots.path_join(label + ".png"))

func run() -> void:
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        for arg in OS.get_cmdline_user_args():
            if arg.begins_with("--pets-test-root="):
                var folder := arg.trim_prefix("--pets-test-root=")
                if FileAccess.file_exists(folder.path_join(".pets-test")): shots = folder
        await frames(5)
    root.size = Vector2i(1280,800)
    world = main.get_node("World")
    travel = world.get_node("Travel")
    camera = world.get_node("Camera")
    pet = world.get_node("Target")
    head = pet.find_child("Head",true,false)
    travel.Stopped.connect(func(location, _spring, _first): stops.append(location))
    await frames(35)
    layout = world.get_node_or_null("Layout")
    check(layout != null and !world.has_node("StandIn"), "six separate locations required")
    if layout:
        for foot in pet.find_children("Foot*", "MeshInstance3D", true, false):
            ground[foot] = foot.global_position.y
        check_paths()
        await exercise()

    print("02-12/foot contacts=", supports, " slide=",slide)
    check(supports>50 and slide<0.001, "planted paws on level bridges")
    print("02-12/Layout stops=", stops, " peak screen step=",peak," turn=",peak_turn," failures=",failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func check_paths() -> void:
    var places := []
    for i in addresses.size():
        var place: Node = layout.Resolve(i)
        check(place.name == addresses[i] and !places.has(place), "distinct location " + str(i))
        places.append(place)
        for side in [-1,1]:
            var j := wrapi(i+side,0,addresses.size())
            var path: PackedVector3Array = layout.Path(i,j)
            check(path.size()>3 and layout.Reachable(i,j), "reachable " + str([i,j]))
            var back: PackedVector3Array = layout.Path(j,i)
            check(path[0].is_equal_approx(back[-1]) and path[-1].is_equal_approx(back[0]), "shared endpoints")
    check(layout.Reachable(1,5) and layout.Reachable(5,1), "kitchen shortcut")
    check(layout.has_node("Spring") and !layout.Resolve(3).has_node("Spring"), "one shared spring")

func exercise() -> void:
    var current := 5
    var props := get_nodes_in_group("distance_detail")
    var orchard := layout.Resolve(4) as Node3D
    var trim: GeometryInstance3D
    for prop in props:
        if orchard.is_ancestor_of(prop):
            trim = prop.find_children("*","GeometryInstance3D",true,false)[0]
            break
    check(trim!=null and trim.is_visible_in_tree(),"orchard neighbor prepared on meadow")
    if !trim: return
    var secondary := trim.lod_bias
    await shot("Meadow")
    if shots.is_empty():
        var basket := world.get_node("Meadow/Basket")
        for point in [basket.get_node("Apple1").global_position, Vector3(0,0,1.65)]:
            var at := camera.unproject_position(point)
            mouse(at,true)
            mouse(at,false)
        await frames(138)
        var ball := world.get_node("Meadow/Ball") as Node3D
        var home := ball.position
        ball.position = Vector3(4.05,0.43,-0.2)
        key(1)
        await follow("")
        key(-1)
        await follow("")
        ball.position = home
        await frames(75)
        check(!basket.has_node("Apple4") and basket.get_node("Apple1").global_position.distance_to(Vector3(0,0,1.65)) < .26,
                "loose apple stays put without refill during trip")
    for direction in [1,-1]:
        for i in 14:
            var spring: bool = !travel.AtSpring and current==(3 if direction==1 else 4)
            var expected := current if spring else wrapi(current + direction,0,6)
            var label: String = "Spring" if spring else addresses[expected]
            var prior := stops.size()
            key(direction)
            check(travel.InTransit and travel.Target == expected, "page accepted " + str(expected))
            if expected==4: check(trim.lod_bias>secondary,"full detail on confirmation before arrival")
            await follow(label if i<7 and direction==1 else "")
            check(travel.AtSpring==spring,"spring in route")
            if expected==2: check(!trim.is_visible_in_tree(),"distant orchard hidden")
            if expected==5: check(trim.is_visible_in_tree() and is_equal_approx(trim.lod_bias,secondary),"neighbor restored")
            check(stops.size() == prior+1 and travel.Current == expected, "only target stopped")
            check(layout.Resolve(expected).global_position.is_zero_approx(), "floor centred")
            check(world.get_node("PointerRouter").can_process() and root.get_camera_3d()==camera, "input returns")
            check(world.get_node("Target")==pet and world.find_children("Target","Node3D",true,false).size()==1,"single pet")
            if direction == 1 and i < 7:
                await shot(label)
                if shots.is_empty(): await handle_pet()
            current = expected
            if failures > 5: return
        if !shots.is_empty(): break
        var count := stops.size()
        laps = 0
        still = 0
        longest_hold = 0
        previous_x = layout.Resolve(5).position.x
        for i in 14:
            key(direction)
            for j in 9:
                await process_frame
                track_wrap()
        await follow("lap",900)
        print("02-12/full laps=",laps," longest mid-trip hold=",longest_hold)
        check(longest_hold < 3, "rapid journey paused")
        check(stops.size()==count+1 and travel.Current==5 and laps==direction*2, "continuous two laps")
    var home := world.get_node("HouseView")
    check(!home.Seen and !home.Opened, "a passing camera cannot consume the first reveal")
    if travel.has_method("Shortcut"):
        for destination in [1,5]:
            var previous := stops.size()
            check(travel.Shortcut()>0, "direct trip")
            await follow("direct-" + addresses[destination], 210)
            check(stops.size()==previous+1 and travel.Current==destination,"kitchen without bedroom stop")
    else:
        check(false, "direct kitchen journey unavailable")
    var count := stops.size()
    key(1)
    await frames(35)
    key(-1)
    await follow("")
    check(stops.size()==count+1 and travel.Current==5, "midway reversal")

# Count physical passes through the far side of the ring, even if the
# confirmed destination is identical to the starting location.
func track_wrap() -> void:
    var x: float = layout.Resolve(5).position.x
    if absf(x-previous_x)>addresses.size()*8: laps += signi(int(x-previous_x))
    if travel.Moving and travel.Progress>0.01 and travel.Progress<0.99 and absf(x-previous_x)<0.0001:
        still += 1
        longest_hold = maxi(longest_hold,still)
    else:
        still = 0
    previous_x = x

func follow(label: String, limit := 150) -> void:
    planted.clear()
    var before := camera.unproject_position(head.global_position)
    var axis := head.global_basis.z.normalized()
    var seen := false
    var spring := layout.get_node("Spring") as Node3D
    var grass := world.get_node("Meadow/Atmosphere/Grass") as MeshInstance3D
    var orchard := layout.Resolve(4) as Node3D
    for i in limit:
        if !travel.InTransit: break
        check(!world.get_node("PointerRouter").can_process(), "input during movement")
        await process_frame
        check(spring.scale.is_equal_approx(Vector3.ONE),"spring keeps its size throughout travel")
        if not shots.is_empty():
            var rail: Vector2 = grass.get_instance_shader_parameter("rail")
            var length := addresses.size()*16.0
            var x := wrapf(rail.x + orchard.global_position.x - (length-16),-length/2,length/2)
            check(is_equal_approx(rail.y,length) and absf(x)<.001,"lawn stays anchored to orchard")
        for point in addresses.size():
            var site := layout.Resolve(point) as Node3D
            if absf(site.position.x)<10:
                check(site.get_node("Scenery").is_visible_in_tree(),"no missing scenery while steering")
        if label == "lap": track_wrap()
        if travel.Moving and label in ["Studio","Orchard"]:
            var surface := layout.Resolve(travel.Target) as Node3D
            for foot in ground:
                var spot := surface.to_local(foot.global_position)
                if spot.y <= ground[foot]+0.0001:
                    if planted.has(foot):
                        slide = maxf(slide, spot.distance_to(planted[foot]))
                        supports += 1
                    planted[foot] = spot
                else:
                    planted.erase(foot)
        var p := camera.unproject_position(head.global_position)
        var ball := world.get_node("Meadow/Ball") as Node3D
        if ball.position.x > 4:
            var delta := head.global_position - ball.global_position
            check(Vector2(delta.x,delta.z).length() > 0.9, "ball obstructs gate")
        var step := p.distance_to(before)/root.size.x
        var turn := axis.angle_to(head.global_basis.z.normalized())
        peak = maxf(step,peak)
        peak_turn = maxf(turn,peak_turn)
        check(step<0.08 and root.get_visible_rect().has_point(p), "screen discontinuity " + str([label,i,step,p]))
        check(turn<0.55, "abrupt twist " + str([label,i,turn]))
        before = p
        axis = head.global_basis.z.normalized()
        if !label.is_empty() and !seen and travel.Progress >= 0.5:
            seen = true
            await shot("to-" + label)
    check(!travel.InTransit, "trip unfinished")
    await frames(3)

func handle_pet() -> void:
    var pointer := world.get_node("PointerRouter")
    var at := camera.unproject_position(head.global_position)
    mouse(at,true)
    move(at+Vector2(28,0))
    await frames(6)
    check(pointer.CapturedId==pet.get_instance_id() and pointer.CurrentIntent==4, "stroke " + str(travel.Current))
    mouse(at+Vector2(28,0), false)
    await frames(18)
    at = camera.unproject_position(head.global_position)
    mouse(at,true)
    OS.delay_msec(265)
    await frames(42)
    check(pet.position.y>0.4, "pickup")
    var edge := Vector2(30,root.size.y-50)
    move(edge)
    await frames(30)
    mouse(edge,false)
    await frames(126)
    check(absf(pet.position.y)<0.001 and absf(pet.position.x)<4.5 and !travel.InTransit, "safe landing")
