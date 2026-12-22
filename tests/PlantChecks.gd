# Fresh isolated v9 garden, four mature pots, run once per variety.
# growth25- starts from four sprouts. photos25- renders a row of four kinds.
# edge25- reverses the input methods and offsets each press towards an edge.
# sheet25- starts each plant one watering before flowering. restore25- has picked slots.
extends "PotChecks.gd"

const NAMES := ["strawberry","blueberry","raspberry","blackberry","currant","gooseberry",
    "mandarin","lemon","kiwi","peach","pineapple","banana"]
const KEYS := ["First","Second","Third","Fourth"]

var recoiled := false

func _initialize() -> void:
    super()
    process_frame.connect(observe_restore)

func observe_restore() -> void:
    if !current_scene or !folder.contains("restore25-"): return
    var branch := current_scene.get_node_or_null("World/Layout/Pots/Scenery/Pot1/Plant/Variety/Branch0") as Node3D
    if branch and branch.rotation.length()>.001: recoiled = true

func exercise(previous: Dictionary) -> void:
    suite = "02-25/Plant"
    fields = world.get_node("Layout/Pots/Scenery")
    chest = fields.get_node("Chest")
    bank = world.get_node("Layout/Spring")
    can = bank.get_node("Can")
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(15)
    check(route.Current==3 and previous.has("Garden"),"garden fixture")
    for i in 4:
        var kind := int(previous.Garden[KEYS[i]].Kind)
        var model := bed(i).get_node_or_null("Plant/Variety")
        check(model != null and model.scene_file_path.ends_with("/"+NAMES[kind]+".glb"),"individual "+NAMES[kind])
        if !model: return
        for j in previous.Garden[KEYS[i]].Slots.size():
            check(model.has_node("Branch"+str(j)) and model.has_node("Seat"+str(j)), "attachment "+str(j))
    if folder.contains("restore25-"):
        check(!bed(0).get_node("Slot0").visible and !recoiled,"no fresh pick on restore")
        return
    if folder.contains("sprouts25-"):
        for i in 4:
            check(bed(i).get_node("Plant/Variety/Shoot").visible and !bed(i).get_node("Slot0").visible,"seedling")
        await shot("sprouts")
        return
    if folder.contains("sheet25-"):
        await flowering()
        return
    if folder.contains("growth25-"):
        await growing()
        return
    if folder.contains("photos25-"):
        await shot("harvest")
        for size in [Vector2i(1280,720),Vector2i(1024,768)]:
            root.size = size
            await frames(18)
            for i in 4:
                for j in previous.Garden[KEYS[i]].Slots.size():
                    var fruit := bed(i).get_node("Slot"+str(j))
                    check(fruit.visible and root.get_visible_rect().grow(-30).has_point(point(fruit)), "framing")
            await shot("harvest"+str(size.x))
            press("Map")
            await frames(30)
            check(atlas.Opened,"map visible")
            await shot("map"+str(size.x))
            click(atlas.Point(3))
            await travel(3)
        return
    if folder.contains("refresh25-"):
        await refresh()
        return
    await pick_all(previous)

func pick_all(previous: Dictionary) -> void:
    var count: int = previous.Garden.First.Slots.size()
    var kind := int(previous.Garden.First.Kind)
    var room := world.get_node("Layout/Pots")
    var points := []
    for i in 4:
        for j in count:
            var fruit := bed(i).get_node("Slot"+str(j))
            var pos := point(fruit)
            check(fruit.is_visible_in_tree() and root.get_visible_rect().has_point(pos),"visible")
            for other in points:
                check(pos.distance_to(other) > root.size.y*.05,"separate targets")
            points.append(pos)
    print("TARGETS ",NAMES[kind]," ",points)
    for i in 4:
        for j in count:
            var label := str([kind,i,j])
            var fruit := bed(i).get_node("Slot"+str(j))
            var branch := bed(i).get_node("Plant/Variety/Branch"+str(j)) as Node3D
            var rest := branch.transform
            var pos := point(fruit)
            var reverse := folder.contains("edge25-")
            if reverse:
                pos += Vector2(-1 if i < 2 else 1,-1 if j%2==1 else 1)*root.size.y*.012
            if (i%2==0) != reverse:
                click(pos)
                click(body(room,true))
            else:
                button(pos,true)
                move(pos+Vector2(12,21),true)
                move(body(room,true),true)
                button(body(room,true),false)
            await frames(5)
            check(!fruit.visible,"picked "+label)
            check(!branch.transform.is_equal_approx(rest),"spring "+label)
            if failures>0: return
        await frames(55)
        check(bed(i).get_node("Plant/Variety/Branch0").rotation.length()<.001,"settle")
    for frame in 130:
        var save := read_save()
        if save.has("Garden") and int(save.Basket.Counts[kind])==4*count:
            check(save.Basket.Outside.is_empty() and save.Can.Portions==4, "inventory")
            return
        OS.delay_msec(9)
        await process_frame
    check(false,"all fruit returned to basket")

func growing() -> void:
    await shot("sprouts")
    click(handle())
    for i in 2:
        click(soil(i))
    await frames(35)
    check(can.Portions==2 and bed(0).get_node("Plant/Bud0").visible,"buds")
    check(world.get_node("Target/Gaze").WatchingGarden,"watching")
    await shot("buds")
    key(KEY_SPACE)
    var bud := bed(0).get_node("Plant/Bud0") as Node3D
    var frozen := bud.transform
    await frames(50)
    check(paused and bud.transform.is_equal_approx(frozen),"growth paused")
    key(KEY_SPACE)
    await frames(125)
    await shot("flowers")
    check(bed(0).get_node("Plant/Bloom0").visible,"bloom")
    click(soil(0))
    click(soil(1))
    await frames(25)
    await map_to(4)
    await frames(152)
    await map_to(3)
    check(bed(0).get_node("Slot0").visible and bed(1).get_node("Slot0").visible and can.Portions==0,"finish away")

func refresh() -> void:
    click(handle())
    click(soil(0))
    click(soil(0))
    await frames(50)
    var drop := fields.get_node_or_null("Pot1/Plant/NoseDrop") as Node3D
    check(drop != null and drop.is_visible_in_tree() and can.Portions==3, "one splash")
    await shot("refresh")
    await frames(105)
    check(drop != null and !drop.visible and can.Portions==3, "drop landed")
    for j in 3:
        check(bed(0).get_node("Slot"+str(j)).visible,"unchanged harvest")

func flowering() -> void:
    await shot("plants")
    click(handle())
    for i in 4: click(soil(i))
    await frames(56)
    check(can.Portions==0,"four pours")
    for i in 4:
        check(bed(i).get_node("Plant/Bud0").visible,"visible bud")
    await shot("buds")
    await frames(100)
    for i in 4:
        check(bed(i).get_node("Plant/Bloom0").visible,"open flower")
    await shot("flowers")
