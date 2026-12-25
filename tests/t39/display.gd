# Additional real-time display and timing checks, loaded in a disposable copy.
extends "route.gd"

var measured := {}
var request: Dictionary
var probing := false
var mouse_at := Vector2.INF
var trips := []
var night_start := 0

func check_display() -> void:
    request = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("device.cfg")))
    var config: Dictionary = request.Graphics
    var display: Dictionary = request.Display
    var actual := root.get_texture().get_size()
    var sync := DisplayServer.window_get_vsync_mode()
    var scaled: bool = ProjectSettings.get_setting("display/window/stretch/mode") == "viewport"
    var requested := Vector2i(int(display.Width),int(display.Height))
    measured.merge({
        "fps": Engine.max_fps, "vsync": sync == DisplayServer.VSYNC_ENABLED,
        "mode": root.mode, "window": [root.size.x,root.size.y], "render": [actual.x,actual.y],
        "gpu": RenderingServer.get_video_adapter_name(),
        "screen_hz": DisplayServer.screen_get_refresh_rate(),
        "usable": str(DisplayServer.screen_get_usable_rect()),
        "shadows": world.get("Detail")
    })
    print("T39 display probe ", measured)
    await require(Engine.max_fps == int(config.Fps), "cap")
    await require(measured.shadows == int(config.Shadows), "shadow setting")
    await require(sync == (DisplayServer.VSYNC_ENABLED if config.VSync else DisplayServer.VSYNC_DISABLED), "vsync")
    var modes := [Window.MODE_FULLSCREEN, Window.MODE_WINDOWED, Window.MODE_EXCLUSIVE_FULLSCREEN]
    await require(root.mode == modes[int(display.Mode)], "display mode fallback")
    if int(display.Mode) == 1:
        await require(root.size == requested, "window fallback")
        var rect := Rect2i(DisplayServer.window_get_position_with_decorations(), DisplayServer.window_get_size_with_decorations())
        await require(DisplayServer.screen_get_usable_rect().encloses(rect), "window outside work area")
    await require(actual == (Vector2(2560,1600) if scaled else Vector2(root.size)), "render size")

func first_draw() -> void:
    measured["first_draw_ms"] = Time.get_ticks_msec()
    super.first_draw()

# Shared actions specify waits in 60 Hz units. Never stall the render thread.
func ticks(count: int) -> void:
    var end := Time.get_ticks_usec() + roundi(count * 1000000.0 / 60.0)
    while Time.get_ticks_usec() < end:
        await tree.process_frame

func until(test: Callable, label: String, limit := 420) -> void:
    var end := Time.get_ticks_usec() + roundi(limit * 1000000.0 / 60.0)
    while Time.get_ticks_usec() < end:
        if test.call(): return
        await tree.process_frame
    await require(false, label)

func _input(event: InputEvent) -> void:
    if probing and event is InputEventMouseMotion:
        mouse_at = event.position

func pointer_samples() -> void:
    phase = "cursor"
    var errors := []
    var glove := main.get_node("Hand/Glove") as Control
    var glove_errors := []
    for uv in [Vector2(.08,.14), Vector2(.5,.5), Vector2(.93,.87)]:
        var target: Vector2 = root.get_visible_rect().size * uv
        var pixel: Vector2 = (Vector2(root.size) * uv).round()
        var e := InputEventMouseMotion.new()
        e.position = pixel
        mouse_at = Vector2.INF
        probing = true
        root.push_input(e, false)
        probing = false
        await require(mouse_at.is_finite(), "pointer sample")
        var delta := ((mouse_at - target) * Vector2(root.size) / root.get_visible_rect().size).abs()
        errors.append(maxf(delta.x,delta.y))
        await require(delta.x <= .5001 and delta.y <= .5001, "cursor offset")
        await tree.process_frame
        var hot := glove.position + glove.pivot_offset
        var offset := ((hot - target) * Vector2(root.size) / root.get_visible_rect().size).abs()
        glove_errors.append(maxf(offset.x,offset.y))
        await require(glove.is_visible_in_tree() and offset.x <= .5001 and offset.y <= .5001, "glove offset")
    measured["cursor_errors_px"] = errors
    measured["glove_errors_px"] = glove_errors
    move(Vector2(160,400))

func close_up() -> void:
    phase = "loupe"
    var loupe := world.get_node("Loupe/Button") as BaseButton
    await until(func(): return loupe.is_visible_in_tree() and not loupe.disabled, "loupe")
    var fov := camera.fov
    click(loupe.get_global_rect().get_center())
    await ticks(85)
    await require(camera.fov < fov*.55, "zoom")
    var lens := camera.attributes as CameraAttributesPractical
    var blur: bool = request.Graphics.Blur
    measured["blur"] = lens.dof_blur_far_enabled
    await require(lens.dof_blur_near_enabled == blur and lens.dof_blur_far_enabled == blur, "blur")
    click(loupe.get_global_rect().get_center())
    await ticks(85)
    await require(is_equal_approx(camera.fov,fov) and not lens.dof_blur_far_enabled, "close zoom")

