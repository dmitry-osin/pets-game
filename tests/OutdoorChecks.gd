# --fixed-fps 60, fresh marked folder. Run twice for foreground save/restore.
extends "PotChecks.gd"

func exercise(previous: Dictionary) -> void:
    suite = "Outdoors"
    fields = world.get_node("Layout/Pots/Scenery")
    chest = fields.get_node("Chest")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    root.mode = Window.MODE_WINDOWED
    root.size = Vector2i(1280,800) if folder.contains("tall-") else Vector2i(1280,720)
    await frames(24)
    var pet := world.get_node("Target") as Node3D
    if not previous.is_empty():
        print("resume ",pet.position," saved ",previous.Position)
        check(route.Current==4 and pet.position.z > 2.6 and absf(pet.position.z-previous.Position.Z)<.07,"resume near front edge")
        check(at_bank() and can.Portions==0,"parked can on resume")
        return
    var corners := folder.contains("corners-")
    await approach(pet,.91 if folder.contains("right-") else .09 if corners else .33)
    await map_to(3)
    await approach(pet,.91 if corners else .68)
    await shot("pots")
    check(bank.scale.is_equal_approx(Vector3.ONE),"full size at pots")
    check(can.Spend(),"use one portion")
    await map_to(0)
    await map_to(3)
    check(at_bank() and can.Portions==3,"parked can in view")
    await shot("parked")
    await sow(2,1,false)
    check(can.is_visible_in_tree() and can.Portions==3 and can.global_position.distance_to(pet.global_position)<2.5,"plant brings back the same can")
    await shot("sown")
    for i in 3:
        check(can.Spend(),"use remaining water")
    await frames(125)
    check(at_bank() and can.Portions==0,"empty can at spring")
    await sow(7,2,false)
    check(can.Portions==0 and not can.Selected,"planting does not refill")
    await shot("empty")
    click(handle())
    var before := can.global_position
    for i in 200:
        if not route.InTransit: break
        await process_frame
        check(before.distance_to(can.global_position)<.75,"can stays on bank during approach")
        before = can.global_position
    await travel(3)
    check(route.AtSpring,"click distant can")
    await shot("bank")
    if route.AtSpring:
        press("Next")
        await travel(4)
    else:
        await map_to(4)
    check(at_bank() and can.Portions==0,"empty can from orchard")
    await shot("orchard")
    await approach(pet,.5)
    root.focus_exited.emit()
    for i in 150:
        var saved := read_save()
        if not saved.is_empty() and saved.Position.Z>2.6: return
        OS.delay_msec(8)
        await process_frame
    check(false,"save foreground on focus loss")

func approach(pet: Node3D, x: float) -> void:
    var marker := world.get_node("Destination") as Node3D
    var where := Vector2(root.size)*Vector2(x,.95)
    click(where)
    await frames(2)
    check(marker.visible and marker.global_position.z > 3.1,"foreground click "+str(route.Current))
    for i in 800:
        if not marker.visible: break
        await process_frame
    await frames(60)
    print("front pet=",pet.position," head=",head.global_position," screen=",point(head))
    check(not marker.visible and head.global_position.z>3.1,"walk to foreground")
    check(root.get_visible_rect().grow(-50).has_point(point(head)),"head in view")
    if route.Current==5:
        for side in ["LeftLeaf","RightLeaf"]:
            var bush := world.get_node("Meadow/Background/"+side) as Node3D
            var gap := (head.global_position-bush.global_position)*Vector3(1,0,1)
            check(gap.length()>1.1,"face clears "+side)
    for foot in pet.find_children("Foot*","MeshInstance3D",true,false):
        check(root.get_visible_rect().grow(-10).has_point(point(foot)),"feet in view")
    await shot("front"+str(route.Current))
