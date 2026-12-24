# Isolated --fixed-fps 60. twice34- runs two days, pause34- pauses during dawn.
# fail34- exercises the Windows retry panel with a read-only test save.
# For stop1-, stop3-, stop5-, stop7- launch twice in the same marked directory.
extends "TrayChecks.gd"

var night: Node
var hud: CanvasLayer
var plants: Dictionary

func exercise(previous: Dictionary) -> void:
    suite = "02-34/"+mode
    bind_bed()
    night = room.get_node("Night")
    hud = current_scene.get_node("WorldHud")
    var stop := int(mode.trim_prefix("stop")) if mode.begins_with("stop") else 0
    if !previous.is_empty():
        # The base test advances 110 frames after pressing Continue.
        var start: float = night.Seconds-110.0/60
        check(absf(start-(stop-1))<.04,"resume checkpoint "+str(start))
        await finish_day(1)
        return
    move(Vector2(160,700))
    if mode=="harvest34":
        for place in [3,4]:
            await map_to(place)
            var garden := world.get_node("Layout/Pots" if place==3 else "Layout/Orchard")
            for plant in (["Pot1"] if place==3 else ["AppleTree","PearTree"]):
                var slot := garden.get_node("Scenery/"+plant+"/Slot0")
                click(point(slot))
                click(body(garden,true))
                await frames(12)
                check(!slot.visible,"picked "+plant)
    await map_to(0)
    await walk()
    if mode=="late34":
        await step(650)
        await frames(30)
    await sleep_now(0)
    if mode in ["jump34","late34"]:
        current_scene.set_process(false)
        await step(4)
        var sun := world.get_node("Meadow/Sun")
        check(sun.light_energy<.3,"midnight")
        await step(4)
        await step(.1)
        check(absf(sun.light_energy-.64)<.001,"morning light after long frame")
        move(Vector2(160,700))
        await step(61)
        await frames(15)
        expect("Water")
        if mode=="late34":
            await map_to(5)
            var flies := world.get_node("Fireflies")
            check(!flies.visible and !flies.is_processing() and !flies.Held and flies.TrailCount==0,"no morning fireflies")
        return
    if stop>0:
        await until_time(stop)
        key(KEY_SPACE)
        var cut := await checkpoint_at(1+floori(stop/2.0))
        check(paused and !cut.is_empty(),"pause and flush")
        if !cut.is_empty():
            check(cut.DaysLived==int(stop>6) and cut.Basket.Outside.size()==int(stop<2),"only completed effects")
        return
    await until_time(1)
    await shot("sleep")
    await until_time(2.5)
    check(!hud.visible and !world.get_node("PointerRouter").can_process(),"gameplay locked")
    click(floor_point)
    key(KEY_M)
    await until_time(3.9)
    check(!atlas.Opened and route.Current==0 and night.visible and quilt.get_blend_shape_value(0)>.99,"moon and quilt")
    await shot("moon")
    if mode=="fail34":
        await fail_sunrise()
        return
    await until_time(5.5)
    await shot("sunrise")
    if mode=="pause34":
        key(KEY_SPACE)
        var t: float = night.Seconds
        var y: float = quilt.position.y
        await frames(60)
        check(paused and night.Seconds==t and quilt.position.y==y,"pause holds time and pose")
        key(KEY_SPACE)
        await frames(2)
        check(!paused and absf(night.Seconds-t)<.04,"no jump")
    await until_time(6.43)
    check(world.get_node("MeadowAudio/song").playing,"morning song")
    await shot("stretch")
    await until_time(6.91)
    check(pet.get_node("Motion").get("parameters/Stop/active")==true,"wake clip playing")
    var voice := pet.get_node("Voice")
    check(voice.playing and voice.stream.resource_path.contains("hello"),"morning voice")
    await shot("hello")
    await until_time(7.43)
    await shot("stairs")
    await finish_day(1)
    if mode=="twice34":
        await carry(at_bed(Vector3(0,.8,0)))
        await sleep_now(1)
        await finish_day(2)

