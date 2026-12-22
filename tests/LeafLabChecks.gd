# Run the standalone lab with --script ../LeafLabChecks.gd after its .NET build and import.
extends SceneTree

var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, message: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL LeafLab ", message)

func run() -> void:
    var scene := load("res://Comparison.tscn") as PackedScene
    var lab := scene.instantiate()
    root.add_child(lab)
    await process_frame
    var models := lab.find_children("*", "Skeleton3D", true, false)
    check(models.size() == 2, "expected both reference and candidate skeletons")
    if models.size() != 2:
        quit(1)
        return
    var old := models[0] as Skeleton3D
    var new := models[1] as Skeleton3D
    var clips := lab.get_node("Controls/Clips") as OptionButton
    var shapes := lab.get_node("Controls/Shapes") as OptionButton
    var pause := lab.get_node("Controls/Pause") as Button
    var timeline := lab.get_node("Controls/Timeline") as HSlider
    check(clips.item_count >= 24 and shapes.item_count == 14, "animation and face controls")
    check(new.get_bone_count() == old.get_bone_count(), "compatible rig")
    for marker in ["Nose", "Mouth", "PawL", "PawR", "Head", "SproutL", "SproutR"]:
        check(new.find_child(marker, true, false) != null, marker)
    var feet := new.find_children("Foot*", "MeshInstance3D", true, false)
    check(feet.size() == 8, "eight moving feet")
    var seen := {}
    for i in clips.item_count:
        clips.select(i)
        clips.item_selected.emit(i)
        var key := clips.get_item_text(i)
        var poses := {}
        for step in range(13):
            timeline.value = step / 12.0
            await process_frame
            if key in ["GreetingPeek", "GreetingCrawl"]:
                for rig: Skeleton3D in [old, new]:
                    var mid := rig.to_global(rig.get_bone_global_pose(rig.find_bone("Body03")).origin)
                    var center := -1.65 if rig == old else 1.65
                    check(absf(center - mid.x) < 0.35, key + " stays in view")
            for j in new.get_bone_count():
                var bone := new.get_bone_name(j)
                var pose := new.get_bone_global_pose(j)
                var ref_pose := old.get_bone_global_pose(old.find_bone(bone))
                check(pose.is_finite(), key + " " + bone)
                if i < 24:
                    check(pose.basis.is_equal_approx(ref_pose.basis), key + " rotation " + bone)
                if step == 0:
                    poses[bone] = pose
                elif not pose.is_equal_approx(poses[bone]):
                    seen[key] = true
        if i < 24:
            check(seen.has(key), "animated " + key)
    var paw := new.find_child("PawL", true, false) as Node3D
    timeline.value = 0.01
    for i in 3:
        await process_frame
    var upright := paw.global_position
    timeline.value = 0.5
    for i in 3:
        await process_frame
    var rolled := paw.global_position
    check(rolled.distance_to(upright) > 0.3, "roll lifts front paw")
    for i in 4:
        await process_frame
    check(rolled.is_equal_approx(paw.global_position), "roll freezes when paused")
    var faces := new.find_children("SoftFace*", "MeshInstance3D", true, false)
    check(faces.size() == 2, "independent gaze")
    for i in range(1, shapes.item_count):
        shapes.select(i)
        shapes.item_selected.emit(i)
        await process_frame
        var key := shapes.get_item_text(i)
        var active := false
        for mesh: MeshInstance3D in faces:
            var id := mesh.find_blend_shape_by_name(key)
            if id >= 0 and mesh.get_blend_shape_value(id) > 0.9:
                active = true
        check(active, "face " + key)
    shapes.item_selected.emit(0)
    clips.item_selected.emit(0)
    timeline.value = 0.3
    var before := timeline.value
    for i in 4:
        await process_frame
    check(is_equal_approx(before, timeline.value), "seek pauses")
    pause.pressed.emit()
    for i in 5:
        await process_frame
    check(timeline.value > before, "resume")
    print("LeafLab clips=",seen.size()," poses=",clips.item_count*13," shapes=",shapes.item_count-1," failures=",failures)
    quit(1 if failures else 0)
