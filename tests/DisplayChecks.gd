# Run in a disposable copy with a unique PetsAudioChecks- application name.
# Run write, read and reset in sequence with the Windows display driver.
# For fallback, seed a separate copy with a confirmed size larger than its work area.
extends SceneTree

var failures := 0
var settings: Control
var display: Control
const FILE := "user://settings.cfg"

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 29/", label)

func button(point: Vector2, down: bool) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func click(target: Control) -> void:
    var point := target.get_global_rect().get_center()
    check(target.is_visible_in_tree() and root.get_visible_rect().encloses(target.get_global_rect()), str(target.name))
    button(point, true)
    button(point, false)

func frames(count := 5) -> void:
    for i in count:
        await process_frame

func press(path: String) -> void:
    click(display.get_node(path))
    await frames()

func open_panel(mode: String) -> void:
    click(current_scene.get_node("Pause/Clock"))
    var gear: Vector2 = settings.get_node("../Gear").get_global_rect().get_center()
    Input.warp_mouse(gear)
    await frames()
    button(gear, true)
    var end := Time.get_ticks_msec() + 2150
    while Time.get_ticks_msec() < end: await process_frame
    button(gear, false)
    check(paused and settings.is_visible_in_tree(), "open during pause")
    if mode == "write":
        settings.get_node("Leaf/Slider").value = 42
        click(settings.get_node("Leaf/Mute"))
    click(settings.get_node("Screen"))
    await frames()
    check(display.is_visible_in_tree(), "graphics page")

func run() -> void:
    if not OS.get_user_data_dir().get_file().begins_with("PetsAudioChecks-") or DisplayServer.get_name() == "headless":
        printerr("Requires a disposable project and Windows display")
        quit(2)
        return
    var args := OS.get_cmdline_user_args()
    if args.size() > 1 and not ProjectSettings.load_resource_pack(args[1], true):
        quit(2)
        return
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(10)
    settings = current_scene.get_node("Pause/Panel/Settings")
    display = settings.get_node_or_null("Display")
    check(display != null and settings.has_node("Screen"), "graphics controls present")
    if failures == 0:
        await open_panel(args[0])
        if failures == 0: await exercise(args[0])
    print("29/", args[0], " failures=", failures)
    quit(1 if failures else 0)

func exercise(mode: String) -> void:
    var options := display.get_node("Options")
    if mode == "write":
        check(root.mode == Window.MODE_FULLSCREEN and root.size == DisplayServer.screen_get_size(), "borderless desktop")
        check(Engine.max_fps == 60 and options.get_node("High").button_pressed, "defaults")
        await press("Options/Window")
        await press("Sizes/Presets/Size800x500")
        check_window(Vector2i(800, 500))
        await press("Trial/Return")
        check(root.mode == Window.MODE_FULLSCREEN, "reject")
        await press("Options/Fullscreen")
        check(root.mode == Window.MODE_EXCLUSIVE_FULLSCREEN, "exclusive")
        var start := Time.get_ticks_msec()
        var pet := current_scene.get_node("Meadow/Target") as Node3D
        var position := pet.position
        while display.get_node("Trial").visible and Time.get_ticks_msec() - start < 17000:
            await process_frame
        var elapsed := Time.get_ticks_msec() - start
        print("29/timeout ms after initial frames=", elapsed)
        check(elapsed >= 14000 and elapsed < 16500 and root.mode == Window.MODE_FULLSCREEN, "timeout")
        check(paused and pet.position == position, "world stayed paused")
        await press("Options/Window")
        await press("Sizes/Presets/Size960x600")
        await press("Trial/Accept")
        check_window(Vector2i(960, 600))
        await press("Options/Fullscreen")
        root.focus_exited.emit()
        root.focus_entered.emit()
        await frames()
        check_window(Vector2i(960, 600))
        check(options.visible, "focus loss cancels pending mode")
        await press("Options/Choose")
        await press("Sizes/Presets/Size800x500")
        await press("Trial/Accept")
        await press("Options/Sync")
        for cap in [30, 60, 120]:
            await press("Options/Fps" + str(cap))
            check(Engine.max_fps == cap, "limit " + str(cap))
        for quality in ["Medium", "High", "Low"]:
            await press("Options/" + quality)
            check(options.get_node(quality).button_pressed, quality)
        await press("Options/Blur")
        await press("Options/Defaults")
        await press("Trial/Return")
        check_custom(options)
        await press("Options/Fullscreen")
        check(display.get_node("Trial").visible, "close during preview")
    elif mode == "read":
        check_custom(options)
        await press("Options/Fullscreen")
        await press("Trial/Accept")
        check(root.mode == Window.MODE_EXCLUSIVE_FULLSCREEN, "accept exclusive")
    elif mode == "reset":
        check(root.mode == Window.MODE_EXCLUSIVE_FULLSCREEN, "exclusive restored")
        await press("Options/Defaults")
        await press("Trial/Accept")
        check(root.mode == Window.MODE_FULLSCREEN and Engine.max_fps == 60, "reset display")
        check(options.get_node("Blur").button_pressed and options.get_node("High").button_pressed, "reset quality")
        check(DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_ENABLED, "reset sync")
    elif mode == "fallback":
        check(root.mode == Window.MODE_FULLSCREEN, "unavailable window falls back")
        check(Engine.max_fps == 120 and options.get_node("Low").button_pressed, "keep independent options")
    else:
        check(false, "unknown test mode")

func check_window(expected: Vector2i) -> void:
    check(root.mode == Window.MODE_WINDOWED and root.size == expected and root.unresizable, "fixed window " + str(expected))
    var rect := Rect2i(DisplayServer.window_get_position_with_decorations(), DisplayServer.window_get_size_with_decorations())
    check(DisplayServer.screen_get_usable_rect().encloses(rect), "entire window accessible")

func check_custom(options: Node) -> void:
    check_window(Vector2i(800, 500))
    check(DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED and Engine.max_fps == 120, "sync and fps")
    check(not options.get_node("Blur").button_pressed and options.get_node("Low").button_pressed, "low shadows, no blur")
    var data = JSON.parse_string(FileAccess.get_file_as_string(FILE))
    check(data.Display.Width == 800 and data.Display.Height == 500, "only confirmed size on disk")
    check(data.Audio.Leaf.Percent == 42 and data.Audio.Leaf.Muted, "preserve audio")
    check(settings.get_node("Leaf/Slider").value == 42 and AudioServer.is_bus_mute(AudioServer.get_bus_index("Leaf")), "live mix")
