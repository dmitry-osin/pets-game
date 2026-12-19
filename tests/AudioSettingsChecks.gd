# Use a separate project copy named PetsAudioChecks-<unique id>. Run write, read, reset
# as three processes with the same project and --max-fps 60 (real mixer time).
extends SceneTree

var failures := 0
var panel: Control
var settings: Control
var mode: String
const FILE := "user://settings.cfg"
const CHANNELS := ["Master", "Leaf", "Effects", "Ambience"]

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 28/", label)

func wait_for(seconds: float) -> void:
    await create_timer(seconds, true).timeout

func button(point: Vector2, down: bool) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func click(target: Control) -> void:
    var point := target.get_global_rect().get_center()
    button(point, true)
    button(point, false)

func run() -> void:
    if not OS.get_user_data_dir().get_file().begins_with("PetsAudioChecks-"):
        printerr("Use a disposable project with an isolated user directory")
        quit(2)
        return
    var args := OS.get_cmdline_user_args()
    mode = args[0]
    # Pass a Windows PCK as the second argument to also check repacked UI geometry.
    if args.size() > 1 and not ProjectSettings.load_resource_pack(args[1], true):
        quit(2)
        return
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    panel = current_scene.get_node("Pause/Panel")
    settings = panel.get_node("Settings")
    check(settings.has_node("Leaf/Slider"), "sound controls present")
    if failures == 0:
        check(settings.position + settings.size / 2 == panel.size / 2, "settings centred after instancing")
        for name in CHANNELS:
            var title := settings.get_node(name + "/Title") as Label
            check(not title.text.is_empty() and slider(name).position.x > title.position.x + title.size.x, "row layout " + name)
        if mode == "read":
            verify([65, 33, 71, 0], ["Effects"])
        else:
            verify([100, 100, 70, 40], [])
        if mode == "write":
            check(DirAccess.make_dir_absolute("user://settings.cfg.tmp") == OK, "reserve conflicting temporary name")
        if mode != "reset":
            await open_settings()
            if mode == "write": await exercise()
            if mode == "blocked":
                var last := FileAccess.get_file_as_string(FILE)
                slider("Master").value = 23
                await wait_for(0.35)
                check(settings.get_node("Notice").text.contains("Не удалось"), "show file error")
                check(FileAccess.get_file_as_string(FILE) == last, "last saved settings unchanged")
                check(AudioServer.get_bus_volume_linear(0) < 0.24, "local edit still works")
            if mode == "read":
                click(settings.get_node("Reset"))
                verify([100, 100, 70, 40], [])
                click(settings.get_node("Back"))
                check_file()
    print("28/", mode, " failures=", failures)
    quit(1 if failures else 0)

func open_settings() -> void:
    click(current_scene.get_node("Pause/Clock"))
    var gear: Vector2 = panel.get_node("Gear").get_global_rect().get_center()
    button(gear, true)
    var end := Time.get_ticks_msec() + 2100
    while Time.get_ticks_msec() < end: await process_frame
    button(gear, false)
    check(paused and settings.is_visible_in_tree(), "open during pause")

func slider(channel: String) -> HSlider:
    return settings.get_node(channel + "/Slider")

func mute(channel: String) -> void:
    click(settings.get_node(channel + "/Mute"))

func verify(levels: Array, muted: Array) -> void:
    for i in CHANNELS.size():
        var name: String = CHANNELS[i]
        var bus := AudioServer.get_bus_index(name)
        var silent: bool = muted.has(name) or levels[i] == 0
        check(AudioServer.is_bus_mute(bus) == silent, "mute " + name)
        if levels[i] > 0:
            check(is_equal_approx(AudioServer.get_bus_volume_linear(bus), levels[i] / 100.0), "gain " + name)
        check(slider(name).value == levels[i], "slider " + name)
        check(settings.get_node(name + "/Mute").button_pressed == muted.has(name), "switch " + name)

func check_file() -> void:
    if not FileAccess.file_exists(FILE):
        check(false, "settings missing")
        return
    var data = JSON.parse_string(FileAccess.get_file_as_string(FILE))
    check(data is Dictionary and data.keys() == ["Audio", "Display", "Graphics"], "device data only")
    if not data is Dictionary: return
    check(data.Audio.size() == 4, "four channels")
    for name in CHANNELS:
        var entry: Dictionary = data.Audio[name]
        check(entry.size() == 2 and entry.has("Percent") and entry.has("Muted"), "no session data")

func peak() -> float:
    return maxf(AudioServer.get_bus_peak_volume_left_db(0, 0), AudioServer.get_bus_peak_volume_right_db(0, 0))

func exercise() -> void:
    for size in [Vector2i(1024, 768), Vector2i(2560, 1600), Vector2i(1280, 720)]:
        root.size = size
        await process_frame
        for name in CHANNELS:
            var region := slider(name).get_global_rect()
            check(root.get_visible_rect().encloses(region), "visible slider " + name)
            var title := settings.get_node(name + "/Title") as Label
            check(region.position.x - title.get_global_rect().end.x > 4, "label clearance " + name)
            check(not region.intersects(settings.get_node(name + "/Mute").get_global_rect()), "independent controls")
    var preview := settings.get_node("Preview") as AudioStreamPlayer
    for name in CHANNELS:
        var region := slider(name).get_global_rect()
        var p := region.position + region.size * Vector2(0.61, 0.5)
        button(p, true)
        button(p, false)
        check(slider(name).value > 55 and slider(name).value < 68, "mouse changes " + name)
        var loudest := -200.0
        for frame in 26:
            await process_frame
            loudest = maxf(loudest, peak())
        print("28/preview ", name, " ", preview.bus, " ", loudest, " dB")
        check(loudest > -80 and (name == "Master" or preview.bus == name), "heard " + name)
        mute(name)
        await wait_for(0.24)
        slider(name).value = 43
        await wait_for(0.28)
        check(not preview.playing and peak() < -90, "muted example " + name)
        mute(name)
        await wait_for(0.28)
        check(preview.playing, "example restored " + name)
    var track := slider("Leaf").get_global_rect()
    button(track.get_center(), true)
    var last := slider("Leaf").value
    root.focus_exited.emit()
    root.focus_entered.emit()
    button(track.get_center(), false)
    var hover := InputEventMouseMotion.new()
    hover.position = track.position + track.size * Vector2(0.9, 0.5)
    root.push_input(hover, true)
    check(slider("Leaf").value == last, "focus cancels slider drag")
    mute("Master")
    slider("Leaf").value = 33
    slider("Effects").value = 71
    slider("Ambience").value = 0
    slider("Master").value = 65
    mute("Effects")
    await wait_for(0.4)
    check(not preview.playing and peak() < -90, "master silences all examples")
    verify([65, 33, 71, 0], ["Master", "Effects"])
    mute("Master")
    await wait_for(0.42)
    verify([65, 33, 71, 0], ["Effects"])
    check_file()
    root.focus_exited.emit()
    root.focus_entered.emit()
    await wait_for(0.15)
    check(not preview.playing, "focus loss ends preview")
    click(settings.get_node("Back"))
    click(panel.get_node("Restart"))
    click(panel.get_node("Confirm/Accept"))
    await wait_for(0.18)
    check(not paused and current_scene.get_node("Meadow/Greeting").visible, "new greeting")
    verify([65, 33, 71, 0], ["Effects"])
