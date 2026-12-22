# Embedded main. Step its normal session clock without simulating an hour of physics.
extends SceneTree

var failures := 0
var main: Node
var world: Node
var sun: DirectionalLight3D
var shots := ""
var events := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    failures += 1
    printerr("FAIL 02-29/", label)

func frames(n: int) -> void:
    for i in n: await process_frame

func click(at: Vector2, button := MOUSE_BUTTON_LEFT) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.button_index = button
        event.pressed = down
        root.push_input(event, true)

func shot(label: String) -> void:
    if shots.is_empty(): return
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(shots.path_join(label+".png"))

func shadows(label: String) -> void:
    if shots.is_empty(): return
    for level in ["low","high"]:
        RenderingServer.directional_shadow_atlas_set_size(1024 if level == "low" else 4096, true)
        RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_LOW if level == "low" else RenderingServer.SHADOW_QUALITY_SOFT_HIGH)
        await frames(3)
        await shot(label+"-"+level)

func run() -> void:
    main = load("res://app/Main.tscn").instantiate()
    root.add_child(main)
    main.set_process(false)
    world = main.get_node("World")
    sun = world.get_node("Meadow/Sun")
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        for arg in OS.get_cmdline_user_args():
            var folder := arg.trim_prefix("--pets-test-root=")
            if FileAccess.file_exists(folder.path_join(".pets-test")): shots = folder
    root.size = Vector2i(1280,720) if shots.contains("wide29-") else Vector2i(1280,800)
    await frames(42)
    await cycle()
    print("02-29/DayLight failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func step(dt: float) -> void:
    main._process(dt)

func crossing() -> void:
    var angle := sun.rotation
    var tint := sun.light_color
    step(0.02)
    check(angle.distance_to(sun.rotation)<0.002 and tint.is_equal_approx(sun.light_color), "smooth boundary")

func cycle() -> void:
    var light := world.get_node_or_null("DayLight")
    if light: light.connect("EveningStarted", func(): events += 1)
    var room := world.get_node("Layout/Bedroom/Scenery/RoomLamp") as OmniLight3D
    var flower := world.get_node("Meadow/Foliage/Flowers/Sunny").get_child(0) as MeshInstance3D
    var petals := flower.material_override as ShaderMaterial
    var bud := world.get_node("Meadow/Background/LeftBud/Petal1") as MeshInstance3D
    var opening := bud.position
    var morning := sun.rotation.x
    var air := world.get_node("Meadow/WorldEnvironment") as WorldEnvironment
    var fog := air.environment.fog_density
    check(!room.visible and petals.get_shader_parameter("moisture") == 1.0, "dew before daylight")
    await shadows("morning")
    step(120)
    var mid := sun.rotation.x
    check(mid < morning and is_equal_approx(petals.get_shader_parameter("moisture"), 0.5), "gradual morning")
    await shadows("warming")
    step(59.99)
    await shadows("before-day")
    crossing()
    await shadows("day")
    check(petals.get_shader_parameter("fold") == 0.0, "open petals")
    check(bud.position.y > opening.y, "foreground bud opens")
    var field := world.get_node("Layout/Pots/Scenery").find_child("MorningFlower",true,false) as MeshInstance3D
    check(field.material_override == petals,"garden shares flower phase")
    var noon := sun.rotation.x
    check(noon < mid and air.environment.fog_density < fog, "short shadows and clear sky")
    step(367.49)
    check(sun.rotation.x > noon and sun.rotation_degrees.x < -30, "gradual sunset")
    await shadows("golden")
    step(52.49)
    check(events == 0 and !room.visible, "no early evening")
    await shadows("before-evening")
    crossing()
    check(events == 1 and room.visible, "one dusk event")
    await shadows("dusk")
    step(1.99)
    var halfway := room.light_energy
    step(10.01)
    check(halfway > 0 and halfway < room.light_energy, "gradual room lighting")
    await shadows("evening")
    check(petals.get_shader_parameter("fold") > 0.5 and room.light_energy > 1, "flowers closing and lights up")
    check(bud.position.y < opening.y, "foreground bud folds at sunset")
    check(sun.rotation.x > morning and sun.light_color.b < 0.6, "long peach shadows")
    var windows := world.get_node_or_null("Meadow/House/Cottage/WindowLight")
    check(windows != null and windows.visible, "lit windows")
    var sunset := sun.rotation
    room.hide()
    step(1)
    check(!room.visible, "dusk does not force lights back on")
    step(3600)
    check(events == 1 and !room.visible, "manual choice survives long evening")
    check(sun.rotation.is_equal_approx(sunset) and sun.light_energy > 0.4, "playable after one hour")
    await shot("late")
    await views()

func views() -> void:
    var button := main.get_node("WorldHud/Map") as BaseButton
    click(button.get_global_rect().get_center())
    await frames(27)
    var atlas := world.get_node("WorldMap")
    check(atlas.Opened and sun.rotation.is_equal_approx(atlas.get_node("Diorama/Sun").rotation), "map sun")
    check(!atlas.get_node("Diorama/House/WindowLight").get_child(0).visible,"map respects lamp switch")
    var flower := atlas.get_node("Diorama/Ground").find_child("MorningFlower",true,false) as MeshInstance3D
    check(flower.material_override == world.get_node("Meadow/Foliage/Flowers/Sunny").get_child(0).material_override, "map shares blooms")
    await shot("map")
    click(Vector2(50,600), MOUSE_BUTTON_RIGHT)
    await frames(40)
    var house := world.get_node("HouseView")
    house.OpenHome()
    await frames(56)
    var glass := house.get_node("Diorama/House/Front/Front_glass") as MeshInstance3D
    var reveal := glass.get_active_material(0) as ShaderMaterial
    check(reveal != null and reveal.get_shader_parameter("edge") > 0, "glass dissolves with the facade")
    await shot("opening")
    await frames(42)
    check(house.Choosing and sun.rotation.is_equal_approx(house.get_node("Diorama/Sun").rotation), "cutaway sun")
    await shot("house")
    click(house.RoomPoint(1))
    await frames(80)
    check(world.get_node("Travel").Current == 1, "evening kitchen reachable")
    await shot("kitchen")
    var angle := sun.rotation
    world.get_node("Camera").SetClose(true)
    await frames(58)
    check(world.get_node("Camera").fov < 25 and sun.rotation.is_equal_approx(angle), "same sun in close-up")
    await shot("close")
