# Run twice with the same marked directory to check the orchard reservation.
# Separate fresh roots containing offer21- and clock21- exercise dragging and time.
# For stock21- use a copy of the orchard save, clear Choice and Outside, and set
# Counts[12]. To test overflow also seed 14 loose orchard apples and set stock to 1.
extends "TransferChecks.gd"

var panel: Node

func button(at: Vector2, down: bool) -> void:
    var e := InputEventMouseButton.new()
    e.position = at
    e.button_index = MOUSE_BUTTON_LEFT
    e.pressed = down
    root.push_input(e, true)

func move(at: Vector2, held := false) -> void:
    var e := InputEventMouseMotion.new()
    e.position = at
    e.button_mask = MOUSE_BUTTON_MASK_LEFT if held else 0
    root.push_input(e, true)

func body(place: Node, handle := false) -> Vector2:
    var at := Vector3(0,1.02,-.26) if handle else Vector3(0,.19,.59)
    return camera.unproject_position(place.get_node("Basket").to_global(at))

func open(place: Node, handle := false) -> bool:
    click(body(place,handle))
    await frames(30)
    panel = world.get_node_or_null("PantryPanel")
    var shown: bool = panel != null and panel.visible
    check(shown, "open "+str(place.name)+" handle="+str(handle))
    return shown

func exercise(previous: Dictionary) -> void:
    suite = "02-21/Pantry"
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(15)
    var meadow := world.get_node("Meadow")
    var pots := world.get_node("Layout/Pots")
    var orchard := world.get_node("Layout/Orchard")
    if folder.contains("stock21-"):
        await stock_case(orchard, previous)
        return
    if folder.contains("side21-"):
        world.get_node("Target").position = Vector3(3.2,0,1.6)
        await frames(30)
        if !await open(meadow): return
        var face := point(head)
        for side in ["Fruit","Berries"]:
            var tray: Control = panel.get_node("Touch/"+side)
            var bounds := Rect2(tray.global_position,tray.scale*Vector2(480,360))
            check(!bounds.has_point(face), "basket covers Leaf at edge")
        await shot("side")
        return
    if !previous.is_empty():
        check(route.Current == 4 and previous.Choice == 2, "resume reserved apple")
        var reserved := apple_at(orchard)
        check(reserved != null and reserved.position.y > .55, "raised after reload")
        return
    await shot("home")
    if !await open(meadow,true): return
    if folder.contains("offer21-"):
        await offer(meadow)
        return
    if folder.contains("clock21-"):
        await basket_clock()
        return
    var pile: Vector2 = panel.ApplePoint
    move(pile)
    await frames(25)
    await shot("open")
    check(panel.AppleCount == "3", "hover leaves all apples")
    click(Vector2(182,140))
    check(!panel.visible, "outside dismisses")
    if !await open(meadow): return
    click(panel.ApplePoint)
    check(!panel.visible, "click closes")
    var selection := await saved(5,false,2)
    if selection.is_empty(): return
    check(selection.Basket.Counts[12]=="3" and selection.Basket.Outside.is_empty(), "reservation is reversible")
    click(point(apple_at(meadow)))
    if !await open(meadow): return
    var ground := camera.unproject_position(Vector3(2.0,0,1.3))
    button(panel.ApplePoint,true)
    move(ground,true)
    await frames(3)
    check(!panel.visible and world.get_node("PointerRouter").CapturedId != 0, "drag continues")
    button(ground,false)
    await frames(12)
    var taken := await saved(5,false,0)
    if taken.is_empty(): return
    check(taken.Basket.Counts[12]=="2" and taken.Basket.Outside.size()==1, "one debit")
    await map_to(3)
    await shot("pots")
    if !await open(pots): return
    check(panel.AppleCount=="2", "pots share stock")
    click(panel.ApplePoint)
    check(!panel.visible, "pots selection")
    await frames(3)
    await map_to(1)
    await frames(30)
    await shot("kitchen")
    click(body(kitchen))
    await frames(32)
    if !await open(kitchen): return
    check(panel.AppleCount=="2", "return to kitchen")
    click(Vector2(170,130))
    await frames(3)
    await map_to(4)
    await shot("orchard")
    if !await open(orchard): return
    check(panel.AppleCount=="2", "orchard shares return")
    click(panel.ApplePoint)
    await saved(4,false,2)

# Seed a marked orchard save with zero, a long count, or one apple and 14 loose fruit.
func stock_case(place: Node, previous: Dictionary) -> void:
    if previous.is_empty() or !await open(place):
        check(false, "orchard fixture")
        return
    var count: String = previous.Basket.Counts[12]
    check(panel.AppleCount == count, "exact count")
    await shot("stock")
    click(panel.ApplePoint)
    if count == "0":
        check(panel.visible, "empty pile cannot be picked")
        click(Vector2(160,115))
        await frames(260)
        check(apple_at(place) == null, "no refill")
        return
    var chosen := await saved(4,false,2)
    if chosen.is_empty(): return
    if previous.Basket.Outside.size() != 14: return
    click(camera.unproject_position(Vector3(2.2,0,1.3)))
    await frames(28)
    var data := await saved(4,false,0)
    if data.is_empty(): return
    check(data.Basket.Counts[12]=="1" and data.Basket.Outside.size()==14, "return oldest to stock")
    check(data.Basket.Outside[0].Id == previous.Basket.Outside[1].Id, "oldest free fruit retired")
    if !await open(place): return
    check(panel.AppleCount=="1", "returned stock on tray")
    click(panel.ApplePoint)
    await frames(6)
    var next := await saved(4,false,2)
    check(!next.is_empty(), "returned apple available again")

func offer(place: Node) -> void:
    var mouth := point(world.get_node("Target").find_child("Mouth",true,false))
    button(panel.ApplePoint,true)
    move(mouth,true)
    await frames(85)
    var apple := place.get_node("Basket/Apple1") as Node3D
    check(apple.get_node("Bite1").visible, "offer straight from panel")
    move(body(place),true)
    button(body(place),false)
    await frames(32)
    if !await open(place): return
    check(panel.AppleCount=="3", "drag return")
    click(panel.ApplePoint)
    await frames(5)
    check(place.get_node("Basket/Apple4/Whole").visible, "whole after return")

func space() -> void:
    for down in [true,false]:
        var e := InputEventKey.new()
        e.keycode = KEY_SPACE
        e.pressed = down
        root.push_input(e,true)

func paused_time(after: float) -> float:
    space()
    for i in 200:
        await process_frame
        var state := read_save()
        if state.get("ActiveSeconds",0) > after:
            check(paused and panel.visible, "panel retained on pause")
            return state.ActiveSeconds
        OS.delay_msec(8)
    check(false,"time snapshot")
    return -1

func basket_clock() -> void:
    # Ignore the asynchronous publications for launch and skipping the greeting.
    var first := await paused_time(1.0)
    await frames(30)
    space()
    await frames(61)
    check(!paused and panel.visible, "still open on resume")
    var second := await paused_time(first)
    print("Basket clock ", first, " -> ", second)
    check(absf(second-first-1) < .00001, "exactly one active second inside panel")
    space()
    await frames(4)
    var e := InputEventKey.new()
    e.keycode = KEY_ESCAPE
    e.pressed = true
    root.push_input(e,true)
    check(!panel.visible and !paused, "escape closes basket first")
