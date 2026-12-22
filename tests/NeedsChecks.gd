# --fixed-fps 60. Separate roots for queue31-, room31-, cup31- (two launches), care31- and busy31-.
extends "SpringChecks.gd"

var hints: Node
var cloud: TextureButton
var meadow: Node

func read_save() -> Dictionary:
    # Let the pending rename finish before opening world.json on Windows.
    if current_scene != null and current_scene.get_node("Saves").get("Writing"): return {}
    return super.read_save()

func step(dt: float) -> void:
    current_scene._process(dt)
    await frames(3)

func expect(kind: String) -> void:
    check(hints.Prompt==kind and cloud.visible==(kind!=""), "expected ["+kind+"] got ["+hints.Prompt+"]")

func exercise(previous: Dictionary) -> void:
    suite = "02-31/Needs"
    hints = world.get_node("Wish/View")
    cloud = hints.get_node("Cloud")
    meadow = world.get_node("Meadow")
    current_scene.set_process(false)
    # A live pointer near Leaf keeps his attention. Establish an idle frame explicitly.
    move(Vector2(160,700))
    await frames(3)
    if !previous.is_empty():
        if folder.contains("cup31-"):
            check(route.Current==0 and previous.Cup.Portions==0 and previous.Drank,"empty from bedroom")
            expect("")
            await step(30)
            expect("Tap")
            return
        if folder.contains("room31-"):
            check(route.Current==0 and previous.Prompts.Showing==0, "bedroom request saved")
            expect("Water")
            await step(1.3)
            expect("")
            return
        check(previous.Prompts.Water.Count==1 and previous.Prompts.Food.Count==1, "both reminder counters")
        var remaining: float = previous.Prompts.Water.At - previous.ActiveSeconds - 110.0/60
        check(absf(remaining-28.26667)<.05,"remaining interval "+str(remaining))
        await step(remaining-.15)
        expect("")
        await step(.3)
        expect("Water")
        return
    expect("Home")
    await step(6)
    expect("")
    if folder.contains("room31-"):
        await map_to(0)
        await step(60)
        expect("Water")
        await step(2)
        key(KEY_SPACE)
        for i in 200:
            await process_frame
            OS.delay_msec(8)
            var data := read_save()
            if data.has("Prompts") and data.Prompts.Showing==0 and data.Prompts.Until-data.ActiveSeconds<3.1:
                return
        check(false,"bedroom request on disk")
    elif folder.contains("busy31-"):
        await busy()
    elif folder.contains("care31-"):
        await care()
    elif folder.contains("cup31-"):
        await summon()
    else:
        await reminders()

func reminders() -> void:
    await step(53)
    expect("Water")
    await frames(19)
    await shot("drink")
    await step(4.99)
    expect("Water")
    await step(.01)
    expect("")
    await step(55)
    expect("Food")
    await frames(18)
    await shot("food")
    await step(5)
    expect("")
    await step(29.9)
    expect("")
    key(KEY_SPACE)
    for i in 200:
        OS.delay_msec(8)
        await process_frame
        var state := read_save()
        if state.has("Prompts") and state.ActiveSeconds>150:
            check(paused and !state.Ate and !state.Drank,"unanswered")
            check(absf(state.Prompts.QuietUntil-state.ActiveSeconds-.1)<.01, "quiet remaining")
            return
    check(false,"no pause snapshot")

func busy() -> void:
    var ball := world.get_node("Meadow/Ball/RedBall")
    click(point(ball))
    await frames(7)
    await step(100)
    expect("")
    var at := point(head)
    button(at,true)
    move(at+Vector2.RIGHT*20,true)
    await frames(12)
    await step(200)
    expect("")
    button(at,false)
    await frames(16)
    await step(2)
    expect("Water")
    var fruit := point(apple_at(meadow))
    button(fruit,true)
    expect("")
    await step(90)
    expect("")
    button(fruit,false)
    await frames(9)
    expect("")

func care() -> void:
    await step(115)
    expect("Water")
    click(point(apple_at(meadow)))
    expect("")
    click(point(head))
    await frames(78)
    click(mug(meadow))
    click(point(head))
    await frames(94)
    var cup := meadow.get_node("Cup")
    check(cup.Level==.75,"one sip")
    click(point(head))
    await frames(75)
    for i in 200:
        var state := read_save()
        if state.get("Ate",false) and state.Drank:
            check(state.Prompts.Thirst==0 and state.Prompts.Hunger==0, "atomic timer reset")
            break
        OS.delay_msec(8)
        await process_frame
        if i==199: check(false,"missing day flags")
    await step(299.99)
    expect("")
    await step(.01)
    expect("Water")
    await step(5)
    await step(115)
    expect("Food")
    await step(5)
    await step(35)
    expect("Water")
    await step(5)
    await step(30)
    expect("Sleep")
    await frames(18)
    await shot("sleep")
    var at := point(head)
    button(at,true)
    move(at+Vector2.RIGHT*21,true)
    await frames(9)
    await step(3)
    check(world.Fatigue<600 and !cloud.visible,"recovery")
    button(at,false)

func summon() -> void:
    await map_to(0)
    await step(60)
    expect("Water")
    click(cloud.get_global_rect().get_center())
    await frames(20)
    var cup := world.get_node("Layout/Bedroom/Cup")
    check(cup.visible and !meadow.get_node("Cup").visible and cup.Level==1,"one mug without drinking")
    await shot("summon")
    click(mug(world.get_node("Layout/Bedroom")))
    click(point(head))
    await frames(92)
    check(cup.Level==.75,"manual drink after summon")
    await frames(250)
    check(cup.Level==0,"last sip")
    await step(1)
    expect("")
    key(KEY_SPACE)
    for i in 200:
        OS.delay_msec(8)
        await process_frame
        var saved := read_save()
        if saved.has("Cup") and saved.Cup.Portions==0 and saved.Prompts.QuietUntil>saved.ActiveSeconds:
            return
    check(false,"empty cup before the tap invitation")
