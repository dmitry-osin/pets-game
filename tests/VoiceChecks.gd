# Run against Main at 60 fixed frames per second after build and import.
extends SceneTree

const FRAME_USEC := 16_667 # 60 Hz
var next_frame_usec := 0
var failures := 0
var pet: Node3D
var cam: Camera3D
var router: Node
var meter := AudioEffectCapture.new()
var voice: AudioStreamPlayer

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 24/", label)
        failures += 1

func frames(count: int) -> void:
    for i in count:
        # The mixer uses wall time. Include engine work in each frame's budget.
        var now := Time.get_ticks_usec()
        if now > next_frame_usec + 3 * FRAME_USEC:
            next_frame_usec = now
        next_frame_usec += FRAME_USEC
        if next_frame_usec > now:
            OS.delay_usec(next_frame_usec - now)
        await process_frame

func part(id: String) -> Node3D:
    return pet.find_child(id, true, false)

func screen(id: String, height := 0.0) -> Vector2:
    return cam.unproject_position(part(id).global_position + Vector3.UP * height)

func weight(id: String, key: String) -> float:
    var mesh := part(id) as MeshInstance3D
    return mesh.get_blend_shape_value(mesh.find_blend_shape_by_name(key))

func button(point: Vector2, down: bool, index := MOUSE_BUTTON_LEFT) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = index
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func move(point: Vector2) -> void:
    var event := InputEventMouseMotion.new()
    event.button_mask = MOUSE_BUTTON_MASK_LEFT
    event.position = point
    root.push_input(event, true)

func click(point: Vector2) -> void:
    button(point, true)
    button(point, false)

func stroke(point: Vector2) -> void:
    button(point, true)
    move(point + Vector2(22, 0))
    check(router.CapturedId == pet.get_instance_id(), "pet owns the stroke")

func run() -> void:
    check_imports()
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    var main := current_scene
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    voice = pet.get_node_or_null("Voice")
    for bus in ["Master", "Leaf", "Effects", "Ambience"]:
        check(AudioServer.get_bus_index(bus) >= 0, "bus " + bus)
    check(voice != null and voice.bus == &"Leaf", "independent voice player")
    if voice and AudioServer.get_bus_index("Leaf") >= 0:
        await exercise()
    main.queue_free()
    await frames(4)
    print("24/Voice failures=", failures)
    quit(1 if failures else 0)

func check_imports() -> void:
    var clips := {}
    # Exported packs contain import descriptors instead of the original WAV files.
    for entry in DirAccess.get_files_at("res://audio/voice"):
        var file := entry.trim_suffix(".import")
        if not file.ends_with(".wav") or clips.has(file):
            continue
        clips[file] = true
        var clip := load("res://audio/voice/" + file) as AudioStreamWAV
        check(clip != null and clip.format == AudioStreamWAV.FORMAT_16_BITS and clip.mix_rate == 48000, "48 kHz PCM " + file)
    check(clips.size() == 23, "all voice clips imported")

func exercise() -> void:
    check(pet.get_node("../Meadow/Foliage/Rustle").bus == &"Effects", "rustle bus")
    check(pet.get_node("../Meadow/Visitors/Chirp").bus == &"Ambience", "bird bus")
    # Isolate the voice on Master while the new ambient loops and action sounds run.
    var ambience := AudioServer.get_bus_index("Ambience")
    var effects := AudioServer.get_bus_index("Effects")
    AudioServer.set_bus_mute(ambience, true)
    AudioServer.set_bus_mute(effects, true)
    var leaf := AudioServer.get_bus_index("Leaf")
    meter.buffer_length = 2.5
    # The opening is longer than the capture buffer. Start just before the wave.
    await frames(340)
    AudioServer.add_bus_effect(0, meter)
    await frames(38)
    check(voice.playing and voice.stream.resource_path.get_file() in ["hello_1.wav", "hello_2.wav"], "greeting")
    await frames(80)
    check(peak() > 0.01, "audible greeting")
    await frames(88)
    for cue in ["snuffle_1", "snuffle_2", "sneeze_1", "snuffle_1", "snuffle_2", "sneeze_2"]:
        click(screen("Nose"))
        await frames(6)
        expect(cue)
        if cue.begins_with("sneeze"):
            check(voice.stream.get_length() < 0.7, "short sneeze with the nose movement")
        await frames(80)
    click(screen("SproutL"))
    await frames(8)
    expect("question_1")
    check(pet.get_node("../MeadowAudio/antenna").playing, "antenna flick")
    await frames(74)
    stroke(screen("Head", 0.21))
    await frames(15)
    expect("purr_1")
    button(screen("Head"), false)
    await frames(85)

    var animation := await tickle("laugh_1", true)
    AudioServer.set_bus_mute(leaf, true)
    check(not AudioServer.is_bus_mute(0), "only voice muted")
    var silent := await tickle("laugh_2", false)
    check(animation == silent and animation.max() > 0.9, "same tickle blend on every frame with voice muted")
    AudioServer.set_bus_mute(leaf, false)
    await tickle("laugh_3", true)
    await meal()
    await lift_and_wait_for_invitation()
    AudioServer.remove_bus_effect(0, AudioServer.get_bus_effect_count(0) - 1)
    AudioServer.set_bus_mute(ambience, false)
    AudioServer.set_bus_mute(effects, false)

