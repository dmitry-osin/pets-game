# Run after building Pets.csproj and importing the game with Godot .NET.
extends SceneTree

const CLIPS := ["Idle", "Explore", "Crawl", "Chase", "Settle"]
const SOCKETS := ["Mouth", "Nose", "PawL", "PawR"]
var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 06/", label)
        failures += 1

func wait_ticks(count: int) -> void:
    for i in count:
        await physics_frame

func check_steering(pet: Node3D, tree: AnimationTree) -> void:
    # Freeze the base pose to isolate steering in model space.
    tree.active = false
    var nose := pet.find_child("Nose", true, false) as Node3D
    var before := nose.global_position
    tree.SetPace(0, 1)
    await wait_ticks(18)
    var left := nose.global_position
    tree.SetPace(0, -1)
    await wait_ticks(30)
    var right := nose.global_position
    check(absf(left.x - right.x) > 0.15 and absf(left.y - right.y) < 0.001, "horizontal turn")
    tree.SetPace(0, 0)
    await wait_ticks(18)
    check(before.distance_to(nose.global_position) < 0.001, "turn returns to rest")
    tree.active = true

func check_step(pet: Node3D, tree: AnimationTree, speed: float) -> void:
    var feet := pet.find_children("Foot*", "MeshInstance3D", true, false)
    check(feet.size() == 10, "five pairs of feet")
    var direction := Vector3(-0.875, 0, 0.484).normalized()
    var nose := pet.find_child("Nose", true, false) as Node3D
    var previous := nose.global_position
    var last := {}
    var support := {}
    var max_step := 0.0
    tree.SetPace(speed, 0)
    for i in 100:
        await physics_frame
        max_step = maxf(max_step, previous.distance_to(nose.global_position))
        previous = nose.global_position
        for foot: Node3D in feet:
            var pos := foot.global_position
            if i >= 28:
                # Add the expected scene travel to the in-place clip at 60 Hz.
                var slip: Vector3 = pos - last[foot] + direction * speed / 60
                if slip.length() < 0.0001:
                    support[foot] = support.get(foot, 0) + 1
            last[foot] = pos
    check(max_step < 0.055, "smooth transition at " + str(speed))
    for foot in feet:
        var count: int = support.get(foot, 0)
        check(count >= 24 and count < 60, "%s support and swing at %s" % [foot.name, speed])

func check_motion(pet: Node3D, bones: Skeleton3D, tree: AnimationTree) -> void:
    var start := pet.transform
    var root_bone := bones.find_bone("Root")
    var rest := bones.get_bone_global_rest(root_bone)
    var mouth := pet.find_child("Mouth", true, false) as Node3D
    await check_steering(pet, tree)
    var low := mouth.global_position
    await wait_ticks(80)
    check(mouth.global_position.distance_to(low) > 0.015, "breathing")
    for speed in [0.20, 0.45, 0.92, 0.60, 0.10]:
        await check_step(pet, tree, speed)
        check(bones.get_bone_global_pose(root_bone).is_equal_approx(rest), "static root")
        check(pet.transform == start and pet.get_node("Model").transform == Transform3D.IDENTITY, "scene owns travel")
    var paw := pet.find_child("PawL", true, false) as Node3D
    var pose := paw.global_position
    pet.Body = Color.BLUE
    pet.Apply()
    check(paw.global_position == pose and tree.active, "palette preserves pose")
    paused = true
    await wait_ticks(12)
    check(paw.global_position == pose, "pause holds pose")
    paused = false
    await wait_ticks(8)
    check(paw.global_position.distance_to(pose) > 0.005, "resumed after recolor")
    tree.SetPace(0, 0)
    await wait_ticks(14)
    check(tree.get("parameters/Stop/active"), "stopping")
    await wait_ticks(50)
    check(not tree.get("parameters/Stop/active"), "returns to idle")
    tree.PlayReaction("Settle")
    await wait_ticks(16)
    check(tree.get("parameters/Stop/active"), "explicit reaction")
    tree.SetPace(0.45, 0)
    await wait_ticks(18)
    check(not tree.get("parameters/Stop/active"), "moving interrupts reaction")

func run() -> void:
    var pet := load("res://leaf/Leaf.tscn").instantiate() as Node3D
    root.add_child(pet)
    var bones: Skeleton3D
    var skeletons := pet.find_children("*", "Skeleton3D", true, false)
    check(skeletons.size() == 1, "one skeleton")
    if skeletons.size() == 1:
        bones = skeletons[0]
    var player := pet.find_child("AnimationPlayer", true, false) as AnimationPlayer
    var tree := pet.get_node_or_null("Motion") as AnimationTree
    check(player != null, "imported clips")
    check(tree != null and tree.active, "motion tree")
    for socket in SOCKETS:
        check(pet.find_child(socket, true, false) is Node3D, socket)
    if bones and player and tree:
        check(tree.get_node(tree.anim_player) == player, "tree uses imported player")
        for clip in CLIPS:
            check(player.has_animation(clip), clip)
            if player.has_animation(clip):
                var animation := player.get_animation(clip)
                var mode := Animation.LOOP_NONE if clip == "Settle" else Animation.LOOP_LINEAR
                check(animation.loop_mode == mode, clip + " loop")
        check(tree.has_method("SetPace") and tree.has_method("PlayReaction"), "controller")
        if tree.has_method("SetPace") and tree.has_method("PlayReaction"):
            await check_motion(pet, bones, tree)
    print("06/Motion failures=", failures)
    quit(1 if failures else 0)
