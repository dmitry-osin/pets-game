# --fixed-fps 60. Use fresh marked worlds for paint36-, clock36-, size36-, edge36-, sun36- and sound36-.
extends "NeedsChecks.gd"

var easel: Node
var canvas: Node
var palette: Node
var hand: Node

func paper(u: float, v: float) -> Vector2:
    var rect: Rect2 = easel.PaperRect()
    return rect.position+rect.size*Vector2(u,v)

func enter() -> bool:
    click(point(canvas))
    await frames(60)
    check(easel.Opened and !current_scene.get_node("WorldHud").visible,"drawing view")
    if !easel.Opened: return false
    var rect: Rect2 = easel.PaperRect()
    var extent := root.get_visible_rect().size
    check(absf(rect.size.aspect()-1.8)<.001 and Rect2(Vector2.ZERO,extent).encloses(rect),"paper fits")
    if extent.aspect()<=1.8: check(rect.size.x/extent.x>=.70 and rect.size.x/extent.x<=.75,"paper width")
    return true

func exercise(_previous: Dictionary) -> void:
    suite = "02-36/Easel"
    if DisplayServer.get_name()!="headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(12)
    current_scene.set_process(false)
    move(Vector2(155,700))
    if folder.contains("clock36-"):
        meadow = world.get_node("Meadow")
        click(point(apple_at(meadow)))
        click(point(head))
        await frames(78)
        click(mug(meadow))
        click(point(head))
        await frames(78)
        click(point(head))
        await frames(78)
        await step(235)
    await map_to(2)
    easel = world.get_node_or_null("Layout/Studio/Scenery/Easel")
    canvas = easel.get_node_or_null("Canvas")
    check(canvas!=null,"working canvas in studio")
    if !canvas: return
    palette = easel.get_node("Tools/Palette")
    hand = current_scene.get_node("Hand")
    await shot("studio")
    if folder.contains("edge36-"):
        await seat_return()
        return
    if folder.contains("sun36-"):
        if await enter(): await sunshine()
        return
    if !await enter(): return
    check(palette.InkIndex==0 and palette.Thickness==1,"medium red")
    if folder.contains("sound36-"):
        await brush_sound()
    elif folder.contains("clock36-"):
        await clocks()
    elif folder.contains("size36-"):
        await resize()
    else:
        await draw()

func brush_sound() -> void:
    var effects := AudioServer.get_bus_index("Effects")
    var recording := AudioEffectRecord.new()
    recording.format = AudioStreamWAV.FORMAT_16_BITS
    AudioServer.add_bus_effect(effects,recording)
    for tool in [0,12]:
        click(palette.ToolPoint(tool))
        await frames(32)
        OS.delay_msec(350)
        var layers := world.get_node("WorldAudio")
        var peak := 0.
        var starts := 0
        var pitch := [0.,0.,0.]
        recording.set_recording_active(true)
        button(paper(.15,.43),true)
        for i in 90:
            move(paper(.15+i*.007,.43),true)
            await process_frame
            OS.delay_msec(16)
            for j in 3:
                var player := layers.get_node("Action"+str(j)) as AudioStreamPlayer3D
                if not player.stream: continue
                var clip := player.stream.resource_path.get_file()
                if clip != ("brush.wav" if tool==0 else "sponge.wav"): continue
                peak = maxf(peak,player.volume_linear)
                if pitch[j]!=player.pitch_scale and player.playing:
                    starts += 1
                    pitch[j] = player.pitch_scale
        button(paper(.78,.43),false)
        recording.set_recording_active(false)
        var buffer := recording.get_recording().data
        var sample_peak := 0
        for i in range(0,buffer.size(),2):
            sample_peak = maxi(sample_peak,absi(buffer.decode_s16(i)))
        print("draw tool=",tool," gain=",peak," starts=",starts," effects peak=",sample_peak)
        check(sample_peak>8 and sample_peak<32767,"audible stroke without clipping")
        check(peak>0 and peak<.4,"quiet drawing")
        check(starts>0 and starts<=5,"space successive scrapes")
    AudioServer.remove_bus_effect(effects,AudioServer.get_bus_effect_count(effects)-1)

func seat_return() -> void:
    var pet := world.get_node("Target") as Node3D
    var travel_node := pet.get_node("Travel")
    for pos in [Vector3(4.15,0,-1.7),Vector3(4.15,0,1.8)]:
        travel_node.GoTo(pos)
        await travel_node.Arrived
    await frames(30)
    var before := pet.transform
    if !await enter(): return
    await frames(45)
    key(KEY_ESCAPE)
    await frames(50)
    check(pet.transform.is_equal_approx(before),"leave in original pose "+str(before.origin)+" -> "+str(pet.position))
    var house := world.get_node("HouseView")
    click(house.PassagePoint("Arch"))
    await travel(1)

