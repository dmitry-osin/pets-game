# Three launches, one fresh marked Pets-test-arrival47- directory, --fixed-fps 60.
# Leave immediately after the arrival write. An orderly close could mask a stale checkpoint.
extends "WorldClockChecks.gd"

func first_visit() -> void:
    click(Vector2(400,340))
    await frames(30)
    var world := current_scene.get_node("World")
    var route := world.get_node("Travel")
    check(route.Arrive(route.Confirm(0,1)), "arrive in bedroom")
    await frames(25)
    var lamp := world.get_node("Layout/Bedroom/Scenery/Lantern") as Node3D
    click(world.get_node("Camera").unproject_position(lamp.to_global(Vector3(0,2,0))))
    await frames(18)
    check(lamp.get_node("Stars").visible,"night light turned on")
    check(route.Confirm(4,1)>0,"confirmed orchard")
    await drain()
    var saved := read_save()
    check(saved.Route.InTransit and saved.Bed.LampOn,"save before arrival")

func drain() -> void:
    var saves := current_scene.get_node("Saves")
    for i in 200:
        if !saves.Writing: return
        OS.delay_msec(8)
        await process_frame
    check(false, "write timeout")

func return_visit(previous: Dictionary) -> void:
    check(current_scene.get_node("Start").visible and previous.Bed.LampOn, "previous checkpoint")
    press("Start/Continue")
    await frames(2)
    await drain()
    var data := read_save()
    var route := current_scene.get_node("World/Travel")
    check(route.Current==4 and !route.InTransit and !data.Route.InTransit, "confirmed location")
    check(data.Bed.LampOn, "arrival saved before night light restored")
    check(data.Revision==previous.Revision+int(previous.Route.InTransit), "only one arrival")
    for field in ["ProfileId","DaysLived","Ate","Drank","Cup","Basket","Catalog","Garden","Orchard","Skills"]:
        check(previous[field]==data[field], "unexpected change to "+field)