func travel(place: int, spring := false) -> void:
    phase = "spring" if spring else "map" + str(place)
    hud("Map")
    await ticks(26)
    await require(atlas.Opened, "map opens")
    var size: Vector2i = atlas.get_node("Diorama").size
    measured["map_size"] = [size.x,size.y]
    var extent := root.get_visible_rect().size
    var height := float([800,1200,1600][int(request.Graphics.Shadows)])
    var scale_factor := minf(1, minf(height/extent.y, sqrt(1.6*height*height/extent.x/extent.y)))
    await require(Vector2(size).distance_to(extent*scale_factor) < 1.5, "map quality")
    var start := Time.get_ticks_usec()
    click(atlas.SpringPoint() if spring else atlas.Point(place))
    # The room becomes current while the cutaway is still consuming clicks.
    await until(func(): return not atlas.Opened and not house.Opened and not route.InTransit and route.Current == place and route.AtSpring == spring, "map stop",600)
    trips.append({"to": phase, "ms": (Time.get_ticks_usec()-start)/1000.0})
    await ticks(12)

func lift_and_ball() -> void:
    phase = "lift"
    var pet := world.get_node("Target") as Node3D
    var head := pet.find_child("Head",true,false) as Node3D
    var at := camera.unproject_position(head.global_position + Vector3.UP*.1)
    var y := pet.position.y
    var start := Time.get_ticks_usec()
    button(at,true)
    move(at+Vector2.RIGHT,true)
    await require(world.get_node("PointerRouter").CapturedId == pet.get_instance_id(), "pickup")
    await until(func(): return pet.position.y > y+.005, "lift",150)
    measured["lift_ms"] = (Time.get_ticks_usec()-start)/1000.0
    await ticks(24)
    button(at,false)
    await until(func(): return pet.position.y < .03, "land")
    await ticks(60)
    phase = "ball"
    var ball := world.get_node("Meadow/Ball") as CharacterBody3D
    var center := point(ball.get_node("RedBall"))
    button(center,true)
    await ticks(46)
    start = Time.get_ticks_usec()
    var released := Engine.get_physics_frames()
    button(center,false)
    await until(func(): return ball.velocity.y > 0, "pop",120)
    var peak := ball.position.y
    var falling := false
    # physics_frame sees the preceding completed step, even at 30 rendered FPS.
    while Time.get_ticks_usec() - start < 3000000:
        await tree.physics_frame
        peak = maxf(peak,ball.position.y)
        if ball.velocity.y < 0: falling = true
        if falling and ball.velocity.y > 0:
            measured["bounce_ms"] = (Time.get_ticks_usec()-start)/1000.0
            measured["bounce_ticks"] = Engine.get_physics_frames()-released
            measured["physics_hz"] = Engine.physics_ticks_per_second
            measured["peak_m"] = peak
            break
    await require(measured.has("bounce_ms"), "first bounce")
    await ticks(160)

func fill_can() -> void:
    phase = "refill"
    var bank := world.get_node("Layout/Spring")
    var can := bank.get_node("Can")
    await require(can.Portions == 0, "can empty")
    click(camera.unproject_position(can.global_position+Vector3.UP*.36))
    click(point(bank.get_node("Bank/Dock")))
    await ticks(8)
    await require(can.Docked, "can docked")
    var start := Time.get_ticks_usec()
    click(point(bank.get_node("Bank/TapLeaf")))
    var portions := []
    for n in range(1,5):
        await until(func(): return can.Portions == n, "fill " + str(n),150)
        portions.append((Time.get_ticks_usec()-start)/1000.0)
    await require(not bank.Running, "flow stopped")
    measured["portions_ms"] = portions
    measured["fill_ms"] = portions.back()

func ripen() -> void:
    phase = "ripen"
    var grove := world.get_node("Layout/Orchard/Scenery")
    await until(func(): return not saves.Writing, "orchard save")
    var start := Time.get_ticks_usec()
    var slots := []
    var labels := ["apple","pear"]
    for i in 2:
        var slot := -1
        for j in [8,6][i]:
            if grove.Remaining(i,j) > 0:
                slot = j
                break
        await require(slot >= 0, "fallen fruit " + labels[i])
        slots.append(slot)
        measured[labels[i]+"_timer_ms"] = grove.Remaining(i,slot)*1000.0
    for i in 2:
        await until(func(): return grove.Remaining(i,slots[i]) <= 0, "ripe " + labels[i], 6000)
        measured[labels[i]+"_ms"] = (Time.get_ticks_usec()-start)/1000.0

func timing_route() -> void:
    await lift_and_ball()
    await grow_and_visit()
    await fill_can()
    await shake_trees()
    await ripen()
    await tuck_in()
    var night := world.get_node("Layout/Bedroom/Night")
    await until(func(): return night.Seconds >= 8, "night", 900)
    measured["night_ms"] = (Time.get_ticks_usec()-night_start)/1000.0
    phase = "waking"
    await until(func(): return saved().get("DaysLived",0) == 1, "day saved")
    await ticks(225)
    await until(func(): return saved().get("Life",{}).get("Phase",-1)==4, "awake")
    var state := saved()
    await require(state.Pet.Day==2 and not state.Ate and not state.Drank, "daily reset")
    days = 1
    measured["days"] = days
    await travel(5)

func button(at: Vector2, down: bool) -> void:
    if phase == "sleep" and down:
        night_start = Time.get_ticks_usec()
    super.button(at,down)

func run_route() -> void:
    await birth()
    await ticks(70)
    await pointer_samples()
    if Engine.max_fps != 60:
        await timing_route()
    await close_up()
    await navigate()
    await ticks(45)
    measured["trips"] = trips
    var out := FileAccess.open(folder.path_join("display.json"),FileAccess.WRITE)
    out.store_string(JSON.stringify(measured))
    out.close()
    mark("end")
    stopped = true
    print("T39 DONE ",mode)
    tree.quit(0)
