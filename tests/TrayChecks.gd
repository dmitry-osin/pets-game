# Isolated --fixed-fps 60. Run tray33- twice and ordinary33- once.
# Copy seed33-'s world/world.json to seed.json in a fresh test root for each fixture.
extends "BedChecks.gd"

var table: Node3D
var bedside: Node3D
var room: Node
var bowl: Node3D
var floor_point: Vector2
var mode: String

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size()==1 and args[0].begins_with("--pets-test-root="):
        var dir := args[0].trim_prefix("--pets-test-root=")
        mode = dir.replace("\\","/").get_file().trim_prefix("Pets-test-").get_slice("-",0)
        if mode in ["selected33","mature33","move33","exit33","loose33","tree33","pot33","last33","magic33"] and FileAccess.file_exists(dir.path_join(".pets-test")):
            fixture(dir)
    await super.run()

func fixture(dir: String) -> void:
    var target := dir.path_join("world/world.json")
    if FileAccess.file_exists(target): return
    var data = JSON.parse_string(FileAccess.get_file_as_string(dir.path_join("seed.json")))
    data.Cup.Portions = 0
    data.Basket.Counts[12] = "0"
    if mode=="exit33": data.Basket.Counts[12] = "1"
    if mode in ["loose33","move33","selected33"]:
        data.Basket.Outside = [{"Id":"12345678-4444-4444-9999-112233445566","Kind":13,"Place":0 if mode=="selected33" else 5,
            "Use":0,"Remaining":3,"Peeled":false,"Position":{"X":1,"Z":1}}]
    if mode=="selected33":
        data.Bed.Tray = {"Open":true,"Water":3,"Apple":0}
        data.Choice = 5
    if mode=="last33": data.Basket.Counts[1] = "1"
    if mode in ["pot33","magic33","mature33"]:
        data.Orchard.Apples.fill(60)
        data.Orchard.Pears.fill(90)
    if mode in ["magic33","mature33"]: data.Garden.First.Slots.fill(4)
    DirAccess.make_dir_recursive_absolute(dir.path_join("world"))
    var out := FileAccess.open(target,FileAccess.WRITE)
    # JSON.parse_string converts every number to float. Keep integral tokens for the C# codec.
    var ints := RegEx.create_from_string("(\\d+)\\.0(?=[,}\\]])")
    out.store_string(ints.sub(JSON.stringify(data,"",true,true),"$1",true))
    out.close()

func state_after(open: bool, ate: bool, drank: bool) -> Dictionary:
    for i in 200:
        await process_frame
        OS.delay_msec(6)
        var data := read_save()
        if data.has("Bed") and data.Bed.Tray.Open == open and data.Ate==ate and data.Drank==drank:
            return data
    check(false,"saved tray and daily flags")
    return {}

func show_tray() -> void:
    expect("Water")
    await shot("hint")
    click(cloud.get_global_rect().get_center())
    await frames(24)
    check(table.visible and bedside.visible and bedside.Level==1 and !cloud.visible,"both on one request")
    await shot("open")

func sip() -> void:
    click(point(bedside.get_node("Mug")))
    click(point(head))
    await frames(74)
    check(bedside.Level==.75,"one sip")
    await shot("drink")
    click(point(head))
    await frames(50)

func treat() -> Node3D:
    for item in bowl.get_children():
        if item is Node3D and item.visible and item.get("Remaining")!=null: return item
    return null

func bite() -> void:
    var fruit := treat()
    check(fruit!=null,"fruit presented")
    if !fruit: return
    click(point(fruit))
    await frames(6)
    click(point(head))
    await frames(45)
    await shot("bite")
    await frames(29)
    click(point(head))
    await frames(48)

func exercise(previous: Dictionary) -> void:
    suite = "02-33/"+mode
    bind_bed()
    await tray_case(previous)

func bind_bed() -> void:
    room = world.get_node("Layout/Bedroom")
    table = room.get_node("Tray")
    bed = room.get_node("Scenery/Bed")
    lamp = room.get_node("Scenery/Lantern")
    quilt = bed.get_node("Model/Quilt")
    pillow = bed.get_node("Model/Pillow")
    bedside = room.get_node("BedCup")
    bowl = room.get_node("Basket")
    pet = world.get_node("Target")
    hints = world.get_node("Wish/View")
    cloud = hints.get_node("Cloud")

