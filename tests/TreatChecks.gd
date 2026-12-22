# 60 fps, isolated marked test root. Start in Meadow with no selection or loose items.
# Counts by kind: 3,1,2,5,9,6,100000,2,3,1,4,3,3,5. Use click22- or drag22-.
# resume22- takes three launches, carry22- takes two. Use repeat22- for a sour fruit.
# For lineup22- start in Orchard with one of each kind already on the ground.
extends "PantryChecks.gd"

const BITES := [3,1,2,2,1,2,3,3,3,4,5,4,4,4]
const PEEL := [6,7,8,10,11]
var room: Node
var nose_rest: float

func exercise(previous: Dictionary) -> void:
    suite = "02-22/Treat"
    var nose := world.get_node("Target").find_child("ButtonNose",true,false) as Node3D
    nose_rest = nose.position.z
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(15)
    room = world.get_node("Meadow")
    if folder.contains("resume22-"):
        await resume_banana(previous)
        return
    if folder.contains("carry22-"):
        await carry_peach(previous)
        return
    if folder.contains("lineup22-"):
        room = world.get_node("Layout/Orchard")
        var kinds := []
        for fruit in room.get_node("Basket").get_children():
            if !"Kind" in fruit or fruit.position.y > .4: continue
            kinds.append(fruit.Kind)
            var bottom := 1.0
            for part in fruit.get_children():
                if part is MeshInstance3D and part.visible:
                    var box: AABB = part.transform * part.get_aabb()
                    bottom = minf(bottom,box.position.y)
            check(absf(fruit.position.y + bottom) < .02, "on ground "+str(fruit.Kind))
        check(kinds.size() == 14, "all silhouettes")
        move(Vector2(640,705))
        await frames(4)
        await shot("lineup")
    if folder.contains("repeat22-"):
        await repeat_lemon()
        return
    if folder.contains("berry22-"):
        await serve(4,false)
        return
    if !await open(room): return
    if !panel.has_method("Point"):
        check(false, "all kinds available")
        return
    move(Vector2(640,705))
    await frames(4)
    await shot("full")
    var points := []
    for i in 14:
        var p: Vector2 = panel.Point(i)
        check(root.get_visible_rect().has_point(p) and p != Vector2.ZERO and !points.has(p), "distinct pile "+str(i))
        points.append(p)
    click(Vector2(155,113))
    if folder.contains("tray22-") or folder.contains("lineup22-"): return
    for i in 14:
        await serve(i,folder.contains("drag22-"))

func serve(kind: int, held: bool) -> void:
    if !await open(room): return
    var p: Vector2 = panel.Point(kind)
    var mouth := point(world.get_node("Target").find_child("Mouth",true,false))
    if held:
        button(p,true)
        move(mouth,true)
    else:
        click(p)
        click(point(head))
    check(!panel.visible, "panel closed")
    await frames(3)
    var feeding := room.get_node("Feeding")
    var model: Node3D = room.get_node("Basket").Chosen
    if model == null:
        check(false, "selection "+str(kind))
        return
    check(model.Kind == kind, "correct selection "+str(kind))
    if PEEL.has(kind):
        check(model.get_node("Peel0").visible, "whole first")
        await frames(49)
        check(!model.get_node("Peel0").visible and model.get_node("Peeled").visible, "peel "+str(kind))
    for bite in range(1,BITES[kind]+1):
        for frame in 170:
            await process_frame
            if !is_instance_valid(model) or model.Remaining == BITES[kind]-bite: break
        if bite == BITES[kind]:
            check(!is_instance_valid(model) or !model.is_inside_tree(), "finish "+str(kind))
        else:
            check(is_instance_valid(model) and model.Remaining == BITES[kind]-bite and
                model.get_node("Bite"+str(bite)).visible, "stage "+str([kind,bite]))
        if bite == 1:
            check(feeding.mesh.get_surface_count() > 0 if kind == 12 else feeding.mesh.get_surface_count() == 0, "favorite "+str(kind))
        if bite == 1: await reaction(kind)
    if held: button(mouth,false)
    await frames(83)

