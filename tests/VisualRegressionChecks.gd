# Embedded scene, --fixed-fps 60. Optional captures in a marked disposable directory.
extends SceneTree

var world: Node
var house: Node
var route: Node
var pet: Node3D
var head: Node3D
var nose: Node3D
var front: Node3D
var camera: Camera3D
var shots := ""
var failures := 0

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if ok: return
    failures += 1
    printerr("FAIL visual/", label)

func frames(n: int) -> void:
    for i in n: await process_frame

func shot(label: String) -> void:
    if shots.is_empty(): return
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(shots.path_join(label+".png"))

func click(at: Vector2) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event,true)

func run() -> void:
    var main := load("res://app/Main.tscn").instantiate() as Node
    root.add_child(main)
    if DisplayServer.get_name() != "headless":
        root.mode = Window.MODE_WINDOWED
        for arg in OS.get_cmdline_user_args():
            if not arg.begins_with("--pets-test-root="): continue
            var folder := arg.trim_prefix("--pets-test-root=")
            if FileAccess.file_exists(folder.path_join(".pets-test")): shots = folder
    root.size = Vector2i(1280,800)
    world = main.get_node("World")
    camera = world.get_node("Camera")
    route = world.get_node("Travel")
    house = world.get_node("HouseView")
    pet = world.get_node("Target")
    head = pet.find_child("Head",true,false)
    nose = pet.find_child("Nose",true,false)
    front = pet.find_child("Body01",true,false)
    if not shots.is_empty():
        RenderingServer.directional_shadow_atlas_set_size(4096,true)
        RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_HIGH)
    await frames(45)
    await shadows()
    await bedroom()
    await stairs()
    await enter(1)
    await shot("kitchen")
    print("Visual failures=",failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func shadows() -> void:
    if shots.is_empty(): return
    paused = true
    await RenderingServer.frame_post_draw
    var img := root.get_texture().get_image()
    img.save_png(shots.path_join("meadow.png"))
    # Right-hand daisy at 1280x800. Compare identical captures on the same GPU.
    print("Daisy high-frequency pixels=",grain(img,Rect2i(992,620,130,115)))
    var fov := camera.fov
    camera.fov = fov*.45
    await frames(4)
    await shot("antennae")
    camera.fov = fov
    paused = false

func grain(im: Image, region: Rect2i) -> int:
    var count := 0
    for y in range(region.position.y,region.end.y):
        for x in range(region.position.x,region.end.x):
            var c := im.get_pixel(x,y).get_luminance()
            var l := im.get_pixel(x-1,y).get_luminance()
            var r := im.get_pixel(x+1,y).get_luminance()
            var d := im.get_pixel(x,y+1).get_luminance()
            var u := im.get_pixel(x,y-1).get_luminance()
            if absf(c-(l+r+d+u)*.25) > .085: count += 1
    return count

func enter(room: int) -> void:
    house.OpenRoom(room,2)
    for i in 300:
        await process_frame
        if not route.InTransit and not house.Opened and route.Current == room: break
    await frames(15)
    check(route.Current == room and not route.InTransit,"enter "+str(room))

func bedroom() -> void:
    await enter(0)
    var bed := world.get_node("Layout/Bedroom/Scenery/Bed") as Node3D
    click(camera.unproject_position(bed.to_global(Vector3(-.25,.84,.12))))
    for i in 1300:
        await process_frame
        if pet.position.y > .03: break
    check(pet.position.y > .03,"approach bed")
    var previous := Vector3.ZERO
    var max_step := 0.0
    var min_lead := INF
    for i in 224:
        await process_frame
        var face := (nose.global_position-head.global_position) * Vector3(1,0,1)
        if i > 0: max_step = maxf(max_step,previous.angle_to(face))
        previous = face
        min_lead = minf(min_lead,(head.global_position-front.global_position).dot(face.normalized()))
        if i%20 == 0 or i in [145,150,155,158,159,165]:
            await shot("climb"+str(i))
    print("Bed turn step=",rad_to_deg(max_step)," face lead=",min_lead)
    check(max_step < deg_to_rad(9),"continuous head direction while settling")
    check(min_lead > .05,"face stays clear of chest while climbing")
    check(bed.get_node("Model/Pillow").position.y < -.09,"rest on pillow")
    await shot("pillow")

func stairs() -> void:
    await enter(2)
    var deck := world.get_node("Layout/StudioPath/Veranda") as Node3D
    var room := world.get_node("Layout/Studio/Scenery") as Node3D
    var overlaps := 0
    var contacts := 0
    for board in deck.get_children():
        if not (board is MeshInstance3D and board.mesh is BoxMesh): continue
        var a: AABB = board.global_transform * board.get_aabb()
        for plank in room.get_children():
            if not (plank is MeshInstance3D and plank.mesh is BoxMesh): continue
            var b: AABB = plank.global_transform * plank.get_aabb()
            if not a.intersects(b): continue
            contacts += 1
            if absf(a.end.y-b.end.y) < .0001: overlaps += 1
    check(contacts > 0,"found the joint between landing and floor")
    print("deck coplanar=",overlaps)
    check(overlaps == 0,"veranda and floor have distinct top faces")
    click(house.PassagePoint("Veranda"))
    await frames(180)
    check(route.Current == 3,"slide")
    click(house.PassagePoint("Steps"))
    var count := 0
    for i in 210:
        await process_frame
        if not route.InTransit: break
        if route.Progress >= .3 and route.Progress <= .85:
            if count % 4 == 0: await shot("steps"+str(count))
            count += 1
    check(route.Current == 2 and count > 0,"climb stairs")
