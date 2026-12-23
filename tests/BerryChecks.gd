# Run once at 60 fixed fps with a fresh marked Pets-test-berry-* folder.
# The ordinary starter garden has ripe strawberries and two empty pots for us.
extends "PotChecks.gd"

var basket: Node3D
var mouth: Node3D
var pet: Node3D

func exercise(previous: Dictionary) -> void:
    suite = "BerryFeeding"
    if not previous.is_empty() or route.Current != 5:
        check(false, "expected a fresh meadow profile")
        return
    await harvest_berries()
    if failures: return
    pet = world.get_node("Target")
    mouth = pet.find_child("Mouth", true, false)
    basket = world.get_node("Meadow/Basket")
    await shot("basket")
    await feed("Strawberry", 3)
    await feed("Raspberry", 2)
    await feed("RedCurrant", 1)
    await shot("finished")

func harvest_berries() -> void:
    await map_to(3)
    var garden := world.get_node("Layout/Pots")
    fields = garden.get_node("Scenery")
    chest = fields.get_node("Chest")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    await sow(2, 1, false)
    await sow(4, 2, true)
    click(handle())
    for _cycle in 2:
        click(soil(1))
        click(soil(2))
        await frames(165)
    check(can.Portions == 0, "watered both berry bushes")
    await shot("harvest")
    # Catalog entries are interleaved with blueberry and blackberry.
    var kinds := [0, 2, 4]
    for slot in kinds.size():
        var fruit := bed(slot).get_node("Slot0") as Node3D
        check(fruit.visible and fruit.get("Kind") == kinds[slot], "ripe fruit "+str(slot))
        click(point(fruit))
        click(body(garden, true))
        await frames(18)
        check(not fruit.visible, "harvest "+str(slot))
    await map_to(5)

func stage(fruit: Node3D, taken: int) -> bool:
    var parts := []
    for part in fruit.get_children():
        if part is MeshInstance3D and part.visible:
            parts.append(str(part.name))
    parts.sort()
    if taken == 0: return parts == ["Detail", "Whole"]
    return parts == ["Bite%d" % taken]

func bite_side(fruit: Node3D, taken: int) -> void:
    var model := fruit.get_node("Bite%d" % taken) as MeshInstance3D
    var centre := Vector3.ZERO
    var count := 0
    for i in model.mesh.get_surface_count():
        var mat := model.mesh.surface_get_material(i)
        if mat == null or not mat.resource_name.ends_with("Flesh"): continue
        var vertices: PackedVector3Array = model.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX]
        for vertex in vertices:
            centre += vertex
        count += vertices.size()
    check(count > 0, str(fruit.name)+" exposed flesh")
    if count == 0: return
    var side := camera.unproject_position(model.to_global(centre/count)) - point(fruit)
    var direction := point(mouth) - point(fruit)
    var alignment := side.normalized().dot(direction.normalized())
    check(alignment > .65 and side.x*direction.x > 0, "%s bite %d faces mouth" % [fruit.name, taken])

func feed(kind: String, total: int) -> void:
    var fruit := basket.find_child(kind+"*", false, false) as Node3D
    check(fruit != null, "basket contains "+kind)
    if not fruit: return
    var entry := fruit.get_path()
    var start := fruit.global_position
    check(stage(fruit, 0) and fruit.has_node("Grip"), kind+" whole")
    click(point(fruit))
    key(KEY_ESCAPE)
    await frames(3)
    check(fruit.global_position.distance_to(start) < .001 and stage(fruit, 0), kind+" cancel")
    click(point(fruit))
    click(point(head))
    var taken := 0
    var last := fruit.global_position
    for _tick in 610:
        await process_frame
        if not root.has_node(entry):
            check(taken == total-1, kind+" removed on last bite")
            check(last.distance_to(mouth.global_position) < .26, kind+" last contact")
            await frames(120)
            check(not basket.find_child(kind+"*", false, false), kind+" fully eaten")
            return
        if not stage(fruit, taken):
            taken += 1
            if taken >= total or not stage(fruit, taken):
                check(false, kind+" unexpected stage "+str(taken))
                return
            check(fruit.global_position.distance_to(mouth.global_position) < .26, kind+" contact")
            check(last.distance_to(fruit.global_position) < .055, kind+" stable grip")
            bite_side(fruit, taken)
            await frames(12)
            await shot(kind+str(taken))
            if taken == 1:
                click(point(fruit))
                await frames(97)
                check(stage(fruit, taken) and fruit.global_position.y < .25, kind+" put down")
                click(point(fruit))
                click(point(head))
        last = fruit.global_position
    check(false, kind+" timed out at "+str(taken))
