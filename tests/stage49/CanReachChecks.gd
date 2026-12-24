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
    # The compact shore sits further in from the spring than the wide-screen bank.
    var side := 1 if pots else -1
    var shore := Vector3(-3.32*side,0,3.18)
    check((can.global_position-bank.global_position).is_equal_approx(shore),"compact shore position")
    check(at_bank() and can.Portions==4 and !route.AtSpring,"full can on shore")
    await shot("shore")
    var centre := handle()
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
    # The entire can hit ellipse must stop short of the page button.
    await map_to(2)
    await map_to(place)
    await frames(60)
    var rim := handle()+Vector2(40*side,-8)
    var outer := handle()+Vector2(.078*root.get_visible_rect().size.y*side,0)
    check(can.Parked and !rect.has_point(outer) and !rect.has_point(rim),"clear of arrow up to rim")
    button(rim,true)
    var water: bool = router.CapturedId==bank.get_node("Bank/Pond").get_instance_id()
    button(rim,false)
    await frames(170)
    print("T38 rim=",rim," water target=",water," spring=",route.AtSpring," place=",route.Current)
    check(water and route.AtSpring and route.Current==place,"rim opens spring instead of paging")
    check(!route.InTransit and can.Portions==4,"no lost portions or stuck transition")
    if failures: return
    await map_to(2)
    await map_to(place)
    await frames(60)
    click(rect.get_center())
    await travel(place)
    check(route.AtSpring and can.Portions==4,"arrow stops at spring with full can")
    click(rect.get_center())
    await travel(4 if pots else 3)
    check(!route.AtSpring,"arrow still pages")
    await map_to(2)
    await map_to(place)
    for size in [Vector2i(1280,800),Vector2i(1280,720),Vector2i(1680,720),Vector2i(1024,768)]:
        root.size = size
        await frames(30)
        var viewport := root.get_visible_rect()
        check(Vector2i(viewport.size)==size,"resize "+str(size))
        var inset: float = (bank.global_position.x-can.global_position.x)*side
        if size.y==720: check(is_equal_approx(inset,2.6),"original wide bank")
        else: check(is_equal_approx(inset,3.32),"compact bank restored")
        var limit := handle()+Vector2(.078*viewport.size.y*side,0)
        check(at_bank() and viewport.has_point(limit) and !arrow.get_global_rect().has_point(limit),"shore after resize "+str(size))
        var gap := arrow_gap(arrow.get_global_rect(),side)
        print("T38 size=",size," silhouette gap=",gap)
        check(gap>0,"entire can clear of page button "+str(size))
        await shot("shore-%dx%d"%[size.x,size.y])

# The tip of the spout can extend beyond the pointer hit ellipse.
func arrow_gap(rect: Rect2, side: int) -> float:
    var gap := INF
    for part: MeshInstance3D in can.get_node("Model").find_children("*","MeshInstance3D",true,false):
        if !part.is_visible_in_tree(): continue
        for surface in part.mesh.get_surface_count():
            var vertices: PackedVector3Array = part.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]
            for vertex in vertices:
                var x: float = camera.unproject_position(part.to_global(vertex)).x
                gap = minf(gap,rect.position.x-x if side>0 else x-rect.end.x)
    return gap if is_finite(gap) else -INF
