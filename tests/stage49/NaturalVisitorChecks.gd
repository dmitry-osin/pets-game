# The release has no DEBUG-only Visitors.Replay. Wait for each real arrival.
extends "../VisitorChecks.gd"

func run() -> void:
    root.size = Vector2i(1280,800)
    await fresh()
    print("T07 debug Replay=",visitors.has_method("Replay"))
    for kind in ["Ladybug","Bee","Bird"]:
        await encounter(kind)
        if failures: break
    await finish_sound()
    main.queue_free()
    await frames(12)
    print("49/Visitors failures=", failures)
    quit(1 if failures else 0)

func encounter(kind: String) -> void:
    for i in 3300:
        if visitors.ActiveName==kind: break
        await process_frame
    check(visitors.ActiveName==kind,kind+" arrived")
    if failures: return
    await frames(144)
    var guest := visitors.get_node(kind) as Node3D
    check(guest.visible, kind+" on meadow")
    var start := guest.position
    var where := point(guest)
    button(where,true)
    check(router.CapturedId==guest.get_instance_id(),kind+" captured before cancellation")
    button(where,true,MOUSE_BUTTON_RIGHT)
    button(where,false)
    check(router.CapturedId==0 and !visitors.Responding,kind+" cancelled")
    greet(guest)
    if failures: return
    var width := 0.0
    var height := 0.0
    for i in 145:
        await process_frame
        width = maxf(width, absf(guest.position.x-start.x))
        height = maxf(height,guest.position.y-start.y)
        if i==40 and kind=="Ladybug":
            check(guest.find_child("LadybugShellL",true,false).rotation.y>.6,"opens wings")
        if i==3 and kind=="Bird":
            check(visitors.get_node("Chirp").playing,"bird chirps")
    print("T07 ", kind, " travel=",width," rise=",height)
    if kind=="Ladybug": check(guest.position.y>.4,"lands on flower")
    if kind=="Bee": check(width>.75 and height>1,"bee loop")
    if kind=="Bird": check(height>1 and !guest.visible,"bird leaves")
