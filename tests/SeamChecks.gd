# Render the active torso against a contrasting background, including the original five-piece mesh.
extends "TransferChecks.gd"

func exercise(previous: Dictionary) -> void:
    suite = "03-04/seams03"
    check(previous.get("Version")==23 and DisplayServer.get_name()!="headless","isolated window")
    var pet := world.get_node("Target") as Node3D
    var lens := Camera3D.new()
    current_scene.add_child(lens)
    lens.set_orthogonal(1.7,.05,30)
    lens.environment = Environment.new()
    lens.environment.background_mode = Environment.BG_COLOR
    lens.environment.background_color = Color.MAGENTA
    lens.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    lens.environment.ambient_light_color = Color.WHITE
    lens.cull_mask = 1 << 18
    lens.make_current()
    current_scene.get_node("WorldHud").hide()
    world.get_node("Wish").hide()
    world.get_node("Loupe").hide()
    # Double-sided fleece can show the inside of the opposite wall in a crack.
    var outside := StandardMaterial3D.new()
    outside.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
    outside.cull_mode = BaseMaterial3D.CULL_BACK
    var segments: Array[MeshInstance3D] = []
    var markers: Array[Node3D] = []
    for i in range(1,6):
        var mesh := pet.find_child("Plush0"+str(i),true,false) as MeshInstance3D
        segments.append(mesh)
        markers.append(pet.find_child("Body0"+str(i),true,false))
    pet.get_node("Motion").active = false
    var player := pet.get_node("Model/AnimationPlayer") as AnimationPlayer
    player.speed_scale = 0
    for clip in ["GreetingWave","Crawl"]:
        player.play(clip)
        player.seek(player.current_animation_length*.35,true)
        for day in [1,4,7,10]:
            pet.SetAge(day,1.0)
            var targets := segments.duplicate()
            if day != 7:
                var coat := pet.find_child("Coat" + str(day), true, false) as MeshInstance3D
                check(coat != null and coat.is_visible_in_tree() and coat.layers > 0, "active mesh")
                targets.assign([coat])
            var original := {}
            for mesh in targets:
                original[mesh] = mesh.material_override
                mesh.layers = lens.cull_mask
            for tint in [-1,0,1,2]:
                for mesh in targets:
                    mesh.material_override = outside if tint==-1 else original[mesh]
                if tint>=0: pet.SetVariant(tint)
                await frames(2)
                var front := markers[0].global_position
                var tail := markers[4].global_position
                var centre := front.lerp(tail,.5)
                var side := (tail-front).cross(Vector3.UP).normalized()
                lens.look_at_from_position(centre+(side+Vector3.UP*.15)*5,centre)
                await frames(2)
                await RenderingServer.frame_post_draw
                var pic := root.get_texture().get_image()
                var label := "%s-%d-%s" % [clip,day,"outside" if tint==-1 else str(tint)]
                check(pic.save_png(folder.path_join(label+".png"))==OK,label)
                check(background(pic.get_pixel(10,10)),label+" background")
                var gaps := 0
                for i in 4:
                    var a := lens.unproject_position(markers[i].global_position)
                    var b := lens.unproject_position(markers[i+1].global_position)
                    gaps += leaks(pic,a,b)
                print(label," gaps=",gaps)
                check(gaps==0,label+" visible background")

func background(pixel: Color) -> bool:
    return pixel.r>.7 and pixel.b>.7 and pixel.g<.3

func leaks(pic: Image, a: Vector2, b: Vector2) -> int:
    var count := 0
    var width := int(absf(b.x-a.x))
    check(width>30,"side view")
    var band := int(pic.get_height()*.09)
    for x in width:
        var p := Vector2i(a.lerp(b,float(x)/width))
        for y in range(p.y-band,p.y+band):
            if background(pic.get_pixel(p.x,y)): count += 1
    return count
