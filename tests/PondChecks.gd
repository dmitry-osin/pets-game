# --fixed-fps 60, fresh marked Pets-test-<case>28-* root per run.
extends "SpringChecks.gd"

var pond: Node3D
var gaze: Node
var pet: Node3D
var pointer: Node

func exercise(previous: Dictionary) -> void:
    suite = "02-28/Pond"
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    pet = world.get_node("Target")
    gaze = pet.get_node("Gaze")
    pointer = world.get_node("PointerRouter")
    if DisplayServer.get_name()!="headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        if folder.contains("wide28-"): root.size = Vector2i(1560,720)
        if folder.contains("compact28-"): root.size = Vector2i(1024,768)
        await frames(15)
    if folder.contains("water28-"):
        await map_to(3)
        check(can.Spend(),"use one portion in garden")
        click(camera.unproject_position(bank.to_global(Vector3(0,1.15,0))))
    else:
        press("Map")
        await frames(24)
        click(atlas.SpringPoint())
    await travel(3)
    await frames(42)
    check(route.AtSpring,"at spring")
    var tap := point(bank.get_node("Bank/TapLeaf"))
    check(root.get_visible_rect().grow(-32).has_point(tap),"leaf in reach")
    var near_edge := camera.unproject_position(bank.to_global(Vector3(0,.27,1.52)))
    var far_edge := camera.unproject_position(bank.to_global(Vector3(0,.27,-1.3)))
    check((near_edge.y-far_edge.y)/root.get_visible_rect().size.y>.13,"pond leaves room to play")
    await shot("pond")
    if folder.contains("bank28-"):
        var at := point(head)+Vector2.UP*5
        button(at,true)
        move(at+Vector2.RIGHT,true)
        OS.delay_msec(525)
        await frames(34)
        check(pet.position.y>1,"lift at bank")
        var water := camera.unproject_position(bank.to_global(Vector3(0,.27,.68)))
        move(water,true)
        await frames(55)
        button(water,false)
        await frames(78)
        check(abs(pet.position.y)<.06,"land")
        for i in 5:
            var part := pet.find_child("Body%02d"%(i+1),true,false) as Node3D
            var p := bank.to_local(part.global_position)
            check(Vector2(p.x/2.93,p.z/1.67).length()>1,"dry body "+str(i))
        await shot("shore")
        await dock(true)
        click(tap)
        await frames(5)
        check(can.Portions==4 and !bank.Running,"full can priority")
        await leave_return()
        return
    pond = bank.get_node_or_null("Life")
    check(pond!=null,"pond life")
    if pond==null: return
    if folder.contains("hold28-"):
        var at := camera.unproject_position(bank.to_global(Vector3(.73,.29,1.39)))
        button(at,true)
        move(at+Vector2.RIGHT*18,true)
        await frames(41)
        check(pond.get_node("Ripple0").visible and !pond.get_node("Ripple2").visible,"one stroke at rest")
        await frames(65)
        check(!pond.Watching and !pond.get_node("Ripple0").visible,"holding still does not refresh interest")
        move(at+Vector2.LEFT*32,true)
        await frames(5)
        check(pond.Watching and pond.get_node("Ripple2").visible,"new stroke without release")
        button(at+Vector2.LEFT*32,false)
        return
    if folder.contains("falls28-"):
        var falls := camera.unproject_position(bank.to_global(Vector3(-.72,1.08,.15)))
        click(falls)
        await frames(5)
        var ripple := pond.get_node("Ripple0") as Node3D
        check(ripple.visible and ripple.position.x<-.2,"waterfall splash under waterfall")
        press("Previous")
        await travel(3)
        check(!route.AtSpring and !ripple.visible and !pond.get_node("Splash0").visible,"clear on exit")
        var idle := (pond.get_node("Fish2") as Node3D).position
        await frames(30)
        check(!idle.is_equal_approx(pond.get_node("Fish2").position),"background swimmers")
        return
    if folder.contains("water28-"):
        await water_play()
    else:
        await residents()

func leave_return() -> void:
    click(camera.unproject_position(bank.to_global(Vector3(3.82,0,3.8))))
    await travel(4)
    check(!route.AtSpring,"return path")
    click(camera.unproject_position(bank.to_global(Vector3(0,1.15,0))))
    await travel(4)
    await frames(45)
    check(route.AtSpring,"second visit")