func expect(cue: String) -> void:
    var actual := voice.stream.resource_path.get_file().get_basename() if voice.stream else ""
    check(voice.playing and actual == cue, "expected %s, got %s playing=%s" % [cue, actual, voice.playing])

func peak() -> float:
    var value := 0.0
    for sample in meter.get_buffer(meter.get_frames_available()):
        value = maxf(value, absf(sample.x))
    return value

func tickle(cue: String, audible: bool) -> Array[float]:
    meter.clear_buffer()
    stroke(screen("Body03", -0.07))
    await frames(6)
    expect(cue)
    voice.PlayCue("hello")
    expect(cue)
    var animation: Array[float] = []
    var motion := pet.get_node("Motion")
    var rolled := 0
    for i in 115:
        await frames(1)
        animation.append(motion.get("parameters/Tickle/blend_amount"))
        if rolled == 0 and part("Foot02R").global_position.y > 0.57:
            rolled = i + 7
    var level := peak()
    print("24/", cue, " peak=", level, " roll frame=", rolled)
    check(level > 0.01 if audible else level == 0.0, "master level " + cue)
    check(not voice.playing, "no repeat on hold")
    button(screen("Body03"), false)
    await frames(125)
    check(rolled > 0, "rolled over " + cue)
    return animation

func meal() -> void:
    var fruit := pet.get_node("../Meadow/Basket/Apple1") as Node3D
    var chew := pet.get_node("../MeadowAudio/chew") as AudioStreamPlayer3D
    click(cam.unproject_position(fruit.global_position))
    click(screen("Head"))
    var bite_frame := 0
    var chew_frame := 0
    for frame in range(1, 91):
        await frames(1)
        if frame == 28:
            expect("sniff_1")
        if frame == 73:
            expect("apple_1")
            check(pet.get_node("../MeadowAudio/crunch").playing, "first bite crunch")
        if bite_frame == 0 and fruit.get_node("Bite1").visible:
            bite_frame = frame
        if chew_frame == 0 and chew.playing:
            chew_frame = frame
    print("24/bite=", bite_frame, " chew=", chew_frame, " playing at 90=", chew.playing)
    check(bite_frame > 0 and chew_frame > bite_frame, "chewing follows first bite")
    check(chew.playing, "chewing after contact")
    check(fruit.get_node("Bite1").visible, "voice matches bite")
    await frames(253)
    expect("apple_2")
    await frames(100)
    var cup := pet.get_node("../Meadow/Cup/Mug") as Node3D
    click(cam.unproject_position(cup.global_position))
    click(screen("Head"))
    await frames(301)
    check(pet.get_node("../Meadow/Cup").Level == 0, "last sip")
    expect("exhale_1")
    await frames(110)

func lift_and_wait_for_invitation() -> void:
    var head := screen("Head", 0.1)
    button(head, true)
    OS.delay_msec(520)
    await frames(6)
    expect("surprise_1")
    button(head, false)
    var activity := pet.get_node("Activity")
    for i in 1800:
        await frames(1)
        if activity.Current == "Invite":
            expect("invite_1")
            await frames(100)
            return
    check(false, "ball invitation after quiet time")
