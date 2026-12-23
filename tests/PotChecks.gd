# Use fresh isolated click24-, drag24-, swap24- and mixed24- worlds at 60 fps.
# Launch swap and mixed twice in the same root to verify restart.
extends "SpringChecks.gd"

var fields: Node
var chest: Node

func bed(i: int) -> Node3D:
    return fields.get_node("Pot"+str(i+1))

func soil(i: int) -> Vector2:
    return camera.unproject_position(bed(i).global_position+Vector3.UP*.91)

func seeds() -> void:
    click(camera.unproject_position(chest.global_position+Vector3.UP*.6))
    await frames(21)
    check(chest.Opened,"open chest")

func sow(kind: int, i: int, drag: bool) -> void:
    await seeds()
    var start: Vector2 = chest.PacketPoint(kind)
    if drag:
        button(start,true)
        move(soil(i),true)
        await frames(4)
        button(soil(i),false)
    else:
        click(start)
        check(chest.Selection==kind,"packet "+str(kind))
        click(soil(i))
    await frames(4)
    check(!chest.Opened and chest.Selection<0, "packet released")

func until_saved(key: String, kind: int, water: int) -> Dictionary:
    for frame in 190:
        await process_frame
        var state := read_save()
        if state.has("Garden") and state.Garden[key].Kind==kind and state.Can.Portions==water:
            return state
        OS.delay_msec(10)
    check(false,"saved "+key+" "+str(kind)+" water="+str(water))
    return {}

