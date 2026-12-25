# --fixed-fps 60, separate marked roots for sound44- (two launches), sleep44-, cycle44-,
# focus44- and voices44-. Use --windowed --max-fps 60 for window44-. Record game buses only.
extends "NightChecks.gd"

var layers: Node
var recording := AudioEffectRecord.new()

const CHANNELS := ["Master","Leaf","Effects","Ambience"]
const LEVELS := [73,82,69,55]

func run() -> void:
    scene_changed.connect(title_sample,CONNECT_ONE_SHOT)
    await super.run()

func title_sample() -> void:
    if !current_scene.get_node("Start").visible: return
    layers = current_scene.get_node("World/WorldAudio")
    recording.format = AudioStreamWAV.FORMAT_16_BITS
    AudioServer.add_bus_effect(0,recording)
    await sample("start","Start",40)
    if FileAccess.file_exists(folder.path_join(".first-active")):
        check(layers.get_node("Crickets").volume_linear<.2,"saved morning on title")
    else:
        check(layers.get_node("Crickets").volume_linear>.2,"saved evening on title")
    detach()

func detach() -> void:
    AudioServer.remove_bus_effect(0,AudioServer.get_bus_effect_count(0)-1)

func sample(label: String, expected: String, ticks := 64) -> void:
    # Let the mixer consume the fade before sampling, also under accelerated frame time.
    for i in 36:
        await process_frame
        OS.delay_msec(6)
    check(layers.Context==expected,label+" mode "+layers.Context)
    recording.set_recording_active(true)
    for i in ticks:
        await process_frame
        OS.delay_msec(14)
    recording.set_recording_active(false)
    var wav := recording.get_recording()
    var peak := 0
    var buffer := wav.data
    for i in range(0,buffer.size(),2):
        peak=maxi(peak,absi(buffer.decode_s16(i)))
    print("44/capture ",label," peak=",peak)
    check(peak==0 if label in ["pause","silent"] else peak>8,label+" sound")
    check(peak<32767,label+" clipping")
    check(wav.save_to_wav(folder.path_join(label+".wav"))==OK,"save "+label)

func exercise(previous: Dictionary) -> void:
    suite = "02-44/"+mode
    bind_bed()
    layers = world.get_node_or_null("WorldAudio")
    check(layers!=null,"soundscape available")
    if !layers: return
    recording.format = AudioStreamWAV.FORMAT_16_BITS
    AudioServer.add_bus_effect(0,recording)
    if mode=="window44":
        await window_check()
        return
    elif mode=="voices44":
        await voices()
    elif mode=="cycle44":
        await cycle()
    elif mode=="focus44":
        await interruptions()
    elif mode=="sleep44":
        night = room.get_node("Night")
        hud = current_scene.get_node("WorldHud")
        await map_to(0)
        await walk()
        await sleep_now(0)
        await sample("night","Night",370)
        await finish_day(1)
        await sample("awake","Location")
    elif !previous.is_empty():
        check(route.Current==4,"resume orchard")
        for i in CHANNELS.size():
            check(is_equal_approx(AudioServer.get_bus_volume_linear(AudioServer.get_bus_index(CHANNELS[i])),LEVELS[i]*.01),"saved "+CHANNELS[i])
        await sample("resume","Location")
    else:
        await route_audio()
    detach()