func water_play() -> void:
    var start := pet.global_position
    var at := camera.unproject_position(bank.to_global(Vector3(.73,.29,1.39)))
    var lily := bank.get_node("Bank/Lily2") as Node3D
    click(at)
    await frames(20)
    check(pond.Focus=="Water" and pond.get_node("Ripple0").visible,"touch water")
    check(pond.has_node("Reflection") and pond.get_node("Reflection").visible,"reflection")
    await shot("reflection")
    await frames(10)
    check(abs(lily.rotation.x)>.01,"lily moves with wave")
    var bubble := pond.get_node("Bubble0") as Node3D
    click(point(bubble))
    await frames(6)
    check(!bubble.visible and pond.Focus=="Bubble","pop")
    var jet := camera.unproject_position(bank.to_global(Vector3(1.13,1.0,1.31)))
    click(jet)
    await frames(5)
    check(pond.Focus=="Stream" and !bank.Running,"play with jet")
    button(at,true)
    move(at+Vector2(70,0),true)
    await frames(15)
    move(at+Vector2(320,0),true)
    button(at+Vector2(320,0),false)
    check(!route.InTransit and pet.global_position.distance_to(start)<.03,"water never walks or pages")
    await frames(160)
    check(bubble.visible and !pond.Watching and !gaze.WatchingGarden,"interest expires")
    await dock(false)
    click(point(bank.get_node("Bank/TapLeaf")))
    await frames(14)
    check(bank.Running,"start filling")
    click(point(pond.get_node("Fish1")))
    await frames(8)
    check(pond.WatchingFish and bank.Running,"watch while filling")
    var hold := pond.get_node("Fish1").position as Vector3
    key(KEY_SPACE)
    await frames(25)
    check(paused and hold.is_equal_approx(pond.get_node("Fish1").position),"pause swimmer")
    key(KEY_SPACE)
    await frames(55)
    check(!bank.Running and can.Portions==4,"fill once")
    await shot("filled")

func residents() -> void:
    for name in ["Fish0","Fish1","Fish2","Frog","Dragonfly"]:
        check(pond.has_node(name),"missing "+name)
        if failures: return
        var actor: Node3D = pond.get_node(name)
        var at := point(actor)
        check(root.get_visible_rect().grow(-22).has_point(at),"in frame "+name)
        click(at)
        await frames(4)
        check(pond.Watching and pond.Focus==name and gaze.WatchingGarden,"observe "+name+" got "+pond.Focus)
        check(pond.WatchingFish==name.begins_with("Fish"),"fish observation state")
        check(pointer.CapturedId==0 and route.AtSpring,"release "+name)
        if name=="Frog":
            await frames(14)
            check(actor.position.y>1.0,"frog jumps")
            await follow_jump(actor,at)
            continue
        if name=="Dragonfly":
            await frames(50)
            check(actor.global_position.distance_to(head.global_position)<1.8,"visit")
            var gap := point(actor).distance_to(point(head))/root.get_visible_rect().size.y
            print("dragonfly gap=",gap)
            check(gap>.073,"clear face")
            await shot("visit")
        await frames(69)
    await dock(false)
    check(!pond.Watching and !gaze.WatchingGarden,"switch to can")
    click(point(pond.get_node("Fish0")))
    await frames(6)
    check(pond.Watching,"watch before leaving")
    await leave_return()
    check(!pond.Watching and !gaze.WatchingGarden,"clear gaze after leaving")
    check(pond.find_children("Fish*","Node3D",false,false).size()==3,"three fish")
    await dock(true)

func follow_jump(frog: Node3D, pad: Vector2) -> void:
    var left := pet.find_child("SoftFaceL",true,false) as MeshInstance3D
    var right := pet.find_child("SoftFaceR",true,false) as MeshInstance3D
    var nose := pet.find_child("Nose",true,false) as Node3D
    var left_up := left.find_blend_shape_by_name("LookUp")
    var right_up := right.find_blend_shape_by_name("LookUp")
    var down := left.find_blend_shape_by_name("LookDown")
    check(left.get_blend_shape_value(left_up)>.12,"eyes follow frog above face on screen")
    var high := 0
    var peak := 0.0
    var followed_pointer := false
    # Start 18 frames after the click. Both eyes should follow the arc, then relax.
    for i in 69:
        var up := minf(left.get_blend_shape_value(left_up),right.get_blend_shape_value(right_up))
        if i<24 and frog.position.y>1.0:
            peak = maxf(peak,up)
            if up>.65: high += 1
        if i==2: move(pad+Vector2(4,3))
        if i==10: await shot("jump")
        if i==18:
            var facing := (nose.global_position-head.global_position).normalized()
            check(facing.y>.1,"head lifts with the jump")
        if i==48:
            check(frog.position.y<.85 and up<peak-.12,"eyes lower after landing")
            await shot("landed")
            move(point(head)+Vector2.DOWN*90)
        if i>48 and left.get_blend_shape_value(down)>.15:
            followed_pointer = true
        await process_frame
    print("jump day=",pet.AgeDay," high=",high," peak=",peak)
    check(high>=14,"sustained upward gaze with both eyes, frames="+str(high))
    check(followed_pointer,"pointer after landing")
