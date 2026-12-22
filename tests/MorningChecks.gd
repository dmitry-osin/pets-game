# Run with Godot .NET after build and import, --fixed-fps 60 --quit-after 300.
extends SceneTree

var failures := 0

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 20/", label)

func _initialize() -> void:
    run.call_deferred()

func run() -> void:
    var main := load("res://app/Main.tscn").instantiate() as Node3D
    root.add_child(main)
    await process_frame
    var meadow := main.get_node("World")
    var world := meadow.get_node("Meadow/WorldEnvironment") as WorldEnvironment
    check(world.environment.fog_enabled and world.environment.resource_path == "res://meadow/Morning.tres", "morning haze")
    check(meadow.has_node("Meadow/Atmosphere/Pollen") and meadow.has_node("Meadow/Atmosphere/Clouds"), "ambient effects")
    check(meadow.get_node("Meadow/Sun").shadow_enabled, "sun shadows")
    var counts := {"house": 0, "tree": 0, "fence": 0, "rocks": 0, "mushroom": 0}
    var play := Rect2(-4.5, -2.6, 9.0, 5.2)
    for prop in meadow.find_children("*", "Node3D", true, false):
        # The cutaway renders a second model in its own coordinate system.
        if prop.get_world_3d() != main.get_world_3d(): continue
        var path: String = prop.scene_file_path
        var cottage := path == "res://house/mushroom_house.glb"
        if !cottage and !path.begins_with("res://meadow/props/"):
            continue
        var key := "house" if cottage else path.get_file().get_basename()
        if not counts.has(key):
            continue
        counts[key] += 1
        check(not play.has_point(Vector2(prop.global_position.x, prop.global_position.z)), key + " outside play")
        check(prop.find_children("*", "CollisionObject3D", true, false).is_empty(), key + " visual only")
        var parts := prop.find_children("*", "MeshInstance3D", true, false)
        check(not parts.is_empty(), key + " imported mesh")
        for part in parts:
            check(part.get_active_material(0) != null, key + " material")
            for vertex in part.mesh.get_faces():
                var p: Vector3 = part.global_transform * vertex
                if p.y >= 0 and p.y <= 1.5 and play.has_point(Vector2(p.x, p.z)):
                    check(false, str(prop.name, " enters play at ", p))
                    break
    check(counts.house == 1, "one cottage in the playable world")
    for key in counts:
        check(counts[key] >= (2 if key in ["tree", "fence", "mushroom"] else 1), key + " instances")
    var glints := 0
    var contour := false
    for part in meadow.get_node("Target").find_children("*", "MeshInstance3D", true, false):
        if not part.mesh: continue
        for slot in part.mesh.get_surface_count():
            var tint := part.get_active_material(slot) as ShaderMaterial
            if not tint: continue
            if part.name.begins_with("SoftFace") and tint.get_shader_parameter("eye_light") > 0:
                glints += 1
            if part.name.begins_with("Plush") and tint.get_shader_parameter("rim_strength") > 0:
                contour = true
    check(glints >= 2 and contour, "eye light and rim")
    var clouds := meadow.get_node("Meadow/Atmosphere/Clouds") as Node3D
    var lawn := meadow.get_node("Meadow/Atmosphere/Grass") as MeshInstance3D
    var start := clouds.position
    for i in 12: await process_frame
    check(start != clouds.position, "clouds drift")
    var held := clouds.position
    var patch: float = lawn.get_instance_shader_parameter("drift")
    paused = true
    for i in 12: await process_frame
    check(held == clouds.position and patch == lawn.get_instance_shader_parameter("drift"), "paused morning")
    paused = false
    for i in 12: await process_frame
    check(held != clouds.position and patch != lawn.get_instance_shader_parameter("drift"), "morning resumes")
    print("20/Morning failures=", failures, " props=", counts)
    quit(1 if failures else 0)