func route_audio() -> void:
    move(Vector2(160,700))
    await sample("morning","Location")
    camera.SetClose(true)
    await frames(60)
    await sample("close","Close")
    camera.SetClose(false)
    await frames(65)
    world.get_node("Meadow/Ball").Apply(1,Vector3.ZERO)
    await frames(12)
    var roll := world.get_node("MeadowAudio/roll")
    check(roll.playing,"rolling before map")
    press("Map")
    await sample("map","Map")
    check(!roll.playing,"no frozen roll on map")
    click(atlas.Point(0))
    await travel(0)
    await sample("bedroom","Location")
    press("Home")
    await frames(120)
    await sample("cutaway","Cutaway")
    click(world.get_node("HouseView").RoomPoint(1))
    await travel(1)
    await sample("kitchen","Location")
    var tap := point(kitchen.get_node("Furniture/Daisy/TapLeaf/Press"))
    click(tap)
    await sample("water","Location")
    press("Album")
    await frames(60)
    check(layers.Context=="Book" and !layers.get_node("Tap").playing,"no running tap in book")
    click(world.get_node("Album").BackPoint())
    await frames(50)
    check(layers.get_node("Tap").playing,"water resumed")
    click(tap)
    await open(kitchen)
    await sample("basket","Basket")
    key(KEY_ESCAPE)
    await frames(30)
    await map_to(2)
    await sample("studio","Location")
    var stand := world.get_node("Layout/Studio/Scenery/Easel")
    click(point(stand.get_node("Canvas")))
    await frames(66)
    await sample("easel","Easel")
    var tools := stand.get_node("Tools/Palette")
    var paper: Rect2 = stand.PaperRect()
    click(tools.ToolPoint(4))
    click(paper.get_center())
    check(stand.Actions>0,"brush")
    click(tools.ToolPoint(17))
    await frames(30)
    click(stand.get_node("Tools/FinishDrawing").ButtonPoint(0))
    for i in 240:
        await process_frame
        OS.delay_msec(5)
        if !stand.Opened: break
    await frames(70)
    press("Album")
    await frames(45)
    var book := world.get_node("Album")
    click(book.TabPoint())
    await sample("book","Book")
    click(book.WorkPoint(0))
    await sample("gallery","Book")
    check(book.get_node("Gallery").Loaded,"loaded picture")
    key(KEY_ESCAPE)
    await frames(30)
    click(book.BackPoint())
    await frames(66)
    await sample("returned","Location")
    current_scene._process(183)
    await map_to(3)
    await sample("pots","Location")
    bank = world.get_node("Layout/Spring")
    click(camera.unproject_position(bank.to_global(Vector3(0,1.15,0))))
    await travel(3)
    await sample("spring","Spring")
    var falls := layers.get_node("Falls")
    check(falls.playing,"one waterfall")
    click(camera.unproject_position(bank.to_global(Vector3(3.82,0,3.8))))
    await travel(4)
    await sample("orchard","Location")
    click(camera.unproject_position(bank.to_global(Vector3(0,1.15,0))))
    await travel(4)
    await sample("other","Spring")
    check(falls==layers.get_node("Falls") and falls.playing,"same source")
    click(camera.unproject_position(bank.to_global(Vector3(3.82,0,3.8))))
    await travel(4)
    current_scene._process(435)
    await sample("evening","Location")
    key(KEY_SPACE)
    await sample("pause","Pause")
    key(KEY_SPACE)
    await sample("continue","Location")
    await settings(true)
    await map_to(3)
    await sample("silent","Location")
    await map_to(4)
    check(AudioServer.is_bus_mute(0),"master muted after travel")
    await settings(false)
    await sample("unmuted","Location")
    key(KEY_SPACE)
    await frames(45)

func settings(mute: bool) -> void:
    key(KEY_SPACE)
    await frames(32)
    var panel := current_scene.get_node("Pause/Panel")
    var gear: Vector2 = panel.get_node("Gear").get_global_rect().get_center()
    move(gear)
    button(gear,true)
    var end := Time.get_ticks_msec()+2200
    while Time.get_ticks_msec()<end:
        await process_frame
        OS.delay_msec(10)
    button(gear,false)
    var menu := panel.get_node("Settings")
    check(menu.is_visible_in_tree(),"open sound panel")
    for i in CHANNELS.size():
        var slider := menu.get_node(CHANNELS[i]+"/Slider") as HSlider
        if mute:
            slider.value = 0
        else:
            if i==0:
                # The master example needs at least one audible source.
                menu.get_node("Leaf/Slider").value = 50
            slider.value = LEVELS[i]
        check(AudioServer.is_bus_mute(AudioServer.get_bus_index(CHANNELS[i]))==mute,"bus "+CHANNELS[i])
        await frames(20)
        if !mute:
            check(menu.get_node("Preview").playing,"example "+CHANNELS[i])
            OS.delay_msec(110)
    click(menu.get_node("Back").get_global_rect().get_center())
    await frames(15)
    key(KEY_SPACE)
    await frames(24)
    check(!paused and !menu.get_node("Preview").playing,"back to game")

func interruptions() -> void:
    for ms in [29000,30100]:
        root.focus_exited.emit()
        var stamp: float = world.ActiveSeconds
        var start := Time.get_ticks_msec()
        await sample("pause","Pause",25)
        while Time.get_ticks_msec()-start < ms:
            OS.delay_msec(30)
            await process_frame
        check(paused and world.ActiveSeconds==stamp,"no progress")
        root.focus_entered.emit()
        check(paused==(ms>=30000),"return after "+str(ms))
        if paused: key(KEY_SPACE)
        await sample("after"+str(ms),"Location",30)
    key(KEY_SPACE)
    root.focus_exited.emit()
    root.focus_entered.emit()
    check(paused,"manual pause retained")
    key(KEY_SPACE)
    await frames(30)

