# T38. Inspect the visible part of the can beside the page arrows at 4:3.
extends "../SpringChecks.gd"

func exercise(_previous: Dictionary) -> void:
    suite = "49/CanReach"
    root.mode = Window.MODE_WINDOWED
    await frames(3)
    root.size = Vector2i(1024,768)
    await frames(20)
    check(root.get_visible_rect().size==Vector2(1024,768),"actual 4:3 viewport")
    var pots := folder.contains("potcan49-")
    var place := 3 if pots else 4
    var router := world.get_node("PointerRouter")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    current_scene._process(601)
    await map_to(place)
    await map_to(2)
    await map_to(place)
    move(Vector2(230,520))
    await frames(60)
    check(at_bank() and can.Parked and can.Portions==4 and !route.AtSpring,"full can on shore")
    await shot("shore")
    var centre := handle()
    var side := 1 if pots else -1
    var arrow := current_scene.get_node("WorldHud/"+("Next" if pots else "Previous")) as Control
    var rect := arrow.get_global_rect()
    print("T38 centre=",centre," arrow=",rect)
    check(!rect.has_point(centre),"centre clear of arrow")
    # A parked can should open the spring. It becomes draggable after arrival.
    var edge := centre+Vector2(26*side,2)
    print("T38 edge=",edge," in arrow rect=",rect.has_point(edge))
    check(!rect.has_point(edge),"side of can clear of arrow")
    click(edge)
    await travel(place)
    check(route.AtSpring and !can.Parked,"spring via visible side of parked can")
    if failures: return
    await frames(20)
    centre = handle()
    button(centre,true)
    check(router.CapturedId==can.get_instance_id(),"can owns centre press")
    var target := centre+Vector2(-130*side,42)
    move(target,true)
    await frames(12)
    check(can.Dragging and can.Selected and !route.InTransit,"drag without paging")
    await shot("drag")
    button(target,false)
    await frames(30)
    check(!can.Dragging and route.Current==place and !route.InTransit and can.Portions==4,"safe release")
    check(route.AtSpring,"stay at spring")
    # Measure which target owns the overlap separately from the visible can.
    await map_to(2)
    await map_to(place)
    await frames(60)
    var overlap := handle()+Vector2(40*side,-8)
    check(can.Parked and rect.has_point(overlap),"probe over arrow and parked can")
    button(overlap,true)
    var water: bool = router.CapturedId==bank.get_node("Bank/Pond").get_instance_id()
    button(overlap,false)
    await frames(170)
    print("T38 overlap=",overlap," water target=",water," spring=",route.AtSpring," place=",route.Current)
    check(!route.InTransit and can.Portions==4,"no lost portions or stuck transition")
