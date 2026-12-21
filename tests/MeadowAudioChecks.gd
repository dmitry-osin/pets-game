# Run against Main with --headless --max-fps 60. The mixer uses wall time.
extends SceneTree

var failures := 0
var meadow: Node3D
var sound: Node
var meter := AudioEffectCapture.new()

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 25/", label)
        failures += 1

func wait_for(seconds: float) -> void:
    await create_timer(seconds, true).timeout

func peak() -> Vector2:
    var result := Vector2.ZERO
    for sample in meter.get_buffer(meter.get_frames_available()):
        result = result.max(sample.abs())
    return result

func master_peak_db() -> float:
    return maxf(AudioServer.get_bus_peak_volume_left_db(0, 0), AudioServer.get_bus_peak_volume_right_db(0, 0))

func run() -> void:
    root.size = Vector2i(1280, 800)
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    meadow = main.get_node("World")
    sound = meadow.get_node_or_null("MeadowAudio")
    check(sound != null, "meadow has a spatial sound layer")
    if sound:
        meter.buffer_length = 1.5
        AudioServer.add_bus_effect(0, meter)
        await check_mix()
        await check_drink()
        await check_contacts()
        await check_reentry(main)
        AudioServer.remove_bus_effect(0, AudioServer.get_bus_effect_count(0) - 1)
    print("25/MeadowAudio failures=", failures)
    quit(1 if failures else 0)

func check_mix() -> void:
    var ambience := AudioServer.get_bus_index("Ambience")
    var effects := AudioServer.get_bus_index("Effects")
    var leaf := AudioServer.get_bus_index("Leaf")
    check(is_equal_approx(AudioServer.get_bus_volume_linear(ambience), 0.4), "ambient default")
    check(is_equal_approx(AudioServer.get_bus_volume_linear(effects), 0.7), "effects default")
    AudioServer.set_bus_mute(leaf, true)
    await wait_for(0.55)
    check(peak().length() > 0.001, "meadow audible without voice")
    var wind := sound.get_node("wind") as AudioStreamPlayer3D
    for id in ["wind", "leaves", "insects", "bee", "roll"]:
        var player := sound.get_node(id) as AudioStreamPlayer3D
        check(player.stream.loop_mode == AudioStreamWAV.LOOP_FORWARD, "loop " + id)
        check(player.bus == ("Effects" if id == "roll" else "Ambience"), "routing " + id)
    for focus in [false, true]:
        if focus: root.focus_exited.emit()
        else: paused = true
        await wait_for(0.08)
        check(wind.volume_linear > 0 and wind.volume_linear < 1, "smooth fade")
        await wait_for(0.42)
        meter.clear_buffer()
        await wait_for(0.23)
        check(peak() == Vector2.ZERO and wind.stream_paused, "silence")
        var position := wind.get_playback_position()
        if focus: root.focus_entered.emit()
        else: paused = false
        await wait_for(0.46)
        check(wind.playing and wind.get_playback_position() > position, "resume without restarting")
        check(peak().length() > 0.001, "sound returns")
    AudioServer.set_bus_mute(0, true)
    await wait_for(0.25)
    meter.clear_buffer()
    await wait_for(0.23)
    # The capture effect precedes the Master fader. The output meters follow it.
    check(peak().length() > 0.001, "ambience still feeds muted master")
    var muted := master_peak_db()
    check(muted < -90, "master silences both output channels")
    AudioServer.set_bus_mute(0, false)
    await wait_for(0.25)
    check(master_peak_db() > -80, "master restores audio")
    print("25/master dB muted=", muted, " restored=", master_peak_db())
    check(is_equal_approx(AudioServer.get_bus_volume_linear(ambience), 0.4), "master preserves ambience")
    check(is_equal_approx(AudioServer.get_bus_volume_linear(effects), 0.7), "master preserves effects")
    AudioServer.set_bus_mute(ambience, true)
    await wait_for(0.28)
    for side in [-1, 1]:
        meter.clear_buffer()
        sound.PlayAt("spark", Vector3(side * 4, 1, 0))
        await wait_for(0.72)
        var levels := peak()
        print("25/stereo ", side, " ", levels)
        check((levels.y - levels.x) * side > 0.001, "stereo follows the event")
    AudioServer.set_bus_mute(effects, true)
    await wait_for(0.25)
    meter.clear_buffer()
    sound.PlayAt("bounce", Vector3.ZERO)
    await wait_for(0.32)
    check(peak() == Vector2.ZERO, "effects mute")
    for bus in [leaf, ambience, effects]:
        AudioServer.set_bus_mute(bus, false)

func check_contacts() -> void:
    var ball := meadow.get_node("Meadow/Ball") as CharacterBody3D
    ball.Apply(2, Vector3.ZERO)
    var bounce := sound.get_node("bounce") as AudioStreamPlayer3D
    for i in 95:
        var falling := ball.velocity.y < -1
        await physics_frame
        if falling and ball.velocity.y > 0:
            await process_frame
            check(bounce.global_position.distance_to(ball.global_position) < 0.3, "bounce location")
            check(bounce.playing, "sound on rebound")
            break
        check(i < 94, "rebound occurs")
    await wait_for(1.3)
    ball.Apply(1, Vector3.ZERO)
    await wait_for(0.22)
    check(sound.get_node("roll").playing, "roll follows moving ball")
    await wait_for(3.0)
    check(not sound.get_node("roll").playing, "roll ends")
    for i in 20:
        sound.PlayAt("impact", Vector3(i, 0, 0))
    check(sound.get_node("impact").global_position.x == 0, "rapid impacts keep first contact")
    await wait_for(0.25)
    var first: float = sound.get_node("impact").pitch_scale
    sound.PlayAt("impact", Vector3.LEFT)
    check(sound.get_node("impact").pitch_scale != first, "next contact varies")

func check_reentry(main: Node) -> void:
    var count := sound.get_child_count()
    main.remove_child(meadow)
    main.add_child(meadow)
    await wait_for(0.42)
    check(count == sound.get_child_count(), "no duplicate sound players")
    for id in ["wind", "leaves", "insects"]:
        check(sound.get_node(id).playing, "resume on re-entry " + id)

func click(target: Node3D) -> void:
    var cam := meadow.get_node("Camera") as Camera3D
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = cam.unproject_position(target.global_position)
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)

func check_drink() -> void:
    var cup := meadow.get_node("Meadow/Cup")
    var sip := sound.get_node("sip") as AudioStreamPlayer3D
    var head := meadow.get_node("Target").find_child("Head", true, false) as Node3D
    click(cup.get_node("Mug"))
    click(head)
    var last: float = cup.Level
    var sips := 0
    var heard := false
    for i in 400:
        await process_frame
        var started := sip.playing and not heard
        check(started == (cup.Level < last), "sip matches the level change")
        if started:
            sips += 1
            check(sip.global_position.distance_to(head.global_position) < 1, "sip at mouth")
        last = cup.Level
        heard = sip.playing
        if last == 0: break
    check(sips == 4, "four separate sips")
    await wait_for(1.8)
    check(!sound.get_node("fill").playing, "no automatic water")
    await wait_for(2)
    check(cup.Level == 0 and !sound.get_node("refill").playing, "no refill sound for empty mug")
