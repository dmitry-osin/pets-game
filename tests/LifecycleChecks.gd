# Live input from a fresh egg or a 0.2 save. Never write game state from the driver.
extends "GrowthChecks.gd"

var saves: Node
var change: Node
var generation: int
var actions: Array[int] = []
var expected_events: Array = []
var choice_id: int

func settle() -> void:
    await frames(4)
    for i in 300:
        if !saves.Writing and !saves.Blocked: return
        await process_frame
        OS.delay_msec(4)
    check(false,"writer blocked")

func want(phase: int, limit := 800) -> bool:
    for i in limit:
        if is_instance_valid(nest_view) and nest_view.Phase==phase and !saves.Writing: break
        await process_frame
        if !is_instance_valid(nest_view): nest_view=current_scene.get_node_or_null("Nest")
    await settle()
    nest_view=current_scene.get_node("Nest")
    var state := read_save()
    var ok: bool = state.has("Life") and state.Life.Phase==phase and nest_view.Phase==phase
    check(ok,"expected phase "+str(phase)+" after "+str(actions))
    if ok: actions.append(phase)
    return ok

func exercise(previous: Dictionary) -> void:
    suite="03-10/"+mode
    if !FileAccess.file_exists(folder.path_join(".pets-v23")):
        check(false,"expected an isolated generation world")
        return
    saves=current_scene.get_node("Saves")
    nest_view=current_scene.get_node("Nest")
    await settle()
    var start := read_save()
    generation=int(start.Life.Story.Generation)
    var imported := mode=="migrate03"
    choice_id=1 if generation%2 else 2
    var total := 11 if mode=="repeat03" else 2 if mode=="loop03" else 1
    if generation==9:
        change=nest_view.get_node("Change")
        if !await want(12): return
        await frames(190)
        await reward()
        return
    if generation>total:
        check(generation==total+1 and start.Life.Phase==1 and start.Life.Egg.Steps==0,"next egg")
        check(previous.Life==start.Life,"last relaunch")
        if mode=="repeat03": await second_branch()
        return
    if generation>1:
        check(previous.Life.Story==start.Life.Story and previous.Life.Preferences==start.Life.Preferences and
            previous.Life.Rewards==start.Life.Rewards,"egg and ledger on next launch")
    if imported:
        check(previous.Version==22 and start.Pet.Day==7 and previous.Catalog==start.Catalog,"from accepted game")
    else:
        if !await hatch(): return
    # The next birth replaces the whole world, not just the pet.
    world=current_scene.get_node("World")
    camera=world.get_node("Camera")
    route=world.get_node("Travel")
    atlas=world.get_node("WorldMap")
    head=world.get_node("Target").find_child("Head",true,false)
    bind_bed()
    night=room.get_node("Night")
    if !imported:
        await play()
        if failures: return
    if route.Current!=0: await map_to(0)
    for day in range(7 if imported else 1,11):
        print("generation ",generation," day ",day)
        check(pet.AgeDay==day,"correct age")
        await walk()
        if failures: return
        await show_tray()
        if day!=1:
            await bite()
            if imported and day==7: expected_events.append([18,day])
        await sip()
        if day==(7 if imported else 1): expected_events.append([20,day])
        var fed := await state_after(true,true,true)
        if failures or fed.is_empty(): return
        check(fed.Pet.Day==day and fed.Life.Readiness.Day==(10 if day==10 else 0),"care and readiness")
        if day==10: break
        await pull()
        await until_time(8)
        if day==(7 if imported else 1): expected_events.append([23,day])
        if day+1 in [3,6,9]: expected_events.append([{3:3,6:4,9:5}[day+1],day+1])
        await frames(40)
        await settle()
        if failures: return
    click(camera.unproject_position(Vector3(2,0,1.3)))
    await frames(70)
    await map_to(6)
    await frames(100)
    change=nest_view.get_node("Change")
    await transform_pet(imported)
    if failures: return
    await reward()
    print("generation ",generation," path ",actions)

func second_branch() -> void:
    var memories := nest_view.get_node("Memories")
    var tree := world.get_node("Layout/Grove/Scenery/WonderTree")
    for id in [1,3,6,7,22]:
        click(memories.Point(id))
        await settle()
        await frames(18)
        if id==6: check(memories.Branch==1 and tree.Memories==8,"eight earlier friends")
        if id in [3,7]: check(memories.Branch==2 and tree.Memories==3,"last three friends")
    check(read_save().Life.Visitors.Focus==11,"third flower belongs to friend eleven")
    await shot("eleven")

