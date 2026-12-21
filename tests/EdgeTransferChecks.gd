# Use a fresh marked folder per mode. Run before20 and after20 twice.
extends "TransferChecks.gd"

var pointer: Node
var right: Vector2
var left: Vector2
var hud: Node

func mouse(at: Vector2, down: bool) -> void:
    var e := InputEventMouseButton.new()
    e.position = at
    e.button_index = MOUSE_BUTTON_LEFT
    e.pressed = down
    root.push_input(e, true)

func drag(at: Vector2) -> void:
    var e := InputEventMouseMotion.new()
    e.position = at
    e.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(e, true)

func space() -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event, true)

func wait_ms(duration: int) -> void:
    var start := Time.get_ticks_msec()
    while Time.get_ticks_msec()-start < duration:
        OS.delay_msec(6)
        await process_frame
    # SceneTree.process_frame fires before the router samples the elapsed time.
    await process_frame

func exercise(previous: Dictionary) -> void:
    suite = "02-20/EdgeTransfer"
    pointer = world.get_node("PointerRouter")
    hud = current_scene.get_node("WorldHud")
    right = hud.get_node("Next").get_global_rect().get_center()
    left = hud.get_node("Previous").get_global_rect().get_center()
    var meadow := world.get_node("Meadow")
    var bedroom := world.get_node("Layout/Bedroom")
    var after := folder.contains("after20")
    if !previous.is_empty():
        check(route.Current == (0 if after else 5) and !route.InTransit, "resume on correct side")
        check(!previous.Ate and !previous.Drank and previous.Basket.Outside.size()==1, "one intact apple on disk")
        mouse(right, false)
        await frames(30)
        check(pointer.CapturedId == 0 and apple_at(bedroom if after else meadow) != null, "no synthetic press")
        var state := await saved(0 if after else 5, false, 5)
        if !state.is_empty():
            check(!state.Ate and state.Basket.Outside.size()==1, "safe restart")
            var rest: Dictionary = state.Basket.Outside[0].Position
            var saved_pet: Dictionary = state.Position
            check(Vector2(rest.X, rest.Z).distance_to(Vector2(saved_pet.X, saved_pet.Z)) < 2.2, "resume beside Leaf")
        return
    if folder.contains("blocked20"):
        mouse(mug(meadow), true)
        mouse(mug(meadow), false)
        click(point(head))
        await frames(500)
        await map_to(1)
        check(kitchen.get_node("Cup").Level == 0, "empty cup")
        mouse(mug(kitchen), true)
        drag(right)
        await wait_ms(900)
        check(!route.InTransit and route.Current==1 and !hud.get_node("EdgeRing").visible, "no empty transfer")
        check(hud.get_node("Next").modulate.a < .5, "blocked leaf")
        mouse(right, false)
        await frames(24)
        press("Next")
        await travel(2)
        check(kitchen.get_node("Cup").visible and kitchen.get_node("Cup").Level == 0, "empty stays and travel works")
        return
    if folder.contains("cup20"):
        mouse(mug(meadow), true)
        drag(right)
        await wait_ms(850)
        check(route.InTransit and route.Target==0, "cup confirmed")
        if !route.InTransit: return
        check(meadow.get_node("Cup/Glow").mesh.get_surface_count()==0, "cup glow clears on departure")
        mouse(point(head), false)
        await travel(0)
        check(bedroom.get_node("Cup").visible and !meadow.get_node("Cup").visible, "one cup")
        var delivered := await saved(0,false,1)
        if !delivered.is_empty(): check(!delivered.Drank and delivered.Cup.Portions==4, "no sip")
        return
    if folder.contains("focus20"):
        await focus_trip(meadow, bedroom)
        return
    if folder.contains("drop20"):
        await early_drop(meadow)
        return
    var fruit := meadow.get_node("Basket/Apple1") as Node3D
    mouse(point(fruit), true)
    drag(right)
    await wait_ms(225)
    var ring := hud.get_node_or_null("EdgeRing") as Control
    check(ring != null and ring.visible and abs(camera.h_offset)<.02, "ring before preview")
    if !ring: return
    await shot("ring")
    await wait_ms(300)
    check(camera.h_offset > .05 and !route.InTransit, "preview before commit")
    await shot("preview")
    if after or folder.contains("before20"):
        if after: await wait_ms(335)
        check(route.InTransit==after, "threshold")
        space()
        check(paused, "pause")
        mouse(right, false)
        var snapshot := await saved(0 if after else 5, after, 5)
        if !snapshot.is_empty(): check(snapshot.Basket.Outside.size()==1 and !snapshot.Ate, "paused state")
        return
    drag(left)
    await frames(12)
    check(!route.InTransit and abs(camera.h_offset)<.04, "reversal cancels preview")
    await wait_ms(445)
    check(camera.h_offset < -.05 and !route.InTransit, "fresh opposite preview")
    drag(Vector2(640,170))
    await frames(12)
    check(!ring.visible and abs(camera.h_offset)<.04, "withdraw")
    var edge := Vector2(root.size.x-1, right.y)
    drag(edge)
    await wait_ms(835)
    check(route.InTransit and route.Target==0, "commit at screen edge")
    if !route.InTransit: return
    check(meadow.get_node("Basket/Glow").mesh.get_surface_count()==0, "source glow clears on departure")
    await shot("travelling")
    var flip := folder.contains("flip20")
    if flip: drag(left)
    await travel(0)
    await wait_ms(900)
    check(!route.InTransit and route.Current==0 and pointer.CapturedId!=0, "same edge held")
    await shot("held")
    if flip: drag(Vector2(640,170))
    drag(left)
    await wait_ms(855)
    check(route.InTransit and route.Target==5, "back after re-entry")
    mouse(point(head),false)
    await travel(5)
    var data := await saved(5,false,5)
    if !data.is_empty(): check(!data.Ate and data.Basket.Outside.size()==1 and data.Basket.Counts[12]=="2","one apple")

