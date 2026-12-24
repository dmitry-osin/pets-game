# Isolated --fixed-fps 60 worlds. First stop: pots23-, orchard23-, spring23-.
extends "PantryChecks.gd"

var bank: Node3D
var can: Node3D

func exercise(previous: Dictionary) -> void:
    suite = "02-23/Spring"
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(15)
    if folder.contains("bank50-"):
        await page_bank(previous)
        return
    if folder.contains("edge23-"):
        await map_to(3)
        var arrow: Vector2 = current_scene.get_node("WorldHud/Next").get_global_rect().get_center()
        button(handle(),true)
        move(arrow,true)
        var start := Time.get_ticks_msec()
        while !route.InTransit and Time.get_ticks_msec()-start < 1250:
            OS.delay_msec(8)
            await process_frame
        check(route.InTransit and Time.get_ticks_msec()-start >= 790, "hold to transfer")
        button(arrow,false)
        await travel(3)
        check(route.AtSpring and can.Selected and can.visible and can.Portions==4,"hold reaches spring")
        press("Next")
        await travel(4)
        check(can.Selected and can.visible and can.Portions==4, "release during travel")
        return
    if folder.contains("pass23-"):
        for i in 4: check(route.Page(-1)>0,"queue one page")
        for i in 550:
            await process_frame
            check(!can.visible and !route.AtSpring,"pass through")
            if !route.InTransit: break
        check(!route.InTransit and route.Current==2 and can.Portions==0, "pass without issuance")
        return
    if folder.contains("invite23-"):
        await invitation()
        return
    if !previous.is_empty():
        await refill(previous)
        return
    check(!can.visible, "no can before first visit")
    var side := 4 if folder.contains("orchard23-") else 3
    if folder.contains("spring23-"):
        press("Map")
        await frames(25)
        await shot("map")
        click(atlas.SpringPoint())
        await travel(3)
    else:
        await map_to(side)
        await shot("side")
        check(can.is_visible_in_tree() and can.Portions == 4 and !route.AtSpring, "first full can on side")
        click(camera.unproject_position(bank.to_global(Vector3(0,1.15,0))))
        await travel(side)
    await shot("bank")
    check(route.AtSpring and can.is_visible_in_tree() and can.Portions == 4, "shared spring")
    if !route.AtSpring: return
    check(world.find_children("Can","Node3D",true,false).size()==1,"only one can")
    if folder.contains("paths23-"):
        for direction in [1,-1]:
            click(camera.unproject_position(bank.to_global(Vector3(3.82*direction,0,3.8))))
            side = 4 if direction==1 else 3
            await travel(side)
            check(!route.AtSpring and can.visible, "path to "+str(side))
            click(camera.unproject_position(bank.to_global(Vector3(0,1.15,0))))
            await travel(side)
            check(route.AtSpring, "return to water")
        return
    await dock(side==4)
    click(point(bank.get_node("Bank/TapLeaf")))
    await frames(6)
    check(!bank.Running and can.Portions==4, "no fifth portion")
    press("Previous" if side==4 else "Next")
    await travel(3 if side==4 else 4)
    check(!route.AtSpring and can.visible and !can.Docked and can.Portions==4,"exit opposite side")
    click(handle())
    await map_to(0)
    check(!can.visible,"leave with can")
    await map_to(4)
    check(at_bank() and world.find_children("Can","Node3D",true,false).size()==1,"single parked can on return")
    click(handle())
    await travel(4)
    check(route.AtSpring and can.visible and can.Portions==4,"parked at spring")

func handle() -> Vector2:
    return camera.unproject_position(can.global_position+Vector3.UP*.36)

func page_bank(previous: Dictionary) -> void:
    var ring := bank.get_node("DockGuide") as MeshInstance3D
    var leaf := bank.get_node("Bank/TapLeaf") as MeshInstance3D
    if !previous.is_empty():
        check(route.AtSpring and can.Docked and can.Portions==0 and !bank.Running,"resume at dock")
        check(leaf.material_overlay!=null,"tap guide survives restart")
        click(point(leaf))
        await frames(10)
        check(bank.Running and leaf.material_overlay==null,"guide ends during flow")
        await frames(245)
        check(can.Portions==4 and !bank.Running,"refill after restart")
        press("Previous")
        await travel(3)
        check(!route.AtSpring and can.Portions==4,"return to pots with full can")
        return
    await map_to(3)
    press("Next")
    await frames(12)
    check(route.InTransit,"approach before reversal")
    press("Previous")
    await travel(3)
    check(!route.AtSpring and can.Portions==4,"reverse before reaching bank")
    for side in [3,4]:
        var direction := 1 if side==3 else -1
        for step in [direction,direction,-direction]:
            check(route.Page(step)>0,"retarget queued crossing")
        await travel(side)
        check(route.AtSpring and route.Current==side,"queued reversal keeps approach side "+str(side))
        if failures: return
        check(route.Page(direction)>0 and route.Page(-direction)>0,"undo departure")
        await travel(side)
        check(route.AtSpring and route.Current==side,"undo keeps original bank")
        check(route.Page(direction)>0,"continue after reversal")
        await travel(7-side)
    for level in [4,2,0]:
        for side in [3,4]:
            var arrow := "Next" if side==3 else "Previous"
            press(arrow)
            await travel(side)
            check(route.AtSpring and can.Portions==level,"spring stop "+str([side,level]))
            if failures: return
            check(ring.visible and (ring.transparency==0)==(level<4) and leaf.material_overlay==null,"dock guide "+str(level))
            await shot("bank-"+str(side)+"-"+str(level))
            if level==0 and side==4:
                await dock(false)
                await frames(30)
                check(!ring.visible and leaf.material_overlay!=null and !bank.Running,"tap guide after docking")
                await shot("dock")
                return
            press(arrow)
            await travel(7-side)
            check(!route.AtSpring and can.Portions==level,"leave bank "+str([side,level]))
        for i in 2: check(can.Spend(),"use water")
        await frames(5)