func cycle() -> void:
    click(mug(world.get_node("Meadow")))
    click(point(head))
    await frames(430)
    for phase in ["morning","day","evening"]:
        if phase=="day": current_scene._process(183)
        if phase=="evening": current_scene._process(435)
        for place in (7 if folder.contains("-active03-") else 6):
            await map_to(place)
            await sample(phase+str(place),"Location",80)
            if place==1 and phase=="morning":
                click(mug(kitchen))
                click(point(kitchen.get_node("Furniture/Daisy/Dock")))
                await frames(20)
                click(point(kitchen.get_node("Furniture/Daisy/TapLeaf/Press")))
                await sample("pour","Location",110)
                check(layers.get_node("Pour").playing,"cup filling")
                await frames(65)
                check(!layers.get_node("Pour").playing,"cup full")
    await rapid()

func rapid() -> void:
    for i in 3:
        key(KEY_RIGHT)
        await frames(6)
        check(route.Target==i,"confirmed destination "+str(i))
    var intermediate := false
    for i in 450:
        if !route.InTransit: break
        if layers.get_node("Bedroom").playing or layers.get_node("Kitchen").playing:
            intermediate = true
        await process_frame
    check(!intermediate,"no intermediate room intros")
    await frames(36)
    check(!route.InTransit and route.Current==2 and layers.get_node("Studio").playing,"rapid arrival")
    await sample("rapid","Location",55)

# Windowed Godot only. Minimize our own application, then restore the same world.
func window_check() -> void:
    check(DisplayServer.get_name()!="headless","native window required")
    await sample("before","Location")
    root.mode = Window.MODE_MINIMIZED
    await create_timer(.7,true).timeout
    check(paused and root.mode==Window.MODE_MINIMIZED,"minimized")
    var stamp: float = world.ActiveSeconds
    await sample("pause","Pause",25)
    check(world.ActiveSeconds==stamp,"no background progress")
    root.mode = Window.MODE_WINDOWED
    root.grab_focus()
    await create_timer(.8,true).timeout
    check(!paused and root.has_focus(),"short minimize resumes")
    await sample("restored","Location")
    root.close_requested.emit()
    await frames(20)
    var panel := current_scene.get_node("Pause/Panel")
    check(paused and panel.get_node("Confirm").visible,"ask before exit")
    click(panel.get_node("Confirm/Cancel").get_global_rect().get_center())
    await frames(35)
    check(!paused,"cancel exit")
    await sample("cancel","Location")
    key(KEY_SPACE)
    await frames(34)
    click(panel.get_node("Start").get_global_rect().get_center())
    await frames(24)
    click(panel.get_node("Confirm/Accept").get_global_rect().get_center())
    await frames(75)
    check(current_scene.get_node("Start").visible,"return to title")
    layers = current_scene.get_node("World/WorldAudio")
    await sample("door","Start")
    detach()
    print("44/window failures=",failures)
    click(current_scene.get_node("Start/Exit").get_global_rect().get_center())
    await frames(120)
    check(false,"exit door")

func voices() -> void:
    # Freeze autonomous behaviour in the book while keeping Leaf's player active.
    press("Album")
    await frames(150)
    check(layers.Context=="Book","isolated voice check")
    var voice := world.get_node("Target/Voice") as AudioStreamPlayer
    var bus := AudioServer.get_bus_index("Leaf")
    var capture := AudioEffectCapture.new()
    capture.buffer_length = 3
    AudioServer.add_bus_effect(bus,capture)
    var heard := {}
    for cue in ["hello","question","surprise","sniff","snuffle","purr","laugh","sneeze","invite","apple","exhale"]:
        for take in (3 if cue=="laugh" else 2):
            capture.clear_buffer()
            voice.PlayCue(cue)
            check(voice.playing,"started "+cue)
            if !voice.playing: continue
            var clip := voice.stream.resource_path.get_file()
            check(clip.begins_with(cue+"_") and !heard.has(clip),"unique "+clip)
            for i in ceili((voice.stream.get_length()+.4)*60):
                await process_frame
                OS.delay_msec(17)
            var peak := 0.0
            for frame in capture.get_buffer(capture.get_frames_available()):
                peak = maxf(peak,maxf(absf(frame.x),absf(frame.y)))
            check(!voice.playing and peak>.001 and peak<1,"audible "+clip)
            heard[clip] = peak
    print("44/voice peaks ",heard)
    check(heard.size()==23,"all voice clips")
    AudioServer.remove_bus_effect(bus,AudioServer.get_bus_effect_count(bus)-1)