func early_drop(meadow: Node) -> void:
    var fruit := meadow.get_node("Basket/Apple1") as Node3D
    mouse(point(fruit), true)
    drag(right)
    await wait_ms(680)
    var start := fruit.global_position
    mouse(right, false)
    check(start.distance_to(fruit.global_position)<.02, "no snap on early drop")
    await frames(42)
    check(!route.InTransit and route.Current==5 and !hud.get_node("EdgeRing").visible, "early release")
    check(abs(fruit.global_position.y-.19)<.01 and fruit.global_position.x > 2, "safe edge landing")
    mouse(mug(meadow), true)
    drag(left)
    await wait_ms(555)
    var cup := meadow.get_node("Cup/Mug") as Node3D
    var high := cup.global_position
    mouse(left,false)
    check(high.distance_to(cup.global_position)<.02, "cup descends smoothly")
    await frames(44)
    check(route.Current==5 and !route.InTransit and abs(cup.global_position.y-.222)<.01, "mug stays on meadow")

func focus_trip(meadow: Node, bedroom: Node) -> void:
    mouse(mug(meadow), true)
    drag(right)
    await wait_ms(530)
    root.focus_exited.emit()
    check(pointer.CapturedId==0 and paused and !hud.get_node("EdgeRing").visible, "focus resets preview")
    root.focus_entered.emit()
    mouse(right, false)
    await frames(30)
    check(!paused and !route.InTransit and route.Current==5, "no stale release before threshold")
    mouse(mug(meadow), true)
    drag(right)
    await wait_ms(845)
    check(route.InTransit, "second fresh drag")
    if !route.InTransit: return
    root.focus_exited.emit()
    check(paused, "focus pauses trip")
    root.focus_entered.emit()
    await travel(0)
    mouse(right, false)
    await frames(20)
    check(pointer.CapturedId==0 and !route.InTransit and bedroom.get_node("Cup").visible, "no phantom drag")
    var stored := await saved(0,false,1)
    if !stored.is_empty(): check(!stored.Drank and stored.Cup.Portions==4, "no automatic drink")
