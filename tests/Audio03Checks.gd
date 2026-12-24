extends "BirthChecks.gd"

func check_clips() -> void:
    var counts: Dictionary={"N":23,"H":13,"M":9}
    var limits: Array=[20,10,2,10,10,10,7,5,6.4]
    for group in counts:
        for i in range(1,counts[group]+1):
            var id: String="%s%02d" % [group,i]
            var path: String=("res://audio/music/%s.ogg" if group=="M" else "res://audio/narration/%s.wav") % id
            check(ResourceLoader.exists(path),"missing "+id)
            if !ResourceLoader.exists(path): continue
            var clip:=load(path) as AudioStream
            check(clip!=null and clip.get_length()>.3,"decode "+id)
            if group=="M":
                check(clip is AudioStreamOggVorbis and !clip.loop and clip.get_length()<=limits[i-1],"music window "+id)
            else:
                check(clip is AudioStreamWAV and !clip.stereo and clip.mix_rate==48000 and
                    clip.format==AudioStreamWAV.FORMAT_16_BITS and clip.loop_mode==AudioStreamWAV.LOOP_DISABLED,"voice format "+id)

func exercise(previous: Dictionary) -> void:
    check_clips()
    var menu := current_scene.get_node("Pause/Panel/Settings")
    var score := nest.get_node_or_null("MagicMusic")
    var voice := nest.get_node_or_null("Narrator")
    check(score!=null and voice!=null,"event players")
    if !score or !voice: return
    for bus in ["Master","Leaf","Effects","Ambience","Speech","Music"]:
        check(AudioServer.get_bus_index(bus)>=0 and menu.has_node(bus+"/Slider"),"mix "+bus)
    if !previous.is_empty():
        check(menu.get_node("Modes/Off").button_pressed,"saved mode")
        check(menu.get_node("Speech/Slider").value==43 and AudioServer.is_bus_mute(AudioServer.get_bus_index("Music")),"saved separate levels")
        check(!score.playing and !voice.playing,"no stale audio")
        return
    check(menu.get_node("Modes/Moderate").button_pressed,"default mode")
    check(score.playing and score.bus=="Music" and voice.playing and voice.bus=="Speech","intro routed")
    click(nest.Point(7))
    await frames(6)
    check(score.stream_paused and voice.stream_paused,"skip confirmation freezes audio")
    click(nest.Point(9))
    await frames(30)
    check(nest.Phase==1 and !score.playing and voice.playing and voice.stream.resource_path.ends_with("N03.wav"),"skip replaces intro")
    check(nest.CurrentCue=="N03","new hint after interrupting intro")
    await flush()
    var p: Vector2=nest.EggPoint
    for i in 3:
        click(p)
        await frames(4)
    await frames(80)
    check(nest.CurrentCue=="H01" and voice.playing and voice.stream.resource_path.ends_with("H01.wav"),"help after three unsuccessful taps")
    for i in 3:
        mouse(p,true)
        drag(p+Vector2(45,0))
        drag(p-Vector2(45,0))
        mouse(p,false)
        await flush()
        check(nest.Steps==i+1,"confirmed stroke "+str(i))
    await frames(22)
    check(nest.Phase==2 and score.playing and score.stream.resource_path.ends_with("M02.ogg"),"birth cue")
    space()
    await frames(25)
    check(paused and score.stream_paused,"music paused")
    space()
    await frames(605)
    check(nest.Phase==3 and !score.playing,"naming silent")
    if folder.contains("music03"): return
    space()
    await frames(24)
    var gear: Vector2=current_scene.get_node("Pause/Panel/Gear").get_global_rect().get_center()
    if DisplayServer.get_name()!="headless": Input.warp_mouse(gear)
    var hover:=InputEventMouseMotion.new()
    hover.position=gear
    root.push_input(hover,true)
    await frames(6)
    mouse(gear,true)
    for i in 220:
        if menu.is_visible_in_tree(): break
        OS.delay_msec(12)
        await process_frame
    mouse(gear,false)
    check(menu.is_visible_in_tree(),"open sound panel")
    await frames(10)
    await shot("mix")
    check(nest.CurrentCue=="N05","paused naming")
    for mode in ["Minimal","Moderate","Off"]:
        var button := menu.get_node("Modes/"+mode)
        click(button.get_global_rect().get_center())
        await frames(5)
        check(button.button_pressed,"select "+mode)
        check(nest.CurrentCue=="","paused advice cancelled immediately")
    menu.get_node("Speech/Slider").value=43
    menu.get_node("Music/Mute").button_pressed=true
    await frames(16)
    check(AudioServer.is_bus_mute(AudioServer.get_bus_index("Music")) and !AudioServer.is_bus_mute(AudioServer.get_bus_index("Leaf")),"independent mute")
    click(menu.get_node("Back").get_global_rect().get_center())
    await frames(10)
    space()
    await frames(12)
    for i in [1,2,3]: click(nest.Point(i))
    await frames(18)
    check(voice.playing and voice.stream.resource_path.ends_with("N08.wav"),"last requested name with automatic speech off")
    click(nest.Point(5))
    await frames(80)
    await flush()
    check(!voice.playing and nest.CurrentCue=="","no automatic speech")
    var life: Dictionary=read_save().Life
    check(life.Narration==0 and life.Speech.Percent==43 and life.Music.Muted,"saved audio")