# Three launches. First stop after peeling, then after a bite, then put it back.
func resume_banana(previous: Dictionary) -> void:
    var basket := room.get_node("Basket")
    var outside: Array = previous.Basket.Outside
    var banana: Node3D
    var left := 4
    if outside.is_empty():
        if !await open(room): return
        click(panel.Point(11))
        banana = basket.Chosen
    else:
        left = int(outside[0].Remaining)
        banana = basket.find_child("Banana*",false,false)
        check(banana != null and banana.Peeled and banana.Remaining == left, "restore banana")
        if banana == null: return
        check(!banana.get_node("Peel0").visible and banana.get_node("Peeled" if left == 4 else "Bite1").visible, "restore shape")
        check(previous.Ate == (left == 3), "only a bite counts")
        click(point(banana))
        if left == 3:
            click(body(room))
            await frames(32)
            if !await open(room): return
            click(panel.Point(11))
            var fresh: Node3D = basket.Chosen
            check(fresh.Kind == 11 and fresh.Remaining == 4 and !fresh.Peeled and fresh.get_node("Peel0").visible, "return restores peel")
            var stored := await saved(5,false,30)
            if !stored.is_empty():
                check(stored.Basket.Counts[11] == "3" and stored.Basket.Outside.is_empty(), "one refund")
            return
    click(point(head))
    await frames(50 if outside.is_empty() else 81)
    var expected := 4 if outside.is_empty() else 3
    check(banana.Peeled and banana.Remaining == expected, "interruption stage")
    click(point(banana))
    await frames(70)
    for i in 245:
        OS.delay_msec(9)
        await process_frame
        var state := read_save()
        if state.is_empty() or state.Basket.Outside.size() != 1: continue
        var item: Dictionary = state.Basket.Outside[0]
        if state.Choice == 0 and item.Peeled and item.Remaining == expected:
            check(state.Basket.Counts[11] == "2" and item.Kind == 11, "debit once")
            return
    check(false, "waiting for banana save")

# Two launches. Carry a selection which is not on one of the three visible seats.
func carry_peach(previous: Dictionary) -> void:
    if previous.Choice == 0:
        if !await open(room): return
        click(panel.Point(9))
        await saved(5,false,28)
        return
    var selected: Node3D = room.get_node("Basket").Chosen
    check(selected.Kind == 9, "peach reserved after restart")
    await map_to(3)
    var carried: Node3D = world.get_node("Layout/Pots/Basket").Chosen
    check(carried.Kind == 9 and carried.Remaining == 4, "peach arrives")
    var stored := await saved(3,false,5)
    if !stored.is_empty():
        check(stored.Basket.Counts[9] == "0" and stored.Basket.Outside.size() == 1, "one peach taken")

func weight(part: String, key: String) -> float:
    var mesh := world.get_node("Target").find_child(part,true,false) as MeshInstance3D
    return mesh.get_blend_shape_value(mesh.find_blend_shape_by_name(key))

func reaction(kind: int) -> void:
    var nose := world.get_node("Target").find_child("ButtonNose",true,false) as Node3D
    await frames(14)
    if BITES[kind] == 1:
        if kind == 4: check(nose.position.z - nose_rest < .00815, "currant while chewing")
        await frames(57)
    if kind in [0,1,2,9,11]:
        check(weight("SoftFaceL","Blink") > .8, "sweet "+str(kind))
    elif kind in [4,5,7,8]:
        check(nose.position.z - nose_rest > .01815, "sour "+str(kind))
    else:
        await frames(20)
        check(weight("SoftFaceR","Lick") > .8, "juicy "+str(kind))
    if kind in [0,4,12]: await shot("taste"+str(kind))

func repeat_lemon() -> void:
    if !await open(room): return
    click(panel.Point(7))
    var lemon: Node3D = room.get_node("Basket").Chosen
    click(point(head))
    await frames(32)
    await shot("peel")
    await frames(46)
    var nose := world.get_node("Target").find_child("ButtonNose",true,false) as Node3D
    check(lemon.Remaining == 2 and nose.position.z - nose_rest > .01815, "first sour bite")
    click(point(lemon))
    await frames(100)
    click(point(lemon))
    click(point(head))
    await frames(78)
    check(lemon.Remaining == 1 and nose.position.z - nose_rest < .00815, "no repeat sour taste")
