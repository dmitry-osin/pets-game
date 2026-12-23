# Requires a rendering device for MultiMesh readback. Run after building and importing:
# godot --windowed --resolution 1280x800 --audio-driver Dummy --path game --script <absolute path> --fixed-fps 60 --quit-after 1200
extends SceneTree

var failures := 0
var pet: Node3D
var cam: Camera3D
var router: Node

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 21/", label)
        failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

func button(point: Vector2, down: bool, index := MOUSE_BUTTON_LEFT) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = index
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func move(point: Vector2) -> void:
    var event := InputEventMouseMotion.new()
    event.position = point
    root.push_input(event, true)

func click(point: Vector2) -> void:
    button(point, true)
    button(point, false)

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event, true)

var basket: Node3D
var destination: Node3D

func fruit(id: int) -> Node3D:
    return basket.get_node("Apple%d" % id)

func point(id: int) -> Vector2:
    return cam.unproject_position(fruit(id).global_position)

func seat(slot: int) -> Vector3:
    return basket.get_node("Willow/Seat%d" % slot).global_position

func run() -> void:
    root.size = Vector2i(1280, 800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    destination = main.get_node("World/Destination")
    basket = main.get_node("World/Meadow/Basket")
    await frames(15)
    var meadow := main.get_node("World")
    var plants := meadow.get_node_or_null("Meadow/Foliage")
    check(plants != null, "contact layer")
    check_blossoms(meadow.get_node("Meadow"))
    click(point(1))
    await frames(12)
    var selected := fruit(1).global_position
    var bud := cam.unproject_position(Vector3(3.21, 0.41, -1.41))
    click(bud)
    await frames(18)
    check(fruit(1).global_position.is_equal_approx(selected) and selected.y > seat(0).y, "SelectedAppleHitsFlower keeps reservation")
    check(not destination.visible and not basket.has_node("Apple4"), "no destination or refill")
    if plants:
        await check_flowers(plants, bud)
        await check_contact(plants)
        await check_grass(plants)
        await check_bush(plants)
    print("21/Foliage failures=", failures)
    quit(1 if failures else 0)

func check_blossoms(meadow: Node) -> void:
    var leaves: Array[Node] = []
    for hedge in meadow.get_node("Background").get_children():
        if hedge.is_in_group("hedge") or hedge.is_in_group("distant_hedge"):
            check(hedge.mesh is ArrayMesh, "imported hedge " + hedge.name)
            leaves.append(hedge)
    leaves.append_array(meadow.get_node("Foliage/Shrubs").find_children("MorningBush", "MeshInstance3D", true, false))
    leaves.append(meadow.get_node("PlayArea/Obstacles/Bush/Crown"))
    var count := 0
    for bloom in get_nodes_in_group("blossoms"):
        if not meadow.is_ancestor_of(bloom): continue
        count += 1
        check(bloom.mesh is ArrayMesh and bloom.get_child_count() == 6, "six hinges on " + bloom.name)
        for petal in bloom.get_children():
            var size: Vector3 = petal.get_aabb().size * petal.scale
            check(petal.mesh is ArrayMesh and size.x > 0.13 and size.y > 0.20, "full-sized petal on " + bloom.name)
        var depth := attachment_depth(bloom, leaves)
        check(depth > 0.06 and depth < -bloom.get_aabb().position.z, "stem reaches foliage on " + bloom.name)
    check(count == 8, "all border blossoms")

func attachment_depth(bloom: MeshInstance3D, leaves: Array[Node]) -> float:
    # Measure the first leaf along the stem in the flower's own units.
    var depth := INF
    var inverse := bloom.global_transform.affine_inverse()
    for leaf in leaves:
        var local: Transform3D = inverse * leaf.global_transform
        var bounds: AABB = local * leaf.get_aabb()
        if bounds.intersects_segment(Vector3.BACK * 0.5, Vector3.FORWARD * 0.5) == null: continue
        var faces: PackedVector3Array = local * leaf.mesh.get_faces()
        for i in range(0, faces.size(), 3):
            var hit = Geometry3D.segment_intersects_triangle(Vector3.BACK * 0.5, Vector3.FORWARD * 0.5,
                faces[i], faces[i + 1], faces[i + 2])
            if hit != null: depth = minf(depth, -hit.z)
    return depth

func check_flowers(plants: Node, bud: Vector2) -> void:
    var bloom := plants.get_node("Flowers/Sunny").get_child(0) as MeshInstance3D
    check(plants.get_node("Drops").emitting or bloom.get_instance_shader_parameter("dew_loss") == 1.0, "dew released")
    await frames(60)
    check(is_zero_approx(bloom.rotation.z), "flower recovers")
    check(bloom.get_instance_shader_parameter("dew_loss") == 0.0, "dew returns")
    var petal := bud + Vector2(14, 0)
    button(petal, true)
    check(router.CapturedId == bloom.get_parent().get_instance_id(), "edge of petal belongs to flower")
    button(petal, false)
    await frames(4)
    check(absf(bloom.rotation.z) > 0.05, "second click sways")
    var honey := plants.get_node("Flowers/Honey")
    click(cam.unproject_position(honey.to_global(Vector3.UP * 0.41)))
    await frames(5)
    var tip := cam.unproject_position(Vector3(-4.083, 0.278, 0.763))
    button(tip, true)
    check(router.CapturedId == honey.get_instance_id(), "moving petal keeps its hit area")
    button(tip, false)
    check(fruit(1).global_position.y > seat(0).y, "moving petal keeps apple")
    var floor_point := cam.unproject_position(Vector3(1.81, 0, -1.15))
    click(floor_point)
    await frames(65)
    check(fruit(1).global_position.distance_to(seat(0)) > 3 and not destination.visible, "next grass click places same apple")
    button(point(1), true)
    move(bud)
    key(KEY_ESCAPE)
    button(bud, false)
    check(not destination.visible and not paused, "cancel drag across petals")
    await frames(4)
    check(is_zero_approx(bloom.rotation.z), "crossing never clicks a flower")
    check(fruit(1).visible and fruit(1).global_position.y < seat(0).y, "kept outside apple")

func check_contact(plants: Node) -> void:
    var bloom := plants.get_node("Flowers/Sunny").get_child(0) as MeshInstance3D
    var ball := plants.get_node("../Ball") as Node3D
    var saved := ball.position
    ball.position = Vector3(3.4, 0.43, -1.2)
    await frames(6)
    check(absf(bloom.rotation.z) > 0.01, "ball moves flower")
    await frames(65)
    check(is_zero_approx(bloom.rotation.z), "stationary ball does not repeat contact")
    ball.position = saved
    await frames(3)
    ball.position = Vector3(3.4, 0.43, -1.2)
    await frames(6)
    check(absf(bloom.rotation.z) > 0.01, "contact after separation")
    ball.position = saved

func closest(blades: MultiMesh, where: Vector3) -> int:
    var best := INF
    var index := 0
    for i in blades.instance_count:
        var d := blades.get_instance_transform(i).origin.distance_squared_to(where)
        if d < best:
            best = d
            index = i
    return index

func check_grass(plants: Node) -> void:
    var patch := plants.get_node("Blades") as MultiMeshInstance3D
    var blades := patch.multimesh
    check(blades.instance_count > 1 and blades.use_custom_data, "batched grass")
    var tree := plants.get_node("../Scenery/WestOak").get_child(0) as MeshInstance3D
    check(tree.material_override is ShaderMaterial, "tree breeze")
    var near := Vector3(0.61, 0, 1.93)
    var here := closest(blades, near)
    var far := closest(blades, Vector3(-3.92, 0, 2.31))
    var before := blades.get_instance_custom_data(far)
    move(cam.unproject_position(near))
    await frames(3)
    var bend := blades.get_instance_custom_data(here)
    check(bend.b > 0.25, "pointer parts grass")
    check(before == blades.get_instance_custom_data(far), "only local contact")
    var wind := patch.material_override as ShaderMaterial
    var at: float = wind.get_shader_parameter("seconds")
    paused = true
    await frames(18)
    check(at == wind.get_shader_parameter("seconds"), "wind and recovery pause")
    paused = false
    await frames(38)
    check(wind.get_shader_parameter("seconds") - bend.a > 0.56, "stale contact expires")
    var ball := plants.get_node("../Ball") as Node3D
    var index := closest(blades, ball.position)
    var grounded := blades.get_instance_custom_data(index)
    check(grounded.b > 0.5 and grounded.a > at, "ball presses grass")
    ball.Apply(2, Vector3.ZERO)
    await frames(9)
    var airborne := blades.get_instance_custom_data(index)
    await frames(6)
    check(ball.position.y > 0.6 and airborne == blades.get_instance_custom_data(index), "airborne ball leaves no trail")
    var foot := pet.find_child("Foot02L", true, false) as Node3D
    var step := blades.get_instance_custom_data(closest(blades, foot.global_position))
    check(step.b > 0.1 and step.a > at, "footprint")
    click(cam.unproject_position(near))
    check(destination.visible and destination.position.distance_to(near) < 0.02, "free grass remains a destination")
    await frames(14)
    var next := Vector3(-3.89, 0, -2.0)
    click(cam.unproject_position(next))
    check(destination.visible and destination.position.distance_to(near) > 2, "one updated destination")

func check_bush(plants: Node) -> void:
    var bush := plants.get_node("../PlayArea/Obstacles/Bush") as Node3D
    click(cam.unproject_position(bush.global_position))
    var rustle := plants.get_node("Rustle") as AudioStreamPlayer3D
    check(rustle.playing and rustle.stream.get_length() > 0.2, "rustle starts")
    await frames(4)
    var crown := bush.get_node("Crown") as MeshInstance3D
    check(absf(crown.get_instance_shader_parameter("shake")) > 0.01, "bush sways")
    await frames(62)
    check(is_zero_approx(crown.get_instance_shader_parameter("shake")), "bush recovers")
    # The mixer uses wall time even when the game clock is accelerated.
    var until := Time.get_ticks_msec() + 1500
    while rustle.playing and Time.get_ticks_msec() < until:
        OS.delay_msec(12)
        await process_frame
    check(not rustle.playing, "one-shot ends")
    await frames(3)
    var trim := plants.get_node("../Background/LeftBud") as Node3D
    var initial := trim.rotation
    click(cam.unproject_position(trim.global_position))
    await frames(4)
    check(trim.rotation.distance_to(initial) > 0.04, "foreground blossom responds")
    await frames(63)
    check(trim.rotation.is_equal_approx(initial), "foreground blossom rests")
