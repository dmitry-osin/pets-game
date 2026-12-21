# Run headless without storage at 60 fixed frames per second. MapResumeChecks covers disk-backed worlds.
extends SceneTree

var failures := 0
var panel: Control
var meadow: Node
var clock: Control

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        failures += 1
        printerr("FAIL 27/", label)

func frames(count: int) -> void:
    for i in count:
        await process_frame

func button(point: Vector2, down: bool) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func click(point: Vector2) -> void:
    button(point, true)
    button(point, false)

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event, true)

func centre(path: String) -> Vector2:
    var item := panel.get_node(path) as Control
    check(item.is_visible_in_tree() and root.get_visible_rect().encloses(item.get_global_rect()), path)
    return item.get_global_rect().get_center()

func press(path: String) -> void:
    click(centre(path))

func start_session() -> void:
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    panel = current_scene.get_node("Pause/Panel")
    clock = current_scene.get_node("Pause/Clock")
    meadow = current_scene.get_node("World")

func run() -> void:
    if DisplayServer.get_name() != "headless" or !OS.get_cmdline_user_args().is_empty():
        quit(2)
        return
    root.size = Vector2i(1280,800)
    await start_session()
    check(not auto_accept_quit, "window close requires permission")
    check(panel.has_node("Start") and panel.has_node("Confirm"), "menu exists")
    if failures == 0:
        await frames(151)
        await dialogs()
        for pass_index in 2:
            if pass_index:
                # The isolated replay returns to the title. Start another storage-free
                # session for the second interruption case instead of resetting a profile.
                await start_session()
                await frames(65)
            click(Vector2(350, 300))
            await frames(24)
            await care_and_replay(pass_index)
        await frames(390)
        check(meadow.get_node("Target/Voice").playing, "greeting voice")
        key(KEY_SPACE)
        await replay()
        await frames(562)
        check(current_scene.get_node("Start").visible, "isolated replay ended at title")
        click(current_scene.get_node("Start/Continue").get_global_rect().get_center())
        await frames(54)
        meadow = current_scene.get_node("World")
        check(not meadow.get_node("Greeting").visible, "new greeting finished")
        check(not meadow.has_node("Meadow/Basket/Apple4"), "no late refills in a storage-free session")
        check(not meadow.get_node("Target/Voice").playing, "no late voice")
        close_request()
        press("Confirm/Cancel")
        check(not paused and not meadow.get_node("Destination").visible, "no click through")
    print("27/Menu failures=", failures)
    quit(1 if failures else 0)

func close_request() -> void:
    root.close_requested.emit()
    check(paused and panel.get_node("Confirm").is_visible_in_tree(), "pending exit")

func dialogs() -> void:
    var intro := meadow.get_node("Greeting")
    var stamp: float = intro.Elapsed
    close_request()
    close_request()
    key(KEY_SPACE)
    await frames(16)
    check(intro.Elapsed == stamp and paused, "no resume under dialog")
    press("Confirm/Cancel")
    check(not paused and intro.Elapsed == stamp, "direct close cancelled")
    for size in [Vector2i(1024, 768), Vector2i(2560, 1600), Vector2i(1280, 800)]:
        root.size = size
        await frames(2)
        click(clock.get_global_rect().get_center())
        press("Start")
        press("Confirm/Cancel")
        check(paused and current_scene.get_node("World") == meadow, "cancel return to title")
        press("Exit")
        key(KEY_ESCAPE)
        check(paused and panel.get_node("Resume").is_visible_in_tree(), "manual pause preserved")
        press("Resume")
        check(not paused and intro.visible, "resume did not skip")
    key(KEY_SPACE)
    var door := panel.get_node("Exit") as Control
    var edge := door.get_global_rect().get_center() - Vector2.RIGHT * 39
    click(edge)
    var accept := panel.get_node("Confirm/Accept") as Control
    check(not accept.get_global_rect().intersects(door.get_global_rect()), "rapid double click must not exit")
    check(not accept.get_global_rect().intersects(panel.get_node("Start").get_global_rect()), "independent title click")
    var right := InputEventMouseButton.new()
    right.position = Vector2(32, 32)
    right.button_index = MOUSE_BUTTON_RIGHT
    right.pressed = true
    root.push_input(right, true)
    right.pressed = false
    root.push_input(right, true)
    check(paused and not panel.get_node("Confirm").visible, "right button cancels dialog")
    if panel.get_node("Confirm").visible: key(KEY_ESCAPE)
    var gear := centre("Gear")
    button(gear, true)
    await frames(2)
    button(gear, false)
    var settings := panel.get_node("Settings") as Control
    check(not settings.visible, "short hold")
    button(gear, true)
    root.focus_exited.emit()
    OS.delay_msec(2010)
    root.focus_entered.emit()
    await frames(2)
    button(gear, false)
    check(paused and not settings.visible, "interrupted hold")
    button(gear, true)
    OS.delay_msec(800)
    await frames(2)
    check(panel.get_node("Gear/Ring").value > 0.3, "visible progress while held")
    OS.delay_msec(1230)
    await frames(2)
    check(settings.visible, "long hold")
    button(gear, false)
    close_request()
    press("Confirm/Cancel")
    check(paused and settings.visible, "return to settings")
    press("Settings/Back")
    key(KEY_SPACE)
    check(not paused and intro.visible, "back to greeting")