func tray_case(previous: Dictionary) -> void:
    current_scene.set_process(false)
    move(Vector2(160,700))
    await frames(5)
    if previous.is_empty():
        if mode=="ordinary33": click(mug(world.get_node("Meadow")))
        await map_to(0)
        if mode=="ordinary33":
            key(KEY_ESCAPE)
            await frames(30)
        await walk()
        if mode=="seed33":
            key(KEY_SPACE)
            var initial := await state_after(false,false,false)
            check(initial.get("Bed",{}).get("InBed",false),"seed in bed")
            return
    floor_point = camera.unproject_position(Vector3(2,0,1.4))
    if mode=="tray33" and !previous.is_empty():
        check(previous.Bed.Tray.Open and previous.Ate and previous.Drank,"restored daily flags")
        check(table.visible and bedside.Level==.75 and !cloud.visible,"restored open tray")
        click(edge())
        click(point(head))
        await frames(45)
        check(!table.visible and !bedside.visible and quilt.get_blend_shape_value(0)>.98,"cover hides tray")
        var saved_bed := await state_after(false,true,true)
        check(saved_bed.get("Bed",{}).get("Covered",false),"covered save")
        return
    if mode=="selected33":
        check(table.visible and bowl.Chosen.visible and bowl.Chosen==treat(),"one visible selected pear after restore")
        click(point(head))
        await frames(74)
        click(floor_point)
        await frames(22)
        var saved_pear := await state_after(false,true,false)
        if !saved_pear.is_empty():
            check(saved_pear.Basket.Outside.size()==1 and saved_pear.Basket.Outside[0].Remaining==2,"selected pear stays unique")
        return
    await show_tray()
    var shown := await state_after(true,false,false)
    if shown.is_empty(): return
    if mode=="ordinary33":
        var regular := room.get_node("Cup")
        check(regular.visible and shown.Cup.Position!=null,"ordinary mug in bedroom")
        for item in [bedside.get_node("Mug"),treat()]:
            var mouth := point(pet.find_child("Mouth",true,false))
            button(point(item),true)
            move(mouth,true)
            await frames(74)
            button(mouth,false)
            await frames(56)
        check(bedside.Level==.75 and regular.Level==1,"independent mugs after drag")
        click(floor_point)
        await frames(30)
        var left := await state_after(false,true,true)
        if !left.is_empty():
            check(left.Cup==shown.Cup and left.Basket.Outside.size()==1 and left.Basket.Outside[0].Remaining==3,"drag preserves ordinary water and apple")
        return
    if mode=="tray33":
        check(shown.Basket.Counts[12]=="3" and shown.Basket.Outside.is_empty(),"preview costs nothing")
        check(bowl.get_node("Willow").visible,"shared basket")
        await sip()
        await bite()
        key(KEY_SPACE)
        var after := await state_after(true,true,true)
        if after.is_empty(): return
        check(after.Cup==shown.Cup and after.Bed.Tray.Water==3,"normal water unchanged")
        check(after.Basket.Counts[12]=="2" and after.Basket.Outside.size()==1 and after.Basket.Outside[0].Remaining==3,"one apple one bite")
        return
    check(shown.Cup.Portions==0 and shown.Basket==previous.Basket,"empty cup and unchanged stock")
    if mode=="move33":
        click(point(treat()))
        await map_to(1)
        var transferred := await saved(1,false,5)
        if !transferred.is_empty():
            check(transferred.Basket.Outside[0].Place==1 and transferred.Basket.Outside[0].Remaining==3,"carry real preview")
        return
    if mode=="exit33":
        click(point(treat()))
        click(point(head))
        await frames(74)
        click(floor_point)
        await frames(28)
        check(!table.visible,"one floor click during meal")
        return
    if mode=="mature33":
        var at := point(treat())
        button(at,true)
        await step(65)
        await frames(25)
        check(table.Source=="Magic" and is_instance_valid(treat()),"held magic stays")
        button(at,false)
        key(KEY_ESCAPE)
        await frames(30)
        check(table.Source=="Tree","ripe fruit after release")
        return
    if mode=="magic33":
        await magic()
        return
    var source: String = {"loose33":"Loose","tree33":"Tree","pot33":"Pot","last33":"Basket"}[mode]
    check(table.Source==source,"source "+source)
    await bite()
    var result := await state_after(true,true,false)
    if result.is_empty(): return
    var outside: Array = result.Basket.Outside
    match mode:
        "loose33":
            check(outside.size()==1 and outside[0].Id==previous.Basket.Outside[0].Id and outside[0].Remaining==2,"same pear")
            await carry(floor_point)
        "tree33":
            check(result.Orchard.Apples.count(0.0)==7 and outside.size()==1 and outside[0].Remaining==3,"one unvisited slot")
            await map_to(4)
        "pot33":
            check(PackedInt32Array(result.Garden.First.Slots)==PackedInt32Array([4,3,3]) and outside.size()==1 and outside[0].Remaining==2,"one strawberry")
            click(floor_point)
        "last33":
            check(outside.is_empty() and result.Basket.Counts[1]=="0" and table.Source=="Tree","last berry consumed")
            click(floor_point)
    await frames(45)
    check(!table.visible and !bedside.visible,"exit hides both")
    var closed := await state_after(false,true,false)
    if closed.is_empty(): return
    # The held fruit's projected drop point is updated when the child puts it down.
    for item in outside: item.erase("Position")
    for item in closed.Basket.Outside:
        check(item.Position!=null and item.Use==0,"released on the floor")
        item.erase("Position")
    check(closed.Basket==result.Basket and closed.Cup==shown.Cup,"exit preserves real leftovers")
    if route.Current!=0: await map_to(0)
    await carry(at_bed(Vector3(0,.8,0)))
    await show_tray()
    check(!world.get_node("Meadow/Cup").visible,"ordinary cup remains empty")

func magic() -> void:
    check(table.Source=="Magic" and !bowl.get_node("Willow").visible,"no harvest")
    var arrow: Vector2 = current_scene.get_node("WorldHud/Next").get_global_rect().get_center()
    for item in [treat(),bedside.get_node("Mug")]:
        button(point(item),true)
        move(arrow,true)
        await frames(10)
        OS.delay_msec(860)
        move(arrow,true)
        button(arrow,false)
        await frames(12)
        check(route.Current==0 and !route.InTransit and !current_scene.get_node("WorldHud/EdgeRing").visible,"local only")
    await bite()
    await sip()
    var magic_save := await state_after(true,true,true)
    if magic_save.is_empty(): return
    check(magic_save.Bed.Tray.Apple==3 and magic_save.Basket.Outside.is_empty(),"magic remainder only on tray")
    click(point(bedside.get_node("Mug")))
    click(point(head))
    await frames(265)
    check(bedside.Level==1,"special mug refilled")
    click(point(treat()))
    click(point(head))
    await frames(350)
    check(treat()!=null and treat().Remaining==4,"another magic apple")
    click(floor_point)
    await frames(28)
    var end := await state_after(false,true,true)
    if end.is_empty(): return
    check(end.Basket.Outside.is_empty() and end.Basket.Counts.count("0")==14 and end.Cup.Portions==0,"no magical stock")
