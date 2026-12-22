# --fixed-fps 60. Use a fresh marked invite42- world or isolated hungry42-/pear42- fixtures.
extends "NeedsChecks.gd"

# Copy the completed invite42- world/world.json to seed.json in a new marked root.
func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size()==1 and args[0].begins_with("--pets-test-root="):
        var dir := args[0].trim_prefix("--pets-test-root=")
        var mode := dir.replace("\\","/").get_file().trim_prefix("Pets-test-").get_slice("-",0)
        if mode in ["hungry42","pear42","paint42","buds42","night42","pour42","partial42","quiet42","tap42","pond42","garden42","orchard42","loose42"] and FileAccess.file_exists(dir.path_join(".pets-test")):
            fixture(dir,mode)
    await super.run()

func fixture(dir: String,mode: String) -> void:
    var target := dir.path_join("world/world.json")
    if FileAccess.file_exists(target): return
    var data = JSON.parse_string(FileAccess.get_file_as_string(dir.path_join("seed.json")))
    var place := 2 if mode=="paint42" else 0 if mode=="night42" else 5
    if mode=="tap42": place=1
    if mode in ["pond42","garden42"]: place=3
    if mode=="orchard42": place=4
    data.Route = {"Origin":{"Place":place,"Spring":false},"Target":{"Place":place,"Spring":false},"Visits":63,"ReturnPath":[],"InTransit":false}
    if mode=="pond42":
        data.Route.Visits = 127
        data.Route.Origin.Spring = true
        data.Route.Target.Spring = true
    data.Invitations = {"Last":null,"Previous":null,"Refusals":0,"After":0}
    data.ActiveSeconds = 600 if mode=="night42" else 120
    data.Fatigue = 0
    data.Drank = true
    data.Prompts.Thirst = 0
    data.Prompts.Water = {"Count":0,"At":0}
    data.Prompts.Food = {"Count":0,"At":0}
    data.Prompts.QuietUntil = 0
    data.Prompts.Hunger = 0 if mode in ["night42","paint42","quiet42","tap42","pond42","garden42","orchard42"] else 120
    data.Basket.Counts.fill("0")
    data.Can.Site = 3
    data.Can.Portions = 1 if mode=="partial42" else 0
    data.Can.Introduced = true
    data.Orchard.Apples.fill(60)
    data.Orchard.Pears.fill(90)
    data.Garden.First.Slots.fill(4)
    if mode=="loose42":
        data.Basket.Outside = [{"Id":"12345678-4444-4444-9999-112233445566","Kind":13,"Place":1,
            "Use":0,"Remaining":3,"Peeled":false,"Position":{"X":1,"Z":1}}]
    if mode in ["pear42","orchard42"]: data.Orchard.Pears[3] = 0
    elif mode=="partial42": data.Orchard.Apples.fill(60)
    elif mode=="buds42": data.Garden.First.Slots[0] = 3
    else: data.Garden.First.Slots[0] = 2
    DirAccess.make_dir_recursive_absolute(dir.path_join("world"))
    var out := FileAccess.open(target,FileAccess.WRITE)
    var ints := RegEx.create_from_string("(\\d+)\\.0(?=[,}\\]])")
    out.store_string(ints.sub(JSON.stringify(data,"",true,true),"$1",true))
    out.close()