func hatch() -> bool:
    if generation==1 and mode!="likes03":
        if !await want(0): return false
        click(nest_view.Point(7))
        await frames(5)
        click(nest_view.Point(9))
    if !await want(1): return false
    await frames(95)
    for i in 3:
        var p: Vector2 = nest_view.EggPoint
        button(p,true)
        move(p+Vector2(45,0),true)
        move(p-Vector2(45,0),true)
        button(p,false)
        await settle()
        check(nest_view.Steps==i+1,"distinct stroke")
    if !await want(2) or !await want(3): return false
    await frames(25)
    expected_events.append([1,1])
    click(nest_view.Point(choice_id))
    await frames(12)
    click(nest_view.Point(4))
    if !await want(4): return false
    expected_events.append([2,1])
    await frames(120)
    return true

func play() -> void:
    var at := point(head)
    button(at,true)
    move(at+Vector2(28,0),true)
    await frames(6)
    button(at+Vector2(28,0),false)
    await frames(36)
    expected_events.append([21,1])
    press("Previous")
    await travel(5)
    await frames(100)
    var ball := world.get_node("Meadow/Ball/RedBall") as Node3D
    at=point(ball)
    var resolved := []
    ball.get_parent().Resolved.connect(func(action, _point, _velocity): resolved.append(action),CONNECT_ONE_SHOT)
    button(at,true)
    OS.delay_msec(535)
    await frames(12)
    button(at,false)
    print("ball action=",resolved," at=",at," size=",root.size)
    check(resolved==[2],"stationary hold releases a pop")
    await frames(22)
    check(ball.global_position.y>1.15,"child pops ball")
    var partner := world.get_node("Target/BallPlay")
    for i in 300:
        if partner.Activity=="Celebrate": break
        await process_frame
    check(partner.Activity=="Celebrate","response to joint play, got "+str(partner.Activity))
    await frames(110)
    await settle()
    var preference = read_save().Life.Preferences
    check(preference.ToyDiscovered==(preference.Toy==0),"original ball matches preference")
    expected_events.append([32,1])
    click(point(apple_at(world.get_node("Meadow"))))
    await map_to(6)
    click(point(head))
    await frames(98)
    click(point(head))
    await frames(85)
    await settle()
    check(read_save().Ate,"picnic in the grove")
    if mode=="likes03":
        var likes = read_save().Life.Preferences
        check(likes.FoodDiscovered and likes.ToyDiscovered and likes.ActivityDiscovered,"all three discoveries")
    expected_events.append([18,1])

func tap(id: int) -> void:
    click(change.Point(id))
    await settle()

func transform_pet(imported: bool) -> void:
    await settle()
    await tap(3)
    check(change.Selected==3,"star preview")
    if imported:
        if !await want(3): return
        click(nest_view.Point(1))
        await frames(15)
        click(nest_view.Point(4))
        if !await want(4): return
        await frames(25)
        await settle()
        expected_events.append([2,10])
    await tap(choice_id)
    check(change.Selected==choice_id,"replaced preview")
    await tap(4)
    for n in range(6,13):
        if !await want(n): return
        if n in [6,7,10,12]: expected_events.append([{6:52,7:53,10:54,12:55}[n],10])
        if n in [8,10]:
            await frames(190)
            check(nest_view.Phase==n,"still waiting for a touch")
            await tap(8)
    for i in 60:
        move(Vector2(640,350)+Vector2.RIGHT.rotated(i*.1)*225)
        await process_frame
    check(change.TrailLength>0,"manual flight")
    await frames(150)

func reward() -> void:
    await tap(9)
    if !await want(13): return
    check(read_save().Life.Rewards.Offer.Boxes.Direct==(generation>9),"switch after ninth grant")
    await tap(21 if generation==1 else 20)
    if !await want(14): return
    expected_events.append([56,15 if generation==9 else 10])
    var grant = read_save().Life.Rewards.Grants[-1]
    if generation>=9: check(grant.Item==(9 if generation==9 else 7),"last new gift then two lanterns")
    await frames(70)
    if generation==1:
        await tap(24)
        await tap(26)
    else: await tap(23)
    if !await want(15): return
    await frames(160)
    await tap(25)
    if !await want(16): return
    await frames(120)
    if generation==1:
        await tap(24)
        await tap(70)
        await tap(26)
    else: await tap(23)
    if !await want(17): return
    expected_events.append([57,15 if generation==9 else 10])
    await frames(140)
    await tap(26)
    if !await want(18): return
    await tap(5)
    if !await want(19): return
    await frames(40)
    nest_view=current_scene.get_node("Nest") as Node
    if !await want(1): return
    var state := read_save()
    check(state.Life.Story.Generation==generation+1 and state.Life.Rewards.Grants.size()==generation,"one handoff")
    if generation==1:
        var wear=state.Life.Rewards.Wear
        check(wear.Quilt or wear.Rug or wear.Lamp,"home gift equipped before the next birth")
    var log_file := FileAccess.open(folder.path_join("route-"+str(generation)+".json"),FileAccess.WRITE)
    log_file.store_string(JSON.stringify({"phases":actions,"expected_events":expected_events,"branch":choice_id}))
    log_file.close()