func exercise(previous: Dictionary) -> void:
    suite = "02-24/Pot"
    fields = world.get_node("Layout/Pots/Scenery")
    chest = fields.get_node("Chest")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(15)
    var swap := folder.contains("swap24-")
    if folder.contains("demo24-"):
        check(previous.Version==8 and route.Current==3 and can.Portions==4, "legacy demo opens in garden")
        check(bed(0).has_node("Slot2") and !bed(1).has_node("Slot0"), "starter plant restored")
        await seeds()
        await frames(70)
        check(!world.get_node("Loupe/Button").visible, "no loupe in seed tray")
        click(chest.PacketPoint(1))
        click(soil(3))
        var upgraded := await until_saved("Fourth",1,4)
        check(!upgraded.is_empty() and upgraded.Version==22 and upgraded.has("Skills") and upgraded.has("Invitations") and upgraded.has("Pictures") and upgraded.has("Album") and upgraded.has("Catalog") and upgraded.has("Draft") and upgraded.Bed.has("Stage") and upgraded.has("Fatigue") and upgraded.has("Prompts") and upgraded.has("Bed") and upgraded.Bed.has("Tray"), "save migrated game")
        return
    if folder.contains("edge24-"):
        await map_to(3)
        var arrow: Vector2 = current_scene.get_node("WorldHud/Next").get_global_rect().get_center()
        button(handle(),true)
        move(arrow,true)
        await frames(2)
        move(soil(0),true)
        await frames(2)
        check(!current_scene.get_node("WorldHud/EdgeRing").visible, "reset edge on watering")
        OS.delay_msec(825)
        move(arrow,true)
        check(!route.InTransit,"hold over pot is not a transition")
        button(arrow,false)
        return
    if folder.contains("crop24-") or folder.contains("berries24-") or folder.contains("tropics24-"):
        await catalog(0 if folder.contains("berries24-") else (4 if folder.contains("crop24-") else 8))
        return
    if folder.contains("meal24-"):
        await map_to(3)
        var apple := apple_at(world.get_node("Layout/Pots"))
        click(point(apple))
        click(point(head))
        await frames(7)
        await seeds()
        check(chest.Opened,"switch from meal to planting")
        return
    if folder.contains("carry24-"):
        await map_to(3)
        await sow(1,1,false)
        button(handle(),true)
        move(soil(1),true)
        await frames(5)
        button(soil(1),false)
        check(can.Selected and can.Portions==3, "release after pour leaves can selected")
        var jug := can.get_node("Model") as Node3D
        await frames(13)
        check(jug.rotation.z > .1 and jug.rotation.z < .9, "can tilts gradually")
        await frames(36)
        check(jug.rotation.z > 1 and can.Portions==3, "still pouring at 0.9 seconds")
        await shot("pour")
        await frames(46)
        check(jug.rotation.z > .02, "return still in progress before 1.8 seconds")
        await frames(12)
        check(jug.transform.is_equal_approx(Transform3D.IDENTITY), "upright after 1.8 seconds")
        await frames(40)
        button(handle(),true)
        move(soil(1),true)
        await frames(5)
        check(can.Portions==2,"second pour on re-entry")
        move(soil(2),true)
        move(soil(1),true)
        check(can.Portions==2, "busy after re-entry")
        await frames(152)
        check(can.Portions==2,"still held after blocked attempt")
        move(soil(2),true)
        move(soil(1),true)
        button(soil(1),false)
        check(can.Portions==1,"refresh on new entry")
        return
    if !previous.is_empty():
        check(route.Current==3 and can.Portions==2,"return to pots")
        verify_mixed(previous,swap)
        await shot("restored")
        if !swap:
            if !can.Selected: click(handle())
            click(soil(0))
            var last := await until_saved("First",0,1)
            if !last.is_empty():
                check(PackedInt32Array(last.Garden.First.Slots)==PackedInt32Array([3,3,3]),"finished third berry")
        return
    await map_to(3)
    await shot("start")
    check(can.Portions==4,"full")
    if swap or folder.contains("mixed24-"):
        await harvest(swap)
        return
    await seeds()
    await shot("packets")
    click(chest.PacketPoint(7))
    key(KEY_ESCAPE)
    check(!paused and chest.Selection<0 and !chest.Opened,"cancel seed")
    click(handle())
    click(soil(1))
    check(can.Portions==4, "skip empty")
    for i in range(1,4):
        await sow([0,2,7,10][i],i,i==2)
    await shot("planted")
    if folder.contains("drag24-"):
        button(handle(),true)
        move(soil(0),true)
        await frames(170)
        check(can.Portions==3, "held beyond growth")
        for i in range(1,4):
            move(soil(i),true)
            await frames(5)
            check(can.Portions==3-i,"drag water "+str(i))
        check(can.visible and world.get_node("PointerRouter").CapturedId==0, "last pour releases the can for Leaf")
        button(soil(3),false)
    else:
        click(handle())
        for i in 4:
            click(soil(i))
            await frames(8)
            check(can.Portions==3-i,"click water "+str(i))
            if i==1:
                await shot("pour")
                click(soil(i))
                check(can.Portions==2,"busy")
    await frames(50)
    check(can.get_node("Model").rotation.z > 1 and !at_bank(),"last pour finishes over plant")
    await frames(118)
    await shot("grown")
    var data := await until_saved("Fourth",10,0)
    if data.is_empty(): return
    check(PackedInt32Array(data.Garden.Second.Slots)==PackedInt32Array([2,2,2,2]) and PackedInt32Array(data.Garden.Third.Slots)==PackedInt32Array([1,1,1]),"two kinds")
    check(data.Can.Site==3 and can.Portions==0 and at_bank() and !can.Selected,"parked empty")
    var hint := world.get_node("Wish/View")
    # Leaving the opening invitation starts the same 30 s cooldown as other clouds.
    for i in 2200:
        if hint.Inviting: break
        await process_frame
    check(hint.Inviting,"invitation")
    if !hint.Inviting: return
    click(hint.get_node("Cloud").get_global_rect().get_center())
    await travel(3)
    check(route.AtSpring and can.visible and can.Portions==0,"reach spring")
    await dock(false)
    click(point(bank.get_node("Bank/TapLeaf")))
    await frames(245)
    press("Previous")
    await travel(3)
    check(can.visible and can.Portions==4 and !route.AtSpring,"back with water")