func at_bank() -> bool:
    # Parked becomes true before the last pour has physically returned to the shore.
    var offset: Vector3 = can.global_position-bank.global_position
    return can.Parked and can.is_visible_in_tree() and is_equal_approx(offset.z,3.18) \
        and absf(offset.x)>=2.599 and absf(offset.x)<=3.321 \
        and root.get_visible_rect().has_point(handle())

func dock(drag: bool) -> void:
    var seat := point(bank.get_node("Bank/Dock"))
    if drag:
        button(handle(),true)
        move(seat,true)
        await frames(5)
        button(seat,false)
    else:
        click(handle())
        check(can.Selected,"can selection")
        click(seat)
    await frames(5)
    check(can.Docked,"install")

func refill(previous: Dictionary) -> void:
    check(route.AtSpring and !bank.Running and can.Portions==previous.Can.Portions,"resume")
    var tap := point(bank.get_node("Bank/TapLeaf"))
    if folder.contains("select23-"):
        check(can.Selected, "restore selection")
        return
    if previous.Can.Docked:
        check(can.Docked, "restore dock")
        check(can.Portions==(2 if folder.contains("manual23-") else 1), "only committed water")
        return
    if folder.contains("open23-"):
        click(tap)
        await frames(70)
        check(bank.Running and can.Portions==2,"open without can")
        await dock(false)
        await frames(61)
        check(can.Portions==3, "fill after open")
        return
    await dock(true)
    click(tap)
    await frames(33)
    if folder.contains("cancel23-"):
        button(handle(),true)
        move(Vector2(650,620),true)
        await frames(6)
        key(KEY_ESCAPE)
        await frames(6)
        check(can.Docked and !bank.Running and can.Portions==2, "cancel drag restores dock")
        return
    if folder.contains("top23-"):
        await shot("stream")
        await frames(37)
        check(can.Portions==3, "one more")
        press("Previous")
        await travel(3)
        check(!route.AtSpring and !bank.Running and can.Portions==3 and can.visible,"partial can follows")
        return
    if folder.contains("full23-"):
        var water := can.get_node("Model/Water") as Node3D
        check(water.visible and water.scale.x > .53 and water.scale.x < .64, "visible water between drops")
        key(KEY_SPACE)
        await frames(92)
        check(paused and can.Portions==0 and bank.Running,"pause holds time")
        key(KEY_SPACE)
        await frames(22)
        var chime := world.get_node("MeadowAudio/spark") as AudioStreamPlayer3D
        for i in range(1,5):
            check(can.Portions==i-1, "before step "+str(i))
            var pitch := chime.pitch_scale
            await frames(9)
            # MeadowAudio alternates high and low takes on each actual playback.
            check(chime.pitch_scale != pitch, "portion sound "+str(i))
            check(can.Portions==i and bank.Running==(i<4),"after step "+str(i))
            check(can.get_node("Model/Drop"+str(i-1)).transparency < .1, "drop "+str(i))
            if i<4: await frames(51)
        return
    await frames(39)
    check(can.Portions==1 and bank.Running,"one completed portion")
    if folder.contains("manual23-"):
        click(tap)
        check(can.Portions==2,"second committed immediately")

func key(code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event,true)

func invitation() -> void:
    var hint := world.get_node("Wish/View")
    await frames(156)
    check(hint.Inviting and hint.get_node("Cloud").visible, "one invitation")
    if !hint.Inviting: return
    await shot("hint")
    click(hint.get_node("Cloud").get_global_rect().get_center())
    await travel(4)
    check(route.AtSpring and route.CanReturn and can.visible and can.Portions==0, "hint goes to empty can")
    await dock(false)
    click(point(bank.get_node("Bank/TapLeaf")))
    await frames(72)
    press("Next")
    await travel(4)
    check(can.Portions==1 and can.visible, "carry one")
    check(can.Spend(), "last use")
    await frames(165)
    check(at_bank() and !hint.Inviting, "return without second invitation")