func care_and_replay(index: int) -> void:
    var cam := meadow.get_node("Camera") as Camera3D
    var basket := meadow.get_node("Meadow/Basket")
    var apple := basket.get_node("Apple1") as Node3D
    var cup := meadow.get_node("Meadow/Cup")
    var head := meadow.get_node("Target/Model").find_child("Head", true, false) as Node3D
    var mug := cup.get_node("Mug") as Node3D
    var view := meadow.get_node("Wish/View")
    check(view.LearnedCount == 0, "fresh gestures")
    for item in [apple, mug]:
        click(cam.unproject_position(item.global_position))
        click(cam.unproject_position(head.global_position))
        for i in 100:
            if (item == apple and apple.get_node("Bite1").visible) or cup.Level == 0.75: break
            await process_frame
        key(KEY_SPACE)
        press("Start")
        await frames(36)
        press("Confirm/Cancel")
        root.focus_exited.emit()
        root.focus_entered.emit()
        check(paused, "focus kept pause")
        press("Resume")
        key(KEY_ESCAPE)
        await frames(80)
        check(apple.get_node("Bite1").visible, "one bite")
        check(cup.Level == (1.0 if item == apple else 0.75), "no repeated sip")
    check(view.LearnedCount > 0, "learned interaction")
    var point := cam.unproject_position(basket.get_node("Apple2").global_position)
    button(point, true)
    var motion := InputEventMouseMotion.new()
    motion.position = cam.unproject_position(Vector3(0, 0, 2))
    motion.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(motion, true)
    await frames(12)
    key(KEY_SPACE)
    root.focus_exited.emit()
    root.focus_entered.emit()
    button(motion.position, false)
    check(paused and meadow.get_node("PointerRouter").CapturedId == 0, "lost capture")
    check(!basket.has_node("Apple4") and apple.get_node("Bite1").visible, "no replacement while paused")
    if index == 1:
        press("Resume")
        await frames(190)
        check(!basket.has_node("Apple4") and apple.get_node("Bite1").visible, "no replacement after resume")
        key(KEY_SPACE)
    press("Resume")
    await frames(10)
    click(current_scene.get_node("WorldHud/Map").get_global_rect().get_center())
    await frames(20)
    check(meadow.get_node("WorldMap").Opened, "pause from map")
    key(KEY_SPACE)
    await replay()

func replay() -> void:
    var old: WeakRef = weakref(meadow)
    var mix := AudioServer.get_bus_volume_db(2)
    press("Start")
    press("Confirm/Accept")
    await frames(4)
    check(current_scene.get_node("Start").visible, "title after confirmed pause action")
    click(current_scene.get_node("Start/Replay").get_global_rect().get_center())
    await frames(4)
    meadow = current_scene.get_node("World")
    check(not paused and old.get_ref() == null, "old meadow disposed")
    check(meadow.get_node("Greeting").visible and meadow.get_node("Greeting").Elapsed < 0.2, "fresh intro")
    check(meadow.get_node("Meadow/Cup").Level == 1 and not meadow.has_node("Meadow/Basket/Apple4"), "fresh food")
    check(meadow.get_node("Wish/View").LearnedCount == 0, "no learned gestures")
    check(current_scene.find_children("wind", "AudioStreamPlayer3D", true, false).size() == 1, "one wind loop")
    check(current_scene.find_children("Cloud", "TextureButton", true, false).size() == 1, "one hint")
    check(AudioServer.get_bus_volume_db(2) == mix, "bus level preserved")
