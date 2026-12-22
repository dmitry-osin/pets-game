# Run with Godot .NET after building and importing game/.
extends SceneTree

const AREAS := ["Body", "Belly", "Feet", "Stem", "Leaves", "Petals", "Pollen", "Iris", "Blush"]
var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 05/", label)
        failures += 1

func read_colors(model: Node, original := false) -> Dictionary:
    var colors := {}
    for part in model.find_children("*", "MeshInstance3D", true, false):
        for slot in part.mesh.get_surface_count():
            var base: StandardMaterial3D = part.mesh.surface_get_material(slot)
            if original:
                colors[base.resource_name] = base.albedo_color
                continue
            if base.resource_name == "Vanilla":
                check(part.get_active_material(slot) == base, "nose material")
                continue
            var material := part.get_active_material(slot) as ShaderMaterial
            if !material:
                check(false, "palette binding " + str(part.name))
                continue
            for key in AREAS:
                var color: Color = material.get_shader_parameter(key)
                if colors.has(key):
                    check(colors[key] == color, "consistent " + key)
                colors[key] = color
    return colors

func check_details(pet: Node3D) -> void:
    var cheek := pet.find_child("SoftFaceL", true, false) as MeshInstance3D
    var plush := pet.find_child("Plush01", true, false) as MeshInstance3D
    var face := cheek.get_active_material(0) as ShaderMaterial
    var surface := plush.get_active_material(0) as ShaderMaterial
    if !face or !surface:
        check(false, "face and body shaders")
        return
    var mask: Image = face.get_shader_parameter("weights").get_image()
    var faint := false
    var middle := false
    var bright := false
    for y in range(0, mask.get_height(), 4):
        for x in range(0, mask.get_width(), 4):
            var a := mask.get_pixel(x, y).a
            faint = faint or a < .05
            middle = middle or (a > .25 and a < .6)
            bright = bright or a > .65
    check(faint and middle and bright, "blush alpha gradient")
    check(surface.get_shader_parameter("normal_map") != null, "packed velour texture")
    check(surface.get_shader_parameter("orm") != null, "metal and roughness texture")

func check_placement(pet: Node3D, camera: Camera3D) -> void:
    # The target now marks the front pair of feet, not the static pose's bounding disc.
    var destination := pet.get_node("../Destination") as Node3D
    var travel := pet.get_node("Travel")
    var radius := 0.69
    var cup := Vector3(-1.85, 0, 1.55)
    var ball := Vector3(2.2, 0, 1.2)
    for goal in [Vector3(-1.24, 0, 1.55), Vector3(2.98, 0, 1.2)]:
        pet.position = Vector3.ZERO
        for down in [true, false]:
            var event := InputEventMouseButton.new()
            event.button_index = MOUSE_BUTTON_LEFT
            event.pressed = down
            event.position = camera.unproject_position(goal)
            root.push_input(event, true)
        check(destination.visible and pet.position.is_zero_approx(), "accepted clear grass " + str(goal))
        check(destination.position.distance_to(cup) >= radius + 0.30 - 0.00001, "clear of cup")
        check(destination.position.distance_to(ball) >= radius + 0.43 - 0.00001, "clear of ball")
        travel.Stop()
    pet.position = Vector3.ZERO

func check_view() -> void:
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    var pet := main.get_node("World/Target") as Node3D
    check_details(pet)
    var camera := main.get_node("World/Camera") as Camera3D
    camera.set_process(false)
    var home := camera.position
    var vertices := PackedVector3Array()
    for part in pet.find_children("*", "MeshInstance3D", true, false):
        for slot in part.mesh.get_surface_count():
            var local: PackedVector3Array = part.mesh.surface_get_arrays(slot)[Mesh.ARRAY_VERTEX]
            vertices.append_array(part.global_transform * local)
    check(not vertices.is_empty(), "visible model in meadow")
    for size in [Vector2i(1280, 800), Vector2i(1280, 720), Vector2i(1024, 768)]:
        root.size = size
        await process_frame
        camera.position = home
        check_placement(pet, camera)
        var frame := Rect2(Vector2.ZERO, size).grow(-4)
        for x in [-1, 1]:
            for z in [-1, 1]:
                # First frame after choosing a corner while the camera is still at the opposite edge.
                camera.position = home - Vector3(x * 0.22, 0, z * 0.16)
                var corner := Vector3(x * 4.2, 0, z * 2.3)
                for vertex in vertices:
                    if not frame.has_point(camera.unproject_position(vertex + corner)):
                        check(false, "cropped at %s on %s" % [corner, size])
                        break

func run() -> void:
    var scene := load("res://leaf/Leaf.tscn") as PackedScene
    var first := scene.instantiate()
    var second := scene.instantiate()
    root.add_child(first)
    root.add_child(second)
    var source := read_colors(first, true)
    var spring := read_colors(first)
    var test_color := Color(0.13, 0.26, 0.54)
    for area in AREAS:
        check(spring.has(area), "material " + area)
        var original: Color = first.get(area)
        check(spring.get(area) == Color(original, 0), "original texture " + area)
        first.set(area, test_color)
        first.Apply()
        var expected := spring.duplicate()
        expected[area] = test_color
        check(read_colors(first) == expected, "only " + area + " changes")
        check(read_colors(second) == spring, "second instance after " + area)
        check(read_colors(first, true) == source, "GLB after " + area)
        first.set(area, original)
        first.Apply()
        check(read_colors(first) == spring, "restore " + area)
    first.queue_free()
    second.queue_free()
    await check_view()
    print("05/Palette areas=", AREAS.size(), " failures=", failures)
    quit(1 if failures else 0)
