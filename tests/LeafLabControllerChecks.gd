# Run the shipped scene with the real movement controller.
extends SceneTree

var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL LeafLab motion ", label)
        failures += 1

func ticks(count: int) -> void:
    for i in count:
        await physics_frame

func run() -> void:
    var pet := load("res://leaf/Leaf.tscn").instantiate() as Node3D
    var candidate := pet.get_node("Model") as Node3D
    root.add_child(pet)
    var motion := pet.get_node("Motion") as AnimationTree
    var rig := candidate.find_child("Skeleton3D", true, false) as Skeleton3D
    check(motion.active and motion.get_node(motion.anim_player) != null, "active animation tree")
    var feet := candidate.find_children("Foot*", "MeshInstance3D", true, false)
    check(feet.size() == 8, "four pairs")
    var nose := candidate.find_child("Nose", true, false) as Node3D
    var button := nose.get_parent() as MeshInstance3D
    check(button != null and button.name == "ButtonNose", "visible nose with contact")
    if button != null:
        var rest := button.position
        var tip := nose.position
        pet.get_node("Face").React("Sniff")
        await ticks(7)
        check(button.position.distance_to(rest) > .01 and nose.position == tip, "sniff")
        await ticks(38)
        check(button.position.is_equal_approx(rest), "nose returns to rest")
    var before := nose.global_position
    motion.SetPace(0, 1)
    await ticks(18)
    var left := nose.global_position
    motion.SetPace(0, -1)
    await ticks(30)
    check(absf(left.x - nose.global_position.x) > 0.15, "steering")
    motion.SetPace(0, 0)
    await ticks(24)
    check(before.distance_to(nose.global_position) < 0.1, "return to rest")
    var direction := Vector3(-0.875, 0, 0.484).normalized()
    for speed in [0.20, 0.45, 0.92, 0.60, 0.10]:
        var previous := {}
        var stance := {}
        var last := nose.global_position
        var max_step := 0.0
        motion.SetPace(speed, 0)
        for frame in 100:
            await physics_frame
            max_step = maxf(max_step, last.distance_to(nose.global_position))
            last = nose.global_position
            for foot: Node3D in feet:
                var pos := foot.global_position
                if frame >= 28:
                    var slip: Vector3 = pos - previous[foot] + direction * speed / 60
                    if slip.length() < 0.0001:
                        stance[foot] = stance.get(foot, 0) + 1
                previous[foot] = pos
        check(max_step < 0.055, "smooth transition at " + str(speed))
        for foot in feet:
            var count: int = stance.get(foot, 0)
            check(count >= 24 and count < 60, "%s support and swing at %s" % [foot.name, speed])
    var paw := candidate.find_child("PawL", true, false) as Node3D
    var held := paw.global_position
    paused = true
    await ticks(12)
    check(paw.global_position == held, "paused contact")
    paused = false
    await ticks(10)
    check(paw.global_position.distance_to(held) > .005, "resumed")
    motion.SetPace(0, 0)
    await ticks(14)
    check(motion.get("parameters/Stop/active"), "stopping")
    await ticks(50)
    check(not motion.get("parameters/Stop/active"), "idle")
    motion.PlayReaction("Settle")
    await ticks(12)
    motion.SetPace(.45, 0)
    await ticks(18)
    check(not motion.get("parameters/Stop/active"), "interruption")
    pet.get_node("Face").React("Blink")
    await ticks(6)
    var faces := rig.find_children("SoftFace*", "MeshInstance3D", true, false)
    check(faces.size() == 2, "both face meshes")
    for mesh: MeshInstance3D in faces:
        check(mesh.get_blend_shape_value(mesh.find_blend_shape_by_name("Blink")) > 0.75, "eyelid " + mesh.name)
    print("LeafLab motion feet=", feet.size(), " speeds=5 failures=", failures)
    quit(1 if failures else 0)