func harvest(swap: bool) -> void:
    for i in 2:
        if can.Selected: click(handle())
        click(point(bed(0).get_node("Slot"+str(i))))
        await frames(3)
        click(handle())
        click(soil(0))
        check(can.Portions==3-i,"regrow "+str(i))
        await frames(155)
    var data := await until_saved("First",0,2)
    if data.is_empty(): return
    verify_mixed(data,false)
    await shot("mixed")
    if !swap: return
    await seeds()
    button(chest.PacketPoint(8),true)
    move(soil(0),true)
    key(KEY_ESCAPE)
    button(soil(0),false)
    check(bed(0).get_node("Slot0").visible and bed(0).get_node("Plant/Variety").scene_file_path.ends_with("/strawberry.glb") and chest.Selection<0,"cancel swap")
    await sow(8,0,true)
    check(bed(0).get_node_or_null("Plant/Spark") != null and bed(0).get_node("Plant/Spark").visible,"swap sparks")
    await shot("flight")
    data = await until_saved("First",8,2)
    if !data.is_empty(): verify_mixed(data,true)

func verify_mixed(data: Dictionary, swapped: bool) -> void:
    check(PackedInt32Array(data.Garden.First.Slots)==PackedInt32Array([0,0,0] if swapped else [3,2,3]),"slots")
    check(data.Basket.Counts[0]==("2" if swapped else "0"),"only ripe")
    check(data.Basket.Outside.size()==2,"picked berries remain")
    if swapped:
        check(bed(0).get_node("Plant/Variety").scene_file_path.ends_with("/kiwi.glb") and
            bed(0).get_node("Plant/Variety/Shoot").visible and !bed(0).get_node("Slot0").visible,"kiwi sprout")
    else:
        check(bed(0).get_node("Slot0").visible and bed(0).get_node("Slot2").visible and
            !bed(0).get_node("Slot1").visible and bed(0).get_node("Plant/Bloom1").visible,"mixed crop")

func catalog(first: int) -> void:
    await map_to(3)
    for i in 4:
        await sow(first+i,i,i%2==0)
    var steps := 2 if first==0 else 3
    for cycle in steps:
        if cycle>0:
            click(camera.unproject_position(bank.to_global(Vector3(0,1.15,0))))
            await travel(3)
            check(route.AtSpring,"refill between cycles")
            if !route.AtSpring: return
            await dock(true)
            click(point(bank.get_node("Bank/TapLeaf")))
            await frames(245)
            press("Previous")
            await travel(3)
        click(handle())
        for i in 4:
            click(soil(i))
            await frames(6)
        check(can.Portions==0 and can.visible,"last pour remains visible "+str(cycle))
        await frames(161)
        check(at_bank(),"can returns to visible bank")
    var data := await until_saved("First",first,0)
    if data.is_empty(): return
    for i in 4:
        var pot: Dictionary = data.Garden[["First","Second","Third","Fourth"][i]]
        var count: int = [3,5,4,4,5,4,3,3,3,2,1,4][first+i]
        check(pot.Kind==first+i and pot.Slots.size()==count and pot.Slots.all(func(slot): return slot==3), "yield "+str(first+i))
    var loupe := world.get_node("Loupe/Button") as Control
    for i in 4:
        check(!loupe.visible or !loupe.get_global_rect().grow(root.size.y*.04).has_point(soil(i)), "unobstructed pot "+str(i))
    await shot("harvest")
    press("Map")
    await frames(25)
    await shot("map")
    for i in 4:
        var pot := atlas.get_node("Diorama/Pots/Scenery/Pot"+str(i+1))
        var source := bed(i).get_node("Plant/Variety").scene_file_path
        check(pot.get_node("Plant/Variety").scene_file_path==source,"map variety "+str(i))
        for j in data.Garden[["First","Second","Third","Fourth"][i]].Slots.size():
            check(pot.get_node("Slot"+str(j)).visible,"map fruit "+str([i,j]))