func sunshine() -> void:
    click(palette.ToolPoint(5))
    for j in 4:
        var r := .19-.014*j
        for i in 101:
            var pos := paper(.46+cos(TAU*i/100)*r/1.8,.46+sin(TAU*i/100)*r)
            if i==0: button(pos,true)
            else: move(pos,true)
            if i==100: button(pos,false)
            if i%10==0: await process_frame
    for i in 12:
        var a := TAU*i/12
        button(paper(.46+cos(a)*.143,.46+sin(a)*.257),true)
        button(paper(.46+cos(a)*.198,.46+sin(a)*.356),false)
    click(palette.ToolPoint(9))
    click(palette.ToolPoint(0))
    for u in [.43,.49]: click(paper(u,.43))
    button(paper(.42,.49),true)
    for i in 20:
        move(paper(.42+.004*i,.49+sin(PI*i/20)*.048),true)
    button(paper(.50,.49),false)
    click(palette.ToolPoint(6))
    click(palette.ToolPoint(1))
    button(paper(.02,.84),true)
    for i in 82:
        move(paper(.02+.011*i,.84-.055*sin(i*.112)),true)
        if i%3==0: await process_frame
    await shot("sun")
    button(paper(.912,.83),false)
    await frames(15)
    await shot("joy")

func clocks() -> void:
    var fatigue: float = world.Fatigue
    await step(60)
    check(absf(fatigue-world.Fatigue-30)<.001 and fatigue>30,"rest while drawing")
    check(!world.get_node("Wish/View/Cloud").visible,"no prompt over paper")
    key(KEY_SPACE)
    for i in 150:
        await process_frame
        OS.delay_msec(6)
        var data := read_save()
        if data.get("ActiveSeconds",0)<295: continue
        check(data.Ate and data.Drank and data.Prompts.Thirst==280 and data.Prompts.Hunger==280,"45 seconds each")
        return
    check(false,"saved clock")

func resize() -> void:
    click(paper(.65,.22))
    for size in [Vector2i(1024,768),Vector2i(1440,810),Vector2i(1280,800)]:
        button(paper(.2,.6),true)
        move(paper(.38,.6),true)
        root.size=size
        await frames(10)
        check(!easel.Drawing and canvas.InkAt(.65,.22)==0,"resize retains paint")
        button(paper(.89,.6),false)
        check(canvas.InkAt(.65,.6)==-1,"no line across resize")
        var rect: Rect2 = easel.PaperRect()
        check(absf(rect.size.aspect()-1.8)<.001 and rect.end.y<palette.ToolPoint(0).y,"layout "+str(size))
        await shot("size"+str(size.x))
    button(paper(.3,.55),true)
    move(paper(.33,.56),true)
    root.propagate_notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
    button(paper(.78,.56),false)
    check(!easel.Drawing and canvas.InkAt(.5,.56)==-1,"leaving window ends action")
    button(paper(.16,.38),true)
    move(Vector2(-20,200),true)
    move(paper(.83,.38),true)
    button(paper(.83,.38),false)
    check(!easel.Drawing and canvas.InkAt(.83,.38)==-1,"captured exit does not resume a stroke")

func draw() -> void:
    move(paper(.35,.25))
    await frames(7)
    check(hand.Pose=="Brush","tinted brush cursor")
    await shot("ready")
    click(paper(.2,.23))
    await frames(13)
    check(easel.Actions==1 and canvas.InkAt(.2,.23)==0 and easel.Delighted,"joy at a single dot")
    for color in 8:
        click(palette.ToolPoint(3+color))
        check(palette.InkIndex==color,"paint "+str(color))
        click(paper(.1+.1*color,.88))
        check(canvas.InkAt(.1+.1*color,.88)==color,"pigment "+str(color))
    for i in 3:
        click(palette.ToolPoint(i))
        check(palette.Thickness==i and palette.InkIndex==7,"brush size")
        click(paper(.12+.08*i,.37))
    button(paper(.04,.5),true)
    move(paper(1.1,.5),true)
    var margin := paper(-.025,.75)
    check(root.get_visible_rect().has_point(margin) and !easel.PaperRect().has_point(margin),"outside paper inside window")
    move(margin,true)
    move(paper(.96,.75),true)
    key(KEY_M)
    key(KEY_RIGHT)
    button(paper(.96,.75),false)
    check(canvas.InkAt(.999,.5)==7 and canvas.InkAt(.5,.75)==7 and canvas.InkAt(.5,.625)==-1,"clip sparse motion")
    check(easel.Actions==13 and !atlas.Opened and route.Current==2 and !route.InTransit,"one action, no travel")
    for i in 3:
        click(palette.ToolPoint(11+i))
        move(paper(.2+.2*i,.5))
        await frames(2)
        check(hand.Pose=="Sponge" and palette.InkIndex==8 and palette.Thickness==i,"sponge cursor")
        click(paper(.2+.2*i,.5))
        check(canvas.InkAt(.2+.2*i,.5)==-1,"erase pigment")
    click(palette.ToolPoint(7))
    button(paper(.23,.18),true)
    move(paper(.49,.18),true)
    key(KEY_SPACE)
    await frames(5)
    check(paused and !easel.Drawing and easel.Actions==17,"pause commits the partial stroke once")
    key(KEY_SPACE)
    await frames(8)
    move(paper(.88,.18),true)
    button(paper(.88,.18),false)
    check(canvas.InkAt(.42,.18)==4 and canvas.InkAt(.7,.18)==-1,"pause leaves no bridge")
    await shot("marks")
    click(palette.ToolPoint(14))
    await frames(60)
    check(!easel.Opened and current_scene.get_node("WorldHud").visible,"leave easel")
    await map_to(3)
    await map_to(2)
    if !await enter(): return
    check(canvas.InkAt(.42,.18)==4 and palette.InkIndex==4,"return to work")
    key(KEY_ESCAPE)
    await frames(60)
    check(!paused and !easel.Opened,"escape returns to studio")
