# Run after building Pets.csproj and importing game/ with Godot .NET.
# godot --headless --path game --script <absolute path to this file> --fixed-fps 60 --quit-after 2400
extends SceneTree

var failures := 0

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 02/", label)

func _initialize() -> void:
    run.call_deferred()

func run() -> void:
    var view := SubViewport.new()
    view.size = Vector2i(1280, 800)
    root.add_child(view)
    var main := load("res://app/Main.tscn").instantiate() as Node3D
    view.add_child(main)
    var meadow := main.get_node("World")
    for frame in 4:
        await physics_frame
    var area := meadow.get_node("Meadow/PlayArea") as NavigationRegion3D
    check(check_positions(area), "positions completed")
    check(check_footprints(area), "footprints completed")
    check(check_physics(area), "physics completed")
    # The region joins the map asynchronously, after the world itself is ready.
    for frame in 120:
        if NavigationServer3D.map_get_closest_point_owner(area.get_navigation_map(), Vector3.ZERO) == area.get_rid():
            break
        await physics_frame
    check(check_route(area), "navigation completed")
    var camera := meadow.get_node("Camera") as Camera3D
    var target := meadow.get_node("Target") as Node3D
    # This camera fixture poses the target directly at each corner.
    target.get_node("Activity").set_physics_process(false)
    for size in [Vector2i(1280, 800), Vector2i(1280, 720), Vector2i(1024, 768)]:
        view.size = size
        await process_frame
        check(await check_camera(camera, target, size) == true, "camera checks completed")
    print("02/Meadow failures=", failures)
    quit(1 if failures else 0)

func check_positions(area: Node3D) -> bool:
    check(area.NearestFree(Vector3(0, 3, 0), 0.3).is_equal_approx(Vector3.ZERO), "clear centre")
    check(area.NearestFree(Vector3(7, 0, 5), 0.3).is_equal_approx(Vector3(4.2, 0, 2.3)), "corner")
    var bush := Vector3(-2.55, 0, -0.85)
    var point: Vector3 = area.NearestFree(bush + Vector3.RIGHT * 0.2, 0.3)
    check(point.is_equal_approx(bush + Vector3.RIGHT * 1.02), "nearest bush edge")
    var middle: Vector3 = area.NearestFree(bush, 0.3)
    check(is_equal_approx(middle.distance_to(bush), 1.02), "exact bush centre")
    var gap: Vector3 = area.NearestFree(Vector3(-2.4, 0, 1.4), 0.3)
    check(gap.distance_to(Vector3(-3.15, 0, 1.3)) >= 0.86999 and
        gap.distance_to(Vector3(-1.85, 0, 1.55)) >= 0.59999, "basket and cup clearance")
    var wall: Vector3 = area.NearestFree(Vector3(-5, 0, 1.3), 0.5)
    check(is_equal_approx(wall.x, -4.0) and
        is_equal_approx(wall.distance_to(Vector3(-3.15, 0, 1.3)), 1.07), "wall and basket clearance")
    return true

func check_route(area: NavigationRegion3D) -> bool:
    var start := Vector3(-4, 0, -0.85)
    var end := Vector3(-0.5, 0, -0.85)
    var route := NavigationServer3D.map_get_path(area.get_navigation_map(), start, end, true)
    check(route.size() >= 3 and route[0].distance_to(start) < 0.1 and
        route[-1].distance_to(end) < 0.1, "route around bush")
    for i in range(1, route.size()):
        var nearest := Geometry3D.get_closest_point_to_segment(Vector3(-2.55, 0, -0.85), route[i-1], route[i])
        check(Vector2(nearest.x + 2.55, nearest.z + 0.85).length() >= 1.02, "route clearance")
    for shape in area.get_node("Obstacles").get_children():
        var center: Vector3 = shape.global_position * Vector3(1, 0, 1)
        var nearest := NavigationServer3D.map_get_closest_point(area.get_navigation_map(), center)
        check(center.distance_to(nearest) >= shape.shape.radius + 0.3, "blocked " + shape.name)
    return true

func check_footprints(area: Node3D) -> bool:
    for shape in area.get_node("Obstacles").get_children():
        var extent := 0.0
        for part in shape.get_children():
            for vertex in part.mesh.get_faces():
                var p: Vector3 = part.transform * vertex
                extent = maxf(extent, Vector2(p.x, p.z).length())
        check(extent <= shape.shape.radius + 0.001, "%s footprint %.3f" % [shape.name, extent])
    return true

func check_physics(area: Node3D) -> bool:
    var space := area.get_world_3d().direct_space_state
    var origin := Vector3(0, 0.25, 0)
    for distance in [Vector3.DOWN * 0.25, Vector3.RIGHT * 4.5, Vector3.LEFT * 4.5,
            Vector3.FORWARD * 2.6, Vector3.BACK * 2.6]:
        var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(origin, origin + distance * 1.2))
        check(not hit.is_empty() and hit.position.is_equal_approx(origin + distance), "boundary " + str(distance))
    return true

func check_camera(camera: Camera3D, target: Node3D, size: Vector2i) -> bool:
    var frame := Rect2(Vector2.ZERO, Vector2(size)).grow(-4)
    check(camera == camera.get_viewport().get_camera_3d(), "active camera")
    target.position = Vector3.ZERO
    for i in 140:
        await process_frame
    var home := camera.position
    target.position = Vector3(1, 0, 0.6)
    for i in 10:
        await process_frame
    check(home.is_equal_approx(camera.position), "stable centre")
    for x in [-1, 1]:
        for z in [-1, 1]:
            target.position = Vector3.ZERO
            for frame_index in 60:
                await process_frame
            var centre := camera.position
            target.position = Vector3(4.2 * x, 0, 2.3 * z)
            for frame_index in 4:
                await process_frame
            var partial := camera.position
            camera.SetInteraction(true)
            target.position *= -1
            for frame_index in 5:
                await process_frame
            check(camera.position == partial, "frozen camera")
            target.position *= -1
            camera.SetInteraction(false)
            for frame_index in 60:
                await process_frame
            check(target.position.is_equal_approx(Vector3(4.2 * x, 0, 2.3 * z)), "fixture holds corner")
            check(x * (partial.x - centre.x) > 0 and z * (partial.z - centre.z) > 0 and
                camera.position.distance_to(centre) > partial.distance_to(centre), "smooth follow")
            for corner_x in [-4.5, 4.5]:
                for corner_z in [-2.6, 2.6]:
                    for height in [0, 1.6]:
                        var pixel := camera.unproject_position(Vector3(corner_x, height, corner_z))
                        check(frame.has_point(pixel), "framing %s at %s" % [size, pixel])
    print("Checked ", size)
    return true