func exercise(previous: Dictionary) -> void:
    suite = "02-42/Invitations"
    hints = world.get_node("Wish/View")
    cloud = hints.get_node("Cloud")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    current_scene.set_process(false)
    if folder.contains("quiet42-"):
        expect("")
        await step(18)
        expect("")
        for i in 12:
            move(Vector2(160+i*7,700))
            await step(4)
            expect("")
        return
    move(Vector2(160,700))
    await frames(3)
    for test in [["tap42-","Splash"],["pond42-","Pond"],["garden42-","Garden"],["orchard42-","Harvest"]]:
        if !folder.contains(test[0]): continue
        await step(51)
        expect(test[1])
        click(cloud.get_global_rect().get_center())
        await frames(12)
        check(hints.Guidance==test[1],"local activity "+test[1])
        if test[1]=="Splash":
            click(hints.HelpPoint)
            await frames(10)
            check(kitchen.get_node("Sink").Running,"tap works")
            click(point(kitchen.get_node("Furniture/Daisy/TapLeaf/Press")))
            await frames(7)
            await step(51)
            expect("")
        return
    if folder.contains("night42-") or folder.contains("paint42-"):
        var evening := folder.contains("night42-")
        await step(51)
        expect("Fireflies" if evening else "Draw")
        await frames(26)
        await shot("light" if evening else "paint")
        click(cloud.get_global_rect().get_center())
        await travel(5 if evening else 2)
        check(hints.Guidance==("Fireflies" if evening else "Draw"),"next activity")
        await shot("lights" if evening else "canvas")
        return
    if !previous.is_empty():
        await food_route()
        return
    await step(7)
    await step(18)
    expect("")
    check(hints.get("Interest")=="Ball","ball interest before invitation")
    await step(25)
    expect("Ball")
    await frames(21)
    await shot("ball")
    await step(6)
    expect("")
    await step(5)
    expect("")
    await map_to(2)
    await step(32)
    expect("Water")
    await step(5)
    await step(34)
    expect("Food")
    click(cloud.get_global_rect().get_center())
    await travel(1)
    check(route.CanReturn and hints.Guidance=="Basket","basket from studio")
    await shot("basket")
    press("Return")
    await travel(2)
    check(!route.CanReturn and hints.Guidance=="","leave without eating")

func food_route() -> void:
    await step(2)
    expect("Food")
    if !cloud.visible: return
    await frames(14)
    await shot("hungry")
    click(cloud.get_global_rect().get_center())
    if folder.contains("loose42-"):
        await travel(1)
        check(hints.Guidance=="Loose" and route.CanReturn,"loose pear")
        return
    if folder.contains("pear42-"):
        await travel(4)
        check(hints.Guidance=="PickTree" and route.CanReturn,"ripe pear")
        await shot("pear")
        await map_to(0)
        check(hints.Guidance=="" and !route.CanReturn,"manual detour clears help")
        return
    if folder.contains("partial42-"):
        await travel(4)
        check(hints.Guidance=="Spring","two portions needed")
        click(hints.HelpPoint)
        await travel(4)
        check(route.AtSpring and hints.Guidance=="Dock" and can.Portions==1,"one portion still needs a refill")
        return
    await travel(3)
    if folder.contains("buds42-"):
        check(hints.Guidance=="PickPot" and route.CanReturn,"berry")
        await shot("berry")
        return
    check(hints.Guidance=="Spring" and route.CanReturn and can.Portions==0,"spring next")
    await shot("spring")
    click(hints.HelpPoint)
    await travel(3)
    check(route.AtSpring and hints.Guidance=="Dock" and !bank.Running and can.Portions==0,"empty can at spring")
    await shot("dock")
    if folder.contains("pour42-"):
        current_scene.set_process(true)
        await dock(false)
        check(hints.Guidance=="Fill" and !bank.Running,"leaf next")
        click(hints.HelpPoint)
        await frames(249)
        check(can.Portions==4 and hints.Guidance=="Exit","filled by hand")
        click(hints.HelpPoint)
        await travel(3)
        check(hints.Guidance=="Can" and route.CanReturn,"suggest can after return")
        click(hints.HelpPoint)
        await frames(9)
        check(hints.Guidance=="WaterPot" and can.Selected,"point only at pot")
        click(hints.HelpPoint)
        await frames(155)
        check(hints.Guidance=="Deselect" and can.Portions==3,"put can down before picking")
        click(hints.HelpPoint)
        await frames(10)
        check(hints.Guidance=="PickPot" and !can.Selected and can.Portions==3,"ripe after real watering")
        var berry := world.get_node("Layout/Pots/Scenery/Pot1/Slot0")
        check(berry.visible,"still on the plant")
        click(hints.HelpPoint)
        await frames(12)
        check(!berry.visible and hints.Guidance=="" and can.Portions==3,"pick the highlighted berry without watering again")
        return
    press("Return")
    await travel(3)
    check(!route.AtSpring and route.CanReturn and hints.Guidance=="","back one step")
    press("Return")
    await travel(5)
    check(!route.CanReturn and can.Portions==0 and !bank.Running,"back without watering")
