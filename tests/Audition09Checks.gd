extends "BirthChecks.gd"

var clips := []
var recorder := AudioEffectRecord.new()
var samples := false

func run() -> void:
    var args:=OS.get_cmdline_user_args()
    if args.size()!=1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    var source:=args[0].trim_prefix("--pets-test-root=")
    if !source.contains("Pets-test-audition09-") or !FileAccess.file_exists(source.path_join(".pets-test")) or !FileAccess.file_exists(source.path_join(".pets-v23")):
        quit(2)
        return
    samples=FileAccess.file_exists(source.path_join("M02.wav"))
    if samples:
        load_samples(source)
    else:
        for id in ["N06","N07","N08"]:
            clips.append(load("res://audio/narration/"+id+".wav"))
        start_recording()
    await super.run()

func load_samples(source:String)->void:
    for id in ["N06","N07","N08","N11"]:
        var line:=AudioStreamMP3.new()
        line.data=FileAccess.get_file_as_bytes(source.path_join(id+".mp3"))
        line.take_over_path("res://audio/narration/"+id+".wav")
        clips.append(line)
    var music:=AudioStreamWAV.load_from_file(source.path_join("M02.wav"))
    music.take_over_path("res://audio/music/M02.wav")
    clips.append(music)

func start_recording()->void:
    recorder.format=AudioStreamWAV.FORMAT_16_BITS
    AudioServer.add_bus_effect(0,recorder)
    recorder.set_recording_active(true)

func line(id:String)->void:
    var voice:=nest.get_node("Narrator") as AudioStreamPlayer
    for i in 900:
        if voice.playing and voice.stream.resource_path.ends_with(id+".wav"): return
        await process_frame
    check(false,"missing line "+id)

func exercise(_previous:Dictionary)->void:
    if samples:
        click(nest.Point(7))
        await frames(6)
        click(nest.Point(9))
        await flush()
        await frames(30)
        start_recording()
    else:
        check(nest.get_node("MagicMusic").playing,"M01")
        await line("N01")
        await line("N02")
        await line("N03")
        await create_timer(2).timeout
    var p: Vector2=nest.EggPoint
    for i in 3:
        mouse(p,true)
        drag(p+Vector2(45,0))
        mouse(p,false)
        await flush()
    await frames(15)
    check(nest.get_node("MagicMusic").playing,"M02")
    if !samples: await line("N04")
    for i in 700:
        if nest.Phase==3: break
        await process_frame
    check(nest.Phase==3 and !nest.Music,"naming")
    if !samples:
        await line("N05")
        await create_timer(3.2).timeout
    for i in 3:
        click(nest.Point(i+1))
        await frames(12)
        check(nest.get_node("Narrator").stream==clips[i],"correct name")
        await create_timer(clips[i].get_length()+.2).timeout
    if samples:
        # A separate voice audition. N11 is not part of the actual birth.
        var preview:=AudioStreamPlayer.new()
        preview.bus="Speech"
        preview.stream=clips[3]
        nest.add_child(preview)
        preview.play()
        await create_timer(clips[3].get_length()+.4).timeout
    else:
        click(nest.Point(4))
        await line("N22")
        await create_timer(3.2).timeout
    recorder.set_recording_active(false)
    var wav:=recorder.get_recording()
    AudioServer.remove_bus_effect(0,AudioServer.get_bus_effect_count(0)-1)
    var data:=wav.data
    var peak:=0
    for i in range(0,data.size(),2):
        peak=maxi(peak,absi(data.decode_s16(i)))
    print("03-09/peak=",peak)
    check(peak>32 and peak<32767,"master recording in range")
    check(wav.save_to_wav(folder.path_join("audition.wav"))==OK,"save audition")