func fail_sunrise() -> void:
    await until_time(4.5)
    var dawn := await checkpoint_at(3)
    if dawn.is_empty(): return
    if OS.get_name()!="Windows" or !FileAccess.file_exists(folder.path_join(".pets-test")) or !folder.get_file().begins_with("Pets-test-fail34-"):
        check(false,"requires an isolated Windows test world")
        return
    var notice := current_scene.get_node("Saves/SaveNotice")
    check(FileAccess.set_read_only_attribute(path,true)==OK,"protect dawn")
    for i in 200:
        if notice.visible: break
        await process_frame
        OS.delay_msec(3)
    check(FileAccess.set_read_only_attribute(path,false)==OK,"restore writable test world")
    var held: float = night.Seconds
    await frames(30)
    check(paused and notice.visible and held>=6 and night.Seconds==held,"failed publication freezes awakening")
    check(read_save()==dawn,"last good day on disk")
    if !notice.visible: return
    click(notice.get_node("Board/Action").get_global_rect().get_center())
    for i in 150:
        if !notice.visible: break
        await process_frame
        OS.delay_msec(5)
    check(!paused and !notice.visible,"retry continues scene")
    await finish_day(1)

func sleep_now(day: int, evening := false) -> void:
    floor_point = camera.unproject_position(Vector3(2,0,1.4))
    await show_tray()
    await bite()
    await sip()
    if day==0:
        click(edge())
        click(point(head))
    else:
        await pull()
    move(Vector2(160,700))
    await frames(2)
    check(night.Seconds>0 and !table.visible,"cover starts night")
    var data := await checkpoint_at(1)
    if !data.is_empty():
        var correct_time: bool = data.ActiveSeconds>=600 if evening or mode=="late34" else data.ActiveSeconds<180
        check(data.Ate and data.Drank and correct_time and data.DaysLived==day,"one bite and sip before sleep")
        if mode=="harvest34":
            plants = data.Garden
            check(data.Orchard.Apples[0]>0 and data.Orchard.Pears[0]>0 and plants.First.Slots[0]==4,"three picked slots")
        else:
            check(data.Basket.Outside.size()==1 and data.Basket.Counts[12]=="2","one actual apple")

func until_time(seconds: float) -> void:
    for i in 550:
        if night.Seconds>=seconds-.00001: return
        await process_frame
    check(false,"time "+str(seconds))

func checkpoint_at(stage: int) -> Dictionary:
    for i in 100:
        var data := read_save()
        if data.has("Bed") and data.Bed.Stage==stage: return data
        await process_frame
        OS.delay_msec(4)
    check(false,"missing checkpoint "+str(stage))
    return {}

func finish_day(day: int) -> void:
    await until_time(8)
    await frames(3)
    check(night.Seconds==8 and hud.visible and !night.visible and !lamp.get_node("Stars").visible,"morning")
    check(pet.position.y<.03 and pillow.position.y==0 and quilt.get_blend_shape_value(0)==0,"out of bed")
    await shot("morning")
    key(KEY_SPACE)
    var data := await checkpoint_at(0)
    if !data.is_empty():
        check(data.DaysLived==day and !data.Ate and !data.Drank and data.Fatigue<1 and data.ActiveSeconds<1,"one dawn, no clock spike")
        if mode=="harvest34":
            check(data.Garden==plants and data.Basket.Outside.is_empty(),"pots remain picked")
            check(data.Basket.Counts[0]=="1" and data.Basket.Counts[12]=="4" and data.Basket.Counts[13]=="1","one return")
        else:
            check(data.Basket.Outside.is_empty() and data.Basket.Counts[12]=="3","one collection")
        check(data.Orchard.Apples.count(0.0)==8 and data.Orchard.Pears.count(0.0)==6,"ripe trees")
    key(KEY_SPACE)
    await frames(5)
